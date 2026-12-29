namespace Kardia.WebApi.Features.Garmin.Models.Entities;

/// <summary>An account's Garmin connection (dbo.GarminConnection). The key is encrypted; see GarminKeyVault.</summary>
public sealed class GarminConnectionRow
{
    /// <summary>Gets or sets the account.</summary>
    public Guid UserUniqueID { get; set; }

    /// <summary>Gets or sets the encrypted key.</summary>
    public string KeyCipher { get; set; } = string.Empty;

    /// <summary>Gets or sets the key's last characters, to recognise it.</summary>
    public string KeyHint { get; set; } = string.Empty;

    /// <summary>Gets or sets the first day of the connection (the history goes back from here).</summary>
    public DateTime ConnectedOn { get; set; }

    /// <summary>Gets or sets the day the key ends.</summary>
    public DateTime ExpiresOn { get; set; }

    /// <summary>Gets or sets when Garmin was last read (UTC).</summary>
    public DateTime? LastSyncAt { get; set; }

    /// <summary>Gets or sets what the last read brought, in words.</summary>
    public string LastSummary { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether Garmin refused the key.</summary>
    public bool KeyRefused { get; set; }

    /// <summary>Gets or sets the watch's own last sync with Garmin, as Garmin writes it: the same value means nothing new.</summary>
    public string WatchSync { get; set; } = string.Empty;

    /// <summary>Gets or sets the next day of history to bring in (going back), or null when it's all in.</summary>
    public DateTime? HistoryNext { get; set; }
}
