using Kardia.WebApi.Features.Garmin.Models.Entities;

namespace Kardia.WebApi.Features.Garmin.Services;

/// <summary>What to tell someone about their Garmin key before (or after) it stops working. Pure, unit-tested.</summary>
internal static class GarminKeyNote
{
    /// <summary>How many days before the end Kardia starts to say so.</summary>
    public const int WarnDays = 7;

    /// <summary>Works out the note.</summary>
    /// <param name="row">The connection, or null.</param>
    /// <param name="today">Today.</param>
    /// <returns>The note, or null when there's nothing to say.</returns>
    public static string? For(GarminConnectionRow? row, DateOnly today)
    {
        if (row is null)
        {
            return null;
        }

        if (row.KeyRefused)
        {
            return "Your Garmin key stopped working";
        }

        return (DateOnly.FromDateTime(row.ExpiresOn).DayNumber - today.DayNumber) switch
        {
            0 => "Your Garmin key ends today",
            1 => "Your Garmin key ends tomorrow",
            > 1 and <= WarnDays and var days => $"Your Garmin key ends in {days} days",
            _ => null,
        };
    }

    /// <summary>The latest of the two connections' last syncs.</summary>
    /// <param name="appleHealth">When Apple Health last sent something (UTC).</param>
    /// <param name="garmin">When Garmin was last read (UTC).</param>
    /// <returns>The latest, or null when neither ever synced.</returns>
    public static DateTimeOffset? LastSync(DateTime? appleHealth, DateTime? garmin)
    {
        var latest = appleHealth is { } a && garmin is { } g ? (a > g ? a : g) : appleHealth ?? garmin;
        return latest is { } at ? new DateTimeOffset(DateTime.SpecifyKind(at, DateTimeKind.Utc)) : null;
    }
}
