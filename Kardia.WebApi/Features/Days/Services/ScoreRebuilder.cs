using System.Threading.Channels;
using Kardia.WebApi.Features.Days.Services.Scoring;
using Kardia.WebApi.Features.Syncs.Repositories;
using Kardia.WebApi.Features.Syncs.Services;
using Kardia.WebApi.Features.Users.Repositories;

namespace Kardia.WebApi.Features.Days.Services;

/// <summary>
/// Works out the stored numbers (day loads, zones, nights) of an account's whole history again, in the background.
/// </summary>
internal interface IScoreRebuilder
{
    /// <summary>Asks for an account's history to be worked out again (its maximum heart rate, age or sex changed).</summary>
    /// <param name="userId">The account.</param>
    void Queue(Guid userId);
}

/// <summary>
/// <see cref="IScoreRebuilder"/>: when Kardia starts, days worked out with older formulas
/// (<see cref="DayLoadService.Method"/>) are done again; after that it waits for <see cref="Queue"/>. A month at a time,
/// oldest first, so it can stop half way and carry on at the next start.
/// </summary>
/// <param name="healthDataRepository">Health data.</param>
/// <param name="userRepository">Accounts.</param>
/// <param name="dayLoadService">Works out the days.</param>
/// <param name="logger">Logger.</param>
internal sealed class ScoreRebuilder(
    IHealthDataRepository healthDataRepository,
    IUserRepository userRepository,
    IDayLoadService dayLoadService,
    ILogger<ScoreRebuilder> logger) : BackgroundService, IScoreRebuilder
{
    private const int BatchDays = 30;

    private static readonly DateOnly FirstDay = new(2000, 1, 1);
    private static readonly DateOnly LastDay = new(2100, 1, 1);

    private readonly Channel<Guid> _queue = Channel.CreateUnbounded<Guid>();

    /// <inheritdoc />
    public void Queue(Guid userId) => _queue.Writer.TryWrite(userId);

    /// <summary>Works out an account's days again.</summary>
    /// <param name="userId">The account.</param>
    /// <param name="onlyOld">Only from the first day worked out with older formulas on.</param>
    /// <param name="stoppingToken">Stops between two months.</param>
    /// <returns>The days done.</returns>
    public async Task<int> RebuildAsync(Guid userId, bool onlyOld, CancellationToken stoppingToken = default)
    {
        var loads = await healthDataRepository.LoadsListAsync(userId, FirstDay, LastDay);
        var days = loads.OrderBy(static load => load.DayDate)
            .SkipWhile(load => onlyOld && load.Method >= DayLoadService.Method)
            .Select(static load => DateOnly.FromDateTime(load.DayDate))
            .ToList();
        foreach (var batch in days.Chunk(BatchDays))
        {
            stoppingToken.ThrowIfCancellationRequested();
            await VitalsAsync(userId, batch[0], batch[^1]);
            await dayLoadService.RecomputeAsync(userId, batch);
        }

        return days.Count;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        try
        {
            foreach (var user in await userRepository.ListAsync())
            {
                await SafelyAsync(user.UserUniqueID, true, stoppingToken);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Could not list the accounts to bring their scores up to date.");
        }

        await foreach (var userId in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            await SafelyAsync(userId, false, stoppingToken);
        }
    }

    private async Task SafelyAsync(Guid userId, bool onlyOld, CancellationToken stoppingToken)
    {
        try
        {
            var days = await RebuildAsync(userId, onlyOld, stoppingToken);
            if (days > 0 && logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Worked out {Days} days of {UserId} again.", days, userId);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Working out the days of {UserId} again failed.", userId);
        }
    }

    /// <summary>
    /// Nights that had a nap joined to them took the afternoon's HRV and breathing too: those are read again from the night
    /// alone.
    /// </summary>
    private async Task VitalsAsync(Guid userId, DateOnly from, DateOnly to)
    {
        var joined = (await healthDataRepository.SleepsListAsync(userId, from, to))
            .Select(static night => (Saved: night, Main: SleepScore.MainStretch(night)))
            .Where(static pair => !ReferenceEquals(pair.Saved, pair.Main))
            .Select(static pair => pair.Main)
            .ToList();
        foreach (var night in joined)
        {
            var samples = await healthDataRepository.SamplesListAsync(userId, night.BedStart.AddHours(-2), night.BedEnd.AddHours(1));
            await healthDataRepository.MetricsSaveAsync(userId, NightlyVitals.Compute([DateOnly.FromDateTime(night.NightDate)], [night], samples));
        }
    }
}
