using Kardia.WebApi.Features.Journals.Services;
using Kardia.WebApi.Features.Syncs.Models.Entities;

namespace Kardia.WebApi.Features.Days.Services.Scoring;

/// <summary>What one kind of workout does to the next morning's recovery.</summary>
/// <param name="Kind">The workout.</param>
/// <param name="Sessions">Days with it that have a recovery the morning after.</param>
/// <param name="Recovery">The average recovery of those mornings.</param>
/// <param name="Difference">Points against the morning after a day without workouts (negative = it costs you).</param>
/// <param name="Strain">The average strain of those days.</param>
/// <param name="Clear">Whether the difference stands out from your mornings' usual ups and downs.</param>
/// <param name="DaysToNormal">Mornings until recovery is back to your rest-day level, when it dropped and enough sessions were followed by rest.</param>
internal sealed record WorkoutCost(string Kind, int Sessions, double Recovery, double Difference, double? Strain, bool Clear, int? DaysToNormal);

/// <summary>
/// Compares the mornings after each kind of workout with the mornings after days without any. A day with two workouts
/// counts for the longer one. The idea is NOOP's Activity Cost (see README); the way back to normal is only read from sessions followed by rest days: a second workout in
/// between would blur it. It shows what goes together, not what causes what. Pure, unit-tested.
/// </summary>
internal static class WorkoutCosts
{
    /// <summary>The fewest sessions of a kind, and days without workouts, before they are compared.</summary>
    public const int MinimumDays = 5;

    /// <summary>A handful of kinds are compared, not a dozen habits: wrong 1 time in 20 is strict enough.</summary>
    private const double OneInTwenty = 1.96;

    /// <summary>The mornings followed after a session.</summary>
    public const int LookAhead = 4;

    /// <summary>Within this many points of the rest-day level counts as back to normal.</summary>
    public const double Close = 3;

    /// <summary>
    /// Works out the cost of every kind of workout.
    /// </summary>
    /// <param name="workouts">The workouts of the scored days.</param>
    /// <param name="scores">Scored days, oldest first.</param>
    /// <returns>The average recovery after days without workouts, and one cost per kind with enough sessions, the costliest first.</returns>
    public static (double? RestDay, List<WorkoutCost> Costs) Of(IEnumerable<WorkoutRow> workouts, IReadOnlyList<DayScore> scores)
    {
        var byDay = scores.ToDictionary(static score => score.Date);
        double? Morning(DateOnly day) => byDay.TryGetValue(day, out var score) ? score.Recovery.Score : null;
        var kinds = workouts.GroupBy(static workout => DateOnly.FromDateTime(workout.StartedAt))
            .Where(group => byDay.ContainsKey(group.Key))
            .ToDictionary(static group => group.Key, static group => group.MaxBy(static workout => workout.EndedAt - workout.StartedAt)!.Kind);

        // Mornings after a day without workouts (days with no data at all say nothing about resting). A workout the day
        // before that one can still weigh on them, so mornings after two such days are used when there are enough.
        List<double> Rested(int days) => scores.Where(score => score.Strain is not null && Enumerable.Range(0, days).All(back => !kinds.ContainsKey(score.Date.AddDays(-back))))
            .Select(score => Morning(score.Date.AddDays(1))).Where(static value => value is not null).Select(static value => value!.Value).ToList();
        var rest = Rested(2);
        if (rest.Count < MinimumDays)
        {
            rest = Rested(1);
        }

        if (rest.Count < MinimumDays)
        {
            return (null, []);
        }

        var normal = rest.Average();
        var costs = new List<WorkoutCost>();
        foreach (var group in kinds.GroupBy(static pair => pair.Value, static pair => pair.Key))
        {
            var days = group.Where(day => Morning(day.AddDays(1)) is not null).ToList();
            if (days.Count < MinimumDays)
            {
                continue;
            }

            var after = days.Select(day => Morning(day.AddDays(1))!.Value).ToList();
            var difference = after.Average() - normal;
            var strains = days.Select(day => byDay[day].Strain).Where(static value => value is not null).ToList();
            costs.Add(new WorkoutCost(
                group.Key,
                days.Count,
                Math.Round(after.Average()),
                Math.Round(difference),
                strains.Count > 0 ? Math.Round(strains.Average()!.Value, 1) : null,
                JournalImpacts.IsClear(after, rest, OneInTwenty),
                difference < -Close ? DaysToNormal(days, kinds, Morning, normal) : null));
        }

        return (Math.Round(normal), [.. costs.OrderBy(static cost => cost.Difference).ThenBy(static cost => cost.Kind, StringComparer.Ordinal)]);
    }

    private static int? DaysToNormal(List<DateOnly> days, Dictionary<DateOnly, string> kinds, Func<DateOnly, double?> morning, double normal)
    {
        for (var ahead = 2; ahead <= LookAhead; ahead++)
        {
            var followed = days.Where(day => Enumerable.Range(1, ahead - 1).All(step => !kinds.ContainsKey(day.AddDays(step))))
                .Select(day => morning(day.AddDays(ahead))).Where(static value => value is not null).ToList();
            if (followed.Count < 3)
            {
                return null;
            }

            if (followed.Average() >= normal - Close)
            {
                return ahead;
            }
        }

        return null;
    }
}
