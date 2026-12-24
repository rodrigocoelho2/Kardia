using System.Globalization;
using System.Text;
using Kardia.Library.Enums;
using Kardia.Sdk.Models;
using Microsoft.AspNetCore.Html;

namespace Kardia.Website.Helpers;

/// <summary>
/// The charts, drawn on the server as inline SVG (no chart library, nothing to load). The drawings stretch with their
/// box: lines and dots keep their width (non-scaling strokes) and every label is HTML beside them, so text has the same
/// size on a phone and on a computer. Colours come from app.css.
/// </summary>
public static class Charts
{
    private const double Width = 360;

    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static int _ids;

    /// <summary>A score ring: a flat track and the value in the pillar's gradient, with round caps.</summary>
    /// <param name="percent">How full, 0–100.</param>
    /// <param name="palette">rec, mid, low, slp, str or nrg.</param>
    /// <param name="id">A fixed id for its gradient (the rings that stay from page to page), or null for a new one.</param>
    /// <returns>The SVG.</returns>
    public static IHtmlContent Ring(double percent, string palette, string? id = null)
    {
        id ??= NextId();
        return new HtmlString(string.Create(Invariant,
            $"<svg class=\"ring p-{palette}\" viewBox=\"0 0 220 220\" aria-hidden=\"true\"><defs><linearGradient id=\"{id}\" x1=\"0\" y1=\"0\" x2=\"1\" y2=\"1\"><stop offset=\"0\" class=\"rg-a\"/><stop offset=\"1\" class=\"rg-b\"/></linearGradient></defs><circle cx=\"110\" cy=\"110\" r=\"96\" class=\"track\"/><circle cx=\"110\" cy=\"110\" r=\"96\" class=\"arc{Zero(percent)}\" pathLength=\"100\" stroke=\"url(#{id})\" style=\"--off:{Off(percent)}\"/></svg>"));
    }

    /// <summary>A small ring in one colour (the week strip).</summary>
    /// <param name="percent">How full, 0–100.</param>
    /// <param name="palette">rec, mid, low, slp or str.</param>
    /// <returns>The SVG.</returns>
    public static IHtmlContent MiniRing(double percent, string palette) => new HtmlString(string.Create(Invariant,
        $"<svg class=\"mini-ring p-{palette}\" viewBox=\"0 0 30 30\" aria-hidden=\"true\"><circle cx=\"15\" cy=\"15\" r=\"13\" class=\"track\"/><circle cx=\"15\" cy=\"15\" r=\"13\" class=\"arc{Zero(percent)}\" pathLength=\"100\" style=\"--off:{Off(percent)}\"/></svg>"));

    // An empty arc still draws its round cap, a stray dot on days without data: it is hidden instead.
    private static string Zero(double percent) => percent < 0.5 ? " zero" : string.Empty;

    private static string Off(double percent) => (100 - Math.Clamp(percent, 0, 100)).ToString("0.#", Invariant);

    /// <summary>The heart rate through a day: the line goes from blue to red as the heart speeds up.</summary>
    /// <param name="day">The day.</param>
    /// <param name="points">5-minute heart-rate points.</param>
    /// <param name="live">Whether the last point is now (it beats).</param>
    /// <param name="label">What a screen reader hears.</param>
    /// <returns>The chart.</returns>
    public static IHtmlContent DayHeart(DateOnly day, IReadOnlyList<HeartRatePointDTO> points, bool live, string label)
    {
        const double height = 180;
        var start = day.ToDateTime(TimeOnly.MinValue);
        // One point every ten minutes reads as a line; every five, as noise.
        var known = points.GroupBy(p => (int)((p.At - start).TotalMinutes / 10)).Where(static g => g.Key is >= 0 and < 144)
            .Select(static g => (X: (g.Key + 0.5) / 144 * Width, Bpm: g.Average(static p => (double)p.Bpm))).ToList();
        if (known.Count < 2)
        {
            return HtmlString.Empty;
        }

        var low = Math.Min(42, known.Min(static p => p.Bpm) - 4);
        var high = Math.Max(150, known.Max(static p => p.Bpm) + 10);
        double Y(double bpm) => 168 - (bpm - low) / (high - low) * 158;
        var line = Smooth([.. known.Select(p => (p.X, Y(p.Bpm)))]);
        var last = known[^1];
        var id = NextId();
        return Plot(height, label, string.Create(Invariant,
            $"<defs><linearGradient id=\"{id}\" gradientUnits=\"userSpaceOnUse\" x1=\"0\" y1=\"{Y(42):0}\" x2=\"0\" y2=\"{Y(182):0}\"><stop offset=\"0\" stop-color=\"#5BB4F5\"/><stop offset=\".34\" stop-color=\"#4CC9A0\"/><stop offset=\".6\" stop-color=\"#FFC14D\"/><stop offset=\".82\" stop-color=\"#FF7A3D\"/><stop offset=\"1\" stop-color=\"#F2486A\"/></linearGradient></defs>{Area(line, known[0].X, last.X, height, "a-str")}<path d=\"{line}\" class=\"line draw\" pathLength=\"1\" style=\"stroke:url(#{id})\"/>"),
            Dot(last.X, Y(last.Bpm), height, "#5BB4F5", live), Hours(0));
    }

    /// <summary>The stress monitor: one thin bar per 10-minute block from waking up, as tall as the stress (0–3).</summary>
    /// <param name="day">The day.</param>
    /// <param name="blocks">The blocks.</param>
    /// <param name="label">What a screen reader hears.</param>
    /// <param name="tall">Taller, for its own screen.</param>
    /// <returns>The chart.</returns>
    public static IHtmlContent Stress(DateOnly day, IReadOnlyList<StressBlockDTO> blocks, string label, bool tall = false)
    {
        const double height = 76;
        var start = day.ToDateTime(TimeOnly.MinValue);
        var from = From(blocks.Count > 0 ? blocks[0].At : null);
        var top = Math.Max(2.2, blocks.Select(static b => b.Active ? 0 : b.Level ?? 0).DefaultIfEmpty(0).Max());
        var paths = new[] { new StringBuilder(), new StringBuilder(), new StringBuilder(), new StringBuilder() };
        foreach (var block in blocks)
        {
            var x = ((block.At - start).TotalMinutes - from * 60) / ((24 - from) * 60) * (Width - 4) + 2;
            if (x < 0 || x > Width)
            {
                continue;
            }

            if (block.Active)
            {
                paths[0].Append(Invariant, $"M{x:0.0} 74V68");
            }
            else if (block.Level is { } level)
            {
                paths[level >= 2 ? 3 : level >= 1 ? 2 : 1].Append(Invariant, $"M{x:0.0} 74V{72 - Math.Max(0.06, level) / top * 66:0.0}");
            }
        }

        var svg = string.Concat(paths.Select((p, i) => p.Length == 0 ? string.Empty : $"<path d=\"{p}\" class=\"sticks k{i}\"/>"));
        return Plot(height, label, svg, string.Empty, Hours(from), "wipe", tall ? 104 : 76);
    }

    /// <summary>The energy bank through the day, from waking up, 0–100.</summary>
    /// <param name="day">The day.</param>
    /// <param name="points">The charge.</param>
    /// <param name="live">Whether the last point is now (it beats).</param>
    /// <param name="label">What a screen reader hears.</param>
    /// <returns>The chart.</returns>
    public static IHtmlContent Energy(DateOnly day, IReadOnlyList<TrendPointTimeDTO> points, bool live, string label)
    {
        const double height = 170;
        if (points.Count < 2)
        {
            return HtmlString.Empty;
        }

        var start = day.ToDateTime(TimeOnly.MinValue);
        var from = From(points[0].At);
        double X(DateTime at) => Math.Clamp(((at - start).TotalMinutes - from * 60) / ((24 - from) * 60), 0, 1) * Width;
        static double Y(double value) => 164 - value / 100 * 154;
        var every = Math.Max(1, points.Count / 40);
        var kept = points.Where((_, i) => i % every == 0 || i == points.Count - 1).Select(p => (X(p.At), Y(p.Value))).ToList();
        var line = Smooth(kept);
        var (lastX, lastY) = kept[^1];
        return Plot(height, label, $"{Area(line, kept[0].Item1, lastX, height, "a-nrg")}<path d=\"{line}\" class=\"line draw l-nrg\" pathLength=\"1\"/>", Dot(lastX, lastY, height, "var(--nrg)", live), Hours(from));
    }

    /// <summary>The night: one lane per stage (awake, REM, light, deep) joined where the stage changes.</summary>
    /// <param name="sleep">The night.</param>
    /// <returns>The chart (empty when only totals were synced).</returns>
    public static IHtmlContent Night(SleepDTO sleep)
    {
        if (sleep.Segments.Count == 0 || sleep.BedStart is not { } start || sleep.BedEnd is not { } end || end <= start)
        {
            return HtmlString.Empty;
        }

        const double height = 168;
        var total = (end - start).TotalMinutes;
        double X(DateTime at) => Math.Clamp((at - start).TotalMinutes / total, 0, 1) * Width;
        static double Lane(SleepStage stage) => stage switch { SleepStage.Awake => 4, SleepStage.Rem => 48, SleepStage.Core => 92, _ => 136 };
        static string Css(SleepStage stage) => stage switch { SleepStage.Awake => "st-awake", SleepStage.Rem => "st-rem", SleepStage.Core => "st-core", _ => "st-deep" };
        var links = new StringBuilder();
        var blocks = new StringBuilder();
        for (var i = 0; i < sleep.Segments.Count; i++)
        {
            var segment = sleep.Segments[i];
            var x = X(segment.Start);
            if (i > 0)
            {
                links.Append(Invariant, $"M{x:0.0} {Lane(sleep.Segments[i - 1].Stage) + 15}V{Lane(segment.Stage) + 15}");
            }

            blocks.Append(Invariant, $"<rect x=\"{x:0.0}\" y=\"{Lane(segment.Stage)}\" width=\"{Math.Max(3.5, X(segment.End) - x - 1):0.0}\" height=\"30\" rx=\"5\" ry=\"7\" class=\"{Css(segment.Stage)}\"/>");
        }

        return Plot(height, $"Sleep stages from {start:HH:mm} to {end:HH:mm}, {sleep.Cycles} cycles", $"<path d=\"{links}\" class=\"links\"/>{blocks}", string.Empty,
            $"<div class=\"xaxis two\"><span>{start:HH:mm}</span><span>{end:HH:mm}</span></div>", "wipe");
    }

    /// <summary>
    /// A line you can drag a finger over to read any day (app.js moves the marker and the number).
    /// </summary>
    /// <param name="points">The points, oldest first.</param>
    /// <param name="low">The bottom of your usual range.</param>
    /// <param name="high">The top of your usual range.</param>
    /// <param name="label">What a screen reader hears.</param>
    /// <returns>The chart (empty with fewer than two points).</returns>
    public static IHtmlContent Scrub(IReadOnlyList<TrendPointDTO> points, double low, double high, string label)
    {
        const double height = 170;
        var known = points.Select((p, i) => (p, i)).Where(static x => x.p.Value is not null).Select(static x => (x.i, x.p.Date, Value: x.p.Value!.Value)).ToList();
        if (known.Count < 2)
        {
            return HtmlString.Empty;
        }

        var bottom = Math.Min(known.Min(static p => p.Value), low);
        var top = Math.Max(known.Max(static p => p.Value), high);
        var pad = Math.Max(1, (top - bottom) * 0.08);
        (bottom, top) = (bottom - pad, top + pad);
        double X(int index) => 14 + index * (Width - 28) / Math.Max(1, points.Count - 1);
        double Y(double value) => 160 - (value - bottom) / (top - bottom) * 146;
        var places = known.Select(p => (X(p.i), Y(p.Value))).ToList();
        var line = Smooth(places);
        var (lastX, lastY) = places[^1];
        var data = string.Join(',', known.Select((p, i) => string.Create(Invariant, $"[{places[i].Item1 / Width * 100:0.0},{places[i].Item2 / height * 100:0.0},{p.Value:0},\"{Fmt.ShortDate(p.Date)}\"]")));
        return Plot(height, label, string.Create(Invariant,
            $"<rect x=\"0\" y=\"{Y(high):0.0}\" width=\"{Width}\" height=\"{Math.Max(2, Y(low) - Y(high)):0.0}\" class=\"usual\"/>{Area(line, places[0].Item1, lastX, height, "a-rec")}<path d=\"{line}\" class=\"line draw l-rec\" pathLength=\"1\"/>"),
            string.Create(Invariant, $"<i class=\"hair\" style=\"left:{lastX / Width * 100:0.0}%\"></i><i class=\"grip\" style=\"left:{lastX / Width * 100:0.0}%;top:{lastY / height * 100:0.0}%\"></i>"),
            attributes: $" data-scrub='[{data}]'");
    }

    /// <summary>The heart rate of a workout, white on its card.</summary>
    /// <param name="bpms">One point a minute.</param>
    /// <returns>The chart.</returns>
    public static IHtmlContent Workout(IReadOnlyList<int> bpms)
    {
        const double height = 84;
        if (bpms.Count < 2)
        {
            return HtmlString.Empty;
        }

        double low = bpms.Min() - 6, high = bpms.Max() + 4;
        var line = Smooth([.. bpms.Select((b, i) => (i * Width / (bpms.Count - 1), 80 - (b - low) / (high - low) * 74))]);
        return Plot(height, null, $"<path d=\"{line}L{Width} {height}L0 {height}Z\" class=\"wipe\" fill=\"rgba(255,255,255,.24)\"/><path d=\"{line}\" class=\"line draw\" pathLength=\"1\" style=\"stroke:#FFF;stroke-width:3.5\"/>", string.Empty);
    }

    /// <summary>The strain line drawn over recovery bars (stretches with its box).</summary>
    /// <param name="strains">The strain of each day.</param>
    /// <returns>The SVG.</returns>
    public static IHtmlContent StrainLine(IReadOnlyList<double?> strains)
    {
        var width = strains.Count * 100;
        var places = strains.Select(static (s, i) => (s, i)).Where(static p => p.s is not null).Select(static p => (p.i * 100.0 + 50, 200 - p.s!.Value / 21 * 180)).ToList();
        return places.Count < 2 ? HtmlString.Empty : new HtmlString(
            $"<svg class=\"strain-overlay\" viewBox=\"0 0 {width} 200\" preserveAspectRatio=\"none\" aria-hidden=\"true\"><path d=\"{Smooth(places)}\" class=\"line draw l-str\" pathLength=\"1\"/></svg>");
    }

    /// <summary>Biological age against the calendar over the last months.</summary>
    /// <param name="history">Points, oldest first.</param>
    /// <returns>The chart.</returns>
    public static IHtmlContent AgeHistory(IReadOnlyList<AgePointDTO> history)
    {
        if (history.Count < 2)
        {
            return HtmlString.Empty;
        }

        const double height = 160;
        var values = history.SelectMany(static p => new[] { p.BiologicalAge, p.ChronologicalAge }).ToList();
        var low = Math.Floor(values.Min() - 1);
        var high = Math.Ceiling(values.Max() + 1);
        double X(int index) => 6 + index * (Width - 12) / (history.Count - 1);
        double Y(double v) => 150 - (v - low) / (high - low) * 140;
        var bio = history.Select((p, i) => (X(i), Y(p.BiologicalAge))).ToList();
        var line = Smooth(bio);
        var calendar = Smooth([.. history.Select((p, i) => (X(i), Y(p.ChronologicalAge)))]);
        var months = new[] { 0, history.Count / 2, history.Count - 1 }.Distinct()
            .Select(i => (X(i) / Width * 100, history[i].Date.ToString("MMM", Invariant)));
        return Plot(height, $"Biological age over the last months, from {history[0].BiologicalAge.ToString("0.0", Invariant)} to {history[^1].BiologicalAge.ToString("0.0", Invariant)}",
            $"<path d=\"{calendar}\" class=\"line dashed\"/>{Area(line, bio[0].Item1, bio[^1].Item1, height, "a-nrg")}<path d=\"{line}\" class=\"line draw l-nrg\" pathLength=\"1\"/>",
            Dot(bio[^1].Item1, bio[^1].Item2, height, "var(--nrg)", false) + Ticks(height, [(Y(high), high), (Y((low + high) / 2), (low + high) / 2), (Y(low), low)], 0), Labels(months));
    }

    /// <summary>One point of a <see cref="Series"/>.</summary>
    /// <param name="Date">The day (or the first day of the week it stands for).</param>
    /// <param name="Value">The value, or null for a gap.</param>
    /// <param name="Low">The bottom of the band behind the point (your typical range), if any.</param>
    /// <param name="High">The top of the band, if any.</param>
    /// <param name="Status">A class for the point's dot (in, out, far), if any.</param>
    public sealed record SeriesPoint(DateOnly Date, double? Value, double? Low = null, double? High = null, string? Status = null);

    /// <summary>
    /// A line over days or weeks: the area under it, an optional band behind it (your typical range, day by day), dots
    /// coloured by status, the lowest and highest value on the right and a few dates under it. Used by trends, reports
    /// and the Health Monitor.
    /// </summary>
    /// <param name="points">The points, oldest first.</param>
    /// <param name="cssClass">The colour class (ser-rec, ser-slp, ser-str, ser-sky, ser-rose, ser-mid).</param>
    /// <param name="label">What a screen reader hears.</param>
    /// <param name="decimals">Decimals of the axis labels.</param>
    /// <param name="dots">Whether to draw a dot on every point.</param>
    /// <param name="floor">A value the axis must include (0 for strain, for example).</param>
    /// <param name="smooth">Points of a rolling average drawn over a faded daily line (0 = none).</param>
    /// <returns>The chart.</returns>
    public static IHtmlContent Series(IReadOnlyList<SeriesPoint> points, string cssClass, string label, int decimals = 0, bool dots = false, double? floor = null, int smooth = 0)
    {
        var known = points.Where(static p => p.Value is not null).ToList();
        if (known.Count < 2)
        {
            return new HtmlString("<p class=\"muted small-note\">Not enough days yet to draw this.</p>");
        }

        const double height = 150;
        var values = known.Select(static p => p.Value!.Value)
            .Concat(points.Where(static p => p.Low is not null).Select(static p => p.Low!.Value))
            .Concat(points.Where(static p => p.High is not null).Select(static p => p.High!.Value))
            .Concat(floor is { } f ? [f] : [])
            .ToList();
        var low = values.Min();
        var high = values.Max();
        var pad = Math.Max((high - low) * 0.12, Math.Abs(high) * 0.02 + 0.5);
        low = floor is { } floorValue && floorValue >= low - pad ? Math.Min(low, floorValue) : low - pad;
        high += pad;
        double X(int index) => 6 + index * (Width - 12) / Math.Max(1, points.Count - 1);
        double Y(double value) => 144 - (value - low) / (high - low) * 136;

        var svg = new StringBuilder();

        // The band: your typical range, which moves day by day.
        var banded = points.Select(static (p, i) => (p, i)).Where(static x => x.p.Low is not null && x.p.High is not null).ToList();
        if (banded.Count > 1)
        {
            var upper = Smooth([.. banded.Select(x => (X(x.i), Y(x.p.High!.Value)))]);
            var lower = Smooth([.. banded.AsEnumerable().Reverse().Select(x => (X(x.i), Y(x.p.Low!.Value)))]);
            svg.Append(Invariant, $"<path d=\"{upper}L{lower[1..]}Z\" class=\"usual\"/>");
        }

        // The line breaks at gaps of more than a few points; the area follows the line.
        var segments = new List<List<(double X, double Y)>>();
        var current = new List<(double X, double Y)>();
        var missing = 0;
        for (var i = 0; i < points.Count; i++)
        {
            if (points[i].Value is not { } value)
            {
                missing++;
                continue;
            }

            if (missing > 3 && current.Count > 0)
            {
                segments.Add(current);
                current = [];
            }

            missing = 0;
            current.Add((X(i), Y(value)));
        }

        if (current.Count > 0)
        {
            segments.Add(current);
        }

        foreach (var segment in segments.Where(static s => s.Count > 1))
        {
            var line = Smooth(segment);
            if (banded.Count <= 1)
            {
                svg.Append(Area(line, segment[0].X, segment[^1].X, height, "a-c"));
            }

            svg.Append(Invariant, $"<path d=\"{line}\" class=\"line draw{(smooth > 1 ? " faded" : string.Empty)}\" pathLength=\"1\"/>");
        }

        if (smooth > 1)
        {
            var averaged = points.Select((p, i) =>
            {
                var window = points.Skip(Math.Max(0, i - smooth + 1)).Take(Math.Min(smooth, i + 1)).Where(static w => w.Value is not null).Select(static w => w.Value!.Value).ToList();
                return (i, Value: window.Count >= Math.Max(2, smooth / 2) ? window.Average() : (double?)null);
            }).Where(static x => x.Value is not null).ToList();
            if (averaged.Count > 1)
            {
                svg.Append(Invariant, $"<path d=\"{Smooth([.. averaged.Select(x => (X(x.i), Y(x.Value!.Value)))])}\" class=\"line draw\" pathLength=\"1\"/>");
            }
        }

        // Dots are lines of no length with round ends: they stay round however the drawing stretches.
        for (var i = 0; i < points.Count; i++)
        {
            if (points[i].Value is { } value && (dots || points[i].Status is "out" or "far"))
            {
                svg.Append(Invariant, $"<path d=\"M{X(i):0.0} {Y(value):0.0}h.01\" class=\"pt {points[i].Status}\"/>");
            }
        }

        var lastIndex = points.Select(static (p, i) => (p, i)).Last(static x => x.p.Value is not null).i;
        var span = points[^1].Date.DayNumber - points[0].Date.DayNumber;
        var labels = new[] { 0, points.Count / 3, points.Count * 2 / 3, points.Count - 1 }.Distinct()
            .Select(i => (X(i) / Width * 100, points[i].Date.ToString(span > 200 ? "MMM" : "d MMM", Invariant)));
        return Plot(height, label, svg.ToString(),
            Dot(X(lastIndex), Y(points[lastIndex].Value!.Value), height, "var(--c)", false) + Ticks(height, [(Y(high - pad), high - pad), (Y((high + low) / 2), (high + low) / 2), (Y(low + pad), low + pad)], decimals), Labels(labels),
            css: cssClass);
    }

    /// <summary>A drawing in its box, with the marks laid over it and the labels under it.</summary>
    private static IHtmlContent Plot(double height, string? label, string svg, string over, string below = "", string? svgClass = null, double? shown = null, string? css = null, string attributes = "") => new HtmlString(string.Create(Invariant,
        $"<div class=\"plot {css}\" style=\"--h:{shown ?? height}px\"{attributes}><div class=\"draw-box\"><svg class=\"{svgClass}\" viewBox=\"0 0 {Width} {height}\" preserveAspectRatio=\"none\" {(label is null ? "aria-hidden=\"true\"" : $"role=\"img\" aria-label=\"{Escape(label)}\"")}>{svg}</svg>{over}</div>{below}</div>"));

    /// <summary>A soft curve through the points (Catmull-Rom as Béziers).</summary>
    private static string Smooth(IReadOnlyList<(double X, double Y)> p)
    {
        const double k = 0.17;
        var d = new StringBuilder(string.Create(Invariant, $"M{p[0].X:0.0} {p[0].Y:0.0}"));
        for (var i = 0; i < p.Count - 1; i++)
        {
            var (a, b, c) = (p[Math.Max(0, i - 1)], p[i], p[i + 1]);
            var e = p[Math.Min(p.Count - 1, i + 2)];
            d.Append(Invariant, $"C{b.X + (c.X - a.X) * k:0.0} {b.Y + (c.Y - a.Y) * k:0.0} {c.X - (e.X - b.X) * k:0.0} {c.Y - (e.Y - b.Y) * k:0.0} {c.X:0.0} {c.Y:0.0}");
        }

        return d.ToString();
    }

    private static string Area(string line, double from, double to, double height, string css)
    {
        var id = NextId();
        return string.Create(Invariant, $"<defs><linearGradient id=\"{id}\" class=\"{css}\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"1\"><stop offset=\"0\" class=\"stop-a\"/><stop offset=\"1\" class=\"stop-b\"/></linearGradient></defs><path d=\"{line}L{to:0.0} {height}L{from:0.0} {height}Z\" fill=\"url(#{id})\" class=\"wipe\"/>");
    }

    private static string Dot(double x, double y, double height, string colour, bool live) => string.Create(Invariant,
        $"<i class=\"dot{(live ? " live" : string.Empty)}\" style=\"left:{x / Width * 100:0.0}%;top:{y / height * 100:0.0}%;--dot:{colour}\"></i>");

    private static int From(DateTime? first) => first is { } at ? Math.Min(6, at.Hour) : 6;

    /// <summary>The hours under a day: every six, from the hour it starts.</summary>
    private static string Hours(int from) => Labels(new[] { 0, 6, 12, 18, 24 }.Where(h => h >= from).Select(h => ((h - from) * 100.0 / (24 - from), $"{h:00}:00")));

    // Each label is pulled back by its own share of its width, so the first starts at the edge and the last ends at it.
    private static string Labels(IEnumerable<(double At, string Text)> labels) =>
        $"<div class=\"xaxis\" aria-hidden=\"true\">{string.Concat(labels.Select(static l => string.Create(Invariant, $"<span style=\"--x:{l.At:0.#}%\">{l.Text}</span>")))}</div>";

    private static string Ticks(double height, IEnumerable<(double Y, double Value)> ticks, int decimals) =>
        string.Concat(ticks.Select(t => string.Create(Invariant, $"<b class=\"tick\" style=\"top:{t.Y / height * 100:0.0}%\">{(t.Value >= 1000 ? (t.Value / 1000).ToString("0.#", Invariant) + "k" : t.Value.ToString(decimals == 0 ? "0" : "0.0", Invariant))}</b>")));

    private static string NextId() => "k" + Interlocked.Increment(ref _ids).ToString(Invariant);

    private static string Escape(string text) => System.Net.WebUtility.HtmlEncode(text);
}
