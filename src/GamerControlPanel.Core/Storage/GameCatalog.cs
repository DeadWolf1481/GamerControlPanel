using System.Text.Json;
using System.Text.RegularExpressions;
using GamerControlPanel.Core.Detection;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Models;

namespace GamerControlPanel.Core.Storage;

public enum AddGameError
{
    None,
    NameMissing,
    NameTooLong,
    NotAnExe,
    AlreadyListed,
    SystemProgram,
    Launcher,
}

/// <summary>
/// All known games: the built-in list (games.json, shipped with the app) plus the games the
/// user added (custom-games.json in the data folder).
/// </summary>
public sealed partial class GameCatalog
{
    private readonly string _customFile;
    private readonly List<GameDefinition> _builtIn = [];
    private readonly List<GameDefinition> _custom = [];
    private readonly List<string> _removedNonGames = [];
    private readonly List<(string CustomId, string BuiltInId)> _nowBuiltIn = [];

    public GameCatalog(string customGamesFile)
    {
        _customFile = customGamesFile;
        if (JsonFile.TryLoad<GameListFile>(customGamesFile, out var file))
        {
            foreach (var game in file.Games ?? [])
            {
                if (!IsValid(game, custom: true))
                {
                    Log.Warn($"Skipping invalid entry '{game.Id}' in {customGamesFile}.");
                }
                else if (game.Executables.Exists(e => NonGamePrograms.Classify(e) != NonGameKind.None))
                {
                    // Added by mistake with an older version (e.g. explorer.exe = the desktop itself).
                    Log.Warn($"Removing '{game.Name}' ({string.Join(", ", game.Executables)}): not a game.");
                    _removedNonGames.Add(game.Id);
                }
                else
                {
                    game.IsCustom = true;
                    _custom.Add(game);
                }
            }

            if (_removedNonGames.Count > 0)
            {
                SaveCustom();
            }
        }
    }

    /// <summary>Custom entries dropped on load because they are not games (their profiles can go too).</summary>
    public IReadOnlyList<string> RemovedNonGames => _removedNonGames;

    /// <summary>
    /// Custom entries dropped on load because the built-in list now has the same game
    /// (their profiles can move to the built-in entry).
    /// </summary>
    public IReadOnlyList<(string CustomId, string BuiltInId)> NowBuiltIn => _nowBuiltIn;

    public event EventHandler? Changed;

    public string? BuiltInSource { get; private set; }

    public string? BuiltInUpdated { get; private set; }

    public IReadOnlyList<GameDefinition> All => [.. _builtIn, .. _custom];

    [GeneratedRegex("^[a-z0-9][a-z0-9_-]{0,61}$", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();

    /// <summary>Loads the built-in list. Invalid entries are skipped (and logged).</summary>
    public bool LoadBuiltIn(Stream json, string source)
    {
        try
        {
            var file = JsonSerializer.Deserialize<GameListFile>(json, JsonFile.Options);
            if (file is null)
            {
                return false;
            }

            _builtIn.Clear();
            foreach (var game in file.Games ?? [])
            {
                if (IsValid(game, custom: false) && !_builtIn.Exists(g => g.Id == game.Id))
                {
                    _builtIn.Add(game);
                }
                else
                {
                    Log.Warn($"Skipping invalid game entry '{game.Id}' in {source}.");
                }
            }

            DropCustomCoveredByBuiltIn();
            BuiltInSource = file.Source;
            BuiltInUpdated = file.Updated;
            Changed?.Invoke(this, EventArgs.Empty);
            return true;
        }
        catch (JsonException ex)
        {
            Log.Error($"Could not read the game list {source}.", ex);
            return false;
        }
    }

    public GameDefinition? Find(string id) => All.FirstOrDefault(g => g.Id == id);

    /// <summary>True when any game uses this exe name (fast pre-check before reading window titles).</summary>
    public bool IsKnownExecutable(string exeName) =>
        All.Any(g => g.Executables.Exists(e => string.Equals(e, exeName, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// Finds the game for a process. <paramref name="windowTitle"/> is only called for games that
    /// need a title check.
    /// </summary>
    public GameDefinition? Match(string exeName, Func<string> windowTitle)
    {
        string? title = null;
        foreach (var game in All)
        {
            if (!game.Executables.Exists(e => string.Equals(e, exeName, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (string.IsNullOrEmpty(game.WindowTitleContains))
            {
                return game;
            }

            title ??= windowTitle();
            if (title.Contains(game.WindowTitleContains, StringComparison.OrdinalIgnoreCase))
            {
                return game;
            }
        }

        return null;
    }

    /// <summary>Adds a user game. The exe is matched by file name, so moving the game still works.</summary>
    public (GameDefinition? Game, AddGameError Error) AddCustom(string name, string exePath, bool antiCheat)
    {
        name = name.Trim();
        if (name.Length == 0)
        {
            return (null, AddGameError.NameMissing);
        }

        if (name.Length > GameDefinition.MaxNameLength)
        {
            return (null, AddGameError.NameTooLong);
        }

        var exeName = Path.GetFileName(exePath.Trim());
        if (!exeName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || exeName.Length <= 4)
        {
            return (null, AddGameError.NotAnExe);
        }

        switch (NonGamePrograms.Classify(exeName))
        {
            case NonGameKind.System:
                return (null, AddGameError.SystemProgram);
            case NonGameKind.Launcher:
                return (null, AddGameError.Launcher);
        }

        if (OwnerOf(exeName) is not null)
        {
            return (null, AddGameError.AlreadyListed);
        }

        var game = new GameDefinition
        {
            Id = "c-" + Guid.NewGuid().ToString("N")[..8],
            Name = name,
            Executables = [exeName],
            AntiCheat = antiCheat,
            ExecutablePath = exePath.Trim(),
            IsCustom = true,
        };
        _custom.Add(game);
        SaveCustom();
        Changed?.Invoke(this, EventArgs.Empty);
        return (game, AddGameError.None);
    }

    public bool RemoveCustom(string id)
    {
        if (_custom.RemoveAll(g => g.Id == id) == 0)
        {
            return false;
        }

        SaveCustom();
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>
    /// The game that always matches this exe (one without a window-title condition). Exe names a
    /// built-in game only claims with a title check (e.g. Client-Win64-Shipping.exe) can still be added.
    /// </summary>
    private GameDefinition? OwnerOf(string exeName) =>
        All.FirstOrDefault(g => string.IsNullOrEmpty(g.WindowTitleContains)
            && g.Executables.Exists(e => string.Equals(e, exeName, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// A game the user added by hand that a newer built-in list now covers: the built-in entry
    /// always wins the match, so the custom copy would only show up twice in the list.
    /// </summary>
    private void DropCustomCoveredByBuiltIn()
    {
        _nowBuiltIn.Clear();
        foreach (var game in _custom.ToArray())
        {
            var builtIn = _builtIn.FirstOrDefault(b => string.IsNullOrEmpty(b.WindowTitleContains)
                && game.Executables.TrueForAll(e => b.Executables.Exists(x => string.Equals(x, e, StringComparison.OrdinalIgnoreCase))));
            if (builtIn is not null)
            {
                Log.Info($"'{game.Name}' is now a built-in game ('{builtIn.Name}'); removing the custom copy.");
                _custom.Remove(game);
                _nowBuiltIn.Add((game.Id, builtIn.Id));
            }
        }

        if (_nowBuiltIn.Count > 0)
        {
            SaveCustom();
        }
    }

    private static bool IsValid(GameDefinition game, bool custom) =>
        game.Id is { } id && IdPattern().IsMatch(id)
        && (custom == id.StartsWith("c-", StringComparison.Ordinal))
        && !string.IsNullOrWhiteSpace(game.Name)
        && game.Executables is { Count: > 0 }
        && game.Executables.TrueForAll(e => e.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));

    private void SaveCustom()
    {
        try
        {
            JsonFile.Save(_customFile, new GameListFile { Games = _custom });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Could not save custom games.", ex);
        }
    }
}
