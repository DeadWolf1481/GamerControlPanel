using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using GamerControlPanel.App.Services;
using GamerControlPanel.App.Tray;
using GamerControlPanel.App.ViewModels;
using GamerControlPanel.App.Views;
using GamerControlPanel.Core.Boost;
using GamerControlPanel.Core.Detection;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Display;
using GamerControlPanel.Core.Graphics;
using GamerControlPanel.Core.Launch;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Overlay;
using GamerControlPanel.Core.Platform;
using GamerControlPanel.Core.Restore;
using GamerControlPanel.Core.Sensitivity;
using GamerControlPanel.Core.Stats;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.App;

/// <summary>
/// Composition root and lifetime manager. The app lives in the tray; the main window is
/// created when opened and fully destroyed when closed, so nothing is rendered in the
/// background while a game runs.
/// </summary>
internal sealed class AppHost : IDisposable
{
    // COLORREF (0x00BBGGRR) of the window background, used for the Windows 11 title bar.
    internal const int CaptionColor = 0x00181412;

    private readonly App _app;
    private readonly AppArguments _arguments;
    private readonly AppPaths _paths;
    private readonly GameLaunchService _launcher;
    private readonly SettingsService _settings;
    private readonly RestoreCoordinator _restore;
    private readonly MainViewModel _mainViewModel;
    private readonly IDialogService _dialogs = new DialogService();

    private const int DisplayHotkeyId = 1;
    private const int CrosshairHotkeyId = 2;
    private const int OverlayHotkeyId = 3;

    private readonly GameCatalog _games;
    private readonly GameWatcher _watcher;
    private readonly SessionViewModel _session;
    private readonly DisplayStateViewModel _displayState = new();
    private readonly DisplayCoordinator _display;
    private readonly OverlayStateViewModel _crosshairState = OverlayStateViewModel.ForCrosshair();
    private readonly CrosshairCoordinator _crosshair;
    private readonly OverlayStateViewModel _overlayState = OverlayStateViewModel.ForPerformance();
    private readonly SensorAccessViewModel _access;
    private readonly PerformanceOverlayCoordinator _overlay;
    private readonly SessionStatsCoordinator _stats;
    private readonly GameModeViewModel _gameMode;
    private readonly ResolutionViewModel _resolution;

    private HotkeyService? _hotkeys;
    private TrayIcon? _tray;
    private MainWindow? _window;
    private bool _exiting;
    private bool _closingForGame;

    public AppHost(App app, AppArguments arguments)
    {
        _app = app;
        _arguments = arguments;

        ProcessTuning.ApplyBaseline();

        _paths = arguments.DataDirectory is { } dataDir ? new AppPaths(dataDir) : AppPaths.ForCurrentUser();
        _paths.EnsureCreated();
        Log.Initialize(_paths.LogsDirectory);
        Log.Info($"Starting v{AppVersion.Display} (elevated: {Elevation.IsElevated}, data: {_paths.Root}).");
        HookUnhandledExceptions();

        LoadLanguages();
        _settings = new SettingsService(_paths);
        Localizer.Instance.SetLanguage(_settings.Current.Language);

        // Undo anything a previous session changed but could not revert (crash, power loss).
        var journal = new RestoreJournal(_paths.RestoreJournalFile);
        var gamma = new GammaRampService(journal);
        var color = new ColorEffectService(journal);
        var power = new PowerModeService(journal);
        var windowsGameMode = new WindowsGameModeSetting(journal);
        var priority = new ProcessPriorityService(journal);
        // The smoke test must not switch the real screen: it gets a simulated one.
        var displayModes = new DisplayModeService(journal, arguments.SmokeTestDirectory is null ? null : new SimulatedDisplayModeApi());
        _restore = new RestoreCoordinator(journal, [gamma, color, power, windowsGameMode, priority, displayModes]);
        RecoverPreviousSession();
        var displayController = new DisplayController(gamma, color);

        _games = new GameCatalog(_paths.CustomGamesFile);
        LoadBuiltInGames(_games);
        var inspector = new WindowsDesktopInspector();
        _watcher = new GameWatcher(_games, inspector);
        _watcher.GameStarted += OnGameStarted;
        _watcher.GameStopped += OnGameStopped;

        var load = new AppLoadViewModel();
        _access = new SensorAccessViewModel(_settings) { RestartElevatedRequested = RestartElevated };
        var profiles = new ProfilesViewModel(new ProfileRepository(_paths), _dialogs)
        {
            DisplayState = _displayState,
            CrosshairState = _crosshairState,
            OverlayState = _overlayState,
            Access = _access,
        };
        profiles.GameLookup = _games.Find;
        profiles.ResolutionSource = displayModes.Choices;
        foreach (var gameId in _games.RemovedNonGames)
        {
            profiles.DeleteForGame(gameId); // e.g. "explorer" added by mistake: its profile goes to backups
        }

        foreach (var (customId, builtInId) in _games.NowBuiltIn)
        {
            profiles.MoveGameProfile(customId, builtInId); // added by hand in an older version, now built in
        }

        _session = new SessionViewModel(profiles.DefaultProfile);
        var bestMode = new BestModeService(_restore, power, windowsGameMode, priority, inspector);
        _gameMode = new GameModeViewModel(bestMode, _settings, inspector, GameExecutables);
        _overlay = new PerformanceOverlayCoordinator(_session, _watcher, profiles, _overlayState, _settings, MainWindowHandle);
        _stats = new SessionStatsCoordinator(_watcher, _overlay, _session, new PlayStatsStore(_paths.PlayStatsFile));
        _crosshair = new CrosshairCoordinator(new CrosshairOverlay(), _session, _watcher, profiles, _crosshairState, MainWindowHandle);
        _resolution = new ResolutionViewModel(displayModes, _settings, _dialogs, () => _watcher.Current);
        _watcher.ForegroundChanged += (_, window) => _resolution.OnForegroundChanged(window);
        _launcher = new GameLaunchService(_games, InstalledGameFinder.ForThisPc(), new LaunchShortcutStore(_paths), inspector, profiles, _resolution, _session);
        profiles.Launcher = _launcher;
        _mainViewModel = new MainViewModel(
            new DashboardViewModel(_session, load, _gameMode, new PlayStatsViewModel(_stats, _dialogs)),
            profiles,
            new GamesViewModel(_games, profiles, _session, _dialogs, _watcher, _launcher),
            _gameMode,
            _resolution,
            new GraphicsViewModel(LoadGraphicsGuide, _games, profiles, _session, _settings, lastSessionFor: id => _stats.Store.LastFor(id)),
            new SensitivityViewModel(LoadSensitivity(), _settings),
            new PerformanceTestViewModel(_stats, _crosshair, _overlay, _settings, () => _watcher.Current is not null),
            new SettingsViewModel(_settings, _paths, _displayState, _crosshairState, _overlayState, _access),
            load);
        _display = new DisplayCoordinator(displayController, _session, _mainViewModel, _displayState);
        profiles.TestCrosshairRequested = _crosshair.ShowTest;
        profiles.TestOverlayRequested = _overlay.ShowTest;
    }

    public MainViewModel MainViewModel => _mainViewModel;

    /// <summary>For the smoke test.</summary>
    internal GameCatalog Games => _games;

    /// <summary>For the smoke test.</summary>
    internal GameLaunchService Launcher => _launcher;

    public DisplayStateViewModel DisplayState => _displayState;

    public CrosshairCoordinator Crosshair => _crosshair;

    public PerformanceOverlayCoordinator Overlay => _overlay;

    internal SessionStatsCoordinator Stats => _stats;

    public void Start()
    {
        if (_arguments.SmokeTestDirectory is { } smokeDir)
        {
            _display.Start(); // exercised by the smoke test (live preview check)
            _crosshair.Start();
            _overlay.Start();
            _ = SmokeTest.RunAsync(this, smokeDir);
            return;
        }

        // Keep the startup entry pointing at the current exe, even if the app was moved. An
        // elevated copy also creates/removes the administrator logon task here.
        if (_settings.Current.StartWithWindows || Elevation.IsElevated)
        {
            StartupRegistration.Apply(_settings.Current.StartWithWindows, _settings.Current.RunAsAdministrator);
        }

        _tray = new TrayIcon(Localizer.Get("App.Title"));
        _tray.OpenRequested += (_, _) => ShowMainWindow();
        _tray.ExitRequested += (_, _) => Exit();
        _tray.BestModeState = () => (_gameMode.IsActive, _gameMode.CanToggle);
        _tray.BestModeToggleRequested += (_, _) => _gameMode.ToggleCommand.Execute(null);
        _gameMode.StateChanged += (_, _) => UpdateTrayTooltip();
        Localizer.Instance.LanguageChanged += (_, _) => UpdateTrayTooltip();
        SingleInstance.ListenForActivation(() => _app.Dispatcher.BeginInvoke(ShowMainWindow));
        SingleInstance.ListenForExit(() => _app.Dispatcher.BeginInvoke(Exit));

        _settings.Current.PropertyChanged += OnSettingsChanged;
        if (_settings.Current.GameDetectionEnabled)
        {
            _watcher.Start(); // must run on the UI thread: it uses the window message loop
        }

        _hotkeys = new HotkeyService();
        _hotkeys.HotkeyPressed += (_, id) =>
        {
            if (id == DisplayHotkeyId)
            {
                _display.ToggleSuspended();
            }
            else if (id == CrosshairHotkeyId)
            {
                _crosshair.ToggleSuspended();
            }
            else if (id == OverlayHotkeyId)
            {
                _overlay.ToggleSuspended();
            }
        };
        _hotkeys.DisplayChanged += (_, _) =>
        {
            _display.OnDisplayChanged();
            _crosshair.OnDisplayChanged();
            _overlay.OnDisplayChanged();
        };
        RegisterHotkeys();
        _display.Start(); // applies the active profile's display settings
        _crosshair.Start();
        _overlay.Start();

        if (_arguments.StartInTray || _settings.Current.StartMinimized)
        {
            ScheduleBackgroundMode();
        }
        else
        {
            ShowMainWindow();
        }
    }

    public MainWindow ShowMainWindow()
    {
        if (_window is null)
        {
            ProcessTuning.EnterForegroundMode();
            _window = new MainWindow { DataContext = _mainViewModel };
            _window.Closing += OnWindowClosing;
            _window.Closed += OnWindowClosed;
            _mainViewModel.OnWindowOpened();
            _display.WindowOpen = true;
            _window.Show();
        }

        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Activate();
        return _window;
    }

    /// <summary>Quits the app (tray menu → Exit). Everything the app changed is restored.</summary>
    public void Exit()
    {
        _exiting = true;
        if (_window is not null)
        {
            _window.Close(); // continues in OnWindowClosed
        }
        else
        {
            Shutdown(0);
        }
    }

    public void Shutdown(int exitCode)
    {
        _watcher.Stop();
        _display.Dispose();  // screen back to its original gamma and colors
        _crosshair.Dispose(); // crosshair window closed
        _stats.Dispose();     // a game still running: what was played so far is kept
        _overlay.Dispose();   // overlay window closed, FPS session and sensors released
        _gameMode.ShutDown();  // Best Mode changes reverted, closed apps started again (if chosen)
        _resolution.Dispose(); // the resolution itself is put back by RestoreAll below
        _hotkeys?.Dispose();
        _hotkeys = null;
        _mainViewModel.Profiles.FlushPendingSaves();
        var report = _restore.RestoreAll();
        if (!report.AllRestored)
        {
            Log.Warn($"Exit: {report.Failed.Count} change(s) could not be restored, {report.Unhandled.Count} unhandled.");
        }

        Log.Info("Exiting.");
        _tray?.Dispose();
        _tray = null;
        _app.Shutdown(exitCode);
    }

    public void Dispose()
    {
        _watcher.Dispose();
        _hotkeys?.Dispose();
        _tray?.Dispose();
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        _mainViewModel.Profiles.FlushPendingSaves();
        if (!_settings.Current.CloseToTray && !_closingForGame)
        {
            _exiting = true;
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _window = null;
        _mainViewModel.OnWindowClosed();
        _display.WindowOpen = false; // ends any live preview
        var closedForGame = _closingForGame;
        _closingForGame = false;

        if (_exiting)
        {
            Shutdown(0);
            return;
        }

        // Never show a notification over a game that is starting.
        if (!closedForGame && !_settings.Current.TrayHintShown && _tray is not null)
        {
            _tray.ShowBalloon(Localizer.Get("Tray.HintTitle"), Localizer.Get("Tray.HintText"));
            _settings.Current.TrayHintShown = true;
            _settings.TrySave();
        }

        ScheduleBackgroundMode();
    }

    /// <summary>
    /// Goes to background mode (EcoQoS + memory trim) once, a few seconds after the window
    /// closes or the app starts in the tray. The delay lets WPF teardown and the runtime's
    /// start-up JIT work finish first, so the trimmed memory is not touched again right away.
    /// </summary>
    private void ScheduleBackgroundMode()
    {
        var timer = new DispatcherTimer(DispatcherPriority.ApplicationIdle, _app.Dispatcher) { Interval = TimeSpan.FromSeconds(5) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (_window is null)
            {
                ProcessTuning.EnterBackgroundMode();
            }
        };
        timer.Start();
    }

    private void OnGameStarted(object? sender, GameSession session)
    {
        var profile = _mainViewModel.Profiles.GetOrCreateForGame(session.Game);
        _session.CurrentGame = session.Game;
        _session.ActiveProfile = profile;
        Log.Info($"Active profile: {profile.Name} ({profile.Id}).");
        UpdateTrayTooltip();

        // Nothing should be drawn while playing: close the window (the app stays in the tray).
        if (_window is not null && _settings.Current.CloseWindowOnGameStart)
        {
            _closingForGame = true;
            _window.Close();
        }

        // The display, crosshair and overlay coordinators follow ActiveProfile by themselves.
        // Best Mode turns on here if the profile asks for it (on a background thread).
        _gameMode.OnGameStarted(session.Game, session, profile);
        _resolution.OnGameStarted(session, profile);
    }

    private void OnGameStopped(object? sender, GameSession session)
    {
        _session.CurrentGame = null;
        _session.ActiveProfile = _mainViewModel.Profiles.DefaultProfile;
        UpdateTrayTooltip();

        // The display, crosshair and overlay coordinators switch back to the desktop profile by
        // themselves. Best Mode is reverted if it was turned on for this game.
        _gameMode.OnGameStopped(session.Game);

        // A resolution picked for this game: the desktop resolution comes back.
        _resolution.OnGameStopped(session);

        // Closing the sensors and the FPS session touches memory; give it back while in the tray.
        if (_window is null)
        {
            ScheduleBackgroundMode();
        }
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AppSettings.GameDetectionEnabled) when _settings.Current.GameDetectionEnabled:
                _watcher.Start();
                break;
            case nameof(AppSettings.GameDetectionEnabled):
                _watcher.Stop();
                break;
            case nameof(AppSettings.DisplayToggleHotkey):
            case nameof(AppSettings.CrosshairToggleHotkey):
            case nameof(AppSettings.OverlayToggleHotkey):
                RegisterHotkeys();
                break;
        }
    }

    private void RegisterHotkeys()
    {
        RegisterHotkey(DisplayHotkeyId, _settings.Current.DisplayToggleHotkey, _displayState.Shortcut);
        RegisterHotkey(CrosshairHotkeyId, _settings.Current.CrosshairToggleHotkey, _crosshairState.Shortcut);
        RegisterHotkey(OverlayHotkeyId, _settings.Current.OverlayToggleHotkey, _overlayState.Shortcut);
    }

    /// <summary>
    /// Settings → "Restart as administrator": starts an elevated copy (UAC prompt) that takes
    /// over once this copy has exited and restored everything. False if the user said no.
    /// </summary>
    private bool RestartElevated()
    {
        _mainViewModel.Profiles.FlushPendingSaves();
        _settings.TrySave();
        // The new copy opens its window (the user is looking at Settings).
        using var elevated = Privileges.StartElevated((_arguments with { StartInTray = false }).ToCommandLine(replace: true));
        if (elevated is null)
        {
            return false;
        }

        Log.Info("Restarting as administrator.");
        Exit();
        return true;
    }

    private void RegisterHotkey(int id, string text, HotkeyStatusViewModel status)
    {
        if (_hotkeys is null)
        {
            return;
        }

        if (Hotkey.TryParse(text, out var hotkey))
        {
            status.Hotkey = hotkey.ToString();
            status.Failed = !_hotkeys.Register(id, hotkey);
            if (status.Failed)
            {
                Log.Warn($"Shortcut {hotkey} is already used by another program.");
            }
        }
        else
        {
            _hotkeys.Unregister(id);
            status.Hotkey = "";
            status.Failed = false;
        }
    }

    /// <summary>Every exe of every known game: Best Mode never lowers or closes them. Call on the UI thread.</summary>
    private ISet<string> GameExecutables() =>
        new HashSet<string>(_games.All.SelectMany(g => g.Executables), StringComparer.OrdinalIgnoreCase);

    private IntPtr MainWindowHandle() =>
        _window is null ? IntPtr.Zero : new System.Windows.Interop.WindowInteropHelper(_window).Handle;

    private void UpdateTrayTooltip()
    {
        var title = Localizer.Get("App.Title");
        var text = _session.CurrentGame is { } game ? Localizer.Format("Tray.TooltipInGame", title, game.Name) : title;
        _tray?.SetTooltip(_gameMode.IsActive ? text + " · " + Localizer.Get("Tray.BestModeOn") : text);
    }

    /// <summary>
    /// The graphics advice. Like games.json, a graphics.json in a "Data" folder next to the exe
    /// replaces the built-in one.
    /// </summary>
    private static GraphicsCatalog LoadGraphicsGuide()
    {
        var catalog = new GraphicsCatalog();
        var external = Path.Combine(AppContext.BaseDirectory, "Data", "graphics.json");
        if (File.Exists(external))
        {
            using var file = File.OpenRead(external);
            if (catalog.Load(file, external))
            {
                return catalog;
            }
        }

        using var embedded = typeof(AppHost).Assembly.GetManifestResourceStream("Data.graphics.json");
        if (embedded is not null)
        {
            catalog.Load(embedded, "embedded graphics.json");
        }

        return catalog;
    }

    private static SensitivityCatalog LoadSensitivity()
    {
        var catalog = new SensitivityCatalog();
        var external = Path.Combine(AppContext.BaseDirectory, "Data", "sensitivity.json");
        if (File.Exists(external))
        {
            using var file = File.OpenRead(external);
            if (catalog.Load(file, external))
            {
                return catalog;
            }
        }

        using var embedded = typeof(AppHost).Assembly.GetManifestResourceStream("Data.sensitivity.json");
        if (embedded is not null)
        {
            catalog.Load(embedded, "embedded sensitivity.json");
        }

        return catalog;
    }

    private static void LoadBuiltInGames(GameCatalog catalog)
    {
        // A games.json in a "Data" folder next to the exe replaces the built-in list
        // (lets the list be updated without a new build).
        var external = Path.Combine(AppContext.BaseDirectory, "Data", "games.json");
        if (File.Exists(external))
        {
            using var file = File.OpenRead(external);
            if (catalog.LoadBuiltIn(file, external))
            {
                return;
            }
        }

        using var embedded = typeof(AppHost).Assembly.GetManifestResourceStream("Data.games.json");
        if (embedded is not null)
        {
            catalog.LoadBuiltIn(embedded, "embedded games.json");
        }
    }

    private static void LoadLanguages()
    {
        // Built-in languages are embedded in the exe.
        var assembly = typeof(AppHost).Assembly;
        foreach (var name in assembly.GetManifestResourceNames()
                     .Where(n => n.StartsWith("Languages.", StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name);
            if (stream is not null)
            {
                Localizer.Instance.LoadLanguage(stream, name);
            }
        }

        // Optional "Languages" folder next to the exe: adds or overrides languages (for translators).
        Localizer.Instance.LoadFrom(Path.Combine(AppContext.BaseDirectory, "Languages"));
    }

    private void RecoverPreviousSession()
    {
        if (!_restore.Journal.HasPending)
        {
            return;
        }

        var report = _restore.RestoreAll();
        Log.Info($"Recovered previous session: {report.Restored} restored, {report.Failed.Count} failed, {report.Unhandled.Count} waiting for a handler.");
    }

    private void HookUnhandledExceptions()
    {
        _app.DispatcherUnhandledException += (_, e) =>
        {
            Log.Error("Unhandled UI exception.", e.Exception);
            if (_arguments.SmokeTestDirectory is { } smokeDir)
            {
                SmokeTest.Fail(smokeDir, e.Exception);
                e.Handled = true;
                _app.Shutdown(1);
                return;
            }

            // Keep running: overlays and restore logic must survive a UI glitch.
            e.Handled = true;
            _dialogs.ShowError(Localizer.Get("Error.Title"), Localizer.Format("Error.Message", Log.FilePath ?? ""));
        };

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Log.Error("Fatal exception.", e.ExceptionObject as Exception);
            try
            {
                _restore?.RestoreAll(); // put the system back before the process dies
            }
            catch
            {
                // Nothing more we can do here.
            }
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Warn("Unobserved task exception.", e.Exception);
            e.SetObserved();
        };
    }
}
