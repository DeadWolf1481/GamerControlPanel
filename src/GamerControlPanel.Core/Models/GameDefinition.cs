using System.Text.Json.Serialization;

namespace GamerControlPanel.Core.Models;

/// <summary>A game the app can recognize, from the built-in list or added by the user.</summary>
public sealed class GameDefinition
{
    public const int MaxNameLength = 64;

    /// <summary>Lowercase id, also used for the game's profile ("g-&lt;id&gt;").</summary>
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    /// <summary>Process file names, e.g. "cs2.exe". Compared case-insensitively.</summary>
    public List<string> Executables { get; set; } = [];

    /// <summary>
    /// Optional extra check for generic hosts: the game's window title must contain this text
    /// (Minecraft Java runs as javaw.exe, like any Java program).
    /// </summary>
    public string? WindowTitleContains { get; set; }

    /// <summary>
    /// Protected by anti-cheat. Such games are never touched: no process access, no file writes,
    /// no priority changes. Unknown means true.
    /// </summary>
    public bool AntiCheat { get; set; } = true;

    public string? AntiCheatName { get; set; }

    /// <summary>"high" or "low". Low: the exe name still needs checking on a real install.</summary>
    public string Confidence { get; set; } = "high";

    public string? Note { get; set; }

    /// <summary>Custom games: the exe the user picked (for later stages, e.g. config files).</summary>
    public string? ExecutablePath { get; set; }

    [JsonIgnore]
    public bool IsCustom { get; set; }

    [JsonIgnore]
    public bool IsLowConfidence => string.Equals(Confidence, "low", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Shape of games.json (built-in) and custom-games.json (user's games).</summary>
public sealed class GameListFile
{
    public int SchemaVersion { get; set; } = 1;

    /// <summary>Date the list was last reviewed (yyyy-MM-dd).</summary>
    public string? Updated { get; set; }

    /// <summary>Where the data comes from, and how reliable it is.</summary>
    public string? Source { get; set; }

    public List<GameDefinition> Games { get; set; } = [];
}
