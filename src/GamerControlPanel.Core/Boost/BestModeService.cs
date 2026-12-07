using GamerControlPanel.Core.Detection;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Restore;

namespace GamerControlPanel.Core.Boost;

/// <summary>
/// "Best Mode": prepares the PC for a game in one go and undoes it afterwards. Every change that
/// can be undone goes through the restore journal first (category "boost-*"), so it is reverted
/// when Best Mode turns off, when the app exits, or on the next start after a crash.
/// Calls may come from any thread; they run one at a time.
/// </summary>
public sealed class BestModeService
{
    public const string CategoryPrefix = "boost-";

    private readonly object _gate = new();
    private readonly RestoreCoordinator _restore;
    private readonly PowerModeService _power;
    private readonly WindowsGameModeSetting _gameMode;
    private readonly ProcessPriorityService _priority;
    private readonly IDesktopInspector _inspector;
    private readonly AppCloser _closer = new();
    private readonly int _sessionId = Environment.ProcessId is var pid && BoostNative.ProcessIdToSessionId(pid, out var session) ? session : 0;
    private List<ClosedApp> _closed = [];
    private bool _reopen;
    private bool _shutDown;

    public BestModeService(
        RestoreCoordinator restore,
        PowerModeService power,
        WindowsGameModeSetting gameMode,
        ProcessPriorityService priority,
        IDesktopInspector inspector)
    {
        _restore = restore;
        _power = power;
        _gameMode = gameMode;
        _priority = priority;
        _inspector = inspector;
    }

    /// <summary>How long a closed app gets to exit by itself before it is ended.</summary>
    public TimeSpan CloseGracePeriod { get; init; } = AppCloser.DefaultGracePeriod;

    public bool IsActive { get; private set; }

    public static bool IsBoostEntry(RestoreEntry entry) => entry.Category.StartsWith(CategoryPrefix, StringComparison.Ordinal);

    /// <param name="gameExes">Exes of all known games (never lowered or closed); taken on the UI thread.</param>
    public IReadOnlyList<BestModeStep> Activate(BestModePlan plan, BestModeGame? game, ISet<string> gameExes)
    {
        lock (_gate)
        {
            if (_shutDown)
            {
                return []; // the app is exiting: change nothing any more
            }

            IsActive = true;
            _reopen = plan.ReopenClosedApps;
            var steps = new List<BestModeStep>();
            var games = new HashSet<string>(gameExes, StringComparer.OrdinalIgnoreCase);
            if (game is not null)
            {
                games.Add(game.ExeName);
            }

            var processes = _inspector.GetProcesses();
            if (plan.CloseApps)
            {
                var (step, closed) = _closer.Close(Allowed(plan.CloseExes, games), processes, _sessionId, CloseGracePeriod);
                steps.Add(step);
                _closed.AddRange(closed.Where(c => !_closed.Exists(k => string.Equals(k.ExeName, c.ExeName, StringComparison.OrdinalIgnoreCase))));
                if (closed.Count > 0)
                {
                    processes = _inspector.GetProcesses();
                }
            }

            if (plan.LowerApps)
            {
                steps.Add(_priority.LowerApps(Allowed(plan.LowerExes, games), processes, _sessionId));
            }

            if (plan.PowerMode)
            {
                steps.Add(_power.Apply());
            }

            if (plan.GameMode)
            {
                steps.Add(_gameMode.Apply());
            }

            if (game is { RaisePriority: true })
            {
                steps.Add(_priority.RaiseGame(game));
            }

            if (plan.PurgeStandby)
            {
                steps.Add(SystemCleanup.PurgeStandbyList());
            }

            if (plan.CleanTemp)
            {
                steps.Add(SystemCleanup.CleanTemp());
            }

            Log.Info("Best Mode on" + (game is null ? " (by hand)" : $" for {game.Name}") + ": "
                + string.Join(", ", steps.Select(s => $"{s.Item}={s.Result}")));
            return steps;
        }
    }

    /// <summary>Best Mode is already on (turned on by hand) and a game starts: only its priority is added.</summary>
    public BestModeStep? ApplyGamePriority(BestModeGame game)
    {
        if (!game.RaisePriority)
        {
            return null;
        }

        lock (_gate)
        {
            if (_shutDown)
            {
                return null;
            }

            return _priority.RaiseGame(game);
        }
    }

    /// <summary>
    /// App exit: puts everything back (waits for a change in progress to finish first) and
    /// refuses any later request.
    /// </summary>
    public void ShutDown()
    {
        lock (_gate)
        {
            _shutDown = true;
            if (IsActive)
            {
                Deactivate();
            }
        }
    }

    /// <summary>Puts everything back and starts the closed apps again (if chosen).</summary>
    public IReadOnlyList<BestModeStep> Deactivate()
    {
        lock (_gate)
        {
            var steps = new List<BestModeStep>();
            var report = _restore.RestoreAll(IsBoostEntry);
            var result = !report.AllRestored ? BestModeResult.Failed
                : report.Restored == 0 ? BestModeResult.NothingToDo
                : BestModeResult.Applied;
            steps.Add(new BestModeStep(BestModeItem.Restore, result)
            {
                Count = report.Restored,
                Names = [.. report.Failed, .. report.Unhandled],
            });

            if (_reopen && _closed.Count > 0)
            {
                steps.Add(AppCloser.Reopen(_closed, _inspector.GetProcesses()));
            }

            _closed = [];
            IsActive = false;
            Log.Info($"Best Mode off: {report.Restored} change(s) reverted, {report.Failed.Count} failed.");
            return steps;
        }
    }

    private static string[] Allowed(IReadOnlyList<string> exes, ISet<string> games) =>
        exes.Where(e => !games.Contains(e) && !ProtectedProcesses.IsProtected(e)).ToArray();
}
