using Kardia.Library.Enums;
using Kardia.WebApi.Extensions.Time;
using Kardia.WebApi.Features.Days.Services.Scoring;
using Kardia.WebApi.Features.Profiles.Repositories;
using Kardia.WebApi.Features.Profiles.Services;
using Kardia.WebApi.Features.Syncs.Models.Entities;
using Kardia.WebApi.Features.Syncs.Repositories;

namespace Kardia.WebApi.Features.Days.Services;

/// <summary>
/// Works out each day's cardiovascular load (dbo.DayLoad) from its heart-rate minutes, so the screens never have to
/// read a whole day of heart rate to show strain, the heart-rate recovery of the days' workouts, and each night's heart rate
/// asleep and restless share. Runs after every sync for the days it touched, and for every day when the formulas or your
/// maximum heart rate change (<see cref="ScoreRebuilder"/>).
/// </summary>
internal interface IDayLoadService
{
    /// <summary>
    /// Recomputes the load of some days.
    /// </summary>
    /// <param name="userId">The account.</param>
    /// <param name="days">The days.</param>
    /// <returns>The loads saved.</returns>
    Task<List<DayLoadRow>> RecomputeAsync(Guid userId, IEnumerable<DateOnly> days);
}

/// <summary>
/// <see cref="IDayLoadService"/> over the health data.
/// </summary>
/// <param name="healthDataRepository">Health data.</param>
/// <param name="profileRepository">Profiles (maximum heart rate, sex).</param>
/// <param name="clock">The app's clock.</param>
internal sealed class DayLoadService(IHealthDataRepository healthDataRepository, IProfileRepository profileRepository, IAppClock clock) : IDayLoadService
{
    /// <summary>The version of the formulas. Raise it when a stored number would come out different.</summary>
    public const byte Method = 2;

    private readonly IHealthDataRepository _healthDataRepository = healthDataRepository;
    private readonly IProfileRepository _profileRepository = profileRepository;
    private readonly IAppClock _clock = clock;

    /// <inheritdoc />
    public async Task<List<DayLoadRow>> RecomputeAsync(Guid userId, IEnumerable<DateOnly> days)
    {
        var list = days.Distinct().Order().ToList();
        if (list.Count == 0)
        {
            return [];
        }

        var facts = ProfileFacts.From(await _profileRepository.GetAsync(userId), _clock.Today);
        var metrics = await _healthDataRepository.MetricsListAsync(userId, list[0].AddDays(-(Baseline.Days + DayScoreBuilder.RestingDays)), list[^1]);
        var values = metrics.Where(static row => row.Metric is (int)HealthMetric.RestingHeartRate or (int)HealthMetric.SleepingHeartRate)
            .GroupBy(static row => DateOnly.FromDateTime(row.DayDate))
            .ToDictionary(static group => group.Key, static group => group.ToDictionary(static row => (HealthMetric)row.Metric, static row => (double)row.Value));

        // The nights first: the heart rate asleep stands in for a missing resting heart rate below.
        await NightsAsync(userId, list[0], list[^1], values, facts.MaxHeartRate);
        DayScoreBuilder.EstimateResting(values);

        var loads = new List<DayLoadRow>();
        var recoveries = new List<WorkoutRow>();
        var workouts = await _healthDataRepository.WorkoutsListAsync(userId, list[0], list[^1]);
        foreach (var day in list)
        {
            var samples = await _healthDataRepository.HeartRatesListAsync(userId, day.ToDateTime(TimeOnly.MinValue), day.AddDays(1).ToDateTime(TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(5))));
            samples = samples.Where(sample => DateOnly.FromDateTime(sample.MinuteAt) == day || workouts.Any(w => DateOnly.FromDateTime(w.StartedAt) == day && sample.MinuteAt <= w.EndedAt.AddMinutes(3))).ToList();
            foreach (var workout in workouts.Where(w => DateOnly.FromDateTime(w.StartedAt) == day))
            {
                var (one, two) = DayStress.Recovery(samples, workout);
                if (one != workout.Hrr1 || two != workout.Hrr2)
                {
                    recoveries.Add(new WorkoutRow { StartedAt = workout.StartedAt, EndedAt = workout.EndedAt, Kind = workout.Kind, Hrr1 = (short?)one, Hrr2 = (short?)two });
                }
            }

            samples = samples.Where(sample => DateOnly.FromDateTime(sample.MinuteAt) == day).ToList();
            if (samples.Count == 0)
            {
                continue;
            }

            var rest = DayScoreBuilder.RestingReference(values, day);
            var load = StrainScore.Load(samples, rest, facts.MaxHeartRate, facts.Sex);
            loads.Add(new DayLoadRow
            {
                DayDate = day.ToDateTime(TimeOnly.MinValue),
                Trimp = (decimal)load.Trimp,
                ZoneSeconds = string.Join(',', load.ZoneSeconds),
                MaxBpm = load.MaxBpm is { } max ? (short)max : null,
                AvgBpm = load.AvgBpm is { } avg ? (short)avg : null,
                Minutes = (short)Math.Min(short.MaxValue, load.Minutes),
                Method = Method,
            });
        }

        await _healthDataRepository.LoadsSaveAsync(userId, loads);
        await _healthDataRepository.WorkoutsRecoverySaveAsync(userId, recoveries);
        DataVersion.Bump(userId);
        return loads;
    }

    /// <summary>
    /// Works out each night's heart rate asleep and how restless your heart was against your usual (the 30 days before).
    /// </summary>
    private async Task NightsAsync(Guid userId, DateOnly from, DateOnly to, Dictionary<DateOnly, Dictionary<HealthMetric, double>> values, int maxBpm)
    {
        var rows = new List<DailyMetricRow>();
        foreach (var night in (await _healthDataRepository.SleepsListAsync(userId, from, to)).Select(SleepScore.MainStretch).OrderBy(static night => night.NightDate))
        {
            var minutes = await _healthDataRepository.HeartRatesListAsync(userId, night.BedStart, night.BedEnd);
            if (SleepingHeartRate(minutes) is not { } bpm)
            {
                continue;
            }

            var day = DateOnly.FromDateTime(night.NightDate);
            if (!values.TryGetValue(day, out var known))
            {
                known = [];
                values[day] = known;
            }

            known[HealthMetric.SleepingHeartRate] = bpm;
            rows.Add(new DailyMetricRow { DayDate = night.NightDate.Date, Metric = (int)HealthMetric.SleepingHeartRate, Value = (decimal)bpm });

            var usual = Enumerable.Range(1, Baseline.Days)
                .Select(back => values.TryGetValue(day.AddDays(-back), out var before) && before.TryGetValue(HealthMetric.SleepingHeartRate, out var value) ? value : (double?)null)
                .Where(static value => value is not null)
                .ToList();
            if (usual.Count >= 4)
            {
                rows.Add(new DailyMetricRow { DayDate = night.NightDate.Date, Metric = (int)HealthMetric.SleepRestless, Value = (decimal)SleepScore.Restless(minutes, usual.Average()!.Value, maxBpm) });
            }
        }

        if (rows.Count > 0)
        {
            await _healthDataRepository.MetricsSaveAsync(userId, rows);
        }
    }

    /// <summary>
    /// The heart rate asleep: the mean of the lowest fifth of a night's heart-rate minutes (at least an hour of them),
    /// so a wake-up or a bad reading can't move it.
    /// </summary>
    /// <param name="minutes">The night's heart-rate minutes.</param>
    /// <returns>The bpm, one decimal, or null with too few minutes.</returns>
    internal static double? SleepingHeartRate(IReadOnlyCollection<HeartRateRow> minutes)
    {
        if (minutes.Count < 60)
        {
            return null;
        }

        var lowest = minutes.Select(static minute => (double)minute.Bpm).Order().Take(Math.Max(10, minutes.Count / 5)).ToList();
        return Math.Round(lowest.Average(), 1);
    }
}
