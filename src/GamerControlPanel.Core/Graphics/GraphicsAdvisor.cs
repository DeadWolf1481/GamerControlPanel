using System.Globalization;
using GamerControlPanel.Core.Models;

namespace GamerControlPanel.Core.Graphics;

/// <summary>One line of advice, ready to show. <see cref="Key"/> is the setting's English name (the same in every language).</summary>
public sealed record GraphicsRecommendation(string Key, string Name, string Value, string Why);

/// <summary>
/// Picks the value of every setting for the user's preference and PC level. Nothing is
/// applied anywhere: the user sets these in the game's own menu.
/// </summary>
public static class GraphicsAdvisor
{
    /// <summary>Replaced with the screen's refresh rate (e.g. "144").</summary>
    public const string RefreshToken = "{hz}";

    /// <summary>Replaced with the screen's resolution (e.g. "1920×1080").</summary>
    public const string ResolutionToken = "{res}";

    /// <summary>
    /// A weaker PC moves one step towards FPS (quality → balanced → FPS), a stronger one gets the
    /// quality values for "balanced". "FPS first" always stays FPS first.
    /// </summary>
    public static GraphicsPreset EffectivePreset(GraphicsPreset chosen, HardwareTier tier) => tier switch
    {
        HardwareTier.Entry => chosen == GraphicsPreset.QualityFirst ? GraphicsPreset.Balanced : GraphicsPreset.FpsFirst,
        HardwareTier.High => chosen == GraphicsPreset.Balanced ? GraphicsPreset.QualityFirst : chosen,
        _ => chosen,
    };

    /// <summary>Values for the screen tokens; the "unknown" texts are used when Windows did not say.</summary>
    public static IReadOnlyDictionary<string, string> ScreenTokens(int refreshRate, int width, int height, string unknownRefresh, string unknownResolution) =>
        new Dictionary<string, string>
        {
            [RefreshToken] = refreshRate > 1 ? refreshRate.ToString(CultureInfo.InvariantCulture) : unknownRefresh,
            [ResolutionToken] = width > 0 && height > 0 ? string.Create(CultureInfo.InvariantCulture, $"{width}×{height}") : unknownResolution,
        };

    public static IReadOnlyList<GraphicsRecommendation> Recommend(
        GameGraphicsGuide guide, GraphicsPreset chosen, HardwareTier tier, string language, IReadOnlyDictionary<string, string>? tokens = null)
    {
        var effective = EffectivePreset(chosen, tier);
        var rows = new List<GraphicsRecommendation>(guide.Settings.Count);
        foreach (var setting in guide.Settings)
        {
            var value = ValueFor(setting, effective, tier);
            if (value is null)
            {
                continue;
            }

            rows.Add(new GraphicsRecommendation(
                setting.Name.Get("en"),
                Fill(setting.Name.Get(language), tokens),
                Fill(value.Get(language), tokens),
                Fill(setting.Why?.Get(language) ?? "", tokens)));
        }

        return rows;
    }

    internal static LocalizedText? ValueFor(GraphicsSettingAdvice setting, GraphicsPreset preset, HardwareTier tier)
    {
        var overrides = tier switch
        {
            HardwareTier.Entry => setting.Entry,
            HardwareTier.High => setting.High,
            _ => null,
        };
        return Pick(overrides, preset) ?? preset switch
        {
            GraphicsPreset.FpsFirst => setting.Fps,
            GraphicsPreset.QualityFirst => setting.Quality,
            _ => setting.Balanced,
        };
    }

    private static LocalizedText? Pick(TierValues? values, GraphicsPreset preset) => values is null ? null : preset switch
    {
        GraphicsPreset.FpsFirst => values.Fps,
        GraphicsPreset.QualityFirst => values.Quality,
        _ => values.Balanced,
    };

    private static string Fill(string text, IReadOnlyDictionary<string, string>? tokens)
    {
        if (tokens is null || text.IndexOf('{') < 0)
        {
            return text;
        }

        foreach (var (token, value) in tokens)
        {
            text = text.Replace(token, value, StringComparison.Ordinal);
        }

        return text;
    }
}
