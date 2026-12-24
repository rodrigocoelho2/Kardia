using Kardia.Website.Model;

namespace Kardia.Website.Helpers;

/// <summary>
/// The sky behind every screen: which scene a screen has, and its colour at the top (the phone's status bar takes it).
/// The scenes themselves are drawn in app.css.
/// </summary>
public static class Sky
{
    /// <summary>The light sky's colour at the top, by scene.</summary>
    private static readonly Dictionary<string, (string Light, string Dark)> Tops = new(StringComparer.Ordinal)
    {
        ["today"] = ("#AED8FF", "#0A1630"),
        ["recovery"] = ("#A6EBCB", "#041C16"),
        ["sleep"] = ("#0F1138", "#06071A"),
        ["strain"] = ("#FFBF95", "#1E0B12"),
        ["energy"] = ("#96DEF8", "#031626"),
    };

    /// <summary>The scene of a screen.</summary>
    /// <param name="section">The screen.</param>
    /// <returns>today, recovery, sleep, strain or energy.</returns>
    public static string Scene(AppSection section) => section switch
    {
        AppSection.Recovery or AppSection.Health or AppSection.Calendar => "recovery",
        AppSection.Sleep or AppSection.AiCoach => "sleep",
        AppSection.Strain or AppSection.Report => "strain",
        AppSection.Stress or AppSection.Breathe or AppSection.Age or AppSection.Plan => "energy",
        _ => "today",
    };

    /// <summary>The colour at the top of a scene.</summary>
    /// <param name="scene">The scene.</param>
    /// <param name="light">The light theme.</param>
    /// <returns>A CSS colour.</returns>
    public static string Top(string scene, bool light) => Tops.TryGetValue(scene, out var top) ? (light ? top.Light : top.Dark) : "#0A1630";

    /// <summary>Where the stars are: always the same sky (left %, top %, size in px, delay in s).</summary>
    public static readonly IReadOnlyList<(string X, string Y, string Size, string Delay)> Stars = [.. Enumerable.Range(0, 34).Select(static i =>
    {
        double Place(double k)
        {
            var q = Math.Sin((i + 1) * k) * 43758.5453;
            return (q - Math.Floor(q)) * 100;
        }

        return (Text(Place(12.9898)), Text(Place(78.233) * 0.52), Text(1.4 + (i * 7 % 5) * 0.4), Text(i * 0.37 % 4));
    })];

    private static string Text(double value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
