using Kardia.Library.Enums;
using Kardia.Library.Services;
using Kardia.WebApi.Extensions.Globalization;
using Kardia.WebApi.Extensions.Time;
using Kardia.WebApi.Features.Garmin.Models.DTOs;
using Kardia.WebApi.Features.Garmin.Models.Entities;
using Kardia.WebApi.Features.Garmin.Repositories;
using Kardia.WebApi.Features.Users.Repositories;

namespace Kardia.WebApi.Features.Garmin.Services;

/// <summary>An account's Garmin connection.</summary>
internal interface IGarminService
{
    /// <summary>Gets the connection.</summary>
    /// <param name="userId">The account.</param>
    /// <returns>The connection (never the key).</returns>
    Task<ServiceApiResponse<GarminDTO>> GetAsync(string userId);

    /// <summary>Connects Garmin, or replaces its key. Garmin is asked about the key first: one it refuses isn't saved.</summary>
    /// <param name="request">The account and key.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>The connection.</returns>
    Task<ServiceApiResponse<GarminDTO>> ConnectAsync(GarminConnectRequest request, CancellationToken cancellationToken);

    /// <summary>Reads Garmin now.</summary>
    /// <param name="userId">The account.</param>
    /// <returns>The connection.</returns>
    Task<ServiceApiResponse<GarminDTO>> SyncAsync(string userId);

    /// <summary>Forgets the key. The days already in stay.</summary>
    /// <param name="userId">The account.</param>
    /// <returns>The connection, empty.</returns>
    Task<ServiceApiResponse<GarminDTO>> DisconnectAsync(string userId);
}

/// <summary><see cref="IGarminService"/>.</summary>
/// <param name="garminRepository">Garmin connections.</param>
/// <param name="userRepository">Accounts.</param>
/// <param name="garminClient">Garmin.</param>
/// <param name="vault">Encrypts the key.</param>
/// <param name="garminSync">Reads Garmin.</param>
/// <param name="queue">Starts a read.</param>
/// <param name="globalizationHelper">Messages.</param>
/// <param name="clock">The app's clock.</param>
internal sealed class GarminService(
    IGarminRepository garminRepository,
    IUserRepository userRepository,
    IGarminClient garminClient,
    GarminKeyVault vault,
    GarminSync garminSync,
    IGarminQueue queue,
    IGlobalizationHelper globalizationHelper,
    IAppClock clock) : IGarminService
{
    private const int LongestKey = 4_000;

    /// <summary>The lifetimes Garmin offers for a key.</summary>
    private static readonly int[] Lifetimes = [30, 90, 180, 365];

    /// <inheritdoc />
    public async Task<ServiceApiResponse<GarminDTO>> GetAsync(string userId) =>
        await UserAsync(userId) is { } id ? ServiceApiResponse<GarminDTO>.Success(ToDTO(await garminRepository.GetAsync(id))) : await NotFoundAsync(userId);

    /// <inheritdoc />
    public async Task<ServiceApiResponse<GarminDTO>> ConnectAsync(GarminConnectRequest request, CancellationToken cancellationToken)
    {
        if (await UserAsync(request.UserId) is not { } id)
        {
            return await NotFoundAsync(request.UserId);
        }

        // Pasting on a phone can add spaces and line breaks around (or inside) the key.
        var key = string.Concat((request.Key ?? string.Empty).Where(static c => !char.IsWhiteSpace(c) && c is not ('\u200b' or '\ufeff')));
        if (key.Length is < 12 or > LongestKey || key.Any(static c => c is < '!' or > '~'))
        {
            return await ProblemAsync(nameof(TranslationKeys.GarminKeyInvalid));
        }

        try
        {
            await garminClient.TokenAsync(key, cancellationToken);
        }
        catch (GarminKeyRefusedException)
        {
            return await ProblemAsync(nameof(TranslationKeys.GarminKeyRefused));
        }
        catch (GarminBusyException)
        {
            return await ProblemAsync(nameof(TranslationKeys.GarminBusy));
        }

        var today = clock.Today.ToDateTime(TimeOnly.MinValue);
        await garminRepository.SaveAsync(new GarminConnectionRow
        {
            UserUniqueID = id,
            KeyCipher = await vault.ProtectAsync(id, key),
            KeyHint = key[^4..],
            ConnectedOn = today,
            ExpiresOn = today.AddDays(Lifetimes.Contains(request.LastsDays) ? request.LastsDays : Lifetimes[^1]),

            // Today and yesterday come with the first read.
            HistoryNext = today.AddDays(-2),
        });
        queue.Queue(id);
        return ServiceApiResponse<GarminDTO>.Success(ToDTO(await garminRepository.GetAsync(id)));
    }

    /// <inheritdoc />
    public async Task<ServiceApiResponse<GarminDTO>> SyncAsync(string userId)
    {
        if (await UserAsync(userId) is not { } id)
        {
            return await NotFoundAsync(userId);
        }

        if (await garminRepository.GetAsync(id) is not { } row)
        {
            return await ProblemAsync(nameof(TranslationKeys.GarminNotConnected));
        }

        if (row.KeyRefused)
        {
            return await ProblemAsync(nameof(TranslationKeys.GarminKeyRefused));
        }

        queue.Queue(id);
        return ServiceApiResponse<GarminDTO>.Success(ToDTO(row));
    }

    /// <inheritdoc />
    public async Task<ServiceApiResponse<GarminDTO>> DisconnectAsync(string userId)
    {
        if (await UserAsync(userId) is not { } id)
        {
            return await NotFoundAsync(userId);
        }

        await garminRepository.DeleteAsync(id);
        garminSync.Forget(id);
        return ServiceApiResponse<GarminDTO>.Success(new GarminDTO());
    }

    private GarminDTO ToDTO(GarminConnectionRow? row) => row is null ? new GarminDTO() : new GarminDTO
    {
        Connected = true,
        KeyHint = row.KeyHint,
        ExpiresOn = DateOnly.FromDateTime(row.ExpiresOn),
        LastSyncAt = row.LastSyncAt is { } at ? new DateTimeOffset(DateTime.SpecifyKind(at, DateTimeKind.Utc)) : null,
        LastSummary = string.IsNullOrEmpty(row.LastSummary) ? null : row.LastSummary,
        KeyRefused = row.KeyRefused,
        Syncing = !row.KeyRefused && queue.Working(row.UserUniqueID),
        HistoryDays = GarminSync.HistoryDays,
        HistoryDone = row.HistoryNext is { } next
            ? Math.Clamp(GarminSync.HistoryDays - ((next.Date - GarminSync.HistoryFirst(row)).Days + 1), 0, GarminSync.HistoryDays)
            : GarminSync.HistoryDays,
    };

    private async Task<Guid?> UserAsync(string? userId) => Guid.TryParse(userId, out var id) && await userRepository.GetAsync(id) is not null ? id : null;

    private async Task<ServiceApiResponse<GarminDTO>> NotFoundAsync(string? userId) =>
        ServiceApiResponse<GarminDTO>.NotFound(await globalizationHelper.TranslateAsync(nameof(TranslationKeys.NoRecordsFound), userId ?? string.Empty));

    private async Task<ServiceApiResponse<GarminDTO>> ProblemAsync(string key) =>
        ServiceApiResponse<GarminDTO>.ValidationProblems(await globalizationHelper.TranslateAsync(nameof(TranslationKeys.ValidationProblems)))
            .AddError("Key", await globalizationHelper.TranslateAsync(key));
}
