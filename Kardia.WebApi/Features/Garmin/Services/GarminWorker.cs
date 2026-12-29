using System.Collections.Concurrent;
using System.Threading.Channels;
using Kardia.WebApi.Features.Garmin.Models.Entities;
using Kardia.WebApi.Features.Garmin.Repositories;

namespace Kardia.WebApi.Features.Garmin.Services;

/// <summary>Asks for an account's Garmin to be read now.</summary>
internal interface IGarminQueue
{
    /// <summary>Reads an account's Garmin as soon as possible.</summary>
    /// <param name="userId">The account.</param>
    void Queue(Guid userId);

    /// <summary>Whether an account's Garmin is being read, or waiting its turn.</summary>
    /// <param name="userId">The account.</param>
    /// <returns>True while it is.</returns>
    bool Working(Guid userId);
}

/// <summary>
/// Reads every connected Garmin each half hour, and right away when someone connects or taps "Sync now". One account at a
/// time. When Garmin asks to slow down (or is down) the account waits as long as Garmin says, or longer each time.
/// </summary>
/// <param name="garminRepository">Garmin connections.</param>
/// <param name="garminSync">Reads one account.</param>
/// <param name="timeProvider">The time.</param>
/// <param name="logger">Logger.</param>
internal sealed class GarminWorker(IGarminRepository garminRepository, GarminSync garminSync, TimeProvider timeProvider, ILogger<GarminWorker> logger) : BackgroundService, IGarminQueue
{
    /// <summary>How often each account is read.</summary>
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(30);

    private static readonly TimeSpan LookEvery = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan ShortestWait = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan LongestWait = TimeSpan.FromHours(6);

    private readonly Channel<Guid> _queue = Channel.CreateUnbounded<Guid>();
    private readonly ConcurrentDictionary<Guid, bool> _working = new();
    private readonly ConcurrentDictionary<Guid, (DateTimeOffset Until, int Times)> _waiting = new();

    /// <inheritdoc />
    public void Queue(Guid userId)
    {
        if (_working.TryAdd(userId, true))
        {
            _queue.Writer.TryWrite(userId);
        }
    }

    /// <inheritdoc />
    public bool Working(Guid userId) => _working.ContainsKey(userId);

    /// <summary>Reads the accounts that are due.</summary>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>How many were read.</returns>
    internal async Task<int> RunDueAsync(CancellationToken cancellationToken)
    {
        var due = (await garminRepository.ListAsync()).Where(Due).Select(static row => row.UserUniqueID).ToList();
        var read = 0;
        foreach (var userId in due.Where(userId => _working.TryAdd(userId, true)))
        {
            await ReadAsync(userId, false, cancellationToken);
            read++;
        }

        return read;
    }

    /// <summary>Reads one account, asked for by its owner.</summary>
    /// <param name="userId">The account.</param>
    /// <param name="force">Read the newest days even when the watch hasn't synced.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>A task.</returns>
    internal async Task ReadAsync(Guid userId, bool force, CancellationToken cancellationToken)
    {
        try
        {
            // Garmin's own "wait" holds for "Sync now" too: asking again sooner only makes it longer.
            if (_waiting.TryGetValue(userId, out var wait) && wait.Until > timeProvider.GetUtcNow())
            {
                return;
            }

            await garminSync.RunAsync(userId, force, cancellationToken);
            _waiting.TryRemove(userId, out _);
        }
        catch (GarminBusyException exception)
        {
            var times = _waiting.TryGetValue(userId, out var before) ? before.Times + 1 : 1;
            var wait = exception.RetryAfter ?? TimeSpan.FromMinutes(5 * Math.Pow(2, Math.Min(times - 1, 7)));
            wait = wait < ShortestWait ? ShortestWait : wait > LongestWait ? LongestWait : wait;
            _waiting[userId] = (timeProvider.GetUtcNow() + wait, times);
            logger.LogWarning("Garmin for {UserId}: {Reason} Trying again in {Minutes:0} min.", userId, exception.Message, wait.TotalMinutes);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _waiting[userId] = (timeProvider.GetUtcNow() + Every, 1);
            logger.LogError(exception, "Reading Garmin for {UserId} failed.", userId);
        }
        finally
        {
            _working.TryRemove(userId, out _);
        }
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        while (!stoppingToken.IsCancellationRequested)
        {
            while (_queue.Reader.TryRead(out var userId))
            {
                await ReadAsync(userId, true, stoppingToken);
            }

            try
            {
                await RunDueAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Could not list the Garmin connections.");
            }

            using var look = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            look.CancelAfter(LookEvery);
            try
            {
                await _queue.Reader.WaitToReadAsync(look.Token);
            }
            catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
            {
                // Nobody asked: time to look at the clock again.
            }
        }
    }

    private bool Due(GarminConnectionRow row)
    {
        var now = timeProvider.GetUtcNow();
        return !row.KeyRefused
            && (!_waiting.TryGetValue(row.UserUniqueID, out var wait) || wait.Until <= now)
            && (row.LastSyncAt is null || row.HistoryNext is not null || now.UtcDateTime - row.LastSyncAt >= Every);
    }
}
