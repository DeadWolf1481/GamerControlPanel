using System.ComponentModel;
using System.Windows.Threading;
using GamerControlPanel.App.ViewModels;
using GamerControlPanel.Core.Detection;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Overlay;

namespace GamerControlPanel.App.Services;

/// <summary>
/// Decides when and where the crosshair is shown:
/// <list type="bullet">
/// <item>A game profile's crosshair shows only while that game is the foreground window, at the
/// center of the game's window (Alt+Tab to another app hides it).</item>
/// <item>Never on the desktop.</item>
/// <item>If the profile asks for it, it is see-through while the player looks through a scope.</item>
/// <item>The shortcut hides it until pressed again; "test" shows a profile's crosshair for 5 s.</item>
/// </list>
/// It reacts to foreground changes, game start/stop and setting changes. The one thing that has
/// to be checked repeatedly is the scope key, and only while a crosshair with "hide when scoped"
/// is over the game in front.
/// </summary>
internal sealed class CrosshairCoordinator : IDisposable
{
    private static readonly TimeSpan TestDuration = TimeSpan.FromSeconds(5);

    private readonly CrosshairOverlay _overlay;
    private readonly SessionViewModel _session;
    private readonly GameWatcher _watcher;
    private readonly ProfilesViewModel _profiles;
    private readonly OverlayStateViewModel _state;
    private readonly Func<IntPtr> _mainWindow;
    private readonly DispatcherTimer _refreshTimer;
    private readonly DispatcherTimer _testTimer;
    private readonly ScopeWatcher _scope = new();
    private CrosshairSettings? _watchedActive;
    private CrosshairSettings? _watchedSelected;
    private CrosshairSettings? _test;
    private bool _suspended;
    private bool _started;

    public CrosshairCoordinator(
        CrosshairOverlay overlay, SessionViewModel session, GameWatcher watcher, ProfilesViewModel profiles,
        OverlayStateViewModel state, Func<IntPtr> mainWindow)
    {
        _overlay = overlay;
        _session = session;
        _watcher = watcher;
        _profiles = profiles;
        _state = state;
        _mainWindow = mainWindow;

        _refreshTimer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(40) };
        _refreshTimer.Tick += (_, _) =>
        {
            _refreshTimer.Stop();
            RefreshNow();
        };
        _testTimer = new DispatcherTimer { Interval = TestDuration };
        _testTimer.Tick += (_, _) =>
        {
            _testTimer.Stop();
            _test = null;
            RefreshNow();
        };

        var dispatcher = Dispatcher.CurrentDispatcher;
        _scope.Changed += () => dispatcher.BeginInvoke(DispatcherPriority.Send, RefreshNow);

        _session.PropertyChanged += (_, _) => Refresh();
        _profiles.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProfilesViewModel.Selected))
            {
                Refresh();
            }
        };
        _watcher.ForegroundChanged += (_, _) => Refresh();
        _watcher.GameWindowChanged += (_, _) => Refresh();
    }

    public CrosshairOverlay Overlay => _overlay;

    internal ScopeWatcher Scope => _scope;

    public void Start()
    {
        _started = true;
        RefreshNow();
    }

    public void ToggleSuspended()
    {
        _suspended = !_suspended;
        RefreshNow();
    }

    /// <summary>Shows <paramref name="settings"/> in the middle of the screen for 5 seconds.</summary>
    public void ShowTest(CrosshairSettings settings)
    {
        _test = settings;
        _testTimer.Stop();
        _testTimer.Start();
        RefreshNow();
    }

    public void CancelTest()
    {
        _testTimer.Stop();
        _test = null;
        RefreshNow();
    }

    public void OnDisplayChanged() => Refresh();

    public void Dispose()
    {
        _started = false; // a scope change still on its way must not reopen the window
        _refreshTimer.Stop();
        _testTimer.Stop();
        _scope.Dispose();
        Watch(ref _watchedActive, null);
        Watch(ref _watchedSelected, null);
        _overlay.Dispose();
    }

    private void Refresh()
    {
        if (_started && !_refreshTimer.IsEnabled)
        {
            _refreshTimer.Start(); // coalesces slider drags and event bursts
        }
    }

    private void RefreshNow()
    {
        if (!_started)
        {
            return;
        }

        var active = _session.ActiveProfile;
        Watch(ref _watchedActive, active.Crosshair);
        Watch(ref _watchedSelected, _profiles.Selected?.Crosshair);

        var activeStatus = ShowOrHide(active);
        _state.Status = StatusFor(_profiles.Selected ?? active, active, activeStatus);
    }

    /// <summary>Shows or hides the window for the active profile; returns what happened.</summary>
    private OverlayStatus ShowOrHide(GameProfile active)
    {
        if (_test is not null)
        {
            var (x, y) = ScreenGeometry.MonitorCenter(_mainWindow());
            _overlay.Show(_test, x, y, faded: TrackScope(_test)); // the scope key can be tried out too
            return OverlayStatus.Testing;
        }

        var settings = active.Crosshair;
        if (!settings.Enabled)
        {
            return Hide(OverlayStatus.Off);
        }

        if (_suspended)
        {
            return Hide(OverlayStatus.Suspended);
        }

        // Never on the desktop: only over a running game.
        var game = _watcher.Current;
        if (active.IsDefault || game is null)
        {
            return Hide(OverlayStatus.Waiting);
        }

        if (ScreenGeometry.ProcessIdOf(ScreenGeometry.ForegroundWindow) != game.ProcessId)
        {
            return Hide(OverlayStatus.Background);
        }

        if (!ScreenGeometry.TryGetClientCenter(game.Window, out var cx, out var cy))
        {
            (cx, cy) = ScreenGeometry.MonitorCenter(game.Window);
        }

        var scoped = TrackScope(settings);
        _overlay.Show(settings, cx, cy, faded: scoped);
        _overlay.BringToTop(); // a game window may also be "always on top"
        return scoped ? OverlayStatus.Scoped : OverlayStatus.Visible;
    }

    private OverlayStatus Hide(OverlayStatus reason)
    {
        TrackScope(null);
        _overlay.Hide();
        return reason;
    }

    /// <summary>
    /// Watches the scope key while the crosshair is up and the profile asks for it (null stops);
    /// returns whether the player is scoped in. Coming back to the game starts over, not scoped,
    /// which also puts "press to open, press to close" back in step.
    /// </summary>
    private bool TrackScope(CrosshairSettings? settings)
    {
        if (settings is not { HideWhenScoped: true })
        {
            _scope.Stop();
            return false;
        }

        _scope.Start(settings.ScopeKey, settings.ScopeMode);
        return _scope.IsScoped;
    }

    /// <summary>Status text for the profile open in the editor.</summary>
    private OverlayStatus StatusFor(GameProfile shown, GameProfile active, OverlayStatus activeStatus)
    {
        if (activeStatus == OverlayStatus.Testing)
        {
            return OverlayStatus.Testing;
        }

        if (!shown.Crosshair.Enabled)
        {
            return OverlayStatus.Off;
        }

        if (_suspended)
        {
            return OverlayStatus.Suspended;
        }

        return shown == active ? activeStatus : OverlayStatus.Waiting;
    }

    private void Watch(ref CrosshairSettings? field, CrosshairSettings? settings)
    {
        if (ReferenceEquals(field, settings))
        {
            return;
        }

        if (field is not null)
        {
            field.PropertyChanged -= OnSettingChanged;
        }

        field = settings;
        if (field is not null)
        {
            field.PropertyChanged += OnSettingChanged;
        }
    }

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e) => Refresh();
}
