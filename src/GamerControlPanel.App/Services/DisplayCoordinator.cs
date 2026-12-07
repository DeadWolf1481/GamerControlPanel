using System.ComponentModel;
using System.Windows.Threading;
using GamerControlPanel.App.ViewModels;
using GamerControlPanel.Core.Display;
using GamerControlPanel.Core.Models;

namespace GamerControlPanel.App.Services;

/// <summary>
/// Decides which profile's display settings are on screen and applies them:
/// <list type="bullet">
/// <item>Only a running game's profile is applied; the desktop is never changed.</item>
/// <item>While editing a game profile's Display tab (no game running), that profile is
/// previewed live; leaving the tab or closing the window puts the screen back.</item>
/// <item>The global shortcut suspends everything until pressed again.</item>
/// </list>
/// Slider moves are coalesced (at most ~25 applies per second). While a game runs with
/// adjustments on, the ramp is re-checked every 3 s because some games reset it.
/// </summary>
internal sealed class DisplayCoordinator : IDisposable
{
    private readonly DisplayController _controller;
    private readonly SessionViewModel _session;
    private readonly MainViewModel _main;
    private readonly DisplayStateViewModel _state;
    private readonly DispatcherTimer _applyTimer;
    private readonly DispatcherTimer _reassertTimer;
    private DisplaySettings? _watched;
    private bool _windowOpen;
    private bool _started;

    public DisplayCoordinator(DisplayController controller, SessionViewModel session, MainViewModel main, DisplayStateViewModel state)
    {
        _controller = controller;
        _session = session;
        _main = main;
        _state = state;
        _applyTimer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(40) };
        _applyTimer.Tick += (_, _) =>
        {
            _applyTimer.Stop();
            ApplyNow();
        };
        _reassertTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(3) };
        _reassertTimer.Tick += (_, _) => _controller.Reassert();

        _session.PropertyChanged += (_, _) => Refresh();
        _main.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.SelectedNav))
            {
                Refresh();
            }
        };
        _main.Profiles.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(ProfilesViewModel.Selected) or nameof(ProfilesViewModel.SelectedTab))
            {
                Refresh();
            }
        };
    }

    public bool WindowOpen
    {
        get => _windowOpen;
        set
        {
            _windowOpen = value;
            Refresh();
        }
    }

    public void Start()
    {
        _started = true;
        Refresh();
    }

    public void ToggleSuspended()
    {
        _state.IsSuspended = !_state.IsSuspended;
        Refresh();
    }

    /// <summary>Display configuration changed (monitor plugged in, resolution...): apply again.</summary>
    public void OnDisplayChanged()
    {
        if (_controller.IsActive)
        {
            ScheduleApply();
        }
    }

    public void Dispose()
    {
        _applyTimer.Stop();
        _reassertTimer.Stop();
        Watch(null);
        _controller.Reset();
    }

    private DisplaySettings? Effective()
    {
        if (_state.IsSuspended)
        {
            return null;
        }

        // Editing a game profile's Display tab (no game running): preview it while the tab is open.
        var profiles = _main.Profiles;
        var previewing = _windowOpen && !_session.IsInGame && _main.SelectedNav.Page == profiles
                         && profiles.SelectedTab == 0 && profiles.Selected is { IsDefault: false };
        _state.IsPreview = previewing;
        if (previewing)
        {
            return profiles.Selected!.Display;
        }

        // The desktop is never changed: only a running game's profile is applied.
        return _session.IsInGame && !_session.ActiveProfile.IsDefault ? _session.ActiveProfile.Display : null;
    }

    private void Refresh()
    {
        if (!_started)
        {
            return;
        }

        Watch(Effective());
        ScheduleApply();
    }

    private void Watch(DisplaySettings? settings)
    {
        if (ReferenceEquals(settings, _watched))
        {
            return;
        }

        if (_watched is not null)
        {
            _watched.PropertyChanged -= OnSettingChanged;
        }

        _watched = settings;
        if (_watched is not null)
        {
            _watched.PropertyChanged += OnSettingChanged;
        }
    }

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e) => ScheduleApply();

    private void ScheduleApply()
    {
        if (!_applyTimer.IsEnabled)
        {
            _applyTimer.Start();
        }
    }

    private void ApplyNow()
    {
        var result = _controller.Apply(_watched);
        _state.Result = result;

        var reassert = _session.IsInGame && _controller.IsActive;
        if (reassert && !_reassertTimer.IsEnabled)
        {
            _reassertTimer.Start();
        }
        else if (!reassert)
        {
            _reassertTimer.Stop();
        }
    }
}
