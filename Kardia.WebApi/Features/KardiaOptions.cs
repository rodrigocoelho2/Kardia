namespace Kardia.WebApi.Features;

/// <summary>
/// Module options, bound from the "Kardia" configuration section (in Docker: Kardia__ApiKey, Kardia__TimeZone…).
/// </summary>
public sealed class KardiaOptions
{
    /// <summary>The configuration section name.</summary>
    public const string SectionName = "Kardia";

    /// <summary>Gets or sets the key the Website must send in the x-api-key header. Never commit a real value.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the time zone days are counted in (IANA name). Every time Kardia keeps is a wall-clock time in this zone,
    /// so "today", "last night" and the heart-rate chart line up with the clock on your wall.
    /// </summary>
    public string TimeZone { get; set; } = "Europe/Lisbon";

    /// <summary>
    /// Gets or sets a value indicating whether Kardia runs on sample data kept in memory instead of SQL Server: a "demo"
    /// account with 120 days of generated Apple Watch data, and every new account gets the same. Nothing is saved.
    /// For trying Kardia on a PC and for the README screenshots.
    /// </summary>
    public bool DemoMode { get; set; }

    /// <summary>Gets or sets the password of the "demo" account in demo mode.</summary>
    public string DemoPassword { get; set; } = "kardia-demo";

    /// <summary>Gets or sets a value indicating whether Kardia sends push notifications (morning recovery, bedtime, reports).</summary>
    public bool PushEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the contact push services see with every notification (VAPID "sub"): a mailto: or https: address.
    /// </summary>
    public string PushSubject { get; set; } = "https://github.com/rodrigocoelho2/Kardia";

    /// <summary>
    /// Gets or sets the AI coach's provider: "anthropic" (Claude, needs <see cref="AiApiKey"/>), "claude-cli" (the owner's
    /// Claude plan, through the claude-cli container; its key goes in <see cref="AiApiKey"/>), "openai" (any
    /// OpenAI-compatible API at <see cref="AiBaseUrl"/>: OpenAI, Ollama, LM Studio…) or empty to turn the AI coach off.
    /// </summary>
    public string AiProvider { get; set; } = string.Empty;

    /// <summary>Gets or sets the API key of the AI provider (empty for a local Ollama). Never commit a real value.</summary>
    public string AiApiKey { get; set; } = string.Empty;

    /// <summary>Gets or sets the model ("claude-haiku-5-5", "gpt-4o-mini", "llama3.1:8b"…); empty picks the provider's default.</summary>
    public string AiModel { get; set; } = string.Empty;

    /// <summary>Gets or sets the address of an OpenAI-compatible API, e.g. http://ollama:11434/v1 (provider "openai").</summary>
    public string AiBaseUrl { get; set; } = string.Empty;

    /// <summary>Gets or sets the language the AI coach writes in ("English", "Portuguese (Portugal)"…).</summary>
    public string AiLanguage { get; set; } = "English";

    /// <summary>
    /// Gets or sets who may use the AI: user names separated by commas. Empty: every account, except with "claude-cli",
    /// where empty means nobody (that one answers with the owner's own Claude plan, which is for one person).
    /// </summary>
    public string AiOnlyFor { get; set; } = string.Empty;

    /// <summary>Whether an account may use the AI.</summary>
    /// <param name="userName">The account's user name.</param>
    /// <returns>True when it may.</returns>
    public bool AiAllows(string? userName)
    {
        var names = (AiOnlyFor ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return names.Length > 0
            ? names.Contains((userName ?? string.Empty).Trim(), StringComparer.OrdinalIgnoreCase)
            : !(AiProvider ?? string.Empty).Trim().StartsWith("claude-", StringComparison.OrdinalIgnoreCase);
    }
}
