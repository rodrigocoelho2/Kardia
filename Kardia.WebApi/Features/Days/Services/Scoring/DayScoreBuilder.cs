using Kardia.Library.Enums;
using Kardia.WebApi.Features.Profiles.Services;
using Kardia.WebApi.Features.Syncs.Models.Entities;

namespace Kardia.WebApi.Features.Days.Services.Scoring;

/// <summary>
/// Everything Kardia worked out for one day.
/// </summary>
internal sealed class DayScore
{
    /// <summary>Gets the day.</summary>
    public required DateOnly Date { get; init; }

    /// <summary>Gets the day's values from Apple Health.</summary>
    public required IReadOnlyDictionary<HealthMetric, double> Values { get; init; }

    /// <summary>
    /// Gets a value indicating whether the resting heart rate was worked out from last night's heart rate (Apple's
    /// hadn't arrived).
    /// </summary>
    public bool RestingEstimated { get; init; }

    /// <summary>Gets the resting heart rate strain, zones and stress are measured from: your average of the last two weeks.</summary>
    public required double RestingReference { get; init; }

    /// <summary>
    /// Gets last night's heart rate asleep when recovery was worked out from it (it's final when you wake up; Apple's
    /// resting heart rate keeps moving through the day), or null when it wasn't.
    /// </summary>
    public double? RecoveryHeartRate { get; init; }

    /// <summary>Gets your normal heart rate asleep.</summary>
    public Baseline SleepingBaseline { get; init; }

    /// <summary>Gets the HRV baseline (the 30 days before).</summary>
    public required Baseline HrvBaseline { get; init; }

    /// <summary>Gets the resting heart rate baseline.</summary>
    public required Baseline RestingBaseline { get; init; }

    /// <summary>Gets the respiratory rate baseline.</summary>
    public required Baseline RespiratoryBaseline { get; init; }

    /// <summary>Gets the wrist temperature baseline.</summary>
    public required Baseline TemperatureBaseline { get; init; }

    /// <summary>Gets the blood oxygen baseline.</summary>
    public Baseline OxygenBaseline { get; init; } = new(97, 1.2, 0);

    /// <summary>Gets the night that ended this morning, if any.</summary>
    public SleepNightRow? Night { get; init; }

    /// <summary>Gets what that night needed.</summary>
    public required SleepNeed Need { get; init; }

    /// <summary>Gets the minutes asleep that night.</summary>
    public int? AsleepMinutes { get; init; }

    /// <summary>Gets the share of the need slept (0–100).</summary>
    public int? SleepHours { get; init; }

    /// <summary>Gets the share of the night with a calm heart (0–100), when the night had enough heart rate.</summary>
    public int? SleepCalm { get; init; }

    /// <summary>Gets the sleep score (0–100): hours against the need, regularity, efficiency and a calm heart.</summary>
    public int? SleepPerformance { get; init; }

    /// <summary>Gets the sleep efficiency (0–100).</summary>
    public int? SleepEfficiency { get; init; }

    /// <summary>Gets the sleep consistency (0–100).</summary>
    public int? SleepConsistency { get; init; }

    /// <summary>Gets how far the night was from its own need, in minutes (negative when you slept more).</summary>
    public int GapMinutes { get; init; }

    /// <summary>Gets what the nights up to this one leave to make up in the next, in minutes.</summary>
    public int DebtAfter { get; init; }

    /// <summary>Gets how far short of its own need the night was, in minutes (never negative).</summary>
    public int ShortfallMinutes => Math.Max(0, GapMinutes);

    /// <summary>Gets the recovery.</summary>
    public required RecoveryResult Recovery { get; init; }

    /// <summary>Gets the day's load, when its heart rate was synced.</summary>
    public DayLoadRow? Load { get; init; }

    /// <summary>Gets the day's strain (0–21), when its heart rate was synced.</summary>
    public double? Strain { get; init; }

    /// <summary>Gets the strain worth aiming for, from the recovery.</summary>
    public required (double Low, double High) Target { get; init; }

    /// <summary>
    /// Gets the active minutes, counted like the WHO's 150 moderate or 75 vigorous minutes a week: a minute in zone 1 counts
    /// once, from zone 2 up (60 % of the heart-rate reserve, vigorous) twice.
    /// </summary>
    public int ActiveMinutes
    {
        get
        {
            var seconds = (Load?.ZoneSeconds ?? string.Empty).Split(',').Select(static part => int.TryParse(part, out var value) ? value : 0).ToList();
            return (int)Math.Round((seconds[0] + 2.0 * seconds.Skip(1).Sum()) / 60);
        }
    }

    /// <summary>
    /// A value of the day.
    /// </summary>
    /// <param name="metric">The metric.</param>
    /// <returns>The value, or null.</returns>
    public double? Value(HealthMetric metric) => Values.TryGetValue(metric, out var value) ? value : null;

    /// <summary>Gets a value indicating whether anything was synced for the day.</summary>
    public bool HasData => Values.Count > 0 || Night is not null || Load is not null;
}

/// <summary>
/// Works out <see cref="DayScore"/>s for a range of days from the rows in the database. It walks forward from 34 days
/// before the range, so each day's baselines (the 30 days before it) and sleep need (the strain of the day before and
/// what the nights before still owe) are right. Pure, unit-tested.
/// </summary>
internal static class DayScoreBuilder
{
    /// <summary>The days of history to load before the first day of a range.</summary>
    public const int History = Baseline.Days + 4;

    /// <summary>
    /// Scores a range of days.
    /// </summary>
    /// <param name="from">First day to return.</param>
    /// <param name="to">Last day to return.</param>
    /// <param name="facts">The profile.</param>
    /// <param name="metrics">Daily values from <c>from − History</c> to <paramref name="to"/>.</param>
    /// <param name="nights">Nights in the same range.</param>
    /// <param name="loads">Day loads in the same range.</param>
    /// <returns>One score per day, in order.</returns>
    public static List<DayScore> Build(
        DateOnly from,
        DateOnly to,
        ProfileFacts facts,
        IEnumerable<DailyMetricRow> metrics,
        IEnumerable<SleepNightRow> nights,
        IEnumerable<DayLoadRow> loads)
    {
        var values = new Dictionary<DateOnly, Dictionary<HealthMetric, double>>();
        foreach (var row in metrics)
        {
            var day = DateOnly.FromDateTime(row.DayDate);
            if (!values.TryGetValue(day, out var dayValues))
            {
                dayValues = [];
                values[day] = dayValues;
            }

            dayValues[(HealthMetric)row.Metric] = (double)row.Value;
        }

        var estimated = EstimateResting(values);
        var nightsByDay = nights.GroupBy(static night => DateOnly.FromDateTime(night.NightDate)).ToDictionary(static group => group.Key, static group => group.Last());
        var loadsByDay = loads.GroupBy(static load => DateOnly.FromDateTime(load.DayDate)).ToDictionary(static group => group.Key, static group => group.Last());

        double? Metric(DateOnly day, HealthMetric metric) =>
            values.TryGetValue(day, out var dayValues) && dayValues.TryGetValue(metric, out var value) ? value : null;

        IEnumerable<double> Previous(DateOnly day, HealthMetric metric)
        {
            for (var back = 1; back <= Baseline.Days; back++)
            {
                if (Metric(day.AddDays(-back), metric) is { } value)
                {
                    yield return value;
                }
            }
        }

        // The HRV of the days before, newest first. Garmin's and Apple's aren't on the same scale, so after a change of watch
        // it starts from new days: only days measured like the latest one count (this morning may not have its HRV yet).
        IEnumerable<double> HrvDays(DateOnly day, int first, int last)
        {
            var latest = Enumerable.Range(0, Baseline.Days + 1).Select(back => day.AddDays(-back)).FirstOrDefault(date => Metric(date, HealthMetric.Hrv) is not null, day);
            var method = Metric(latest, HealthMetric.HrvMethod);
            for (var back = first; back <= last; back++)
            {
                if (Metric(day.AddDays(-back), HealthMetric.Hrv) is { } value && Metric(day.AddDays(-back), HealthMetric.HrvMethod).Equals(method))
                {
                    yield return value;
                }
            }
        }

        var scores = new List<DayScore>();
        var gaps = new Dictionary<DateOnly, int>();
        var strains = new Dictionary<DateOnly, double>();
        var owed = 0;
        var recentNights = new List<SleepNightRow>();
        for (var day = from.AddDays(-History); day <= to; day = day.AddDays(1))
        {
            loadsByDay.TryGetValue(day, out var load);
            double? strain = load is null ? null : StrainScore.FromTrimp((double)load.Trimp);
            if (strain is { } dayStrain)
            {
                strains[day] = dayStrain;
            }

            var need = SleepScore.Need(
                facts.SleepNeedMinutes,
                strains.TryGetValue(day.AddDays(-1), out var before) ? before : null,
                owed);

            nightsByDay.TryGetValue(day, out var night);
            int? asleep = night is null ? null : SleepScore.AsleepMinutes(night);
            int? hours = asleep is { } minutes ? SleepScore.Performance(minutes, need.TotalMinutes) : null;
            if (asleep is { } slept)
            {
                gaps[day] = need.OwnMinutes - slept;
                recentNights.Add(night!);
            }

            owed = SleepScore.DebtAfter(need, asleep);

            if (day < from)
            {
                continue;
            }

            // Nights further back than a week say nothing about how regular you are now.
            int? consistency = night is null ? null : SleepScore.Consistency(recentNights.Where(item => DateOnly.FromDateTime(item.NightDate) > day.AddDays(-7)).ToList());
            int? efficiency = night is null ? null : SleepScore.Efficiency(night);
            int? calm = night is not null && Metric(day, HealthMetric.SleepRestless) is { } restless ? (int)Math.Round(100 - restless) : null;
            int? performance = hours is { } share ? SleepScore.Score(share, consistency, efficiency, calm) : null;

            var hrvBaseline = Baseline.Of(HrvDays(day, 1, Baseline.Days), 50, 12);
            var restingBaseline = Baseline.Of(Previous(day, HealthMetric.RestingHeartRate), 60, 4);
            var sleepingBaseline = Baseline.Of(Previous(day, HealthMetric.SleepingHeartRate), 53, 4);
            var sleepingNow = sleepingBaseline.Count >= 4 ? Metric(day, HealthMetric.SleepingHeartRate) : null;
            var hrvWeek = HrvDays(day, 0, 6).Where(static value => value > 0).Select(static value => Math.Log(value)).ToList();
            var respiratoryBaseline = Baseline.Of(Previous(day, HealthMetric.RespiratoryRate), 15, 0.8);
            var temperatureBaseline = Baseline.Of(Previous(day, HealthMetric.WristTemperature), 36.3, 0.3);
            var oxygenBaseline = Baseline.Of(Previous(day, HealthMetric.BloodOxygen), 97, 1.2);
            var recovery = RecoveryScore.Calculate(new RecoveryInputs(
                Metric(day, HealthMetric.Hrv),
                hrvBaseline,
                sleepingNow ?? Metric(day, HealthMetric.RestingHeartRate),
                sleepingNow is null ? restingBaseline : sleepingBaseline,
                Metric(day, HealthMetric.RespiratoryRate),
                respiratoryBaseline,
                temperatureBaseline.Count >= 4 ? Metric(day, HealthMetric.WristTemperature) : null,
                temperatureBaseline,
                performance)
            {
                HrvWeek = hrvWeek.Count >= 4 ? Math.Exp(hrvWeek.Average()) : null,
            });

            scores.Add(new DayScore
            {
                Date = day,
                Values = values.TryGetValue(day, out var dayValues) ? dayValues : new Dictionary<HealthMetric, double>(),
                RestingEstimated = estimated.Contains(day),
                RestingReference = RestingReference(values, day),
                RecoveryHeartRate = sleepingNow,
                SleepingBaseline = sleepingBaseline,
                HrvBaseline = hrvBaseline,
                RestingBaseline = restingBaseline,
                RespiratoryBaseline = respiratoryBaseline,
                TemperatureBaseline = temperatureBaseline,
                OxygenBaseline = oxygenBaseline,
                Night = night,
                Need = need,
                AsleepMinutes = asleep,
                SleepHours = hours,
                SleepCalm = calm,
                SleepPerformance = performance,
                SleepEfficiency = efficiency,
                SleepConsistency = consistency,
                GapMinutes = gaps.TryGetValue(day, out var gap) ? gap : 0,
                DebtAfter = owed,
                Recovery = recovery,
                Load = load,
                Strain = strain,
                Target = RecoveryScore.StrainTarget(recovery.Score),
            });
        }

        return scores;
    }

    /// <summary>The days the resting heart rate behind strain, zones and stress is averaged over.</summary>
    public const int RestingDays = 14;

    /// <summary>
    /// The resting heart rate a day is measured from: the average of the two weeks before it. One odd day (or Apple
    /// updating today's value) can't move your zones. With fewer than four days, the day's own value joins in.
    /// </summary>
    /// <param name="values">The values by day, after <see cref="EstimateResting"/>.</param>
    /// <param name="day">The day.</param>
    /// <returns>The heart rate (60 when nothing is known).</returns>
    internal static double RestingReference(IReadOnlyDictionary<DateOnly, Dictionary<HealthMetric, double>> values, DateOnly day)
    {
        double? Resting(int back) => values.TryGetValue(day.AddDays(-back), out var known) && known.TryGetValue(HealthMetric.RestingHeartRate, out var value) ? value : null;
        var before = Enumerable.Range(1, RestingDays).Select(Resting).Where(static value => value is not null).Select(static value => value!.Value).ToList();
        if (before.Count < 4 && Resting(0) is { } own)
        {
            before.Add(own);
        }

        return before.Count == 0 ? 60 : before.Average();
    }

    /// <summary>The usual gap between Apple's resting heart rate and the heart rate asleep, until yours is known.</summary>
    public const double DefaultRestingOffset = 3;

    /// <summary>
    /// Days without Apple's resting heart rate but with a night of heart rate get one from it: the heart rate asleep
    /// plus your usual gap between the two (the last 30 days with both, at least 3), so it sits on the same scale.
    /// </summary>
    /// <param name="values">The values by day (filled in place).</param>
    /// <returns>The days that got an estimate.</returns>
    internal static HashSet<DateOnly> EstimateResting(Dictionary<DateOnly, Dictionary<HealthMetric, double>> values)
    {
        var estimated = new HashSet<DateOnly>();
        foreach (var (day, dayValues) in values.OrderBy(static pair => pair.Key))
        {
            if (dayValues.ContainsKey(HealthMetric.RestingHeartRate) || !dayValues.TryGetValue(HealthMetric.SleepingHeartRate, out var asleep))
            {
                continue;
            }

            var gaps = new List<double>();
            for (var back = 1; back <= Baseline.Days; back++)
            {
                if (values.TryGetValue(day.AddDays(-back), out var before) && !estimated.Contains(day.AddDays(-back))
                    && before.TryGetValue(HealthMetric.RestingHeartRate, out var resting) && before.TryGetValue(HealthMetric.SleepingHeartRate, out var sleeping))
                {
                    gaps.Add(resting - sleeping);
                }
            }

            var gap = gaps.Count >= 3 ? gaps.Average() : DefaultRestingOffset;
            dayValues[HealthMetric.RestingHeartRate] = Math.Round(asleep + gap);
            estimated.Add(day);
        }

        return estimated;
    }
}
