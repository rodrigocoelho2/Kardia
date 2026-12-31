using System.Globalization;
using Kardia.Library.Enums;
using Kardia.WebApi.Features.Syncs.Models.Entities;

namespace Kardia.WebApi.Features.Days.Services.Scoring;

/// <summary>How much sleep a night needed, and why.</summary>
/// <param name="BaseMinutes">Your base need.</param>
/// <param name="StrainMinutes">Extra for the strain of the day before.</param>
/// <param name="DebtMinutes">Extra to pay back recent short nights.</param>
internal sealed record SleepNeed(int BaseMinutes, int StrainMinutes, int DebtMinutes)
{
    /// <summary>Gets the total need in minutes.</summary>
    public int TotalMinutes => BaseMinutes + StrainMinutes + DebtMinutes;

    /// <summary>Gets the need of the night on its own, without the catching up.</summary>
    public int OwnMinutes => BaseMinutes + StrainMinutes;
}

/// <summary>One stretch of one stage.</summary>
/// <param name="Stage">The stage.</param>
/// <param name="Start">Start, local time.</param>
/// <param name="End">End, local time.</param>
internal sealed record SleepSegment(SleepStage Stage, DateTime Start, DateTime End);

/// <summary>
/// Sleep: what a night needed (base need + the strain of the day before + recent sleep debt), how much of it you got
/// (performance), how much of the time in bed you slept (efficiency), how regular your bed and wake times are
/// (consistency), how calm your heart was, the score they make together, and when to go to bed tonight. Pure, unit-tested.
/// </summary>
internal static class SleepScore
{
    /// <summary>Minutes added to the need per strain point above 8 (a hard day needs more sleep).</summary>
    public const double MinutesPerStrainPoint = 4;

    /// <summary>
    /// The share of what a night missed (its debt included) that the next one has to make up. It fades by itself: a night
    /// two hours short asks for 66 minutes more, then 36, 20 and 11.
    /// </summary>
    public const double DebtShare = 0.55;

    /// <summary>Less than this isn't worth planning for.</summary>
    public const int SmallestDebt = 10;

    /// <summary>The most a night can be asked to make up.</summary>
    public const int LargestDebt = 90;

    /// <summary>The time it usually takes to fall asleep.</summary>
    public const int LatencyMinutes = 15;

    /// <summary>
    /// Works out a night's need.
    /// </summary>
    /// <param name="baseMinutes">Your base need.</param>
    /// <param name="strainBefore">The strain of the day before the night.</param>
    /// <param name="debtMinutes">What the nights before still owe (see <see cref="DebtAfter"/>).</param>
    /// <returns>The need.</returns>
    public static SleepNeed Need(int baseMinutes, double? strainBefore, int debtMinutes)
    {
        var strain = strainBefore is { } value && value > 8 ? (int)Math.Round(Math.Min(40, (value - 8) * MinutesPerStrainPoint)) : 0;
        return new SleepNeed(baseMinutes, strain, debtMinutes);
    }

    /// <summary>
    /// What a night leaves to make up in the next one. Sleeping the whole need clears it; more than that isn't banked.
    /// </summary>
    /// <param name="need">The night's need, its debt included.</param>
    /// <param name="asleepMinutes">The minutes asleep, or null without a night (what was owed just fades).</param>
    /// <returns>The minutes.</returns>
    public static int DebtAfter(SleepNeed need, int? asleepMinutes)
    {
        var missed = asleepMinutes is { } slept ? Math.Max(0, need.TotalMinutes - slept) : need.DebtMinutes;
        var debt = (int)Math.Round(missed * DebtShare);
        return debt < SmallestDebt ? 0 : Math.Min(debt, LargestDebt);
    }

    /// <summary>
    /// The sleep to plan for with a goal below 100 % of the need (WHOOP's Peak 100 %, Perform 85 %, Get by 70 %),
    /// rounded to 5 minutes (100 % is the need itself).
    /// </summary>
    /// <param name="needMinutes">The night's need.</param>
    /// <param name="goalPercent">The goal: 100, 85 or 70.</param>
    /// <returns>The minutes to plan for.</returns>
    public static int Goal(int needMinutes, int goalPercent) =>
        goalPercent >= 100 ? needMinutes : (int)(Math.Round(needMinutes * Math.Clamp(goalPercent, 50, 100) / 100.0 / 5) * 5);

    /// <summary>The minutes asleep in a night (core + deep + REM).</summary>
    /// <param name="night">The night.</param>
    /// <returns>The minutes.</returns>
    public static int AsleepMinutes(SleepNightRow night) => night.CoreMinutes + night.DeepMinutes + night.RemMinutes;

    /// <summary>
    /// The sleep score: the share of the need you slept does the most, and an irregular, broken or restless night takes off
    /// up to <see cref="QualityShare"/> of it. Good quality never makes up for a short night.
    /// </summary>
    /// <param name="hours">The share of the need slept, 0–100.</param>
    /// <param name="consistency">Consistency, 0–100, when known.</param>
    /// <param name="efficiency">Efficiency, 0–100, when known.</param>
    /// <param name="calm">The share of the night with a calm heart, 0–100, when known.</param>
    /// <returns>The score, 0–100.</returns>
    public static int Score(int hours, int? consistency, int? efficiency, int? calm)
    {
        var parts = new (double Weight, int? Value)[] { (0.4, consistency), (0.3, efficiency), (0.3, calm) }.Where(static part => part.Value is not null).ToList();
        var quality = parts.Count == 0 ? 1 : parts.Sum(static part => part.Weight * part.Value!.Value) / parts.Sum(static part => part.Weight) / 100;
        return (int)Math.Clamp(Math.Round(hours * (1 - QualityShare + QualityShare * quality)), 0, 100);
    }

    /// <summary>The most a poor night takes off the score.</summary>
    public const double QualityShare = 0.3;

    /// <summary>
    /// The share of the night your heart was restless: heart-rate readings more than a tenth of your reserve (about
    /// 13 bpm) above your usual heart rate asleep. Alcohol, a late meal, a hard evening or a cold show up here.
    /// </summary>
    /// <param name="night">The night's heart-rate readings.</param>
    /// <param name="usualAsleep">Your usual heart rate asleep.</param>
    /// <param name="maxBpm">Your maximum heart rate.</param>
    /// <returns>The share, 0–100.</returns>
    public static double Restless(IReadOnlyCollection<HeartRateRow> night, double usualAsleep, double maxBpm)
    {
        var limit = usualAsleep + 0.1 * Math.Max(60, maxBpm - usualAsleep);
        return night.Count == 0 ? 0 : Math.Round(night.Count(reading => reading.Bpm > limit) * 100.0 / night.Count, 1);
    }

    /// <summary>A gap between stages longer than this ends a stretch of sleep.</summary>
    public static readonly TimeSpan LongestBreak = TimeSpan.FromHours(2);

    /// <summary>
    /// The night itself: when a row also holds sleep from hours later (going back to bed at 10:00, a long nap in the
    /// afternoon), only the stretch with the most sleep. Otherwise the row as it is.
    /// </summary>
    /// <param name="night">The night as saved.</param>
    /// <returns>The night's main stretch.</returns>
    public static SleepNightRow MainStretch(SleepNightRow night)
    {
        var stretches = new List<List<SleepSegment>>();
        foreach (var segment in Segments(night))
        {
            if (stretches.Count == 0 || segment.Start - stretches[^1][^1].End > LongestBreak)
            {
                stretches.Add([]);
            }

            stretches[^1].Add(segment);
        }

        if (stretches.Count < 2)
        {
            return night;
        }

        static double Asleep(List<SleepSegment> stretch) => stretch.Where(static s => s.Stage != SleepStage.Awake).Sum(static s => (s.End - s.Start).TotalMinutes);
        var main = stretches.MaxBy(Asleep)!;

        // The outer edges keep the time in bed before falling asleep and after waking up.
        var start = main == stretches[0] && main[0].Start - night.BedStart <= LongestBreak ? night.BedStart : main[0].Start;
        var end = main == stretches[^1] && night.BedEnd - main[^1].End <= LongestBreak ? night.BedEnd : main[^1].End;
        short Minutes(SleepStage stage) => (short)main.Where(s => s.Stage == stage).Sum(static s => (s.End - s.Start).TotalMinutes);
        return new SleepNightRow
        {
            NightDate = night.NightDate,
            BedStart = start,
            BedEnd = end,
            AwakeMinutes = Minutes(SleepStage.Awake),
            RemMinutes = Minutes(SleepStage.Rem),
            CoreMinutes = Minutes(SleepStage.Core),
            DeepMinutes = Minutes(SleepStage.Deep),
            Stages = string.Join(';', main.Select(s => string.Create(CultureInfo.InvariantCulture, $"{(int)s.Stage},{(int)(s.Start - start).TotalMinutes},{(int)(s.End - start).TotalMinutes}"))),
        };
    }

    /// <summary>
    /// The share of the need you slept, 0–100.
    /// </summary>
    /// <param name="asleepMinutes">Minutes asleep.</param>
    /// <param name="needMinutes">The night's need.</param>
    /// <returns>The performance.</returns>
    public static int Performance(int asleepMinutes, int needMinutes) =>
        needMinutes <= 0 ? 0 : (int)Math.Clamp(Math.Round(asleepMinutes * 100.0 / needMinutes), 0, 100);

    /// <summary>
    /// Sleep efficiency: the share of the time in bed you were asleep, 0–100.
    /// </summary>
    /// <param name="night">The night.</param>
    /// <returns>The efficiency.</returns>
    public static int Efficiency(SleepNightRow night)
    {
        var inBed = (night.BedEnd - night.BedStart).TotalMinutes;
        return inBed <= 0 ? 0 : (int)Math.Clamp(Math.Round(AsleepMinutes(night) * 100 / inBed), 0, 100);
    }

    /// <summary>
    /// Consistency: how close your bed and wake times are from night to night (the last four nights), 0–100.
    /// A spread of about ±10 minutes scores in the 90s; ±45 minutes in the 60s.
    /// </summary>
    /// <param name="nights">Recent nights, newest last.</param>
    /// <returns>The consistency, or null with fewer than two nights.</returns>
    public static int? Consistency(IReadOnlyList<SleepNightRow> nights)
    {
        var recent = nights.TakeLast(4).ToList();
        if (recent.Count < 2)
        {
            return null;
        }

        var bed = Spread(recent.Select(static night => ClockMinutes(night.BedStart)));
        var wake = Spread(recent.Select(static night => ClockMinutes(night.BedEnd)));
        return (int)Math.Clamp(Math.Round(100 - (bed + wake) / 2 * 0.85), 0, 100);
    }

    /// <summary>
    /// When to go to bed tonight to wake at your usual time having slept what you'll need.
    /// </summary>
    /// <param name="nights">Recent nights, newest last (the usual wake-up time is their median).</param>
    /// <param name="tonightNeedMinutes">Tonight's need.</param>
    /// <param name="today">Today's date.</param>
    /// <returns>The bedtime and the wake-up time, or null without any night.</returns>
    public static (DateTime Bedtime, DateTime WakeAt)? Bedtime(IReadOnlyList<SleepNightRow> nights, int tonightNeedMinutes, DateOnly today)
    {
        var wakes = nights.TakeLast(7).Select(static night => night.BedEnd.TimeOfDay.TotalMinutes).Order().ToList();
        if (wakes.Count == 0)
        {
            return null;
        }

        var median = wakes[wakes.Count / 2];
        var wakeAt = today.AddDays(1).ToDateTime(TimeOnly.MinValue).AddMinutes(Math.Round(median / 5) * 5);
        var bedtime = wakeAt.AddMinutes(-(tonightNeedMinutes + LatencyMinutes));
        return (new DateTime(bedtime.Year, bedtime.Month, bedtime.Day, bedtime.Hour, bedtime.Minute / 5 * 5, 0), wakeAt);
    }

    /// <summary>
    /// The stage stretches of a night, from <see cref="SleepNightRow.Stages"/>.
    /// </summary>
    /// <param name="night">The night.</param>
    /// <returns>The stretches, in order (empty when only totals were sent).</returns>
    public static List<SleepSegment> Segments(SleepNightRow night)
    {
        var segments = new List<SleepSegment>();
        foreach (var part in night.Stages.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var bits = part.Split(',');
            if (bits.Length == 3
                && int.TryParse(bits[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var stage) && Enum.IsDefined((SleepStage)stage)
                && int.TryParse(bits[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var from)
                && int.TryParse(bits[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var to) && to > from)
            {
                segments.Add(new SleepSegment((SleepStage)stage, night.BedStart.AddMinutes(from), night.BedStart.AddMinutes(to)));
            }
        }

        return segments;
    }

    /// <summary>
    /// Sleep cycles: how many times you went into REM after deep or core sleep (a new REM stretch after at least
    /// 20 minutes of other sleep).
    /// </summary>
    /// <param name="segments">The night's stretches.</param>
    /// <returns>The cycles.</returns>
    public static int Cycles(IReadOnlyList<SleepSegment> segments)
    {
        var cycles = 0;
        var sinceRem = 0.0;
        foreach (var segment in segments)
        {
            if (segment.Stage == SleepStage.Rem)
            {
                if (sinceRem >= 20 || cycles == 0)
                {
                    cycles++;
                }

                sinceRem = 0;
            }
            else if (segment.Stage != SleepStage.Awake)
            {
                sinceRem += (segment.End - segment.Start).TotalMinutes;
            }
        }

        return cycles;
    }

    /// <summary>Minutes since noon of the day before, so 23:30 and 00:30 are an hour apart.</summary>
    private static double ClockMinutes(DateTime time)
    {
        var minutes = time.TimeOfDay.TotalMinutes - 12 * 60;
        return minutes < 0 ? minutes + 24 * 60 : minutes;
    }

    private static double Spread(IEnumerable<double> values)
    {
        var list = values.ToList();
        var mean = list.Average();
        return Math.Sqrt(list.Sum(value => (value - mean) * (value - mean)) / list.Count);
    }
}
