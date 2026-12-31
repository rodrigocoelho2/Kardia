using Kardia.Library.Enums;
using Kardia.WebApi.Features.Days.Services;
using Kardia.WebApi.Features.Days.Services.Scoring;
using Kardia.WebApi.Features.Syncs.Models.Entities;
using Xunit;

namespace Kardia.UnitTest.Days;

/// <summary>The health alert's direction and reasons, tomorrow's forecast, what workouts cost and the body clock.</summary>
public sealed class InsightTests
{
    private static readonly DateOnly Day = new(2026, 10, 16);

    // ----- Health Monitor -----

    [Fact]
    public void GoodNews_IsNeverAWarning()
    {
        var signs = HealthMonitor.Of(Score(Day, hrv: 95, resting: 44));

        Assert.Equal(HealthSignStatus.Harmless, signs.Single(static sign => sign.Key == "hrv").Status);
        Assert.Equal(HealthSignStatus.Harmless, signs.Single(static sign => sign.Key == "resting").Status);
        Assert.Equal(0, HealthMonitor.Outside(signs));
        var monitor = DayService.Health(Score(Day, hrv: 95, resting: 44));
        Assert.Equal((2, 2), (monitor.InRange, monitor.Judged));
    }

    [Fact]
    public void BadNews_StillIs()
    {
        var signs = HealthMonitor.Of(Score(Day, hrv: 30, resting: 62));

        Assert.Equal(2, HealthMonitor.Outside(signs));
        Assert.Equal(HealthSignStatus.FarOutside, signs.Single(static sign => sign.Key == "hrv").Status);
    }

    [Fact]
    public void AReason_MustAccountForEverySign()
    {
        var bad = HealthMonitor.Of(Score(Day, hrv: 30, resting: 62));
        var withBreathing = HealthMonitor.Of(Score(Day, hrv: 30, resting: 62, breathing: 18));
        var hard = Score(Day.AddDays(-1), strain: 18);

        Assert.Equal("Alcohol", HealthNote.Reason(bad, [JournalTag.Alcohol, JournalTag.Magnesium], null));
        Assert.Equal("Alcohol and a hard day", HealthNote.Reason(bad, [JournalTag.Alcohol], hard));
        Assert.Equal("A hard day", HealthNote.Reason(bad, [], hard));
        Assert.Null(HealthNote.Reason(withBreathing, [], hard));
        Assert.Equal("Alcohol", HealthNote.Reason(withBreathing, [JournalTag.Alcohol], null));
        Assert.Null(HealthNote.Reason(bad, [JournalTag.Sauna], null));
        Assert.Null(HealthNote.Reason(HealthMonitor.Of(Score(Day)), [JournalTag.Alcohol], hard));
    }

    // ----- Forecast -----

    [Fact]
    public void Forecast_LearnsYourOwnEffects()
    {
        // Someone who loses 2 points per strain point and gains 0.6 per percent of sleep.
        var random = new Random(7);
        var scores = new List<DayScore>();
        var next = 60.0;
        for (var back = 89; back >= 0; back--)
        {
            var (strain, sleep) = (6 + (random.NextDouble() * 12), 65 + (random.NextDouble() * 35));
            var recovery = scores.Count == 0 ? 60 : 60 - (2 * (scores[^1].Strain!.Value - 12)) + (0.6 * (sleep - 82)) + ((random.NextDouble() - 0.5) * 10);
            next = Math.Clamp(recovery, 1, 99);
            scores.Add(Score(Day.AddDays(-back), strain: strain, sleep: (int)sleep, recovery: (int)next));
        }

        var today = scores[^1];
        var forecast = RecoveryForecast.After(scores)!;

        var truth = 60 - (2 * (today.Strain!.Value - 12)) + (0.6 * (100 - 82));
        Assert.InRange(forecast.At(100), truth - 6, truth + 6);
        Assert.InRange(forecast.At(100) - forecast.At(70), 14, 21);
        Assert.Equal(89, forecast.Mornings);
        Assert.Equal(RecoveryForecast.SmallestSpread, forecast.Spread);
    }

    [Fact]
    public void Forecast_StaysSensibleWithFewMornings_AndSaysNothingWithTooFew()
    {
        List<DayScore> Of(int days) => Enumerable.Range(0, days).Select(i => Score(Day.AddDays(i - days + 1), strain: 8 + (i % 5), sleep: 80 + (i % 4), recovery: 60 + (i % 7))).ToList();

        Assert.Null(RecoveryForecast.After(Of(7)));
        var forecast = RecoveryForecast.After(Of(9))!;
        Assert.InRange(forecast.At(100), 55, 80);
        Assert.True(forecast.At(100) > forecast.At(70));
        Assert.True(forecast.Spread >= RecoveryForecast.SmallestSpread + RecoveryForecast.ThinSpread);
        Assert.Null(RecoveryForecast.After([.. Of(20), Score(Day.AddDays(1), sleep: 80, recovery: 50)]));
    }

    [Fact]
    public void Forecast_CountsOnAUsualDayUntilTheEvening()
    {
        var scores = Enumerable.Range(0, 30).Select(i => Score(Day.AddDays(i - 29), strain: i == 29 ? 1 : 10 + (i % 5), sleep: 85, recovery: 60 + (i % 7))).ToList();

        Assert.True(RecoveryForecast.After(scores, dayOver: false)!.At(100) < RecoveryForecast.After(scores)!.At(100));
    }

    // ----- Workouts -----

    [Fact]
    public void Workouts_AreComparedWithRestDays()
    {
        // Boxing every fourth day: 50 the morning after, 64 the next, 70 otherwise. A walk that changes nothing, now and then.
        var workouts = new List<WorkoutRow>();
        var scores = new List<DayScore>();
        for (var i = 0; i < 88; i++)
        {
            var day = Day.AddDays(i - 87);
            if (i % 4 == 0)
            {
                workouts.Add(Workout(day, "Boxing", 60));
                workouts.Add(Workout(day, "Walking", 20));
            }

            if (i % 28 == 3)
            {
                workouts.Add(Workout(day, "Cycling", 45));
            }

            scores.Add(Score(day, strain: i % 4 == 0 ? 15 : 6, recovery: (i % 4) switch { 1 => 50, 2 => 64, _ => 70 } + (i % 3)));
        }

        var (rest, costs) = WorkoutCosts.Of(workouts, scores);

        var boxing = Assert.Single(costs);
        Assert.Equal("Boxing", boxing.Kind);
        Assert.Equal(22, boxing.Sessions);
        Assert.True(boxing.Clear);
        Assert.InRange(boxing.Difference, -21, -18);
        Assert.Equal(15, boxing.Strain);
        Assert.Equal(3, boxing.DaysToNormal);
        Assert.InRange(rest!.Value, 70, 72);
    }

    [Fact]
    public void Workouts_WithoutRestDays_SayNothing()
    {
        var scores = Enumerable.Range(0, 30).Select(i => Score(Day.AddDays(i - 29), strain: 12, recovery: 60)).ToList();

        var (rest, costs) = WorkoutCosts.Of(scores.Select(static score => Workout(score.Date, "Boxing", 60)), scores);

        Assert.Null(rest);
        Assert.Empty(costs);
    }

    // ----- Body clock -----

    [Theory]
    [InlineData(-90, 0, BodyClockType.Early, 0)]
    [InlineData(0, 60, BodyClockType.Middle, 60)]
    [InlineData(60, 150, BodyClockType.Late, 90)]
    public void BodyClock_ComparesWeekAndWeekend(int weekLater, int weekendLater, BodyClockType type, int shift)
    {
        // Asleep 23:30 to 07:30, moved by the minutes given.
        var nights = Enumerable.Range(0, 42).Select(back =>
        {
            var day = Day.AddDays(-back).ToDateTime(TimeOnly.MinValue);
            var later = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? (shift == 0 ? weekLater : weekendLater) : weekLater;
            return new SleepNightRow { NightDate = day, BedStart = day.AddMinutes(later - 30), BedEnd = day.AddMinutes(later + 450), CoreMinutes = 450 };
        }).ToList();

        var clock = BodyClock.Of(nights)!;

        Assert.Equal(type, clock.Type);
        Assert.Equal(shift, clock.Shift);
        Assert.Equal(weekLater - 30, clock.WeekBed);
        Assert.Equal(42, clock.Nights);
        Assert.Null(BodyClock.Of(nights.Take(9).ToList()));
    }

    private static WorkoutRow Workout(DateOnly day, string kind, int minutes) => new() { Kind = kind, StartedAt = day.ToDateTime(new TimeOnly(18, 0)), EndedAt = day.ToDateTime(new TimeOnly(18, 0)).AddMinutes(minutes) };

    private static DayScore Score(DateOnly day, double hrv = 60, double resting = 52, double breathing = 14, double? strain = null, int? sleep = null, int? recovery = null)
    {
        var zone = recovery is { } points ? RecoveryScore.ZoneOf(points) : RecoveryZone.None;
        return new DayScore
        {
            Date = day,
            Values = new Dictionary<HealthMetric, double> { [HealthMetric.Hrv] = hrv, [HealthMetric.RestingHeartRate] = resting, [HealthMetric.RespiratoryRate] = breathing },
            RestingReference = 52,
            HrvBaseline = new Baseline(60, 8, 30),
            RestingBaseline = new Baseline(52, 2.5, 30),
            RespiratoryBaseline = new Baseline(14, 0.8, breathing > 14 ? 30 : 0),
            TemperatureBaseline = new Baseline(36, 0.3, 0),
            Need = new SleepNeed(450, 0, 0),
            SleepHours = sleep,
            Recovery = new RecoveryResult(recovery, zone, 0),
            Strain = strain,
            Target = (9, 11),
        };
    }
}
