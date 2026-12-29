using System.Text.Json;
using Kardia.Library.Enums;
using Kardia.WebApi.Extensions.Globalization;
using Kardia.WebApi.Extensions.Time;
using Kardia.WebApi.Features.Days.Services;
using Kardia.WebApi.Features.Garmin.Models.DTOs;
using Kardia.WebApi.Features.Garmin.Models.Entities;
using Kardia.WebApi.Features.Garmin.Services;
using Kardia.WebApi.Features.Syncs.Models.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Kardia.UnitTest.Garmin;

/// <summary>The Garmin connection: reading Garmin's answers, the key, the sync and what it does to the scores.</summary>
public sealed class GarminTests
{
    private const string Key = "good-garmin-key-0000007Qx2";

    private static readonly TimeZoneInfo Lisbon = AppClock.FindZone("Europe/Lisbon");

    // ----- Reading answers -----

    [Fact]
    public void Totals_ReadStepsEnergyAndExercise_AndSkipWhatIsMissing()
    {
        var rows = GarminReader.Totals(Json("""
            {"data":[{"calendarDate":"2026-10-15","movement":{"steps":{"goal":8000,"value":9120}},"calories":{"burnedActive":512,"burnedResting":1780},"intensityMinutes":{"moderate":12,"vigorous":30}},
                     {"calendarDate":"2026-10-16","movement":null,"calories":{"burnedActive":null}},{"calendarDate":"rubbish","movement":{"steps":{"value":5}}}]}
            """));

        Assert.Equal(4, rows.Count);
        Assert.Equal(9120, Value(rows, HealthMetric.Steps));
        Assert.Equal(512, Value(rows, HealthMetric.ActiveEnergy));
        Assert.Equal(1780, Value(rows, HealthMetric.BasalEnergy));
        Assert.Equal(42, Value(rows, HealthMetric.ExerciseMinutes));
    }

    [Theory]
    [InlineData("1792105200000", "1792132200000")]
    [InlineData("\"1792105200000\"", "\"1792132200000\"")]
    [InlineData("\"2026-10-15T23:00:00.0\"", "\"2026-10-16T06:30:00.0\"")]
    public void Sleep_ReadsTotalsInLocalTime_HoweverGarminWritesTheTimes(string start, string end)
    {
        var (nights, metrics) = GarminReader.Sleep(Json($$"""
            [{"calendarDate":"2026-10-16","sleepStartTimestampGMT":{{start}},"sleepEndTimestampGMT":{{end}},"deepSleepSeconds":4800,"remSleepSeconds":5400,"lightSleepSeconds":15000,"awakeSleepSeconds":1800,"sleepTimeSeconds":25200,"averageRespirationValue":14.2,"averageSpO2Value":0}]
            """), Lisbon);

        var night = Assert.Single(nights);
        Assert.Equal(new DateTime(2026, 10, 16, 0, 0, 0), night.BedStart);
        Assert.Equal(new DateTime(2026, 10, 16, 7, 30, 0), night.BedEnd);
        Assert.Equal((80, 90, 250, 30), (night.DeepMinutes, night.RemMinutes, night.CoreMinutes, night.AwakeMinutes));
        Assert.Empty(night.Stages);
        Assert.Equal(14.2m, Assert.Single(metrics).Value);   // 0 % oxygen is Garmin's "not measured"
    }

    [Fact]
    public void Sleep_KeepsTheNightTheClocksGoBack()
    {
        // 23:30 (summer time) to 06:45 (winter time): 8 h 15 min in bed, 7 h 15 min on the wall.
        var (nights, _) = GarminReader.Sleep(Json("""
            [{"calendarDate":"2026-10-25","sleepStartTimestampGMT":"2026-10-24T22:30:00.0","sleepEndTimestampGMT":"2026-10-25T06:45:00.0","deepSleepSeconds":5400,"remSleepSeconds":6300,"lightSleepSeconds":17100,"awakeSleepSeconds":900,"sleepTimeSeconds":28800}]
            """), Lisbon);

        Assert.Equal(480, nights.Single().DeepMinutes + nights.Single().RemMinutes + nights.Single().CoreMinutes);
    }

    [Fact]
    public void Hrv_IsMarkedAsMeasuredGarminsWay()
    {
        var rows = GarminReader.Hrv(Json("""{"hrvSummaries":[{"calendarDate":"2026-10-15","lastNightAvg":61},{"calendarDate":"2026-10-16","lastNightAvg":null}]}"""));

        Assert.Equal(2, rows.Count);
        Assert.Equal(61, Value(rows, HealthMetric.Hrv));
        Assert.Equal(1, Value(rows, HealthMetric.HrvMethod));
    }

    [Fact]
    public void HeartRate_FollowsGarminsColumns_AndDropsGaps()
    {
        var (minutes, metrics) = GarminReader.HeartRate(Json("""
            {"restingHeartRate":51,"heartRateValueDescriptors":[{"index":1,"key":"timestamp"},{"index":0,"key":"heartrate"}],"heartRateValues":[[62,1792141200000],[null,1792141320000],[66,1792141440000],[-1,1792141560000]]}
            """), new DateOnly(2026, 10, 16), Lisbon);

        Assert.Equal([62, 66], minutes.Select(static minute => (int)minute.Bpm));
        Assert.Equal(new DateTime(2026, 10, 16, 10, 0, 0), minutes[0].MinuteAt);
        Assert.Equal(51, Value(metrics, HealthMetric.RestingHeartRate));
    }

    [Fact]
    public void Workouts_LeaveOutTheRestingEnergy_AndNameTheSport()
    {
        var workout = Assert.Single(GarminReader.Workouts(Json("""
            [{"activityId":123456789012,"activityType":{"typeKey":"trail_running"},"startTimeGMT":"2026-10-15 17:05:12","duration":2400.5,"elapsedDuration":2520.0,"distance":7800.4,"calories":480,"bmrCalories":52,"averageHR":148,"maxHR":171,"vO2MaxValue":49.0},
             {"activityId":2,"startTimeGMT":"2026-10-15 19:00:00","duration":20}]
            """), Lisbon));

        Assert.Equal(123456789012, workout.Id);
        Assert.Equal("Trail Running", workout.Row.Kind);
        Assert.Equal(new DateTime(2026, 10, 15, 18, 5, 12), workout.Row.StartedAt);
        Assert.Equal(TimeSpan.FromMinutes(42), workout.Row.EndedAt - workout.Row.StartedAt);
        Assert.Equal((428m, 7.8m), (workout.Row.ActiveKcal, workout.Row.DistanceKm));
        Assert.Equal(49, workout.Vo2Max);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"data":"x","hrvSummaries":5,"heartRateValues":[[1],["a","b"],7]}""")]
    [InlineData("""[null,3,{"calendarDate":{}}]""")]
    public void OddAnswers_BringNothing(string text)
    {
        var json = Json(text);

        Assert.Empty(GarminReader.Totals(json));
        Assert.Empty(GarminReader.Sleep(json, Lisbon).Nights);
        Assert.Empty(GarminReader.Hrv(json));
        Assert.Empty(GarminReader.HeartRate(json, TestSupport.Today, Lisbon).Minutes);
        Assert.Empty(GarminReader.Workouts(json, Lisbon));
    }

    // ----- The workout file -----

    [Fact]
    public void Fit_ReadsTheHeartRateOfEveryRecord()
    {
        var readings = FitHeartRate.Read(Convert.FromBase64String(FitFile));

        Assert.Equal([120, 124, 128, 132, 136, 140], readings.Select(static reading => reading.Bpm));
        Assert.Equal(new DateTime(2026, 10, 14, 17, 0, 0), readings[0].At);
        Assert.Equal(TimeSpan.FromSeconds(100), readings[^1].At - readings[0].At);
    }

    [Fact]
    public void Fit_ReadsCompressedTimes_BigEndian_AndDeveloperFields()
    {
        // Local 0, big-endian "record": time and heart rate. Local 1: heart rate and a two-byte developer field, no time.
        byte[] body =
        [
            0x40, 0, 1, 0, 20, 2, 253, 4, 0x86, 3, 1, 2,
            0x00, 0x40, 0, 0, 0x1E, 100,
            0x61, 0, 0, 20, 0, 1, 3, 1, 2, 1, 0, 2, 0,
            0xA0 | 0x1F, 101, 9, 9,   // same 32 seconds, one second later
            0xA0 | 0x01, 102, 9, 9,   // rolled over: two seconds later
            0xA0 | 0x02, 0xFF, 9, 9,  // no reading
        ];
        byte[] header = [12, 0x10, 0, 0, (byte)body.Length, 0, 0, 0, (byte)'.', (byte)'F', (byte)'I', (byte)'T'];

        var readings = FitHeartRate.Read([.. header, .. body, 0, 0]);

        Assert.Equal([100, 101, 102], readings.Select(static reading => reading.Bpm));
        Assert.Equal([0, 1, 3], readings.Select(reading => (int)(reading.At - readings[0].At).TotalSeconds));
    }

    [Fact]
    public void Fit_ADamagedFileBringsWhatCanBeRead()
    {
        var file = Convert.FromBase64String(FitFile);

        Assert.Empty(FitHeartRate.Read([]));
        Assert.Empty(FitHeartRate.Read([(byte)'P', (byte)'K', 3, 4, 0, 0]));
        for (var length = 1; length < file.Length; length++)
        {
            Assert.True(FitHeartRate.Read(file[..length]).Count <= 6);
        }
    }

    // ----- The key -----

    [Fact]
    public async Task TheKey_IsEncrypted_AndOnlyOpensForItsAccountAndServer()
    {
        var app = new TestApp();
        var (user, other) = (Guid.NewGuid(), Guid.NewGuid());
        var vault = new GarminKeyVault(app.Secrets, TestSupport.Options());

        var cipher = await vault.ProtectAsync(user, Key);

        Assert.DoesNotContain("good", System.Text.Encoding.Latin1.GetString(Convert.FromBase64String(cipher)), StringComparison.Ordinal);
        Assert.NotEqual(cipher, await vault.ProtectAsync(user, Key));
        Assert.Equal(Key, await vault.OpenAsync(user, cipher));
        Assert.Null(await vault.OpenAsync(other, cipher));
        Assert.Null(await new GarminKeyVault(app.Secrets, TestSupport.Options(configure: static options => options.ApiKey = "another")).OpenAsync(user, cipher));
        Assert.Null(await vault.OpenAsync(user, "not base64"));
    }

    [Theory]
    [InlineData("refused-garmin-key-00000", "didn't accept")]
    [InlineData("short", "doesn't look like")]
    [InlineData("chave-com-ç-0000000000", "doesn't look like")]
    [InlineData(null, "doesn't look like")]
    public async Task Connect_DoesNotSaveAKeyThatDoesNotWork(string? key, string message)
    {
        var kit = await Kit.CreateAsync();

        var response = await kit.Service.ConnectAsync(new GarminConnectRequest { UserId = kit.User, Key = key }, default);

        Assert.False(response.IsSuccess);
        Assert.Contains(message, response.Problems!.Errors.Single().Message, StringComparison.Ordinal);
        Assert.Null(await kit.App.Garmin.GetAsync(kit.Id));
    }

    [Fact]
    public async Task Connect_SaysSoWhenGarminIsDown()
    {
        var kit = await Kit.CreateAsync();
        kit.Garmin.Busy = true;

        var response = await kit.Service.ConnectAsync(new GarminConnectRequest { UserId = kit.User, Key = Key }, default);

        Assert.Contains("isn't answering", response.Problems!.Errors.Single().Message, StringComparison.Ordinal);
        Assert.Null(await kit.App.Garmin.GetAsync(kit.Id));
    }

    // ----- The sync -----

    [Fact]
    public async Task Sync_BringsNinetyDays_AndTheScoresUseThem()
    {
        var kit = await Kit.CreateAsync();
        var connected = await kit.ConnectAsync($" {Key[..10]}\n{Key[10..]} ");
        Assert.Equal(("7Qx2", new DateOnly(2027, 10, 16), 2), (connected.KeyHint, connected.ExpiresOn, connected.HistoryDone));

        await kit.Worker.ReadAsync(kit.Id, true, default);
        await kit.App.Rebuilder.RebuildAsync(kit.Id, false);

        var state = (await kit.Service.GetAsync(kit.User)).Result!;
        Assert.Equal((90, 90, false), (state.HistoryDone, state.HistoryDays, state.KeyRefused));
        Assert.NotNull(state.LastSyncAt);
        Assert.Equal(90, kit.App.Store.Sleeps[kit.Id].Count);
        Assert.Equal(new DateTime(2026, 7, 19), kit.App.Store.Sleeps[kit.Id].Keys.First());

        var day = (await kit.App.DayService.GetAsync(kit.User, null)).Result!;
        Assert.NotNull(day.Recovery.Score);
        Assert.NotNull(day.Strain.Score);
        Assert.True(day.Sleep.HasNight);
        Assert.NotNull(day.LastSyncAt);
        Assert.Null(day.KeyNote);
        Assert.Contains(await kit.App.Health.MetricsListAsync(kit.Id, TestSupport.Today, TestSupport.Today), static row => row.Metric == (int)HealthMetric.SleepRestless);
    }

    [Fact]
    public async Task Sync_TakesTheWorkoutsHeartRateFromItsFile_Once()
    {
        var kit = await Kit.CreateAsync();
        kit.Garmin.File = Convert.FromBase64String(FitFile);
        await kit.ConnectAsync();

        await kit.Worker.ReadAsync(kit.Id, true, default);
        await kit.Worker.ReadAsync(kit.Id, true, default);

        Assert.Equal(1, kit.Garmin.Count("/files/"));
        var minutes = await kit.App.Health.HeartRatesListAsync(kit.Id, new DateTime(2026, 10, 14, 18, 0, 0), new DateTime(2026, 10, 14, 18, 2, 0));
        Assert.Equal([124, 136], minutes.Select(static minute => (int)minute.Bpm));   // means of 120, 124, 128 and of 132, 136, 140
    }

    [Fact]
    public async Task Sync_CostsOneRequestWhenTheWatchHasNotSynced()
    {
        var kit = await Kit.CreateAsync();
        await kit.ConnectAsync();
        await kit.Worker.ReadAsync(kit.Id, true, default);
        kit.App.Time.Value += TimeSpan.FromMinutes(31);
        await kit.Worker.RunDueAsync(default);   // Garmin may still be working out the last sync: read once more
        kit.Garmin.Requests.Clear();

        Assert.Equal(0, await kit.Worker.RunDueAsync(default));
        kit.App.Time.Value += TimeSpan.FromMinutes(31);
        Assert.Equal(1, await kit.Worker.RunDueAsync(default));

        Assert.Equal("/usersummary-service/usersummary/daily?calendarDate=2026-10-16", Assert.Single(kit.Garmin.Requests));
    }

    [Fact]
    public async Task Sync_WaitsAsLongAsGarminAsks_AndCarriesOnWhereItStopped()
    {
        var kit = await Kit.CreateAsync();
        await kit.ConnectAsync();
        kit.Garmin.BusyAfter = 40;
        await kit.Worker.ReadAsync(kit.Id, true, default);
        var stopped = (await kit.Service.GetAsync(kit.User)).Result!.HistoryDone;
        Assert.InRange(stopped, 3, 89);

        kit.Garmin.BusyAfter = null;
        kit.Garmin.Requests.Clear();
        kit.App.Time.Value += TimeSpan.FromMinutes(5);
        Assert.Equal(0, await kit.Worker.RunDueAsync(default));
        await kit.Worker.ReadAsync(kit.Id, true, default);   // "Sync now" doesn't jump the queue either
        Assert.Empty(kit.Garmin.Requests);

        kit.App.Time.Value += TimeSpan.FromMinutes(6);   // Retry-After was 10 minutes
        await kit.Worker.RunDueAsync(default);
        Assert.Equal(90, (await kit.Service.GetAsync(kit.User)).Result!.HistoryDone);
    }

    [Fact]
    public async Task Sync_GetsANewTokenWhenTheOldOneStopsWorking()
    {
        var kit = await Kit.CreateAsync();
        await kit.ConnectAsync();
        await kit.Worker.ReadAsync(kit.Id, true, default);
        var before = kit.Garmin.Tokens;
        kit.Garmin.Expire();

        await kit.Worker.ReadAsync(kit.Id, true, default);

        Assert.Equal(before + 1, kit.Garmin.Tokens);
        Assert.False((await kit.Service.GetAsync(kit.User)).Result!.KeyRefused);
    }

    [Fact]
    public async Task ARefusedKey_StopsTheSync_KeepsTheDays_AndANewKeyCarriesOn()
    {
        var kit = await Kit.CreateAsync();
        await kit.ConnectAsync();
        await kit.Worker.ReadAsync(kit.Id, true, default);
        kit.Garmin.Expire();
        kit.Garmin.Refuse = true;
        await kit.Worker.ReadAsync(kit.Id, true, default);

        Assert.True((await kit.Service.GetAsync(kit.User)).Result!.KeyRefused);
        Assert.Equal("Your Garmin key stopped working", (await kit.App.DayService.GetAsync(kit.User, null)).Result!.KeyNote);
        Assert.False((await kit.Service.SyncAsync(kit.User)).IsSuccess);
        Assert.Equal(90, kit.App.Store.Sleeps[kit.Id].Count);
        kit.App.Time.Value += TimeSpan.FromHours(3);
        Assert.Equal(0, await kit.Worker.RunDueAsync(default));

        kit.Garmin.Refuse = false;
        var state = await kit.ConnectAsync("good-garmin-key-000000abcd");
        Assert.Equal(("abcd", false, 90), (state.KeyHint, state.KeyRefused, state.HistoryDone));
        Assert.Equal(1, await kit.Worker.RunDueAsync(default));
    }

    [Fact]
    public async Task Disconnect_ForgetsTheKey_AndKeepsTheDays()
    {
        var kit = await Kit.CreateAsync();
        await kit.ConnectAsync();
        await kit.Worker.ReadAsync(kit.Id, true, default);

        await kit.Service.DisconnectAsync(kit.User);

        Assert.False((await kit.Service.GetAsync(kit.User)).Result!.Connected);
        Assert.Empty(kit.App.Store.Garmin);
        Assert.Equal(90, kit.App.Store.Sleeps[kit.Id].Count);
    }

    [Fact]
    public async Task NeitherTheKeyNorTheToken_ReachesTheLog()
    {
        var kit = await Kit.CreateAsync();
        await kit.ConnectAsync();
        await kit.Worker.ReadAsync(kit.Id, true, default);
        kit.Garmin.Expire();
        kit.Garmin.Refuse = true;
        await kit.Worker.ReadAsync(kit.Id, true, default);

        Assert.NotEmpty(kit.Log.Lines);
        Assert.DoesNotContain(kit.Log.Lines, static line => line.Contains("garmin-key-0", StringComparison.Ordinal) || line.Contains("token-", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(8, null)]
    [InlineData(7, "Your Garmin key ends in 7 days")]
    [InlineData(1, "Your Garmin key ends tomorrow")]
    [InlineData(0, "Your Garmin key ends today")]
    [InlineData(-3, null)]
    public void TheNote_StartsAWeekBefore(int days, string? note) =>
        Assert.Equal(note, GarminKeyNote.For(new GarminConnectionRow { ExpiresOn = TestSupport.Today.AddDays(days).ToDateTime(TimeOnly.MinValue) }, TestSupport.Today));

    // ----- HRV measured in two ways -----

    [Fact]
    public async Task AfterAChangeOfWatch_HrvIsOnlyComparedWithTheNewOne()
    {
        var app = new TestApp();
        var user = Guid.Parse(await app.CreateUserAsync());
        var rows = Enumerable.Range(0, 20).SelectMany(back =>
        {
            var day = TestSupport.Today.AddDays(-back).ToDateTime(TimeOnly.MinValue);
            var garmin = back < 8;
            var hrv = new DailyMetricRow { DayDate = day, Metric = (int)HealthMetric.Hrv, Value = garmin ? 80 : 40 };
            return garmin ? new[] { hrv, new DailyMetricRow { DayDate = day, Metric = (int)HealthMetric.HrvMethod, Value = 1 } } : [hrv];
        }).ToList();
        await app.Health.MetricsSaveAsync(user, rows);

        var scores = await app.Scores.ScoresAsync(user, Kardia.WebApi.Features.Profiles.Services.ProfileFacts.From(null, TestSupport.Today), TestSupport.Today.AddDays(-10), TestSupport.Today);

        Assert.InRange(scores[^1].HrvBaseline.Mean, 70, 80.5);
        Assert.Equal(7, scores[^1].HrvBaseline.Count);
        Assert.InRange(scores[0].HrvBaseline.Mean, 39.5, 45);
    }

    private const string FitFile = "DCDmUm4AAAAuRklUQAAAAAAFAAEAAQKEAgKEAwSMBASGAAT/AAAAAQAAABBpMkVAAAAUAAP9BIYDAQIFBIYAEGkyRXgAAAAAACRpMkV8iBMAAAA4aTJFgBAnAAAATGkyRYSYOgAAAGBpMkWIIE4AAAB0aTJFjKhhAAA3qQ==";

    private static JsonElement Json(string text)
    {
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    private static decimal Value(IEnumerable<DailyMetricRow> rows, HealthMetric metric) => rows.Single(row => row.Metric == (int)metric).Value;

    /// <summary>The Garmin services on a test app, with one account.</summary>
    private sealed class Kit
    {
        private Kit(string user)
        {
            User = user;
            Id = Guid.Parse(user);
        }

        public string User { get; }

        public Guid Id { get; }

        public TestApp App { get; private init; } = null!;

        public FakeGarmin Garmin { get; } = new();

        public Recorder Log { get; } = new();

        public GarminWorker Worker { get; private set; } = null!;

        public GarminService Service { get; private set; } = null!;

        public static async Task<Kit> CreateAsync()
        {
            var app = new TestApp();
            var kit = new Kit(await app.CreateUserAsync()) { App = app };
            var vault = new GarminKeyVault(app.Secrets, TestSupport.Options());
            var sync = new GarminSync(app.Garmin, kit.Garmin, vault, app.SyncService, app.Rebuilder, app.Clock, app.Time, kit.Log.For<GarminSync>()) { Pause = TimeSpan.Zero };
            kit.Worker = new GarminWorker(app.Garmin, sync, app.Time, kit.Log.For<GarminWorker>());
            kit.Service = new GarminService(app.Garmin, app.Users, kit.Garmin, vault, sync, new NoQueue(), new GlobalizationHelper(), app.Clock);
            return kit;
        }

        public async Task<GarminDTO> ConnectAsync(string key = Key)
        {
            var response = await Service.ConnectAsync(new GarminConnectRequest { UserId = User, Key = key, LastsDays = 365 }, default);
            Assert.True(response.IsSuccess);
            return response.Result!;
        }
    }

    private sealed class NoQueue : IGarminQueue
    {
        public void Queue(Guid userId)
        {
        }

        public bool Working(Guid userId) => false;
    }

    /// <summary>Garmin with invented days: a night, a heart rate every two minutes, and one workout.</summary>
    private sealed class FakeGarmin : IGarminClient
    {
        public List<string> Requests { get; } = [];

        public int Tokens { get; private set; }

        public bool Refuse { get; set; }

        public bool Busy { get; set; }

        public int? BusyAfter { get; set; }

        public byte[]? File { get; set; }

        private bool Expired { get; set; }

        public void Expire() => Expired = true;

        public int Count(string part) => Requests.Count(request => request.Contains(part, StringComparison.Ordinal));

        public Task<string> TokenAsync(string key, CancellationToken cancellationToken)
        {
            if (Busy)
            {
                throw new GarminBusyException("Garmin answered 503.");
            }

            if (Refuse || !key.StartsWith("good-", StringComparison.Ordinal))
            {
                throw new GarminKeyRefusedException();
            }

            Expired = false;
            return Task.FromResult($"token-{++Tokens}");
        }

        public Task<byte[]?> FileAsync(string token, long activityId, CancellationToken cancellationToken)
        {
            Check($"/files/{activityId}");
            return Task.FromResult(File);
        }

        public Task<JsonElement?> GetAsync(string token, string path, CancellationToken cancellationToken)
        {
            Check(path);
            var query = path.Contains('?', StringComparison.Ordinal) ? path[(path.IndexOf('?', StringComparison.Ordinal) + 1)..].Split('&').Select(static part => part.Split('=')).ToDictionary(static part => part[0], static part => part[1]) : [];
            var days = query.TryGetValue("startDate", out var from) ? Days(from, query["endDate"]) : path.Contains("/hrv/daily/", StringComparison.Ordinal) ? Days(path.Split('/')[^2], path.Split('/')[^1]) : [];
            object? answer = path.Split('?')[0] switch
            {
                "/usersummary-service/usersummary/daily" => new { lastSyncTimestampGMT = "2026-10-16T17:30:00.0" },
                "/usersummary-service/v2/dailysummaries" => new { data = days.Select(static day => new { calendarDate = Iso(day), movement = new { steps = new { value = 8000 } } }) },
                "/sleep-service/sleep/dailySleepSummariesByDate" => days.Select(static day => new
                {
                    calendarDate = Iso(day),
                    sleepStartTimestampGMT = $"{Iso(day.AddDays(-1))}T22:{day.Day % 30:00}:00.0",
                    sleepEndTimestampGMT = $"{Iso(day)}T06:00:00.0",
                    deepSleepSeconds = 4800, remSleepSeconds = 5400, lightSleepSeconds = 14400, awakeSleepSeconds = 900, sleepTimeSeconds = 24600, averageRespirationValue = 14.5,
                }),
                "/activitylist-service/activities/search/activities" => days.Contains(new DateOnly(2026, 10, 14)) || days.Contains(new DateOnly(2026, 10, 15))
                    ? days.Where(static day => day == new DateOnly(2026, 10, 14)).Select(static _ => new { activityId = 7, activityType = new { typeKey = "running" }, startTimeGMT = "2026-10-14 17:00:00", duration = 120 })
                    : Array.Empty<object>(),
                "/wellness-service/wellness/dailyHeartRate" => HeartRate(DateOnly.Parse(query["date"], System.Globalization.CultureInfo.InvariantCulture)),
                _ when path.Contains("/hrv/daily/", StringComparison.Ordinal) => new { hrvSummaries = days.Select(static day => new { calendarDate = Iso(day), lastNightAvg = 55 + day.Day % 9 }) },
                _ => null,
            };
            return Task.FromResult<JsonElement?>(answer is null ? null : JsonSerializer.SerializeToElement(answer));
        }

        private static object HeartRate(DateOnly day)
        {
            var start = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).ToUnixTimeMilliseconds();
            var until = day == TestSupport.Today ? 17 * 30 : 720;
            return new
            {
                restingHeartRate = 50 + (day.Day % 4),
                heartRateValues = Enumerable.Range(0, until).Select(i => new long?[] { start + (i * 120_000L), i < 180 ? 50 + (i % 5) : 78 + (i % 30) }),
            };
        }

        private static List<DateOnly> Days(string from, string to)
        {
            var first = DateOnly.Parse(from, System.Globalization.CultureInfo.InvariantCulture);
            return [.. Enumerable.Range(0, DateOnly.Parse(to, System.Globalization.CultureInfo.InvariantCulture).DayNumber - first.DayNumber + 1).Select(first.AddDays)];
        }

        private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        private void Check(string path)
        {
            if (Expired)
            {
                throw new GarminTokenException();
            }

            Requests.Add(path);
            if (Requests.Count > BusyAfter)
            {
                throw new GarminBusyException("Garmin answered 429.", TimeSpan.FromMinutes(10));
            }
        }
    }

    /// <summary>Keeps every line logged.</summary>
    private sealed class Recorder
    {
        public List<string> Lines { get; } = [];

        public ILogger<T> For<T>() => new Logger<T>(Lines);

        private sealed class Logger<T>(List<string> lines) : ILogger<T>
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => NullScope;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                lines.Add(formatter(state, exception) + exception);

            private static IDisposable? NullScope => NullLogger.Instance.BeginScope(string.Empty);
        }
    }
}
