using System.Text.Json;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.Core.Graphics;

/// <summary>The graphics advice shipped with the app (graphics.json). Read-only.</summary>
public sealed class GraphicsCatalog
{
    private readonly Dictionary<string, GameGraphicsGuide> _games = new(StringComparer.OrdinalIgnoreCase);

    public GameGraphicsGuide? General { get; private set; }

    public IReadOnlyCollection<GameGraphicsGuide> Games => _games.Values;

    public string? Updated { get; private set; }

    public LocalizedText? Source { get; private set; }

    public bool IsLoaded => General is not null || _games.Count > 0;

    /// <summary>Loads a guide file. Invalid entries are skipped (and logged).</summary>
    public bool Load(Stream json, string source)
    {
        try
        {
            var file = JsonSerializer.Deserialize<GraphicsGuideFile>(json, JsonFile.Options);
            if (file is null)
            {
                return false;
            }

            _games.Clear();
            General = file.General is { } general && IsValid(general) ? general : null;
            foreach (var game in file.Games ?? [])
            {
                if (string.IsNullOrWhiteSpace(game.GameId) || !IsValid(game) || _games.ContainsKey(game.GameId))
                {
                    Log.Warn($"Skipping invalid graphics guide '{game.GameId}' in {source}.");
                    continue;
                }

                _games[game.GameId] = game;
            }

            Updated = file.Updated;
            Source = file.Source;
            return true;
        }
        catch (JsonException ex)
        {
            Log.Error($"Could not read the graphics guide {source}.", ex);
            return false;
        }
    }

    /// <summary>The advice written for this game, or null (then the general guide applies).</summary>
    public GameGraphicsGuide? Find(string? gameId) =>
        gameId is not null && _games.TryGetValue(gameId, out var guide) ? guide : null;

    /// <summary>Every setting needs a name and a value for all three preferences.</summary>
    private static bool IsValid(GameGraphicsGuide guide)
    {
        guide.Settings ??= [];
        guide.Settings.RemoveAll(s => s is null);
        return guide.Settings.Count > 0 && guide.Settings.TrueForAll(s =>
            s.Name is { IsEmpty: false } && s.Fps is { IsEmpty: false } && s.Balanced is { IsEmpty: false } && s.Quality is { IsEmpty: false });
    }
}
