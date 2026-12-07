namespace GamerControlPanel.Core.Graphics;

/// <summary>graphics.json: settings advice per game, plus a general guide for every other game.</summary>
public sealed class GraphicsGuideFile
{
    public int SchemaVersion { get; set; } = 1;

    public string? Updated { get; set; }

    public LocalizedText? Source { get; set; }

    public GameGraphicsGuide? General { get; set; }

    public List<GameGraphicsGuide>? Games { get; set; }
}

/// <summary>Advice for one game (or the general guide, whose <see cref="GameId"/> is empty).</summary>
public sealed class GameGraphicsGuide
{
    /// <summary>The game's id in games.json.</summary>
    public string GameId { get; set; } = "";

    /// <summary>"high": names checked against the game's menu; "medium": menus change often or differ by version.</summary>
    public string Confidence { get; set; } = "medium";

    /// <summary>Where the settings are in the game ("Settings → Video").</summary>
    public LocalizedText? MenuPath { get; set; }

    public LocalizedText? Note { get; set; }

    public List<GraphicsSettingAdvice> Settings { get; set; } = [];

    public bool IsHighConfidence => string.Equals(Confidence, "high", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// One setting: what to choose for each preference, and why. <see cref="Entry"/> and
/// <see cref="High"/> replace values for weaker or stronger PCs where the general rule
/// (move one step lighter or heavier) does not fit.
/// </summary>
public sealed class GraphicsSettingAdvice
{
    /// <summary>As written in the game's English menu.</summary>
    public LocalizedText Name { get; set; } = new("");

    public LocalizedText? Fps { get; set; }

    public LocalizedText? Balanced { get; set; }

    public LocalizedText? Quality { get; set; }

    public TierValues? Entry { get; set; }

    public TierValues? High { get; set; }

    public LocalizedText? Why { get; set; }
}

/// <summary>Values that replace the usual ones on one PC level.</summary>
public sealed class TierValues
{
    public LocalizedText? Fps { get; set; }

    public LocalizedText? Balanced { get; set; }

    public LocalizedText? Quality { get; set; }
}
