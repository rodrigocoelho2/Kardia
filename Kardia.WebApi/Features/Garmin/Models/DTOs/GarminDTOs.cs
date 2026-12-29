namespace Kardia.WebApi.Features.Garmin.Models.DTOs;

/// <summary>The account's Garmin connection (never the key itself).</summary>
public sealed class GarminDTO
{
    /// <summary>Gets or sets a value indicating whether a Garmin key is saved.</summary>
    public bool Connected { get; set; }

    /// <summary>Gets or sets the key's last characters.</summary>
    public string? KeyHint { get; set; }

    /// <summary>Gets or sets the day the key ends, as chosen when it was made.</summary>
    public DateOnly? ExpiresOn { get; set; }

    /// <summary>Gets or sets when Kardia last read Garmin.</summary>
    public DateTimeOffset? LastSyncAt { get; set; }

    /// <summary>Gets or sets what the last read brought.</summary>
    public string? LastSummary { get; set; }

    /// <summary>Gets or sets a value indicating whether Garmin refused the key (wrong, ended or deleted): a new one is needed.</summary>
    public bool KeyRefused { get; set; }

    /// <summary>Gets or sets a value indicating whether Kardia is reading Garmin right now.</summary>
    public bool Syncing { get; set; }

    /// <summary>Gets or sets the days of history brought in when connecting.</summary>
    public int HistoryDays { get; set; }

    /// <summary>Gets or sets how many of them are in.</summary>
    public int HistoryDone { get; set; }
}

/// <summary>Connects Garmin, or replaces the key.</summary>
public sealed class GarminConnectRequest
{
    /// <summary>Gets or sets the account.</summary>
    public string? UserId { get; set; }

    /// <summary>Gets or sets the personal API key made on Garmin Connect.</summary>
    public string? Key { get; set; }

    /// <summary>Gets or sets how long the key lasts, in days (30, 90, 180 or 365: the choices Garmin gives).</summary>
    public int LastsDays { get; set; } = 365;
}
