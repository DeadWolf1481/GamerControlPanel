using System.Runtime.InteropServices;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.Core.Detection;

/// <summary>A program that came to the front but is not a known game.</summary>
public sealed record ForegroundApp(string ExeName, string Title);

public sealed class GameSession
{
    public required GameDefinition Game { get; init; }

    public required int ProcessId { get; init; }

    public required string ExeName { get; init; }

    public required IntPtr Window { get; set; }

    public DateTimeOffset StartedAt { get; init; } = DateTimeOffset.Now;
}

/// <summary>
/// Notices when a known game starts and stops, with almost no work:
/// <list type="bullet">
/// <item>Start: Windows tells us when the foreground window changes (an out-of-context
/// WinEvent: delivered to our process, nothing is injected anywhere). Only then is the process
/// list read once.</item>
/// <item>Stop: while a game runs, every 2 s one call checks whether its window still exists.
/// Only if it is gone is the process list read again.</item>
/// <item>No game: no timer runs at all.</item>
/// </list>
/// Call <see cref="Start"/> on a thread with a message loop (the UI thread); events are raised
/// on that thread.
/// </summary>
public sealed class GameWatcher : IDisposable
{
    public static readonly TimeSpan DefaultCheckInterval = TimeSpan.FromSeconds(2);

    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    private const uint WINEVENT_SKIPOWNPROCESS = 0x0002;

    private readonly GameCatalog _catalog;
    private readonly IDesktopInspector _desktop;
    private readonly TimeSpan _checkInterval;
    private SynchronizationContext? _context;
    private WinEventDelegate? _hookCallback; // kept in a field so the GC does not collect it
    private IntPtr _hook;
    private Timer? _timer;

    public GameWatcher(GameCatalog catalog, IDesktopInspector desktop, TimeSpan? checkInterval = null)
    {
        _catalog = catalog;
        _desktop = desktop;
        _checkInterval = checkInterval ?? DefaultCheckInterval;
    }

    private delegate void WinEventDelegate(IntPtr hook, uint eventType, IntPtr window, int objectId, int childId, uint threadId, uint time);

    public event EventHandler<GameSession>? GameStarted;

    public event EventHandler<GameSession>? GameStopped;

    /// <summary>Any window came to the foreground (used to hide overlays when the game is behind).</summary>
    public event EventHandler<IntPtr>? ForegroundChanged;

    /// <summary>The running game replaced its window (overlays re-position).</summary>
    public event EventHandler<GameSession>? GameWindowChanged;

    public GameSession? Current { get; private set; }

    /// <summary>
    /// The last program in front that is not a known game. Lets the user add a game the app did
    /// not recognize: start it, come back, and add it in one click.
    /// </summary>
    public ForegroundApp? LastUnknownForeground { get; private set; }

    public bool IsStarted { get; private set; }

    public void Start()
    {
        if (IsStarted)
        {
            return;
        }

        IsStarted = true;
        _context = SynchronizationContext.Current;
        _hookCallback = OnWinEvent;
        _hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _hookCallback, 0, 0,
            WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
        if (_hook == IntPtr.Zero)
        {
            Log.Warn("Could not watch foreground changes; games are only detected at start-up.");
        }

        ScanRunningGames();
    }

    public void Stop()
    {
        if (!IsStarted)
        {
            return;
        }

        IsStarted = false;
        if (_hook != IntPtr.Zero)
        {
            UnhookWinEvent(_hook);
            _hook = IntPtr.Zero;
        }

        if (Current is not null)
        {
            EndSession();
        }
    }

    public void Dispose() => Stop();

    /// <summary>A window came to the foreground: is it a known game?</summary>
    internal void OnForegroundChanged(IntPtr window)
    {
        if (Current is not null || window == IntPtr.Zero)
        {
            return;
        }

        var processId = _desktop.GetWindowProcessId(window);
        if (processId == 0)
        {
            return;
        }

        var exeName = _desktop.GetProcesses().FirstOrDefault(p => p.ProcessId == processId)?.ExeName;
        if (exeName is null)
        {
            return;
        }

        var game = _catalog.Match(exeName, () => _desktop.GetWindowTitle(window));
        if (game is not null)
        {
            BeginSession(game, processId, exeName, window);
        }
        else if (NonGamePrograms.Classify(exeName) != NonGameKind.System)
        {
            // Windows' own windows (desktop, taskbar, Start) are never offered as a game.
            LastUnknownForeground = new ForegroundApp(exeName, _desktop.GetWindowTitle(window));
        }
    }

    /// <summary>Finds a game that was already running before the app started.</summary>
    internal void ScanRunningGames()
    {
        if (Current is not null)
        {
            return;
        }

        foreach (var process in _desktop.GetProcesses())
        {
            if (!_catalog.IsKnownExecutable(process.ExeName))
            {
                continue;
            }

            var window = _desktop.FindMainWindow(process.ProcessId);
            if (window == IntPtr.Zero)
            {
                continue;
            }

            var game = _catalog.Match(process.ExeName, () => _desktop.GetWindowTitle(window));
            if (game is not null)
            {
                BeginSession(game, process.ProcessId, process.ExeName, window);
                return;
            }
        }
    }

    /// <summary>Periodic check while a game runs: did it exit?</summary>
    internal void CheckSession()
    {
        var session = Current;
        if (session is null || _desktop.IsWindowAlive(session.Window))
        {
            return; // the usual case: one cheap call
        }

        // The window is gone: the game exited, or it re-created its window (for example when
        // switching display mode).
        var stillRunning = _desktop.GetProcesses().Any(p =>
            p.ProcessId == session.ProcessId && string.Equals(p.ExeName, session.ExeName, StringComparison.OrdinalIgnoreCase));
        if (!stillRunning)
        {
            EndSession();
            return;
        }

        var window = _desktop.FindMainWindow(session.ProcessId);
        if (window != IntPtr.Zero)
        {
            session.Window = window;
            GameWindowChanged?.Invoke(this, session);
        }
    }

    private void BeginSession(GameDefinition game, int processId, string exeName, IntPtr window)
    {
        var session = new GameSession { Game = game, ProcessId = processId, ExeName = exeName, Window = window };
        Current = session;
        Log.Info($"Game started: {game.Name} ({exeName}, pid {processId}).");
        _timer = new Timer(_ => Post(CheckSession), null, _checkInterval, _checkInterval);
        GameStarted?.Invoke(this, session);
    }

    private void EndSession()
    {
        var session = Current;
        _timer?.Dispose();
        _timer = null;
        Current = null;
        if (session is not null)
        {
            Log.Info($"Game stopped: {session.Game.Name}.");
            GameStopped?.Invoke(this, session);
        }
    }

    private void Post(Action action)
    {
        if (_context is null)
        {
            action();
        }
        else
        {
            _context.Post(_ => action(), null);
        }
    }

    private void OnWinEvent(IntPtr hook, uint eventType, IntPtr window, int objectId, int childId, uint threadId, uint time)
    {
        try
        {
            OnForegroundChanged(window);
            ForegroundChanged?.Invoke(this, window);
        }
        catch (Exception ex)
        {
            Log.Warn("Game detection failed for a foreground change.", ex);
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr module, WinEventDelegate callback,
        uint processId, uint threadId, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWinEvent(IntPtr hook);
}
