using Kardia.WebApi.Extensions.Data;
using Kardia.WebApi.Features.Garmin.Models.Entities;

namespace Kardia.WebApi.Features.Garmin.Repositories;

/// <summary>The Garmin connections (dbo.GarminConnection).</summary>
internal interface IGarminRepository
{
    /// <summary>Gets an account's connection.</summary>
    /// <param name="userId">The account.</param>
    /// <returns>The connection, or null.</returns>
    Task<GarminConnectionRow?> GetAsync(Guid userId);

    /// <summary>Lists every connection.</summary>
    /// <returns>The connections.</returns>
    Task<List<GarminConnectionRow>> ListAsync();

    /// <summary>Saves a new connection, or the new key of one that exists (its history and last sync stay).</summary>
    /// <param name="row">The connection.</param>
    /// <returns>A task.</returns>
    Task SaveAsync(GarminConnectionRow row);

    /// <summary>Records how a read went. Does nothing when the key was replaced meanwhile.</summary>
    /// <param name="row">The connection as read, with its new state.</param>
    /// <returns>A task.</returns>
    Task MarkAsync(GarminConnectionRow row);

    /// <summary>Forgets a connection, key included.</summary>
    /// <param name="userId">The account.</param>
    /// <returns>A task.</returns>
    Task DeleteAsync(Guid userId);
}

/// <summary>Garmin connections in SQL Server.</summary>
/// <param name="connectionFactory">Opens connections.</param>
internal sealed class GarminRepository(ISqlConnectionFactory connectionFactory) : RepositoryBase(connectionFactory), IGarminRepository
{
    /// <inheritdoc />
    public Task<GarminConnectionRow?> GetAsync(Guid userId) => QuerySingleOrDefaultAsync<GarminConnectionRow>("[dbo].[GarminConnectionList]", new { UserUniqueID = (Guid?)userId });

    /// <inheritdoc />
    public Task<List<GarminConnectionRow>> ListAsync() => QueryAsync<GarminConnectionRow>("[dbo].[GarminConnectionList]", new { UserUniqueID = (Guid?)null });

    /// <inheritdoc />
    public Task SaveAsync(GarminConnectionRow row) =>
        ExecuteAsync("[dbo].[GarminConnectionSave]", new { row.UserUniqueID, row.KeyCipher, row.KeyHint, row.ConnectedOn, row.ExpiresOn, row.HistoryNext });

    /// <inheritdoc />
    public Task MarkAsync(GarminConnectionRow row) =>
        ExecuteAsync("[dbo].[GarminConnectionMark]", new { row.UserUniqueID, row.KeyCipher, row.LastSyncAt, row.LastSummary, row.KeyRefused, row.WatchSync, row.HistoryNext });

    /// <inheritdoc />
    public Task DeleteAsync(Guid userId) => ExecuteAsync("[dbo].[GarminConnectionDelete]", new { UserUniqueID = userId });
}

/// <summary>Garmin connections in demo mode.</summary>
/// <param name="store">The in-memory tables.</param>
internal sealed class MemoryGarminRepository(MemoryStore store) : IGarminRepository
{
    /// <inheritdoc />
    public Task<GarminConnectionRow?> GetAsync(Guid userId)
    {
        lock (store.Gate)
        {
            return Task.FromResult(store.Garmin.TryGetValue(userId, out var row) ? Copy(row) : null);
        }
    }

    /// <inheritdoc />
    public Task<List<GarminConnectionRow>> ListAsync()
    {
        lock (store.Gate)
        {
            return Task.FromResult(store.Garmin.Values.Select(Copy).ToList());
        }
    }

    /// <inheritdoc />
    public Task SaveAsync(GarminConnectionRow row)
    {
        lock (store.Gate)
        {
            if (store.Garmin.TryGetValue(row.UserUniqueID, out var known))
            {
                known.KeyCipher = row.KeyCipher;
                known.KeyHint = row.KeyHint;
                known.ExpiresOn = row.ExpiresOn;
                known.KeyRefused = false;
            }
            else
            {
                store.Garmin[row.UserUniqueID] = Copy(row);
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task MarkAsync(GarminConnectionRow row)
    {
        lock (store.Gate)
        {
            if (store.Garmin.TryGetValue(row.UserUniqueID, out var known) && known.KeyCipher == row.KeyCipher)
            {
                store.Garmin[row.UserUniqueID] = Copy(row);
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DeleteAsync(Guid userId)
    {
        lock (store.Gate)
        {
            store.Garmin.Remove(userId);
        }

        return Task.CompletedTask;
    }

    private static GarminConnectionRow Copy(GarminConnectionRow row) => new()
    {
        UserUniqueID = row.UserUniqueID,
        KeyCipher = row.KeyCipher,
        KeyHint = row.KeyHint,
        ConnectedOn = row.ConnectedOn,
        ExpiresOn = row.ExpiresOn,
        LastSyncAt = row.LastSyncAt,
        LastSummary = row.LastSummary,
        KeyRefused = row.KeyRefused,
        WatchSync = row.WatchSync,
        HistoryNext = row.HistoryNext,
    };
}
