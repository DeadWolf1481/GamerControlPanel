using GamerControlPanel.App.ViewModels;
using GamerControlPanel.Core.Detection;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Overlay;
using GamerControlPanel.Core.Platform;
using GamerControlPanel.Core.Stats;

namespace GamerControlPanel.App.Services;

/// <summary>
/// Play history: notes when a game starts and closes, how long it was in front, the highest
/// temperatures and the FPS the overlay saw. Takes no readings of its own: it only listens to
/// the game watcher and the overlay's readings, and writes one file when the game closes.
/// </summary>
internal sealed class SessionStatsCoordinator : IDisposable
{
    private static readonly TimeSpan MemoryInterval = TimeSpan.FromSeconds(30);

    private readonly GameWatcher _watcher;
    private readonly PerformanceOverlayCoordinator _overlay;
    private readonly SessionViewModel _session;
    private readonly AppLoadMonitor _load = new();
    private SessionAccumulator? _current;
    private GameProfile? _profile;
    private DateTime _lastMemory;

    public SessionStatsCoordinator(GameWatcher watcher, PerformanceOverlayCoordinator overlay, SessionViewModel session, PlayStatsStore store)
    {
        _watcher = watcher;
        _overlay = overlay;
        _session = session;
        Store = store;
        _watcher.GameStarted += OnGameStarted;
        _watcher.GameStopped += OnGameStopped;
        _watcher.ForegroundChanged += OnForegroundChanged;
        _overlay.Sampled += OnSampled;
    }

    /// <summary>A reading was added to the running session (raised on the UI thread).</summary>
    public event EventHandler? LiveChanged;

    public PlayStatsStore Store { get; }

    /// <summary>The session of the game that runs now, if any.</summary>
    public SessionAccumulator? Current => _current;

    public void Dispose()
    {
        _watcher.GameStarted -= OnGameStarted;
        _watcher.GameStopped -= OnGameStopped;
        _watcher.ForegroundChanged -= OnForegroundChanged;
        _overlay.Sampled -= OnSampled;

        // Closing the app while a game runs still keeps what was played so far.
        FinishCurrent();
    }

    private void OnGameStarted(object? sender, GameSession game)
    {
        FinishCurrent();
        var inFront = ScreenGeometry.ProcessIdOf(ScreenGeometry.ForegroundWindow) == game.ProcessId;
        _current = new SessionAccumulator(game.Game.Id, game.Game.Name, DateTimeOffset.Now, AppLoadMonitor.ProcessCpuTime(), inFront);
        _profile = _session.ActiveProfile.IsDefault ? null : _session.ActiveProfile; // set by the host just before
        _lastMemory = default;
        LiveChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnGameStopped(object? sender, GameSession game)
    {
        if (_current?.GameId == game.Game.Id)
        {
            FinishCurrent();
        }
    }

    private void OnForegroundChanged(object? sender, IntPtr window)
    {
        if (_current is not null && _watcher.Current is { } game)
        {
            _current.SetInFront(ScreenGeometry.ProcessIdOf(window) == game.ProcessId, DateTimeOffset.Now);
        }
    }

    private void OnSampled(PerformanceSample sample)
    {
        if (_current is null)
        {
            return;
        }

        _current.Add(sample);
        if (DateTime.UtcNow - _lastMemory >= MemoryInterval)
        {
            _lastMemory = DateTime.UtcNow;
            _current.AddAppMemory(_load.Sample().RamBytes);
        }

        LiveChanged?.Invoke(this, EventArgs.Empty);
    }

    private void FinishCurrent()
    {
        var current = _current;
        if (current is null)
        {
            return;
        }

        _current = null;
        current.AddAppMemory(_load.Sample().RamBytes);
        var record = current.Finish(DateTimeOffset.Now, AppLoadMonitor.ProcessCpuTime(), Environment.ProcessorCount, _profile?.Graphics.Preset.ToString());
        _profile = null;
        if (Store.Add(record))
        {
            Log.Info($"Session recorded: {record.GameName}, {record.Open:h\\:mm\\:ss} open, {record.Foreground:h\\:mm\\:ss} in front, " +
                $"GPU max {record.MaxGpuTemperature?.ToString("0") ?? "-"} °C, FPS avg {record.AverageFps?.ToString("0") ?? "-"}, " +
                $"app CPU {record.AppCpuPercent?.ToString("0.###") ?? "-"} %.");
        }

        LiveChanged?.Invoke(this, EventArgs.Empty);
    }
}
