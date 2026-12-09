using System.Diagnostics;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Platform;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.Core.Launch;

/// <summary>
/// Which known games are installed, and how to start each one. Store games are matched to the
/// game list by looking for the game's exe name in the install folder (only file names are
/// listed; nothing is opened). Runs only when asked (the Games or Profiles page is opened),
/// never while a game is played.
/// </summary>
public sealed class InstalledGameFinder
{
    /// <summary>How deep to look for the exe under an install folder (VALORANT: live\ShooterGame\Binaries\Win64).</summary>
    public const int MaxDepth = 6;

    private readonly IReadOnlyList<IStoreLibrary> _libraries;

    public InstalledGameFinder(IReadOnlyList<IStoreLibrary> libraries)
    {
        _libraries = libraries;
    }

    /// <summary>Steam, Epic Games, Riot Client and Ubisoft Connect as installed on this PC.</summary>
    public static InstalledGameFinder ForThisPc() => new(
    [
        new SteamLibrary(SteamLibrary.FindSteamPath()),
        new EpicLibrary(EpicLibrary.FindManifestsFolder()),
        new RiotLibrary(RiotLibrary.DefaultDataFolder()),
        new UbisoftLibrary(),
    ]);

    /// <summary>The stores found on this PC (for the page's text).</summary>
    public IReadOnlyList<LaunchSource> PresentStores() => _libraries.Where(l => l.IsPresent).Select(l => l.Source).ToList();

    /// <summary>Game id → how to start it, for every listed game a store says is installed.</summary>
    public Dictionary<string, LaunchTarget> Find(IReadOnlyList<GameDefinition> games)
    {
        var byExe = new Dictionary<string, GameDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in games)
        {
            if (game.WindowTitleContains is not null)
            {
                continue; // generic hosts such as javaw.exe say nothing about which game a folder holds
            }

            foreach (var exe in game.Executables)
            {
                byExe.TryAdd(exe, game);
            }
        }

        var found = new Dictionary<string, LaunchTarget>(StringComparer.OrdinalIgnoreCase);
        foreach (var library in _libraries)
        {
            IReadOnlyList<StoreInstall> installs;
            try
            {
                installs = library.ReadInstalls();
            }
            catch (Exception ex)
            {
                Log.Warn($"Could not read the {library.Source} library.", ex);
                continue;
            }

            foreach (var install in installs)
            {
                foreach (var game in GamesIn(install.InstallPath, byExe))
                {
                    found.TryAdd(game.Id, install.Target); // first store wins (Steam, Epic, Riot, Ubisoft)
                }
            }
        }

        return found;
    }

    private static IEnumerable<GameDefinition> GamesIn(string folder, Dictionary<string, GameDefinition> byExe)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            MaxRecursionDepth = MaxDepth,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System,
        };
        var games = new HashSet<GameDefinition>();
        try
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*.exe", options))
            {
                if (byExe.TryGetValue(Path.GetFileName(file), out var game))
                {
                    games.Add(game);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Could not list {folder}.", ex);
        }

        return games;
    }
}

/// <summary>
/// Shortcuts the player picked for games no store lists (Battle.net, EA app...):
/// a desktop shortcut (.lnk), an internet shortcut (.url) or the game's .exe.
/// </summary>
public sealed class LaunchShortcutStore
{
    public static readonly string[] AllowedExtensions = [".lnk", ".url", ".exe"];

    private readonly string _file;
    private Dictionary<string, string> _shortcuts = new(StringComparer.OrdinalIgnoreCase);

    public LaunchShortcutStore(AppPaths paths)
    {
        _file = paths.LaunchShortcutsFile;
        Load();
    }

    public static bool IsAllowed(string path) =>
        AllowedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public string? Get(string gameId) => _shortcuts.TryGetValue(gameId, out var path) ? path : null;

    public bool Set(string gameId, string path)
    {
        if (!IsAllowed(path))
        {
            return false;
        }

        _shortcuts[gameId] = Path.GetFullPath(path);
        Save();
        return true;
    }

    public void Remove(string gameId)
    {
        if (_shortcuts.Remove(gameId))
        {
            Save();
        }
    }

    private void Load()
    {
        JsonFile.TryLoad<ShortcutFile>(_file, out var file);
        _shortcuts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, path) in file?.Shortcuts ?? [])
        {
            if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(path) && IsAllowed(path))
            {
                _shortcuts[id] = path;
            }
        }
    }

    private void Save()
    {
        try
        {
            JsonFile.Save(_file, new ShortcutFile { Shortcuts = new Dictionary<string, string>(_shortcuts) });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn("Could not save the game shortcuts.", ex);
        }
    }

    private sealed class ShortcutFile
    {
        public int SchemaVersion { get; set; } = 1;

        public Dictionary<string, string> Shortcuts { get; set; } = [];
    }
}

/// <summary>Starts a game the way the store or the shortcut would when double-clicked.</summary>
public static class GameStarter
{
    /// <summary>
    /// Opens the store link or file. If this app runs as administrator, the game is opened
    /// through the desktop's Explorer instead, so it does not inherit administrator rights
    /// (Steam and Battle.net also refuse hand-offs between different rights levels).
    /// </summary>
    public static void Start(LaunchTarget target)
    {
        var folder = !target.IsUri && Path.GetDirectoryName(target.FileOrUri) is { Length: > 0 } dir ? dir : null;
        if (Elevation.IsElevated)
        {
            if (ExplorerLauncher.ShellExecute(target.FileOrUri, target.Arguments, folder))
            {
                return;
            }

            if (target.Arguments is null)
            {
                // Older fallback: Explorer opens a path or link given on its command line.
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{target.FileOrUri}\"") { UseShellExecute = false })?.Dispose();
                return;
            }

            Log.Warn("Explorer could not start the game; it is started directly and keeps administrator rights.");
        }

        var info = new ProcessStartInfo(target.FileOrUri) { UseShellExecute = true };
        if (target.Arguments is not null)
        {
            info.Arguments = target.Arguments;
        }

        if (folder is not null)
        {
            info.WorkingDirectory = folder;
        }

        Process.Start(info)?.Dispose();
    }
}
