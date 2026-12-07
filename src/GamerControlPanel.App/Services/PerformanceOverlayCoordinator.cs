using System.ComponentModel;
using System.Windows.Threading;
using GamerControlPanel.App.Overlay;
using GamerControlPanel.App.ViewModels;
using GamerControlPanel.Core.Detection;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Fps;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Overlay;
using GamerControlPanel.Core.Platform;
using GamerControlPanel.Core.Sensors;
using GamerControlPanel.Core.Stats;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.App.Services;

/// <summary>
/// The FPS / temperature / usage overlay:
/// <list type="bullet">
/// <item>Shown only while the game whose profile turns it on is in front, in the chosen corner
/// of the game's window. Never on the desktop.</item>
/// <item>Sensors are read every 1-2 s (setting) and only while it is visible; the FPS counter
/// and the sensor library are started when that game starts and released when it closes.</item>
/// <item>The bitmap is redrawn only when a shown value changes.</item>
/// <item>For the play history (setting, on by default) the graphics card temperature is also read
/// every 5 s while a game runs, using the same sensor instance; nothing runs without a game.</item>
/// </list>
/// </summary>
internal sealed class PerformanceOverlayCoordinator : IDisposable
{
    private static readonly TimeSpan TestDuration = TimeSpan.FromSeconds(5);
    private const int MarginPx = 12;

    /// <summary>How often temperatures are read for the play history when the overlay does not read them.</summary>
    public static readonly TimeSpan StatsInterval = TimeSpan.FromSeconds(5);

    private readonly SessionViewModel _session;
    private readonly GameWatcher _watcher;
    private readonly ProfilesViewModel _profiles;
    private readonly OverlayStateViewModel _state;
    private readonly SettingsService _settings;
    private readonly Func<IntPtr> _mainWindow;

    private readonly SystemUsage _system = new();
    private readonly AppLoadMonitor _appLoad = new();
    private readonly FpsCounter _fps = new();
    private readonly HardwareSensors _hardware = new();
    private readonly SemaphoreSlim _hardwareGate = new(1, 1); // the sensor library is single-threaded
    private readonly DispatcherTimer _sampleTimer;
    private readonly DispatcherTimer _testTimer;
    private readonly DispatcherTimer _statsTimer;
    private DateTime _lastHardwareRead;     // UTC; the overlay and the play history share readings
    private bool _statsSampling;

    private LayeredWindow? _window;
    private OverlaySettings? _watched;
    private OverlaySettings? _test;
    private HardwareReading _lastReading;
    private string? _renderedKey;
    private (int Width, int Height) _renderedSize;
    private (int X, int Y)? _position;
    private bool _suspended;
    private bool _sampling;
    private bool _started;
    private int _fpsProcess;                // game whose frames are counted (0 = none)
    private Task _fpsWork = Task.CompletedTask;
    private volatile bool _hardwareWanted;  // sensors should be open (checked after a slow open)
    private OverlaySettings? _selectedWatched;
    private OverlayStatus _loggedStatus;

    public PerformanceOverlayCoordinator(
        SessionViewModel session, GameWatcher watcher, ProfilesViewModel profiles, OverlayStateViewModel state,
        SettingsService settings, Func<IntPtr> mainWindow)
    {
        _session = session;
        _watcher = watcher;
        _profiles = profiles;
        _state = state;
        _settings = settings;
        _mainWindow = mainWindow;

        _sampleTimer = new DispatcherTimer(DispatcherPriority.Background);
        _sampleTimer.Tick += async (_, _) => await SampleAsync();
        _statsTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = StatsInterval };
        _statsTimer.Tick += async (_, _) => await SampleForStatsAsync();
        _testTimer = new DispatcherTimer { Interval = TestDuration };
        _testTimer.Tick += (_, _) =>
        {
            _testTimer.Stop();
            _test = null;
            Refresh();
        };

        _session.PropertyChanged += (_, _) => Refresh();
        _profiles.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProfilesViewModel.Selected))
            {
                WatchSelected();
                UpdateStatus(VisibleNow());
            }
        };
        WatchSelected();
        _watcher.ForegroundChanged += (_, _) => Refresh();
        _watcher.GameWindowChanged += (_, _) => Refresh();
        _settings.Current.PropertyChanged += OnAppSettingChanged;
    }

    /// <summary>A reading taken while a game runs (overlay or play-history sampling). Raised on the UI thread.</summary>
    public event Action<PerformanceSample>? Sampled;

    public bool IsVisible => _window?.IsVisible == true;

    public LayeredWindow? Window => _window;

    public void Start()
    {
        _started = true;
        Refresh();
    }

    public void ToggleSuspended()
    {
        _suspended = !_suspended;
        Refresh();
    }

    /// <summary>Shows <paramref name="settings"/> with live values in the screen center for 5 seconds.</summary>
    public void ShowTest(OverlaySettings settings)
    {
        _test = settings;
        _testTimer.Stop();
        _testTimer.Start();
        Refresh();
    }

    public void CancelTest()
    {
        _testTimer.Stop();
        _test = null;
        Refresh();
    }

    public void OnDisplayChanged() => Refresh();

    public void Dispose()
    {
        _sampleTimer.Stop();
        _statsTimer.Stop();
        _testTimer.Stop();
        Watch(null);
        _hardwareWanted = false;
        _fpsWork.Wait(TimeSpan.FromSeconds(3));
        _fps.Dispose();
        _hardwareGate.Wait();
        _hardware.Dispose();
        _hardwareGate.Release();
        _window?.Dispose();
        _window = null;
    }

    /// <summary>Re-evaluates resources, visibility and position (cheap; no sensor reads).</summary>
    private void Refresh()
    {
        if (!_started)
        {
            return;
        }

        var game = _watcher.Current;
        var active = _session.ActiveProfile;
        Watch(_test ?? (active.IsDefault ? null : active.Overlay));

        // Resources live while the game runs with the overlay on (or during a test); the sensors
        // also while a game runs and the play history records temperatures.
        var statsWanted = game is not null && _settings.Current.RecordSessionTemperature;
        var settings = _test ?? (game is not null && !active.IsDefault && active.Overlay.Enabled ? active.Overlay : null);
        if (settings is not null)
        {
            EnsureResources(settings, game?.ProcessId ?? 0, statsWanted);
        }
        else
        {
            ReleaseResources(statsWanted);
        }

        if (statsWanted && !_statsTimer.IsEnabled)
        {
            _statsTimer.Start();
        }
        else if (!statsWanted)
        {
            _statsTimer.Stop();
        }

        var visible = VisibleNow();
        UpdateStatus(visible);
        if (visible == OverlayStatus.Visible || visible == OverlayStatus.Testing)
        {
            _ = SampleAsync(); // show at once instead of waiting for the next tick
        }
        else
        {
            _window?.Hide();
        }
    }

    private OverlayStatus VisibleNow()
    {
        if (_test is not null)
        {
            return OverlayStatus.Testing;
        }

        var active = _session.ActiveProfile;
        var game = _watcher.Current;
        if (active.IsDefault || game is null || !active.Overlay.Enabled)
        {
            return active.Overlay.Enabled ? OverlayStatus.Waiting : OverlayStatus.Off;
        }

        if (_suspended)
        {
            return OverlayStatus.Suspended;
        }

        return ScreenGeometry.ProcessIdOf(ScreenGeometry.ForegroundWindow) == game.ProcessId ? OverlayStatus.Visible : OverlayStatus.Background;
    }

    private void UpdateStatus(OverlayStatus activeStatus)
    {
        if (activeStatus != _loggedStatus && _watcher.Current is not null)
        {
            Log.Info($"Performance overlay: {activeStatus}.");
        }

        _loggedStatus = activeStatus;
        var shown = _profiles.Selected ?? _session.ActiveProfile;
        _state.Status = activeStatus == OverlayStatus.Testing ? OverlayStatus.Testing
            : !shown.Overlay.Enabled ? OverlayStatus.Off
            : _suspended ? OverlayStatus.Suspended
            : shown == _session.ActiveProfile ? activeStatus
            : OverlayStatus.Waiting;
    }

    private void EnsureResources(OverlaySettings settings, int processId, bool statsWanted)
    {
        _sampleTimer.Interval = TimeSpan.FromSeconds(_settings.Current.SensorIntervalSeconds);
        if (!_sampleTimer.IsEnabled)
        {
            _sampleTimer.Start();
        }

        // FPS: one ETW session per game, started once (also when Windows refused it: no retry
        // loop; the next game or a permission change tries again).
        var fpsFor = settings.ShowFps ? processId : 0;
        if (fpsFor != _fpsProcess)
        {
            _fpsProcess = fpsFor;
            QueueFpsWork(() =>
            {
                if (fpsFor == 0)
                {
                    _fps.Stop();
                }
                else
                {
                    var state = _fps.Start(fpsFor);
                    Log.Info($"FPS counter: {state}.");
                }
            });
        }

        SetHardwareWanted(OverlayNeedsHardware(settings) || statsWanted);
    }

    private bool OverlayNeedsHardware(OverlaySettings settings) =>
        settings.ShowGpuLoad || settings.ShowGpuTemp || (settings.ShowCpuTemp && _settings.Current.CpuTemperatureEnabled);

    private void SetHardwareWanted(bool wanted)
    {
        if (wanted && !_hardwareWanted)
        {
            OpenHardwareInBackground();
        }
        else if (!wanted && _hardwareWanted)
        {
            CloseHardwareInBackground();
        }
    }

    private void ReleaseResources(bool statsWanted)
    {
        _sampleTimer.Stop();
        if (_fpsProcess != 0)
        {
            _fpsProcess = 0;
            QueueFpsWork(_fps.Stop);
        }

        SetHardwareWanted(statsWanted);
    }

    /// <summary>Starting/stopping the ETW session takes a moment: done off the UI thread, in order.</summary>
    private void QueueFpsWork(Action work) =>
        _fpsWork = _fpsWork.ContinueWith(_ => work(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);

    private void OpenHardwareInBackground()
    {
        _hardwareWanted = true;
        var vendor = _settings.Current.GpuVendor;
        var cpuTemperature = _settings.Current.CpuTemperatureEnabled;
        _ = Task.Run(async () =>
        {
            await _hardwareGate.WaitAsync();
            try
            {
                // Opening takes a moment; skip it if the game closed in the meantime.
                if (_hardwareWanted && !_hardware.IsOpen)
                {
                    _hardware.Open(vendor, cpuTemperature);
                }
            }
            finally
            {
                _hardwareGate.Release();
            }
        });
    }

    private void CloseHardwareInBackground()
    {
        _hardwareWanted = false;
        _lastReading = default;
        _ = Task.Run(async () =>
        {
            await _hardwareGate.WaitAsync();
            try
            {
                if (!_hardwareWanted && _hardware.IsOpen)
                {
                    _hardware.Close();
                }
            }
            finally
            {
                _hardwareGate.Release();
            }
        });
    }

    private async Task SampleAsync()
    {
        var status = VisibleNow();
        if (_sampling || (status != OverlayStatus.Visible && status != OverlayStatus.Testing))
        {
            return;
        }

        var settings = _test ?? _session.ActiveProfile.Overlay;
        var anchor = AnchorBounds(status);
        if (anchor is null)
        {
            _window?.Hide();
            return;
        }

        _sampling = true;
        try
        {
            // Sensors are read every tick only when the overlay shows them; for the play history
            // alone every few seconds is enough.
            if (_hardware.IsOpen && (OverlayNeedsHardware(settings) || StatsReadDue()))
            {
                _lastReading = await ReadHardwareAsync();
            }

            // Visibility may have changed while reading.
            status = VisibleNow();
            if (status != OverlayStatus.Visible && status != OverlayStatus.Testing)
            {
                _window?.Hide();
                return;
            }

            var lines = BuildLines(settings, out var fps);
            if (status == OverlayStatus.Visible)
            {
                RaiseSampled(fps);
            }

            Show(settings, lines, anchor.Value);
        }
        finally
        {
            _sampling = false;
        }
    }

    /// <summary>Play history: reads the sensors every few seconds while a game runs, also when
    /// the overlay is off or the game is in the background.</summary>
    private async Task SampleForStatsAsync()
    {
        if (_statsSampling || _sampling || _watcher.Current is null || !_hardware.IsOpen || !StatsReadDue())
        {
            return;
        }

        _statsSampling = true;
        try
        {
            _lastReading = await ReadHardwareAsync();
            if (_watcher.Current is not null && _hardwareWanted)
            {
                RaiseSampled(fps: null);
            }
        }
        finally
        {
            _statsSampling = false;
        }
    }

    private bool StatsReadDue() =>
        _settings.Current.RecordSessionTemperature && DateTime.UtcNow - _lastHardwareRead >= StatsInterval - TimeSpan.FromSeconds(1);

    private Task<HardwareReading> ReadHardwareAsync()
    {
        _lastHardwareRead = DateTime.UtcNow;
        return Task.Run(async () =>
        {
            await _hardwareGate.WaitAsync();
            try
            {
                return _hardware.IsOpen ? _hardware.Read() : default;
            }
            finally
            {
                _hardwareGate.Release();
            }
        });
    }

    private void RaiseSampled(double? fps)
    {
        if (Sampled is null || _test is not null || _watcher.Current is null)
        {
            return;
        }

        var cpu = _settings.Current.CpuTemperatureEnabled ? _lastReading.CpuTemperature : null;
        Sampled(new PerformanceSample(fps, _lastReading.GpuTemperature, cpu, _lastReading.GpuLoad));
    }

    private (int Left, int Top, int Right, int Bottom, IntPtr Window)? AnchorBounds(OverlayStatus status)
    {
        if (status == OverlayStatus.Testing)
        {
            var main = _mainWindow();
            var (l, t, r, b) = ScreenGeometry.MonitorBounds(main);
            return (l, t, r, b, main);
        }

        var game = _watcher.Current;
        if (game is null)
        {
            return null;
        }

        if (ScreenGeometry.TryGetClientBounds(game.Window, out var bounds))
        {
            return (bounds.Left, bounds.Top, bounds.Right, bounds.Bottom, game.Window);
        }

        var (ml, mt, mr, mb) = ScreenGeometry.MonitorBounds(game.Window);
        return (ml, mt, mr, mb, game.Window);
    }

    private List<OverlayLine> BuildLines(OverlaySettings s, out double? fps)
    {
        var culture = Localizer.Instance.Culture;
        string Percent(double? value) => value is { } v ? Localizer.Format("Format.Percent", v.ToString("0", culture)) : "—";
        string Temp(float? value) => value is { } v ? v.ToString("0", culture) + "°C" : "—";

        fps = null;
        var lines = new List<OverlayLine>(5);
        if (s.ShowFps)
        {
            fps = _fps.CurrentFps();
            lines.Add(new OverlayLine("FPS", fps is { } value ? value.ToString("0", culture) : "—", Highlight: true));
        }

        var cpuParts = new List<string>(2);
        if (s.ShowCpuLoad)
        {
            cpuParts.Add(Percent(_system.SampleCpuPercent()));
        }

        if (s.ShowCpuTemp && _settings.Current.CpuTemperatureEnabled)
        {
            cpuParts.Add(Temp(_lastReading.CpuTemperature));
        }

        if (cpuParts.Count > 0)
        {
            lines.Add(new OverlayLine("CPU", string.Join("  ", cpuParts)));
        }

        var gpuParts = new List<string>(2);
        if (s.ShowGpuLoad)
        {
            gpuParts.Add(Percent(_lastReading.GpuLoad));
        }

        if (s.ShowGpuTemp)
        {
            gpuParts.Add(Temp(_lastReading.GpuTemperature));
        }

        if (gpuParts.Count > 0)
        {
            lines.Add(new OverlayLine("GPU", string.Join("  ", gpuParts)));
        }

        if (s.ShowRam && SystemUsage.Memory() is { } memory)
        {
            lines.Add(new OverlayLine("RAM", $"{memory.UsedGb.ToString("0.0", culture)} / {memory.TotalGb.ToString("0", culture)} GB"));
        }

        if (s.ShowAppLoad)
        {
            var load = _appLoad.Sample();
            lines.Add(new OverlayLine(Localizer.Get("Overlay.LineApp"),
                $"{Percent(load.CpuPercent)}  {Localizer.Format("Format.Megabytes", (load.RamBytes / 1048576.0).ToString("0", culture))}"));
        }

        return lines;
    }

    private void Show(OverlaySettings settings, List<OverlayLine> lines, (int Left, int Top, int Right, int Bottom, IntPtr Window) anchor)
    {
        if (lines.Count == 0)
        {
            _window?.Hide();
            return;
        }

        _window ??= new LayeredWindow("Gamer Control Panel overlay");
        var scale = ScreenGeometry.ScaleOf(anchor.Window) * settings.Scale / 100.0;
        var key = string.Join('\n', lines.Select(l => l.Label + "\t" + l.Value)) + $"|{scale:0.00}|{settings.BackgroundOpacity}";

        var size = _renderedSize;
        uint[]? pixels = null;
        if (key != _renderedKey)
        {
            var rendered = PerformanceOverlayRenderer.Render(lines, scale, settings.BackgroundOpacity);
            size = (rendered.Width, rendered.Height);
            pixels = rendered.Pixels;
        }

        var margin = (int)Math.Round(MarginPx * scale);
        var x = settings.Position is OverlayPosition.TopRight or OverlayPosition.BottomRight ? anchor.Right - margin - size.Width : anchor.Left + margin;
        var y = settings.Position is OverlayPosition.BottomLeft or OverlayPosition.BottomRight ? anchor.Bottom - margin - size.Height : anchor.Top + margin;

        if (pixels is not null)
        {
            if (_window.SetContent(x, y, size.Width, size.Height, pixels))
            {
                _renderedKey = key;
                _renderedSize = size;
            }
        }
        else if (_position != (x, y))
        {
            _window.Move(x, y);
        }

        _position = (x, y);
        if (!_window.IsVisible)
        {
            _window.Show();
        }
        else
        {
            _window.BringToTop();
        }
    }

    private void Watch(OverlaySettings? settings)
    {
        if (ReferenceEquals(settings, _watched))
        {
            return;
        }

        if (_watched is not null)
        {
            _watched.PropertyChanged -= OnOverlaySettingChanged;
        }

        _watched = settings;
        if (_watched is not null)
        {
            _watched.PropertyChanged += OnOverlaySettingChanged;
        }
    }

    private void OnOverlaySettingChanged(object? sender, PropertyChangedEventArgs e) => Refresh();

    /// <summary>The Overlay tab shows the selected profile's status, so follow its switch too.</summary>
    private void WatchSelected()
    {
        var settings = _profiles.Selected?.Overlay;
        if (ReferenceEquals(settings, _selectedWatched))
        {
            return;
        }

        if (_selectedWatched is not null)
        {
            _selectedWatched.PropertyChanged -= OnSelectedSettingChanged;
        }

        _selectedWatched = settings;
        if (_selectedWatched is not null)
        {
            _selectedWatched.PropertyChanged += OnSelectedSettingChanged;
        }
    }

    private void OnSelectedSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OverlaySettings.Enabled))
        {
            UpdateStatus(VisibleNow());
        }
    }

    private void OnAppSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppSettings.GpuVendor) or nameof(AppSettings.CpuTemperatureEnabled))
        {
            // Re-open the sensors with the new choice (the refresh opens them again if needed).
            if (_hardwareWanted)
            {
                CloseHardwareInBackground();
            }

            Refresh();
        }
        else if (e.PropertyName == nameof(AppSettings.SensorIntervalSeconds))
        {
            _sampleTimer.Interval = TimeSpan.FromSeconds(_settings.Current.SensorIntervalSeconds);
        }
        else if (e.PropertyName == nameof(AppSettings.RecordSessionTemperature))
        {
            Refresh();
        }
    }
}
