using Kardia.Library.Enums;
using Kardia.WebApi.Features.Syncs.Models.Entities;

namespace Kardia.WebApi.Features.Days.Services.Scoring;

/// <summary>When your body likes to sleep. Times are minutes from midnight (negative = before it).</summary>
/// <param name="Type">Early, in between or late.</param>
/// <param name="WeekBed">Usual bedtime before a working day.</param>
/// <param name="WeekWake">Usual wake-up on a working day.</param>
/// <param name="WeekendBed">Usual bedtime before a weekend day.</param>
/// <param name="WeekendWake">Usual wake-up at the weekend.</param>
/// <param name="Middle">The middle of your sleep when nothing wakes you, corrected for weekend catching up.</param>
/// <param name="Shift">How much later (or earlier, negative) the middle of your sleep is at the weekend.</param>
/// <param name="Nights">The nights it was worked out from.</param>
internal sealed record BodyClockResult(BodyClockType Type, int WeekBed, int WeekWake, int WeekendBed, int WeekendWake, int Middle, int Shift, int Nights);

/// <summary>
/// Your body clock, from when you sleep on working days and at the weekend: the method of the Munich ChronoType
/// Questionnaire (Roenneberg et al., 2003 and 2012). The middle of a free night, less half of the extra weekend sleep that
/// only pays back the week, says whether you're an early or a late type; the distance between the two middles is "social
/// jet lag". Saturday and Sunday mornings are taken as free. Pure, unit-tested.
/// </summary>
internal static class BodyClock
{
    /// <summary>The days looked back.</summary>
    public const int Days = 60;

    /// <summary>Working-day nights needed.</summary>
    public const int MinimumWeek = 8;

    /// <summary>Weekend nights needed.</summary>
    public const int MinimumWeekend = 4;

    /// <summary>A middle of sleep before 03:15 is early and after 05:15 late: about an hour either side of the usual 04:15.</summary>
    public const int EarlyBefore = 195;

    /// <summary>See <see cref="EarlyBefore"/>.</summary>
    public const int LateAfter = 315;

    /// <summary>
    /// Works out the body clock.
    /// </summary>
    /// <param name="nights">Recent nights.</param>
    /// <returns>The clock, or null without enough nights of both kinds.</returns>
    public static BodyClockResult? Of(IReadOnlyCollection<SleepNightRow> nights)
    {
        var free = nights.Where(static night => night.NightDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday).ToList();
        var week = nights.Where(static night => night.NightDate.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)).ToList();
        if (week.Count < MinimumWeek || free.Count < MinimumWeekend)
        {
            return null;
        }

        var (weekBed, weekWake) = (Median(week, static night => night.BedStart), Median(week, static night => night.BedEnd));
        var (freeBed, freeWake) = (Median(free, static night => night.BedStart), Median(free, static night => night.BedEnd));
        var middleWeek = (weekBed + weekWake) / 2;
        var middleFree = (freeBed + freeWake) / 2;
        var sleptWeek = week.Average(static night => SleepScore.AsleepMinutes(night));
        var sleptFree = free.Average(static night => SleepScore.AsleepMinutes(night));
        var usual = ((5 * sleptWeek) + (2 * sleptFree)) / 7;
        var middle = middleFree - (Math.Max(0, sleptFree - usual) / 2);
        var type = middle < EarlyBefore ? BodyClockType.Early : middle > LateAfter ? BodyClockType.Late : BodyClockType.Middle;
        return new BodyClockResult(type, Five(weekBed), Five(weekWake), Five(freeBed), Five(freeWake), Five(middle), Five(middleFree - middleWeek), nights.Count);
    }

    /// <summary>The median clock time, in minutes from the midnight of the night (so 23:30 is −30 and 00:30 is 30).</summary>
    private static double Median(List<SleepNightRow> nights, Func<SleepNightRow, DateTime> time)
    {
        var minutes = nights.Select(night => (time(night) - night.NightDate.Date).TotalMinutes).Order().ToList();
        var half = minutes.Count / 2;
        return minutes.Count % 2 == 1 ? minutes[half] : (minutes[half - 1] + minutes[half]) / 2;
    }

    private static int Five(double minutes) => (int)Math.Round(minutes / 5) * 5;
}
