using System.ComponentModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using GamerControlPanel.App.ViewModels;
using GamerControlPanel.Core.Detection;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Launch;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.App.Services;

/// <summary>
/// The Play button: finds installed games (Steam, Epic Games, Riot Client, or a shortcut the
/// player picked) and starts one after preparing its profile (its resolution is switched to
/// first, so the game opens with it). The game is started exactly as the store's own Play
/// button does; this app never opens or changes the game's files or process.
/// </summary>
public sealed partial class GameLaunchService : ObservableObject
{
    private static readonly TimeSpan RescanAfter = TimeSpan.FromMinutes(1);

    private readonly GameCatalog _catalog;
    private readonly InstalledGameFinder _finder;
    private readonly LaunchShortcutStore _shortcuts;
    private readonly IDesktopInspector _desktop;
    private readonly ProfilesViewModel _profiles;
    private readonly ResolutionViewModel _resolution;
    private readonly SessionViewModel _session;
    private Dictionary<string, LaunchTarget> _found = new(StringComparer.OrdinalIgnoreCase);
    private DateTime _lastScan = DateTime.MinValue;

    [ObservableProperty] private bool _isScanning;
    [ObservableProperty] private bool _hasScanned;
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private bool _messageIsWarning;

    public GameLaunchService(GameCatalog catalog, InstalledGameFinder finder, LaunchShortcutStore shortcuts, IDesktopInspector desktop,
        ProfilesViewModel profiles, ResolutionViewModel resolution, SessionViewModel session)
    {
        _catalog = catalog;
        _finder = finder;
        _shortcuts = shortcuts;
        _desktop = desktop;
        _profiles = profiles;
        _resolution = resolution;
        _session = session;
        _catalog.Changed += (_, _) => _lastScan = DateTime.MinValue; // a new game may be installed already
    }

    /// <summary>The list of found games changed (a scan finished, a shortcut was set).</summary>
    public event EventHandler? Changed;

    /// <summary>The stores found on this PC at the last scan.</summary>
    public IReadOnlyList<LaunchSource> Stores { get; private set; } = [];

    /// <summary>Replaces starting the game (smoke test).</summary>
    internal Action<LaunchTarget>? StartOverride { get; set; }

    /// <summary>How the game is started, or null when it is not found. A shortcut the player picked wins.</summary>
    public LaunchTarget? TargetFor(GameDefinition game)
    {
        if (_shortcuts.Get(game.Id) is { } shortcut)
        {
            return new LaunchTarget(LaunchSource.Shortcut, shortcut);
        }

        if (_found.TryGetValue(game.Id, out var target))
        {
            return target;
        }

        return game.IsCustom && game.ExecutablePath is { Length: > 0 } exe && File.Exists(exe)
            ? new LaunchTarget(LaunchSource.Executable, exe)
            : null;
    }

    public bool HasShortcut(GameDefinition game) => _shortcuts.Get(game.Id) is not null;

    public static string SourceName(LaunchSource source) => source switch
    {
        LaunchSource.Steam => "Steam",
        LaunchSource.Epic => "Epic Games",
        LaunchSource.Riot => "Riot Client",
        LaunchSource.Ubisoft => "Ubisoft Connect",
        LaunchSource.Shortcut => Localizer.Get("Launch.Source.Shortcut"),
        _ => Localizer.Get("Launch.Source.Executable"),
    };

    /// <summary>Looks for installed games again if the last look is older than a minute.</summary>
    public void RefreshIfStale()
    {
        if (DateTime.UtcNow - _lastScan > RescanAfter)
        {
            _ = RefreshAsync();
        }
    }

    public async Task RefreshAsync()
    {
        if (IsScanning)
        {
            return;
        }

        IsScanning = true;
        try
        {
            var games = _catalog.All.ToList();
            var (found, stores) = await Task.Run(() =>
            {
                var thread = Thread.CurrentThread;
                var priority = thread.Priority;
                thread.Priority = ThreadPriority.BelowNormal; // only file names are listed, but quietly
                try
                {
                    return (_finder.Find(games), _finder.PresentStores());
                }
                finally
                {
                    thread.Priority = priority;
                }
            });
            _found = found;
            Stores = stores;
            _lastScan = DateTime.UtcNow;
            HasScanned = true;
            Log.Info($"Installed games: {found.Count} found ({string.Join(", ", stores)}).");
        }
        catch (Exception ex)
        {
            Log.Warn("Could not look for installed games.", ex);
        }
        finally
        {
            IsScanning = false;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool SetShortcut(GameDefinition game, string path)
    {
        if (!_shortcuts.Set(game.Id, path))
        {
            return false;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void RemoveShortcut(GameDefinition game)
    {
        _shortcuts.Remove(game.Id);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Prepares the game's profile, then starts the game. Returns whether it was started.</summary>
    public bool Play(GameDefinition game)
    {
        if (_session.CurrentGame?.Id == game.Id)
        {
            Say(Localizer.Format("Launch.AlreadyRunning", game.Name), warning: false);
            return false;
        }

        if (TargetFor(game) is not { } target)
        {
            Say(Localizer.Format("Launch.NotFound", game.Name), warning: true);
            return false;
        }

        if (target.Source is LaunchSource.Shortcut or LaunchSource.Executable && !File.Exists(target.FileOrUri))
        {
            Say(Localizer.Format("Launch.ShortcutMissing", game.Name), warning: true);
            return false;
        }

        var profile = _profiles.GetOrCreateForGame(game);
        var switched = _resolution.PrepareLaunch(game, profile, () => IsAnyRunning(game));
        try
        {
            (StartOverride ?? GameStarter.Start)(target);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or FileNotFoundException or UnauthorizedAccessException)
        {
            Log.Warn($"Could not start {game.Name} via {target.Source}.", ex);
            _resolution.CancelLaunch();
            Say(target.Source is LaunchSource.Shortcut or LaunchSource.Executable
                ? Localizer.Format("Launch.FailedShortcut", game.Name)
                : Localizer.Format("Launch.Failed", game.Name, SourceName(target.Source)), warning: true);
            return false;
        }

        Log.Info($"Play: {game.Name} via {target.Source}.");
        Say(Localizer.Format(switched ? "Launch.StartedWithResolution" : "Launch.Started",
            game.Name, SourceName(target.Source), $"{profile.Resolution.Width}×{profile.Resolution.Height}"), warning: false);
        return true;
    }

    /// <summary>One of the game's processes runs (it is starting up), read from the process list only.</summary>
    private bool IsAnyRunning(GameDefinition game)
    {
        try
        {
            return _desktop.GetProcesses().Any(p => game.Executables.Contains(p.ExeName, StringComparer.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }

    private void Say(string text, bool warning)
    {
        Message = text;
        MessageIsWarning = warning;
    }
}
