using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Kardia.WebApi.Features.Garmin.Services;

/// <summary>Garmin didn't accept the key: wrong, ended or deleted.</summary>
internal sealed class GarminKeyRefusedException() : Exception("Garmin refused the key.");

/// <summary>The access token stopped working before its time.</summary>
internal sealed class GarminTokenException() : Exception("Garmin refused the access token.");

/// <summary>Garmin can't answer now (too many requests, an outage, no internet).</summary>
/// <param name="message">What happened (no key, no values).</param>
/// <param name="retryAfter">How long Garmin asked to wait.</param>
internal sealed class GarminBusyException(string message, TimeSpan? retryAfter = null) : Exception(message)
{
    /// <summary>Gets how long Garmin asked to wait, when it said so.</summary>
    public TimeSpan? RetryAfter { get; } = retryAfter;
}

/// <summary>Garmin's Personal API (faked in tests).</summary>
internal interface IGarminClient
{
    /// <summary>Exchanges a key for an access token (it lasts 24 hours).</summary>
    /// <param name="key">The personal API key.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>The token.</returns>
    Task<string> TokenAsync(string key, CancellationToken cancellationToken);

    /// <summary>Reads JSON.</summary>
    /// <param name="token">The access token.</param>
    /// <param name="path">The path with its query.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>The answer, or null when Garmin has nothing there.</returns>
    Task<JsonElement?> GetAsync(string token, string path, CancellationToken cancellationToken);

    /// <summary>Downloads a workout's original file (a zip).</summary>
    /// <param name="token">The access token.</param>
    /// <param name="activityId">The workout.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>The bytes, or null when there's none.</returns>
    Task<byte[]?> FileAsync(string token, long activityId, CancellationToken cancellationToken);
}

/// <summary>
/// <see cref="IGarminClient"/> over HTTP (developer.garmin.com › Garmin Connect Personal API). Read only: every data call is
/// a GET. Neither the key nor the token is ever logged.
/// </summary>
/// <param name="options">The options (the address, for tests).</param>
/// <param name="logger">Logger.</param>
internal sealed class GarminClient(IOptions<KardiaOptions> options, ILogger<GarminClient> logger) : IGarminClient
{
    private const string TokenPath = "/personalapitoken-service/personal-api/personal-api-key/token";
    private const int MaxFileBytes = 40 * 1024 * 1024;

    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.All,
    })
    {
        Timeout = TimeSpan.FromSeconds(40),
    };

    /// <inheritdoc />
    public async Task<string> TokenAsync(string key, CancellationToken cancellationToken)
    {
        // The answer is the token as plain text: asking for JSON gets a 406.
        using var response = await SendAsync(HttpMethod.Post, TokenPath, $"ApiKey {key}", "*/*", cancellationToken);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new GarminKeyRefusedException();
        }

        var token = response.IsSuccessStatusCode ? (await response.Content.ReadAsStringAsync(cancellationToken)).Trim() : string.Empty;
        return token.Count(static c => c == '.') == 2 && !token.Any(char.IsWhiteSpace)
            ? token
            : throw new GarminBusyException($"Garmin's token answer wasn't a token (HTTP {(int)response.StatusCode}).");
    }

    /// <inheritdoc />
    public async Task<JsonElement?> GetAsync(string token, string path, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(HttpMethod.Get, path, $"Bearer {token}", "application/json", cancellationToken);
        if (!Found(response, path))
        {
            return null;
        }

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        if (bytes.Length == 0)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(bytes);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            logger.LogWarning("Garmin's answer to {Path} wasn't JSON.", Name(path));
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<byte[]?> FileAsync(string token, long activityId, CancellationToken cancellationToken)
    {
        var path = $"/download-service/files/activity/{activityId}";
        using var response = await SendAsync(HttpMethod.Get, path, $"Bearer {token}", "*/*", cancellationToken);
        return Found(response, path) && response.Content.Headers.ContentLength is not > MaxFileBytes ? await response.Content.ReadAsByteArrayAsync(cancellationToken) : null;
    }

    private static string Name(string path) => path.Split('?')[0];

    private bool Found(HttpResponseMessage response, string path)
    {
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new GarminTokenException();
        }

        if (response.StatusCode == HttpStatusCode.OK)
        {
            return true;
        }

        // One kind of data Garmin won't give (no such day, not on this watch) must not stop the others.
        if (response.StatusCode is not (HttpStatusCode.NoContent or HttpStatusCode.NotFound))
        {
            logger.LogWarning("Garmin answered {Status} to {Path}.", (int)response.StatusCode, Name(path));
        }

        return false;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string authorization, string accept, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, options.Value.GarminBaseUrl.TrimEnd('/') + path);
        request.Headers.TryAddWithoutValidation("Authorization", authorization);
        request.Headers.Accept.Add(MediaTypeWithQualityHeaderValue.Parse(accept));
        request.Headers.UserAgent.ParseAdd("Kardia/1.6 (self-hosted)");
        HttpResponseMessage response;
        try
        {
            response = await Http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new GarminBusyException("Garmin can't be reached.");
        }

        if (response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500)
        {
            var wait = response.Headers.RetryAfter is { } after ? after.Delta ?? (after.Date - DateTimeOffset.UtcNow) : null;
            var status = (int)response.StatusCode;
            response.Dispose();

            // A day Garmin fails on for good would stop everything if a 500 meant "try again": only outages do.
            if (status == 500 && method == HttpMethod.Get)
            {
                return new HttpResponseMessage(HttpStatusCode.InternalServerError);
            }

            throw new GarminBusyException($"Garmin answered {status}.", wait);
        }

        return response;
    }
}
