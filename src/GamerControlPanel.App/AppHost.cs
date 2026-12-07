using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using GamerControlPanel.App.Services;
using GamerControlPanel.App.Tray;
using GamerControlPanel.App.ViewModels;
using GamerControlPanel.App.Views;
using GamerControlPanel.Core.Detection;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Platform;
using GamerControlPanel.Core.Restore;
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
    private readonly SettingsService _settings;
    private readonly RestoreCoordinator _restore;
    private readonly MainViewModel _mainViewModel;
    private readonly IDialogService _dialogs = new DialogService();

    private readonly GameCatalog _games;
    private readonly GameWatcher _watcher;
    private readonly SessionViewModel _session;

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
        // No handlers exist yet in stage 1; later stages register gamma, power plan, etc.
        _restore = new RestoreCoordinator(new RestoreJournal(_paths.RestoreJournalFile), []);
        RecoverPreviousSession();

        _games = new GameCatalog(_paths.CustomGamesFile);
        LoadBuiltInGames(_games);
        _watcher = new GameWatcher(_games, new WindowsDesktopInspector());
        _watcher.GameStarted += OnGameStarted;
        _watcher.GameStopped += OnGameStopped;

        var load = new AppLoadViewModel();
        var profiles = new ProfilesViewModel(new ProfileRepository(_paths), _dialogs);
        _session = new SessionViewModel(profiles.DefaultProfile);
        _mainViewModel = new MainViewModel(
            new DashboardViewModel(_session, load),
            profiles,
            new GamesViewModel(_games, profiles, _session, _dialogs),
            new SettingsViewModel(_settings, _paths),
            load);
    }

    public MainViewModel MainViewModel => _mainViewModel;

    public void Start()
    {
        if (_arguments.SmokeTestDirectory is { } smokeDir)
        {
            _ = SmokeTest.RunAsync(this, smokeDir);
            return;
        }

        // Keep the startup entry pointing at the current exe, even if the app was moved.
        if (_settings.Current.StartWithWindows)
        {
            StartupRegistration.TrySet(true);
        }

        _tray = new TrayIcon(Localizer.Get("App.Title"));
        _tray.OpenRequested += (_, _) => ShowMainWindow();
        _tray.ExitRequested += (_, _) => Exit();
        Localizer.Instance.LanguageChanged += (_, _) => UpdateTrayTooltip();
        SingleInstance.ListenForActivation(() => _app.Dispatcher.BeginInvoke(ShowMainWindow));
        SingleInstance.ListenForExit(() => _app.Dispatcher.BeginInvoke(Exit));

        _settings.Current.PropertyChanged += OnSettingsChanged;
        if (_settings.Current.GameDetectionEnabled)
        {
            _watcher.Start(); // must run on the UI thread: it uses the window message loop
        }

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

        // Stages 3-6 apply the profile's display, crosshair, overlay and boost settings here.
    }

    private void OnGameStopped(object? sender, GameSession session)
    {
        _session.CurrentGame = null;
        _session.ActiveProfile = _mainViewModel.Profiles.DefaultProfile;
        UpdateTrayTooltip();

        // Stages 3-6 revert everything the game profile changed here (restore journal).
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(_settings.Current.GameDetectionEnabled))
        {
            return;
        }

        if (_settings.Current.GameDetectionEnabled)
        {
            _watcher.Start();
        }
        else
        {
            _watcher.Stop();
        }
    }

    private void UpdateTrayTooltip()
    {
        var title = Localizer.Get("App.Title");
        _tray?.SetTooltip(_session.CurrentGame is { } game ? Localizer.Format("Tray.TooltipInGame", title, game.Name) : title);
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
