using System.Globalization;
using Kardia.Library.Enums;
using Kardia.Sdk.Models;
using Kardia.Website.Helpers;

namespace Kardia.Website.Model.Days;

/// <summary>One ring of the stage.</summary>
/// <param name="Key">recovery, sleep, strain or energy.</param>
/// <param name="Name">Its name.</param>
/// <param name="Href">The screen it opens.</param>
/// <param name="Value">The number, or null without one.</param>
/// <param name="Decimals">Its decimals.</param>
/// <param name="Unit">% or nothing.</param>
/// <param name="Fraction">How full, 0–100.</param>
/// <param name="Palette">rec, mid, low, slp, str or nrg.</param>
/// <param name="Caption">The line under it on Today.</param>
/// <param name="Title">The headline on its own screen.</param>
/// <param name="Detail">The line under the headline.</param>
public sealed record StageRing(string Key, string Name, string Href, double? Value, int Decimals, string Unit, double Fraction, string Palette, string Caption, string Title, string Detail)
{
    /// <summary>Gets the number as text.</summary>
    public string Text => Value is { } v ? v.ToString(Decimals == 0 ? "0" : "0.0", CultureInfo.InvariantCulture) : "–";
}

/// <summary>
/// The rings at the top of Today, Recovery, Sleep, Strain and Energy. The same four rings are on every one of those
/// screens (app.css places them by scene), so going from one screen to another moves them instead of drawing them again.
/// </summary>
public static class StageModel
{
    /// <summary>The rings of a day.</summary>
    /// <param name="page">The page.</param>
    /// <returns>Recovery, sleep, strain and energy.</returns>
    public static IReadOnlyList<StageRing> Rings(DayPageModel page)
    {
        var day = page.Day;
        var (rec, sleep, strain, energy) = (day.Recovery, day.Sleep, day.Strain, day.Energy);
        var query = page.IsToday ? string.Empty : "?date=" + Fmt.Iso(page.Date);
        var headline = Fmt.ZoneHeadline(rec.Zone);
        return
        [
            new("recovery", "Recovery", "/recovery" + query, rec.Score, 0, "%", rec.Score ?? 0, Fmt.ZonePalette(rec.Zone), headline, headline,
                rec.Hrv is { } hrv ? $"HRV {hrv:0} ms, your normal is {rec.HrvBaseline:0}" : "It comes with last night's heart rate"),
            new("sleep", "Sleep", "/sleep" + query, sleep.Performance, 0, "%", sleep.Performance ?? 0, "slp",
                sleep.HasNight ? Fmt.Duration(sleep.AsleepMinutes) : "No night yet",
                sleep.HasNight ? Fmt.Duration(sleep.AsleepMinutes) + " asleep" : "No night yet",
                sleep.HasNight ? $"of the {Fmt.Duration(sleep.NeedMinutes)} you needed" : "Wear your Watch to bed and it shows up here"),
            new("strain", "Strain", "/strain" + query, strain.Score, 1, string.Empty, (strain.Score ?? 0) / 21 * 100, "str",
                strain.TargetLow > 0 ? $"of {Fmt.One(strain.TargetLow)}+" : string.Empty, StrainTitle(strain), strain.TargetLow > 0 ? $"Aim for {Fmt.One(strain.TargetLow)} to {Fmt.One(strain.TargetHigh)}" : string.Empty),
            new("energy", "Energy", "/energy" + query, energy.Now, 0, string.Empty, energy.Now ?? 0, "nrg", string.Empty,
                energy.Now switch { null => "Not counting yet", >= 60 => "Plenty left", >= 25 => "Some left", _ => "Running low" },
                energy.Start is { } start ? $"You woke up with {start}" : "It starts from your recovery"),
        ];
    }

    private static string StrainTitle(StrainDTO strain) => strain.Score is not { } score ? "Waiting for heart rate"
        : score < strain.TargetLow ? $"{Fmt.One(strain.TargetLow - score)} to your target"
        : score > strain.TargetHigh ? "Past your target"
        : "Right on target";

    /// <summary>The day before or after in the week strip shows this number, this full, in this colour.</summary>
    /// <param name="section">The screen (sleep and strain show their own number, the others recovery).</param>
    /// <param name="item">The day.</param>
    /// <returns>How full (0–100), the palette and the text.</returns>
    public static (double Fraction, string Palette, string Text) Small(AppSection section, DaySummaryDTO item) => section switch
    {
        AppSection.Sleep => (item.SleepPerformance ?? 0, "slp", item.SleepPerformance?.ToString(CultureInfo.InvariantCulture) ?? "–"),
        AppSection.Strain => ((item.Strain ?? 0) / 21 * 100, "str", item.Strain?.ToString("0.0", CultureInfo.InvariantCulture) ?? "–"),
        _ => (item.Recovery ?? 0, item.Zone switch { RecoveryZone.Medium => "mid", RecoveryZone.Low => "low", _ => "rec" }, item.Recovery?.ToString(CultureInfo.InvariantCulture) ?? "–"),
    };
}
