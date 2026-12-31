using Kardia.Library.Enums;
using Kardia.WebApi.Features.Days.Services;

namespace Kardia.WebApi.Features.Days.Services.Scoring;

/// <summary>
/// Looks for an everyday reason behind a night outside its range: alcohol, a hard day, travel, a late meal, the sauna or
/// stress raise the heart rate asleep and lower HRV just like the start of a cold does. Only when what happened the day
/// before accounts for every sign that's off is the night called explained. It's a likely reason, never a diagnosis.
/// Pure, unit-tested.
/// </summary>
internal static class HealthNote
{
    /// <summary>A day this far above its strain target counts as a hard one.</summary>
    public const double HardDay = 1;

    private static readonly (JournalTag Tag, string[] Signs)[] Causes =
    [
        (JournalTag.Alcohol, ["hrv", "resting", "respiratory", "temperature"]),
        (JournalTag.Travel, ["hrv", "resting", "temperature"]),
        (JournalTag.LateMeal, ["hrv", "resting", "temperature"]),
        (JournalTag.Stress, ["hrv", "resting"]),
        (JournalTag.Sauna, ["resting", "temperature"]),
    ];

    private static readonly string[] HardDaySigns = ["hrv", "resting"];

    /// <summary>
    /// Explains a night.
    /// </summary>
    /// <param name="signs">The night's signs.</param>
    /// <param name="tagsBefore">What was marked in the journal the day before.</param>
    /// <param name="before">The day before, for its strain.</param>
    /// <returns>The reason, e.g. "Alcohol and a hard day", or null when there's nothing off or no reason that covers it.</returns>
    public static string? Reason(IEnumerable<HealthSign> signs, IReadOnlyCollection<JournalTag> tagsBefore, DayScore? before)
    {
        var off = signs.Where(HealthMonitor.IsOff).Select(static sign => sign.Key).ToHashSet();
        if (off.Count == 0)
        {
            return null;
        }

        var reasons = Causes.Where(cause => tagsBefore.Contains(cause.Tag) && cause.Signs.Any(off.Contains))
            .Select(static cause => (Name: JournalText.Name(cause.Tag), cause.Signs)).ToList();
        if (before?.Strain is { } strain && strain > before.Target.High + HardDay && HardDaySigns.Any(off.Contains))
        {
            reasons.Add(("A hard day", HardDaySigns));
        }

        if (reasons.Count == 0 || !off.IsSubsetOf(reasons.SelectMany(static reason => reason.Signs)))
        {
            return null;
        }

        var names = reasons.Take(2).Select(static (reason, index) => index == 0 ? reason.Name : reason.Name.ToLowerInvariant());
        return string.Join(" and ", names);
    }
}
