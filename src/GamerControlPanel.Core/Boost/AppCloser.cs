using System.Diagnostics;
using GamerControlPanel.Core.Detection;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Platform;
using Microsoft.Win32.SafeHandles;

namespace GamerControlPanel.Core.Boost;

/// <summary>An app Best Mode closed, so it can be started again afterwards.</summary>
public sealed record ClosedApp(string ExeName, string? Path);

/// <summary>
/// Closes the apps the user marked "Close": first politely (the same message as clicking the
/// window's X), then, for apps that keep running (most chat and music apps only hide in the
/// tray), the process is ended after a grace period. Only the user's own apps in this session.
/// </summary>
public sealed class AppCloser
{
    public static readonly TimeSpan DefaultGracePeriod = TimeSpan.FromSeconds(5);

    public (BestModeStep Step, IReadOnlyList<ClosedApp> Closed) Close(
        IReadOnlyCollection<string> exeNames, IReadOnlyList<ProcessEntry> processes, int sessionId, TimeSpan gracePeriod)
    {
        if (exeNames.Count == 0)
        {
            return (new BestModeStep(BestModeItem.CloseApps, BestModeResult.NothingToDo) { Note = "BestMode.Note.NoAppsChosen" }, []);
        }

        var wanted = new HashSet<string>(exeNames, StringComparer.OrdinalIgnoreCase);
        var targets = new List<(ProcessEntry Entry, SafeProcessHandle Handle)>();
        var denied = 0;
        foreach (var process in processes)
        {
            if (!wanted.Contains(process.ExeName) || ProtectedProcesses.IsProtected(process.ExeName) || !BoostNative.IsInSession(process.ProcessId, sessionId))
            {
                continue;
            }

            // Holding the handle pins this exact process: a new one with the same id cannot be hit.
            var handle = BoostNative.OpenProcess(
                BoostNative.PROCESS_QUERY_LIMITED_INFORMATION | BoostNative.PROCESS_TERMINATE | BoostNative.SYNCHRONIZE, false, process.ProcessId);
            if (handle.IsInvalid)
            {
                handle.Dispose();
                denied++;
                continue;
            }

            targets.Add((process, handle));
        }

        if (targets.Count == 0)
        {
            var result = denied > 0 ? BestModeResult.Failed : BestModeResult.NothingToDo;
            return (new BestModeStep(BestModeItem.CloseApps, result) { Note = denied > 0 ? "BestMode.Note.SomeDenied" : "BestMode.Note.NoneRunning" }, []);
        }

        try
        {
            return CloseTargets(targets, gracePeriod, denied);
        }
        finally
        {
            foreach (var (_, handle) in targets)
            {
                handle.Dispose();
            }
        }
    }

    private static (BestModeStep, IReadOnlyList<ClosedApp>) CloseTargets(
        List<(ProcessEntry Entry, SafeProcessHandle Handle)> targets, TimeSpan gracePeriod, int denied)
    {
        // Remember where each app lives (prefer the process that owns a window: the main one).
        var windows = BoostNative.GetAppWindows();
        var closed = new Dictionary<string, ClosedApp>(StringComparer.OrdinalIgnoreCase);
        foreach (var (entry, handle) in targets.OrderByDescending(t => windows.ContainsKey(t.Entry.ProcessId)))
        {
            if (!closed.ContainsKey(entry.ExeName))
            {
                closed[entry.ExeName] = new ClosedApp(entry.ExeName, BoostNative.GetImagePath(handle));
            }
        }

        // 1) Ask nicely: WM_CLOSE to every app window, like clicking X.
        foreach (var (entry, _) in targets)
        {
            if (windows.TryGetValue(entry.ProcessId, out var list))
            {
                foreach (var window in list)
                {
                    BoostNative.PostMessage(window, BoostNative.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                }
            }
        }

        // 2) Wait for them to exit.
        var deadline = Stopwatch.StartNew();
        foreach (var (_, handle) in targets)
        {
            var left = gracePeriod - deadline.Elapsed;
            BoostNative.WaitForSingleObject(handle, (uint)Math.Max(0, left.TotalMilliseconds));
        }

        // 3) End what is still running (apps that only hid in the tray).
        var failed = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (entry, handle) in targets)
        {
            if (BoostNative.WaitForSingleObject(handle, 0) == 0)
            {
                continue; // exited
            }

            if (!BoostNative.TerminateProcess(handle, 1) || BoostNative.WaitForSingleObject(handle, 2000) != 0)
            {
                failed.Add(entry.ExeName);
            }
        }

        foreach (var name in failed)
        {
            closed.Remove(name);
        }

        Log.Info($"Best Mode closed: {string.Join(", ", closed.Keys)}" + (failed.Count > 0 ? $"; could not close: {string.Join(", ", failed)}" : ""));
        var step = closed.Count == 0
            ? new BestModeStep(BestModeItem.CloseApps, BestModeResult.Failed) { Names = failed.ToArray() }
            : new BestModeStep(BestModeItem.CloseApps, BestModeResult.Applied)
            {
                Names = closed.Keys.Order(StringComparer.OrdinalIgnoreCase).ToArray(),
                Note = failed.Count > 0 || denied > 0 ? "BestMode.Note.SomeNotClosed" : null,
            };
        return (step, closed.Values.ToArray());
    }

    /// <summary>
    /// Starts closed apps again (those not already running). When this app runs as administrator
    /// the apps are started through Explorer, so they run as the normal user like before.
    /// </summary>
    public static BestModeStep Reopen(IReadOnlyList<ClosedApp> apps, IReadOnlyList<ProcessEntry> processes)
    {
        var running = new HashSet<string>(processes.Select(p => p.ExeName), StringComparer.OrdinalIgnoreCase);
        var started = new List<string>();
        var failed = new List<string>();
        foreach (var app in apps)
        {
            if (running.Contains(app.ExeName))
            {
                continue;
            }

            if (app.Path is not { } path || !File.Exists(path))
            {
                failed.Add(app.ExeName);
                continue;
            }

            try
            {
                var start = Elevation.IsElevated
                    ? new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"\"{path}\"")
                    : new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(path) ?? "" };
                StartAtNormalPriority(start);
                started.Add(app.ExeName);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
            {
                Log.Warn($"Could not start {app.ExeName} again.", ex);
                failed.Add(app.ExeName);
            }
        }

        if (started.Count == 0 && failed.Count == 0)
        {
            return new BestModeStep(BestModeItem.ReopenApps, BestModeResult.NothingToDo);
        }

        return new BestModeStep(BestModeItem.ReopenApps, started.Count > 0 ? BestModeResult.Applied : BestModeResult.Failed)
        {
            Names = started.Count > 0 ? started : failed,
            Note = started.Count > 0 && failed.Count > 0 ? "BestMode.Note.SomeNotReopened" : null,
        };
    }

    private static readonly object StartGate = new();

    /// <summary>
    /// This app runs at below-normal priority, and Windows gives a new process its creator's
    /// below-normal priority. So for the moment of starting, this app goes back to normal; the
    /// started app (e.g. Discord) then runs at normal priority as if the user had opened it.
    /// </summary>
    internal static void StartAtNormalPriority(ProcessStartInfo start)
    {
        lock (StartGate)
        {
            using var self = Process.GetCurrentProcess();
            var own = self.PriorityClass;
            var lowered = own is ProcessPriorityClass.BelowNormal or ProcessPriorityClass.Idle;
            if (lowered)
            {
                self.PriorityClass = ProcessPriorityClass.Normal;
            }

            try
            {
                using var process = Process.Start(start);
            }
            finally
            {
                if (lowered)
                {
                    self.PriorityClass = own;
                }
            }
        }
    }
}
