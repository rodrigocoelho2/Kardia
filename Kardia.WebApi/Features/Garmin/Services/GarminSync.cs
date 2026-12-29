using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using Kardia.Library.Enums;
using Kardia.WebApi.Extensions.Time;
using Kardia.WebApi.Features.Days.Services;
using Kardia.WebApi.Features.Garmin.Models.Entities;
using Kardia.WebApi.Features.Garmin.Repositories;
using Kardia.WebApi.Features.Syncs.Models.Entities;
using Kardia.WebApi.Features.Syncs.Services;

namespace Kardia.WebApi.Features.Garmin.Services;

/// <summary>
/// Reads one account's Garmin: the newest days first, then the history, ten days at a time going back, saving after each
/// so a stop half way loses nothing. Garmin doesn't publish how many requests it allows, so requests go one at a time with a
/// short pause between them, and a watch that hasn't synced since the last read costs one request.
/// </summary>
/// <param name="garminRepository">Garmin connections.</param>
/// <param name="garminClient">Garmin.</param>
/// <param name="vault">Opens the key.</param>
/// <param name="syncService">Saves the days.</param>
/// <param name="scoreRebuilder">Works out the days again once the history is in.</param>
/// <param name="clock">The app's clock.</param>
/// <param name="timeProvider">The time.</param>
/// <param name="logger">Logger (never logs a key or a token).</param>
internal sealed class GarminSync(
    IGarminRepository garminRepository,
    IGarminClient garminClient,
    GarminKeyVault vault,
    ISyncService syncService,
    IScoreRebuilder scoreRebuilder,
    IAppClock clock,
    TimeProvider timeProvider,
    ILogger<GarminSync> logger)
{
    /// <summary>The days of history brought in when connecting.</summary>
    public const int HistoryDays = 90;

    private const int ChunkDays = 10;
    private const int CatchUpDays = 28;
    private const int ActivityPage = 99;

    /// <summary>A token lasts 24 hours; a new one is asked for a little before.</summary>
    private static readonly TimeSpan TokenFor = TimeSpan.FromHours(20);

    /// <summary>Garmin works things out for a while after the watch syncs: until then the days are read again.</summary>
    private static readonly TimeSpan Settle = TimeSpan.FromMinutes(20);

    private readonly ConcurrentDictionary<Guid, (string Cipher, string Token, DateTimeOffset At)> _tokens = new();
    private readonly ConcurrentDictionary<(Guid UserId, long Activity), bool> _filesRead = new();

    /// <summary>Gets the pause between two requests (none in tests).</summary>
    internal TimeSpan Pause { get; init; } = TimeSpan.FromMilliseconds(350);

    /// <summary>The first day of an account's history.</summary>
    /// <param name="row">The connection.</param>
    /// <returns>The day.</returns>
    public static DateTime HistoryFirst(GarminConnectionRow row) => row.ConnectedOn.Date.AddDays(1 - HistoryDays);

    /// <summary>Forgets what's kept in memory about an account (its token).</summary>
    /// <param name="userId">The account.</param>
    public void Forget(Guid userId)
    {
        _tokens.TryRemove(userId, out _);
        foreach (var read in _filesRead.Keys.Where(read => read.UserId == userId))
        {
            _filesRead.TryRemove(read, out _);
        }
    }

    /// <summary>Reads what's new, then the history that's still missing.</summary>
    /// <param name="userId">The account.</param>
    /// <param name="force">Read the newest days even when the watch hasn't synced since the last time.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>A task.</returns>
    /// <exception cref="GarminBusyException">Garmin can't answer now: try later. What was read is saved.</exception>
    public async Task RunAsync(Guid userId, bool force, CancellationToken cancellationToken)
    {
        if (await garminRepository.GetAsync(userId) is not { KeyRefused: false } row)
        {
            return;
        }

        if (await vault.OpenAsync(userId, row.KeyCipher) is not { } key)
        {
            logger.LogWarning("The Garmin key of {UserId} can't be opened (did KARDIA_API_KEY change?). A new one is needed.", userId);
            await RefusedAsync(row);
            return;
        }

        try
        {
            await RecentAsync(row, key, force, cancellationToken);
            while (row.HistoryNext is { } next && await StillAsync(row))
            {
                var first = HistoryFirst(row);
                var from = next.AddDays(1 - ChunkDays) < first ? first : next.AddDays(1 - ChunkDays);
                await ReadAsync(row, key, DateOnly.FromDateTime(from), DateOnly.FromDateTime(next), cancellationToken);
                row.HistoryNext = from <= first ? null : from.AddDays(-1);
                await garminRepository.MarkAsync(row);
                if (row.HistoryNext is null)
                {
                    // The history came in going back, so each day was worked out without the ones before it: again, in order.
                    scoreRebuilder.Queue(userId);
                }
            }
        }
        catch (GarminKeyRefusedException)
        {
            logger.LogInformation("Garmin refused the key of {UserId}.", userId);
            await RefusedAsync(row);
        }
    }

    private async Task RecentAsync(GarminConnectionRow row, string key, bool force, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var summary = await GetAsync(row, key, $"/usersummary-service/usersummary/daily?calendarDate={Iso(today)}", cancellationToken);
        JsonElement stamp = default;
        var watchSync = summary is { ValueKind: JsonValueKind.Object } day && day.TryGetProperty("lastSyncTimestampGMT", out stamp) && stamp.ValueKind is JsonValueKind.String or JsonValueKind.Number
            ? stamp.ToString() : string.Empty;
        watchSync = watchSync.Length > 40 ? watchSync[..40] : watchSync;
        var settled = watchSync.Length > 0 && watchSync == row.WatchSync && row.LastSyncAt is { } last
            && GarminReader.Local(stamp, TimeZoneInfo.Utc) is { } synced && last - synced > Settle;
        if (force || !settled)
        {
            // Yesterday again (a day is only complete after midnight), or everything since the last read.
            var since = DateOnly.FromDateTime(row.LastSyncAt is { } read ? clock.ToLocal(new DateTimeOffset(DateTime.SpecifyKind(read, DateTimeKind.Utc))) : row.ConnectedOn).AddDays(-1);
            var from = since > today.AddDays(-1) ? today.AddDays(-1) : since;
            if (from < today.AddDays(1 - CatchUpDays))
            {
                // A long gap (a key that ended months ago) is brought in like the history.
                from = today.AddDays(1 - CatchUpDays);
                row.HistoryNext = from.AddDays(-1).ToDateTime(TimeOnly.MinValue);
            }

            row.LastSummary = await ReadAsync(row, key, from, today, cancellationToken);
        }

        row.WatchSync = watchSync;
        row.LastSyncAt = now;
        await garminRepository.MarkAsync(row);
    }

    /// <summary>Whether the connection is still the one being read (not disconnected, no new key meanwhile).</summary>
    private async Task<bool> StillAsync(GarminConnectionRow row) => await garminRepository.GetAsync(row.UserUniqueID) is { } now && now.KeyCipher == row.KeyCipher;

    private async Task RefusedAsync(GarminConnectionRow row)
    {
        _tokens.TryRemove(row.UserUniqueID, out _);
        row.KeyRefused = true;
        await garminRepository.MarkAsync(row);
    }

    /// <summary>Reads a range of days and saves it.</summary>
    /// <returns>What it brought, in words.</returns>
    private async Task<string> ReadAsync(GarminConnectionRow row, string key, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var range = $"startDate={Iso(from)}&endDate={Iso(to)}";
        var metrics = GarminReader.Totals(await GetAsync(row, key, $"/usersummary-service/v2/dailysummaries?{range}", cancellationToken));
        var (nights, breathing) = GarminReader.Sleep(await GetAsync(row, key, $"/sleep-service/sleep/dailySleepSummariesByDate?{range}", cancellationToken), clock.Zone);
        metrics.AddRange(breathing);
        metrics.AddRange(GarminReader.Hrv(await GetAsync(row, key, $"/hrv-service/hrv/daily/{Iso(from)}/{Iso(to)}", cancellationToken)));

        var workouts = new List<GarminWorkout>();
        for (var start = 0; start < 10 * ActivityPage; start += ActivityPage)
        {
            var page = await GetAsync(row, key, $"/activitylist-service/activities/search/activities?start={start}&limit={ActivityPage}&{range}", cancellationToken);
            workouts.AddRange(GarminReader.Workouts(page, clock.Zone));
            if (page is not { ValueKind: JsonValueKind.Array } list || list.GetArrayLength() < ActivityPage)
            {
                break;
            }
        }

        // The latest VO2 max of each day.
        metrics.AddRange(workouts.Where(static workout => workout.Vo2Max is not null)
            .GroupBy(static workout => workout.Row.StartedAt.Date)
            .Select(static day => new DailyMetricRow { DayDate = day.Key, Metric = (int)HealthMetric.Vo2Max, Value = Math.Round((decimal)day.MaxBy(static workout => workout.Row.StartedAt)!.Vo2Max!.Value, 2) }));

        var minutes = new Dictionary<DateTime, HeartRateRow>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            var (day, resting) = GarminReader.HeartRate(await GetAsync(row, key, $"/wellness-service/wellness/dailyHeartRate?date={Iso(date)}", cancellationToken), date, clock.Zone);
            metrics.AddRange(resting);
            day.ForEach(minute => minutes[minute.MinuteAt] = minute);
        }

        // During workouts the watch's own file has every second: it takes the place of the reading every two minutes.
        var read = new List<long>();
        foreach (var workout in workouts.Where(workout => !_filesRead.ContainsKey((row.UserUniqueID, workout.Id))))
        {
            var file = await CallAsync(row, key, token => garminClient.FileAsync(token, workout.Id, cancellationToken), cancellationToken);
            var seconds = file is null ? [] : FitHeartRate.Read(file).Select(reading => (clock.ToLocal(new DateTimeOffset(reading.At)), reading.Bpm))
                .Where(reading => reading.Item1 >= workout.Row.StartedAt.AddMinutes(-10) && reading.Item1 <= workout.Row.EndedAt.AddMinutes(10));
            GarminReader.Minutes(seconds).ForEach(minute => minutes[minute.MinuteAt] = minute);
            read.Add(workout.Id);
        }

        if (!await StillAsync(row))
        {
            return row.LastSummary;
        }

        var result = await syncService.ImportAsync(row.UserUniqueID, new HealthPayloadData(
            Latest(metrics),
            [.. minutes.Values.OrderBy(static minute => minute.MinuteAt)],
            [.. nights.GroupBy(static night => night.NightDate).Select(static night => night.Last())],
            [.. workouts.Select(static workout => workout.Row).GroupBy(static workout => workout.StartedAt).Select(static workout => workout.Last())],
            null));
        read.ForEach(id => _filesRead[(row.UserUniqueID, id)] = true);
        logger.LogInformation("Garmin for {UserId}, {From} to {To}: {Summary}", row.UserUniqueID, from, to, result.Summary);
        return result.Summary;
    }

    /// <summary>One value per day and metric (the last one read).</summary>
    private static List<DailyMetricRow> Latest(List<DailyMetricRow> rows) =>
        [.. rows.GroupBy(static row => (row.DayDate, row.Metric)).Select(static group => group.Last())];

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private Task<JsonElement?> GetAsync(GarminConnectionRow row, string key, string path, CancellationToken cancellationToken) =>
        CallAsync(row, key, token => garminClient.GetAsync(token, path, cancellationToken), cancellationToken);

    /// <summary>Makes a request with the account's token, asking for a new one when Garmin stops taking it.</summary>
    private async Task<T> CallAsync<T>(GarminConnectionRow row, string key, Func<string, Task<T>> call, CancellationToken cancellationToken)
    {
        await Task.Delay(Pause, cancellationToken);
        try
        {
            return await call(await TokenAsync(row, key, cancellationToken));
        }
        catch (GarminTokenException)
        {
            _tokens.TryRemove(row.UserUniqueID, out _);
        }

        try
        {
            return await call(await TokenAsync(row, key, cancellationToken));
        }
        catch (GarminTokenException)
        {
            throw new GarminBusyException("Garmin doesn't take a new token.");
        }
    }

    private async Task<string> TokenAsync(GarminConnectionRow row, string key, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        if (_tokens.TryGetValue(row.UserUniqueID, out var known) && known.Cipher == row.KeyCipher && now - known.At < TokenFor)
        {
            return known.Token;
        }

        var token = await garminClient.TokenAsync(key, cancellationToken);
        _tokens[row.UserUniqueID] = (row.KeyCipher, token, now);
        return token;
    }
}
