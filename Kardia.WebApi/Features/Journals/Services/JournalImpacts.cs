using Kardia.Library.Enums;
using Kardia.WebApi.Features.Days.Services.Scoring;

namespace Kardia.WebApi.Features.Journals.Services;

/// <summary>What one journal habit does to the next morning's recovery.</summary>
/// <param name="Tag">The habit.</param>
/// <param name="DaysWith">Days marked with it (that have a recovery the morning after).</param>
/// <param name="DaysWithout">Days without it.</param>
/// <param name="RecoveryWith">Average recovery the morning after a day with it.</param>
/// <param name="RecoveryWithout">Average recovery the morning after a day without it.</param>
internal sealed record JournalImpact(JournalTag Tag, int DaysWith, int DaysWithout, double RecoveryWith, double RecoveryWithout)
{
    /// <summary>Gets the difference in recovery points (positive = it helps).</summary>
    public double Difference => Math.Round(RecoveryWith - RecoveryWithout, 1);

    /// <summary>
    /// Gets a value indicating whether the difference is bigger than your mornings' usual ups and downs would give by
    /// chance. Until it is, nothing is claimed about the habit.
    /// </summary>
    public bool Clear { get; init; }
}

/// <summary>
/// Compares the morning after each journal habit with the mornings after days without it. A habit needs at least
/// <see cref="MinimumDays"/> days each way before it is compared, and the difference must stand out from the usual spread
/// of your mornings (Welch's t-test, strict because a dozen habits are tested at once) before Kardia says anything about it.
/// It shows what goes together, not what causes what. Pure, unit-tested.
/// </summary>
internal static class JournalImpacts
{
    /// <summary>The fewest days with and without a habit before it is compared.</summary>
    public const int MinimumDays = 5;

    /// <summary>
    /// Works out the effect of every habit.
    /// </summary>
    /// <param name="entries">The journal (day and tag name).</param>
    /// <param name="scores">Day scores covering the journal days and the mornings after.</param>
    /// <returns>One impact per habit with enough days: the clear ones first, then by size.</returns>
    public static List<JournalImpact> Calculate(IEnumerable<(DateOnly Day, string Tag)> entries, IReadOnlyList<DayScore> scores)
    {
        var recovery = scores.Where(static score => score.Recovery.Score is not null).ToDictionary(static score => score.Date, static score => (double)score.Recovery.Score!.Value);
        var marked = entries
            .Where(static entry => Enum.TryParse<JournalTag>(entry.Tag, out _))
            .GroupBy(static entry => Enum.Parse<JournalTag>(entry.Tag))
            .ToDictionary(static group => group.Key, static group => group.Select(static entry => entry.Day).ToHashSet());

        // Only days the journal was used at all count as "without": an empty journal says nothing.
        var journalDays = marked.Values.SelectMany(static days => days).ToHashSet();
        var impacts = new List<JournalImpact>();
        foreach (var (tag, days) in marked)
        {
            var with = days.Where(day => recovery.ContainsKey(day.AddDays(1))).Select(day => recovery[day.AddDays(1)]).ToList();
            var without = journalDays.Where(day => !days.Contains(day) && recovery.ContainsKey(day.AddDays(1))).Select(day => recovery[day.AddDays(1)]).ToList();
            if (with.Count >= MinimumDays && without.Count >= MinimumDays)
            {
                impacts.Add(new JournalImpact(tag, with.Count, without.Count, Math.Round(with.Average(), 1), Math.Round(without.Average(), 1)) { Clear = IsClear(with, without) });
            }
        }

        return [.. impacts.OrderByDescending(static impact => impact.Clear).ThenByDescending(static impact => Math.Abs(impact.Difference))];
    }

    /// <summary>Whether two groups of mornings really differ (Welch's t-test).</summary>
    /// <param name="with">Recovery after days with the habit.</param>
    /// <param name="without">Recovery after days without it.</param>
    /// <param name="z">How strict: 2.576 is wrong about 1 time in 100, 1.96 about 1 in 20.</param>
    /// <returns>True when chance is an unlikely explanation.</returns>
    internal static bool IsClear(IReadOnlyList<double> with, IReadOnlyList<double> without, double z = 2.576)
    {
        static double Variance(IReadOnlyList<double> values)
        {
            var mean = values.Average();

            // A handful of alike mornings doesn't prove there is no spread: never below 8 points either way.
            return Math.Max(64, values.Sum(value => (value - mean) * (value - mean)) / (values.Count - 1));
        }

        var (a, b) = (Variance(with) / with.Count, Variance(without) / without.Count);
        var freedom = (a + b) * (a + b) / (a * a / (with.Count - 1) + b * b / (without.Count - 1));
        var t = Math.Abs(with.Average() - without.Average()) / Math.Sqrt(a + b);

        // The two-sided point of Student's t, to within a few hundredths from 4 degrees of freedom up.
        var needed = z + (z * z * z + z) / (4 * freedom) + (5 * Math.Pow(z, 5) + 16 * z * z * z + 3 * z) / (96 * freedom * freedom);
        return t >= needed;
    }
}
