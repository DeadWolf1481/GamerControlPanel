using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using GamerControlPanel.App.Services;
using GamerControlPanel.App.Tray;
using GamerControlPanel.App.ViewModels;
using GamerControlPanel.App.Views;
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

    private TrayIcon? _tray;
    private MainWindow? _window;
    private bool _exiting;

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

        var load = new AppLoadViewModel();
        var profiles = new ProfilesViewModel(new ProfileRepository(_paths), _dialogs);
        _mainViewModel = new MainViewModel(
            new DashboardViewModel(profiles, load),
            profiles,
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
        Localizer.Instance.LanguageChanged += (_, _) => _tray?.SetTooltip(Localizer.Get("App.Title"));
        SingleInstance.ListenForActivation(() => _app.Dispatcher.BeginInvoke(ShowMainWindow));
        SingleInstance.ListenForExit(() => _app.Dispatcher.BeginInvoke(Exit));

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

    public void Dispose() => _tray?.Dispose();

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        _mainViewModel.Profiles.FlushPendingSaves();
        if (!_settings.Current.CloseToTray)
        {
            _exiting = true;
        }
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _window = null;
        _mainViewModel.OnWindowClosed();

        if (_exiting)
        {
            Shutdown(0);
            return;
        }

        if (!_settings.Current.TrayHintShown && _tray is not null)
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
