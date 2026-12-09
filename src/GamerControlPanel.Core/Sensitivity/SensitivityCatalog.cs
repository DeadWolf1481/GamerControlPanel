using System.Text.Json;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Graphics;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.Core.Sensitivity;

/// <summary>
/// A game's mouse sensitivity, for converting between games: how many degrees the view turns
/// per mouse count at sensitivity 1 ("yaw"), for normal (hip-fire) look at the game's default
/// field of view and options.
/// </summary>
public sealed class SensitivityGame
{
    /// <summary>The game's id in games.json when it has one (e.g. "cs2"), else its own id.</summary>
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    /// <summary>Degrees per mouse count at in-game sensitivity 1.</summary>
    public double Yaw { get; set; }

    /// <summary>The setting's name in the game's (English) menu.</summary>
    public string Field { get; set; } = "";

    /// <summary>The menu's lowest value, when confirmed; else null.</summary>
    public double? Min { get; set; }

    /// <summary>The menu's highest value, when confirmed; else null.</summary>
    public double? Max { get; set; }

    /// <summary>Decimals the game's menu takes, when confirmed; else null (results get 3 decimals).</summary>
    public int? Decimals { get; set; }

    /// <summary>"high", or "medium" when the sources disagree a little (shown as "not fully confirmed").</summary>
    public string Confidence { get; set; } = "high";

    public List<string> Sources { get; set; } = [];

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsMediumConfidence => string.Equals(Confidence, "medium", StringComparison.OrdinalIgnoreCase);

    /// <summary>Decimals a result is shown with.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int ShownDecimals => Decimals ?? 3;

    /// <summary>Caveat shown with the result (e.g. "at the default FOV"), or null.</summary>
    public LocalizedText? Note { get; set; }

    internal bool IsValid() =>
        !string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(Name) && double.IsFinite(Yaw) && Yaw > 0
        && (Min is null || (double.IsFinite(Min.Value) && Min >= 0)) && (Max is null || (double.IsFinite(Max.Value) && Max > 0))
        && (Min is null || Max is null || Max > Min) && (Decimals is null or (>= 0 and <= 6));
}

/// <summary>Shape of sensitivity.json.</summary>
public sealed class SensitivityFile
{
    public int SchemaVersion { get; set; } = 1;

    public string? Updated { get; set; }

    public string? Source { get; set; }

    public List<SensitivityGame> Games { get; set; } = [];
}

/// <summary>
/// The games whose sensitivity can be converted. Plain arithmetic: nothing is read from or
/// written to any game.
/// </summary>
public sealed class SensitivityCatalog
{
    private readonly List<SensitivityGame> _games = [];

    public IReadOnlyList<SensitivityGame> Games => _games;

    public string? Updated { get; private set; }

    public string? Source { get; private set; }

    public SensitivityGame? Find(string? id) =>
        id is null ? null : _games.FirstOrDefault(g => string.Equals(g.Id, id, StringComparison.OrdinalIgnoreCase));

    public bool Load(Stream json, string source)
    {
        try
        {
            var file = JsonSerializer.Deserialize<SensitivityFile>(json, JsonFile.Options);
            if (file is null)
            {
                return false;
            }

            _games.Clear();
            foreach (var game in file.Games ?? [])
            {
                if (!game.IsValid() || Find(game.Id) is not null)
                {
                    Log.Warn($"Skipping invalid sensitivity entry '{game.Id}' in {source}.");
                    continue;
                }

                _games.Add(game);
            }

            Updated = file.Updated;
            Source = file.Source;
            return true;
        }
        catch (JsonException ex)
        {
            Log.Warn($"Could not read {source}.", ex);
            return false;
        }
    }
}

/// <summary>Sensitivity arithmetic: the same mouse distance turns the same amount in every game.</summary>
public static class SensitivityMath
{
    public const double CmPerInch = 2.54;

    /// <summary>Mouse travel, in cm, for one full 360° turn.</summary>
    public static double Cm360(double sensitivity, double yaw, double dpi) =>
        sensitivity > 0 && yaw > 0 && dpi > 0 ? 360.0 / (sensitivity * yaw * dpi) * CmPerInch : double.NaN;

    /// <summary>The sensitivity in the target game that turns the same per centimetre of mouse movement.</summary>
    public static double Convert(double sensitivity, double fromYaw, double fromDpi, double toYaw, double toDpi) =>
        sensitivity > 0 && fromYaw > 0 && fromDpi > 0 && toYaw > 0 && toDpi > 0
            ? sensitivity * fromYaw * fromDpi / (toYaw * toDpi)
            : double.NaN;

    /// <summary>Sensitivity × DPI: compares players of the same game.</summary>
    public static double EffectiveDpi(double sensitivity, double dpi) => sensitivity * dpi;

    /// <summary>Rounded as the game's menu takes it; null when it is outside the menu's range (or rounds to 0).</summary>
    public static double? ForMenu(double value, SensitivityGame game)
    {
        if (!double.IsFinite(value))
        {
            return null;
        }

        var rounded = Math.Round(value, game.ShownDecimals, MidpointRounding.AwayFromZero);
        return rounded < (game.Min ?? double.Epsilon) || (game.Max is { } max && rounded > max) ? null : rounded;
    }
}
