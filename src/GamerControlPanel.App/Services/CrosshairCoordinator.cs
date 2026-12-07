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
/// <item>The desktop profile's crosshair shows in the middle of the primary screen all the time
/// (useful for games the app does not recognize).</item>
/// <item>The shortcut hides it until pressed again; "test" shows a profile's crosshair for 5 s.</item>
/// </list>
/// Nothing here polls: it reacts to foreground changes, game start/stop and setting changes.
/// </summary>
internal sealed class CrosshairCoordinator : IDisposable
{
    private static readonly TimeSpan TestDuration = TimeSpan.FromSeconds(5);

    private readonly CrosshairOverlay _overlay;
    private readonly SessionViewModel _session;
    private readonly GameWatcher _watcher;
    private readonly ProfilesViewModel _profiles;
    private readonly CrosshairStateViewModel _state;
    private readonly Func<IntPtr> _mainWindow;
    private readonly DispatcherTimer _refreshTimer;
    private readonly DispatcherTimer _testTimer;
    private CrosshairSettings? _watchedActive;
    private CrosshairSettings? _watchedSelected;
    private CrosshairSettings? _test;
    private bool _suspended;
    private bool _started;

    public CrosshairCoordinator(
        CrosshairOverlay overlay, SessionViewModel session, GameWatcher watcher, ProfilesViewModel profiles,
        CrosshairStateViewModel state, Func<IntPtr> mainWindow)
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
        _refreshTimer.Stop();
        _testTimer.Stop();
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
    private CrosshairStatus ShowOrHide(GameProfile active)
    {
        if (_test is not null)
        {
            var (x, y) = ScreenGeometry.MonitorCenter(_mainWindow());
            _overlay.Show(_test, x, y);
            return CrosshairStatus.Testing;
        }

        var settings = active.Crosshair;
        if (!settings.Enabled)
        {
            _overlay.Hide();
            return CrosshairStatus.Off;
        }

        if (_suspended)
        {
            _overlay.Hide();
            return CrosshairStatus.Suspended;
        }

        var game = _watcher.Current;
        if (active.IsDefault || game is null)
        {
            // Desktop profile (or no game known): middle of the primary screen.
            var (x, y) = ScreenGeometry.MonitorCenter(IntPtr.Zero);
            _overlay.Show(settings, x, y);
            return CrosshairStatus.VisibleDesktop;
        }

        if (ScreenGeometry.ProcessIdOf(ScreenGeometry.ForegroundWindow) != game.ProcessId)
        {
            _overlay.Hide();
            return CrosshairStatus.Background;
        }

        if (!ScreenGeometry.TryGetClientCenter(game.Window, out var cx, out var cy))
        {
            (cx, cy) = ScreenGeometry.MonitorCenter(game.Window);
        }

        _overlay.Show(settings, cx, cy);
        _overlay.BringToTop(); // a game window may also be "always on top"
        return CrosshairStatus.Visible;
    }

    /// <summary>Status text for the profile open in the editor.</summary>
    private CrosshairStatus StatusFor(GameProfile shown, GameProfile active, CrosshairStatus activeStatus)
    {
        if (activeStatus == CrosshairStatus.Testing)
        {
            return CrosshairStatus.Testing;
        }

        if (!shown.Crosshair.Enabled)
        {
            return CrosshairStatus.Off;
        }

        if (_suspended)
        {
            return CrosshairStatus.Suspended;
        }

        return shown == active ? activeStatus
            : shown.IsDefault ? CrosshairStatus.VisibleDesktop
            : CrosshairStatus.Waiting;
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
