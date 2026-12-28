using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Platform;

namespace GamerControlPanel.Core.Overlay;

/// <summary>
/// Checks the scope key once per system clock tick while started. It has its own small thread that
/// sleeps in between (and for good while stopped): measured at about 4 ms of processor time per
/// second, a third of what a .NET timer needs for the same. The UI thread is woken only when the
/// player scopes in or out.
/// </summary>
public sealed class ScopeWatcher : IDisposable
{
    /// <summary>About 1/64 s: quicker than a scope animation, and too short to miss a click.</summary>
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(15);

    private readonly Lock _lock = new();
    private readonly ScopeTracker _tracker = new();
    private readonly AutoResetEvent _wake = new(false);
    private Thread? _thread;
    private bool _disposed;
    private (int Key, ScopeMode Mode)? _watched;

    /// <summary><see cref="IsScoped"/> changed. Raised on a background thread.</summary>
    public event Action? Changed;

    /// <summary>Whether a key is down now. Replaceable, so tests press no real keys.</summary>
    public Func<int, bool> IsKeyDown { get; set; } = KeyState.IsDown;

    public bool IsRunning
    {
        get
        {
            lock (_lock)
            {
                return _watched is not null;
            }
        }
    }

    public bool IsScoped
    {
        get
        {
            lock (_lock)
            {
                return _watched is not null && _tracker.IsScoped;
            }
        }
    }

    /// <summary>Starts watching, not scoped. Does nothing if this key is already being watched.</summary>
    public void Start(int key, ScopeMode mode)
    {
        lock (_lock)
        {
            if (_watched == (key, mode))
            {
                return;
            }

            _watched = (key, mode);
            _tracker.Reset(mode, IsKeyDown(key));
            if (_thread is null)
            {
                _thread = new Thread(Run, maxStackSize: 256 * 1024) { IsBackground = true, Name = "Scope key" };
                _thread.Start();
            }
        }

        _wake.Set();
    }

    public void Stop()
    {
        lock (_lock)
        {
            _watched = null; // the thread goes to sleep after its next look
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _watched = null;
            _disposed = true;
        }

        _wake.Set();
        _thread?.Join();
        _wake.Dispose();
    }

    private void Run()
    {
        while (Check() is { } wait)
        {
            _wake.WaitOne(wait);
        }
    }

    /// <summary>One look at the key; returns how long to sleep, or null to end.</summary>
    private TimeSpan? Check()
    {
        bool changed;
        TimeSpan wait;
        lock (_lock)
        {
            if (_disposed)
            {
                return null;
            }

            wait = _watched is null ? Timeout.InfiniteTimeSpan : Interval;
            changed = _watched is { } watched && _tracker.Update(IsKeyDown(watched.Key));
        }

        if (changed)
        {
            Changed?.Invoke();
        }

        return wait;
    }
}
