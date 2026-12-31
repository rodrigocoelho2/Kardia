using System.Text.Json;
using Kardia.Library.Enums;
using Kardia.WebApi.Features.Days.Services;
using Kardia.WebApi.Features.Days.Services.Scoring;
using Kardia.WebApi.Features.Journals.Services;
using Kardia.WebApi.Features.Profiles.Models.DTOs;
using Kardia.WebApi.Features.Profiles.Services;
using Kardia.WebApi.Features.Syncs.Models.Entities;

namespace Kardia.UnitTest.Days;

/// <summary>The cases where the numbers used to mislead: each one is a real situation with the answer worked out by hand.</summary>
public sealed class AccuracyTests
{
    private static readonly DateOnly Day = new(2026, 10, 16);
    private static readonly ProfileFacts Facts = new(30, BiologicalSex.Male, 187, 450, 180, 78);

    private static DateTime At(DateOnly day, int hour, int minute = 0) => day.ToDateTime(new TimeOnly(hour, minute));

    private static SleepNightRow Night(DateOnly day, int asleep) => new() { NightDate = At(day, 0), BedStart = At(day, 7).AddMinutes(-asleep), BedEnd = At(day, 7), CoreMinutes = (short)asleep };

    private static DailyMetricRow Metric(DateOnly day, HealthMetric metric, double value) => new() { DayDate = At(day, 0), Metric = (int)metric, Value = (decimal)value };

    private static DayLoadRow Load(DateOnly day, double trimp) => new() { DayDate = At(day, 0), Trimp = (decimal)trimp, Minutes = 900 };

    private static List<HeartRateRow> Minutes(DateTime from, int count, int bpm) => Enumerable.Range(0, count).Select(i => new HeartRateRow { MinuteAt = from.AddMinutes(i), Bpm = (short)bpm }).ToList();

    [Fact]
    public void SleepDebt_SettlesWhenEveryNightIsTheSame()
    {
        // Every night half an hour under the need, for two months.
        var nights = Enumerable.Range(0, 60).Select(back => Night(Day.AddDays(-back), 420)).ToList();

        var scores = DayScoreBuilder.Build(Day.AddDays(-3), Day, Facts, [], nights, []);

        Assert.All(scores, static score => Assert.Equal(30, score.ShortfallMinutes));
        Assert.Equal(90, scores.TakeLast(3).Sum(static score => score.ShortfallMinutes));
        Assert.InRange(scores[^1].Need.DebtMinutes, 35, 38);
    }

    [Fact]
    public void SleepingTheWholeNeed_ClearsTheDebt()
    {
        Assert.Equal(0, SleepScore.DebtAfter(new SleepNeed(450, 0, 66), 520));
        Assert.Equal(36, SleepScore.DebtAfter(new SleepNeed(450, 0, 66), 450));
    }

    [Fact]
    public void AShortNight_WeighsMostOnTheNextOne_AndFades()
    {
        var owed = new List<int>();
        var debt = 0;
        foreach (var slept in new int?[] { 330, 450, 450, null, 450, 450 })
        {
            debt = SleepScore.DebtAfter(new SleepNeed(450, 0, debt), slept);
            owed.Add(debt);
        }

        Assert.Equal([66, 36, 20, 11, 0, 0], owed);
        Assert.Equal(SleepScore.LargestDebt, SleepScore.DebtAfter(new SleepNeed(450, 40, 90), 60));
    }

    [Theory]
    [InlineData("2026-10-16 15:00:00", "2026-10-16 15:40:00")]
    [InlineData("2026-10-16 20:15:00", "2026-10-16 21:00:00")]
    [InlineData("2026-10-16 09:40:00", "2026-10-16 10:20:00")]
    [InlineData("2026-10-16 14:00:00", "2026-10-16 17:20:00")]
    public async Task SleepLaterInTheDay_DoesNotStretchLastNight(string start, string end)
    {
        var app = new TestApp();
        var user = await app.CreateUserAsync();
        var key = (await app.SyncService.KeyCreateAsync(user)).Result!.Key;
        await SyncSleep(app, key, ("2026-10-15 23:30:00", "2026-10-16 07:00:00"));
        app.Time.Value = new DateTimeOffset(2026, 10, 16, 21, 0, 0, TimeSpan.Zero);

        await SyncSleep(app, key, (start, end));

        var sleep = (await app.DayService.GetAsync(user, null)).Result!.Sleep;
        Assert.Equal((new DateTime(2026, 10, 15, 23, 30, 0), new DateTime(2026, 10, 16, 7, 0, 0)), (sleep.BedStart, sleep.BedEnd));
        Assert.Equal((450, 100), (sleep.AsleepMinutes, sleep.Efficiency));
    }

    [Fact]
    public async Task TheStartOfTonight_BelongsToTomorrow()
    {
        var app = new TestApp();
        var user = await app.CreateUserAsync();
        var key = (await app.SyncService.KeyCreateAsync(user)).Result!.Key;
        await SyncSleep(app, key, ("2026-10-14 23:30:00", "2026-10-15 07:00:00"));
        await SyncSleep(app, key, ("2026-10-15 22:20:00", "2026-10-15 23:40:00"));
        await SyncSleep(app, key, ("2026-10-15 23:40:00", "2026-10-16 06:20:00"));

        var nights = await app.Health.SleepsListAsync(Guid.Parse(user), Day.AddDays(-1), Day);

        Assert.Equal([450, 480], nights.Select(SleepScore.MainStretch).Select(SleepScore.AsleepMinutes));
    }

    [Fact]
    public void TheMorning_DoesNotReadAsDetraining()
    {
        // Three sessions a week, every week the same: the ratio is 1, whatever the hour.
        var loads = Enumerable.Range(0, 90).Select(back => Load(Day.AddDays(-back), back % 7 is 0 or 2 or 4 ? 140 : 25)).ToList();
        loads[0].Trimp = 3;
        var scores = DayScoreBuilder.Build(Day.AddDays(-40), Day, Facts, [], [], loads);

        Assert.InRange(CardioLoad.Of(scores).Ratio!.Value, 0.7, 0.85);
        Assert.InRange(CardioLoad.Of(scores, Day).Ratio!.Value, 0.98, 1.02);

        // A session bigger than usual counts the moment it raises the load.
        loads[0].Trimp = 400;
        Assert.True(CardioLoad.Of(DayScoreBuilder.Build(Day.AddDays(-40), Day, Facts, [], [], loads), Day).Ratio > 1.3);
    }

    [Fact]
    public void DaysWithoutTheWatch_AreUnknown_NotRest()
    {
        var loads = Enumerable.Range(1, 60).Where(static back => back is not (2 or 5)).Select(back => Load(Day.AddDays(-back), 80)).ToList();
        var scores = DayScoreBuilder.Build(Day.AddDays(-40), Day.AddDays(-1), Facts, [], [], loads);

        Assert.Equal(1.0, CardioLoad.Of(scores).Ratio);
    }

    [Fact]
    public void Recovery_StaysPut_WhenApplesRestingHeartRateArrives()
    {
        List<DailyMetricRow> metrics = [.. Enumerable.Range(0, 30).SelectMany(back => new[]
        {
            Metric(Day.AddDays(-back), HealthMetric.Hrv, 55 + back % 5),
            Metric(Day.AddDays(-back), HealthMetric.SleepingHeartRate, 50 + back % 3),
        })];
        metrics.AddRange(Enumerable.Range(1, 29).Select(back => Metric(Day.AddDays(-back), HealthMetric.RestingHeartRate, 55 + back % 3)));
        var nights = new[] { Night(Day, 440) };
        var morning = DayScoreBuilder.Build(Day, Day, Facts, metrics, nights, [])[0];

        metrics.Add(Metric(Day, HealthMetric.RestingHeartRate, 61));
        var afternoon = DayScoreBuilder.Build(Day, Day, Facts, metrics, nights, [])[0];

        Assert.NotNull(morning.Recovery.Score);
        Assert.Equal(morning.Recovery.Score, afternoon.Recovery.Score);
        Assert.Equal(morning.RestingReference, afternoon.RestingReference);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(15)]
    [InlineData(30)]
    [InlineData(45)]
    [InlineData(58)]
    public void HeartRateRecovery_IsRightWhateverTheSecondYouStop(int second)
    {
        // 170 bpm at the end, 30 less after a minute, 45 less after two.
        var end = new DateTime(2026, 10, 16, 18, 30, second);
        double Bpm(double seconds) => seconds <= 0 ? 170 : 110 + 60 * Math.Pow(0.5, seconds / 60);
        var rows = Enumerable.Range(-5, 10).Select(offset => end.AddSeconds(-second).AddMinutes(offset)).Select(minute => new HeartRateRow
        {
            MinuteAt = minute,
            Bpm = (short)Math.Round(Enumerable.Range(0, 60).Average(s => Bpm((minute.AddSeconds(s) - end).TotalSeconds))),
        }).ToList();

        var (one, two) = DayStress.Recovery(rows, new WorkoutRow { StartedAt = end.AddMinutes(-40), EndedAt = end, Kind = "Outdoor Run" });

        Assert.InRange(one!.Value, 26, 32);
        Assert.InRange(two!.Value, 42, 47);
    }

    [Fact]
    public void TheJournal_RarelyBlamesAHabitThatDoesNothing()
    {
        var random = new Random(7);
        double Morning(double mean) => mean + 18 * Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
        int Clear(int with, int without, double effect) => Enumerable.Range(0, 2000).Count(_ => JournalImpacts.IsClear(
            Enumerable.Range(0, with).Select(_ => Morning(57 - effect)).ToList(), Enumerable.Range(0, without).Select(_ => Morning(57)).ToList()));

        Assert.InRange(Clear(5, 20, 0) / 2000.0, 0, 0.03);
        Assert.InRange(Clear(10, 30, 0) / 2000.0, 0, 0.03);
        Assert.True(Clear(10, 30, 30) / 2000.0 > 0.8, "a big effect still shows");
    }

    [Fact]
    public void TheZones_FollowYourRestingHeartRate()
    {
        Assert.Equal([122, 135, 148, 161, 174], Enumerable.Range(1, 5).Select(static zone => StrainScore.ZoneStart(zone, 56, 187)));

        var easy = StrainScore.Load(Minutes(At(Day, 8), 30, 134), 56, 187, BiologicalSex.Male);
        var steady = StrainScore.Load(Minutes(At(Day, 8), 30, 135), 56, 187, BiologicalSex.Male);

        Assert.Equal(1800, easy.ZoneSeconds[0]);
        Assert.Equal(1800, steady.ZoneSeconds[1]);
    }

    [Fact]
    public void ActiveMinutes_CountVigorousTwice()
    {
        var row = Load(Day, 90);
        row.ZoneSeconds = "1200,600,300,0,0";

        Assert.Equal(20 + 2 * 15, DayScoreBuilder.Build(Day, Day, Facts, [], [], [row])[0].ActiveMinutes);
    }

    [Theory]
    [InlineData(4, 8)]
    [InlineData(12, 14)]
    [InlineData(15, 16)]
    public void ZoneTwoMinutes_ReallyGetYouThere(double from, double to)
    {
        var minutes = StrainScore.ZoneTwoMinutes(from, to, BiologicalSex.Male);
        var bpm = 56 + 0.65 * (187 - 56);
        var before = -StrainScore.Scale * Math.Log(1 - from / StrainScore.Max);
        var share = (bpm - 56) / (187 - 56);

        Assert.Equal(to, StrainScore.FromTrimp(before + minutes * share * 0.64 * Math.Exp(1.92 * share)), 1);
    }

    [Fact]
    public void TheSleepScore_IsMostlyHours_AndQualityNeverMakesUpForThem()
    {
        Assert.Equal(100, SleepScore.Score(100, 100, 100, 100));
        Assert.Equal(90, SleepScore.Score(90, null, null, null));
        Assert.True(SleepScore.Score(50, 100, 100, 100) <= 50);
        Assert.True(SleepScore.Score(100, 60, 85, 50) < SleepScore.Score(100, 90, 95, 95));
        Assert.True(SleepScore.Score(100, 0, 0, 0) >= 70);
    }

    [Fact]
    public void ANightWithARaisedHeartRate_IsLessCalm()
    {
        var calm = Minutes(At(Day, 0), 420, 54);
        var late = Minutes(At(Day, 0), 210, 72).Concat(Minutes(At(Day, 4), 210, 54)).ToList();

        Assert.Equal(0, SleepScore.Restless(calm, 50, 187));
        Assert.Equal(50, SleepScore.Restless(late, 50, 187));
    }

    [Fact]
    public void AWeekOfLowHrv_WeighsOnTopOfTheNight()
    {
        static RecoveryInputs Inputs(double week) => new(55, new Baseline(55, 9, 30), 52, new Baseline(52, 2, 30), null, default, null, default, 90) { HrvWeek = week };

        Assert.True(RecoveryScore.Calculate(Inputs(47)).Score < RecoveryScore.Calculate(Inputs(55)).Score);
        Assert.True(RecoveryScore.Calculate(Inputs(55)).Score < RecoveryScore.Calculate(Inputs(63)).Score);
        var result = RecoveryScore.Calculate(Inputs(47));
        Assert.Equal(result.Signal, result.Parts.Sum(static part => part.Push), 2);
    }

    [Fact]
    public async Task ANewMaximumHeartRate_ReworksTheHistory()
    {
        var app = new TestApp(demo: true);
        var user = await app.CreateUserAsync();
        var id = Guid.Parse(user);
        var before = await app.Health.LoadsListAsync(id, Day.AddDays(-60), Day.AddDays(-30));
        var trimps = before.Select(static load => load.Trimp).ToList();
        var today = (await app.Health.LoadsListAsync(id, Day, Day))[0].Trimp;
        Assert.Equal(0, await app.Rebuilder.RebuildAsync(id, onlyOld: true));

        await app.ProfileService.SaveAsync(new ProfileSaveRequest { UserId = user, BirthDate = new DateOnly(1996, 5, 14), Sex = BiologicalSex.Female, MaxHeartRate = 172 });
        await app.Rebuilder.StartAsync(CancellationToken.None);
        for (var wait = 0; wait < 400 && (await app.Health.LoadsListAsync(id, Day, Day))[0].Trimp == today; wait++)
        {
            await Task.Delay(25);
        }

        await app.Rebuilder.StopAsync(CancellationToken.None);
        var after = await app.Health.LoadsListAsync(id, Day.AddDays(-60), Day.AddDays(-30));
        Assert.True(after.Sum(static load => load.Trimp) > trimps.Sum());
        Assert.All(after, static load => Assert.Equal(DayLoadService.Method, load.Method));
    }

    [Fact]
    public async Task DaysFromOlderFormulas_AreDoneAgainOnce()
    {
        var app = new TestApp(demo: true);
        var id = Guid.Parse(await app.CreateUserAsync());
        var old = (await app.Health.LoadsListAsync(id, Day.AddDays(-10), Day.AddDays(-10)))[0];
        await app.Health.LoadsSaveAsync(id, [new DayLoadRow { DayDate = old.DayDate, Trimp = 1, ZoneSeconds = "0,0,0,0,0" }]);

        Assert.Equal(11, await app.Rebuilder.RebuildAsync(id, onlyOld: true));
        Assert.Equal(0, await app.Rebuilder.RebuildAsync(id, onlyOld: true));
        Assert.Equal(old.Trimp, (await app.Health.LoadsListAsync(id, Day.AddDays(-10), Day.AddDays(-10)))[0].Trimp);
    }

    private static async Task SyncSleep(TestApp app, string key, params (string Start, string End)[] parts)
    {
        var segments = string.Join(",", parts.Select(static part => $$"""{ "startDate": "{{part.Start}} +0100", "endDate": "{{part.End}} +0100", "value": "Core" }"""));
        using var document = JsonDocument.Parse($$"""{ "data": { "metrics": [ { "name": "sleep_analysis", "units": "hr", "data": [ {{segments}} ] } ] } }""");
        Assert.True((await app.SyncService.IngestAsync(key, document.RootElement.Clone())).IsSuccess);
    }
}
