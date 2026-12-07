using GamerControlPanel.App.Interop;

namespace GamerControlPanel.App;

/// <summary>
/// Only one copy runs per Windows session. Starting the app again brings the running copy's
/// window to the front instead of starting a second background process. "--exit" asks the
/// running copy to quit cleanly (used by the installer and uninstaller).
/// </summary>
internal static class SingleInstance
{
    private const string MutexName = @"Local\GamerControlPanel.SingleInstance";
    private const string ActivateEventName = @"Local\GamerControlPanel.Activate";
    private const string ExitEventName = @"Local\GamerControlPanel.Exit";

    private static Mutex? _mutex;
    private static EventWaitHandle? _activateEvent;
    private static EventWaitHandle? _exitEvent;
    private static readonly List<RegisteredWaitHandle> WaitRegistrations = [];

    public static bool TryAcquire()
    {
        var mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew)
        {
            mutex.Dispose();
            return false;
        }

        _mutex = mutex;
        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        _exitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ExitEventName);
        return true;
    }

    /// <summary>Asks the already running copy to show its window.</summary>
    public static void SignalRunningInstance()
    {
        try
        {
            using var activate = EventWaitHandle.OpenExisting(ActivateEventName);
            Win32.AllowSetForegroundWindow(-1); // let the running copy take the foreground
            activate.Set();
        }
        catch (WaitHandleCannotBeOpenedException)
        {
            // The other copy is still starting or just exited.
        }
    }

    /// <summary>
    /// Asks the running copy to exit (it restores everything it changed) and waits until it
    /// has. Returns immediately when no copy is running.
    /// </summary>
    public static void RequestRunningInstanceExit(TimeSpan timeout)
    {
        try
        {
            using var exit = EventWaitHandle.OpenExisting(ExitEventName);
            using var mutex = Mutex.OpenExisting(MutexName);
            exit.Set();

            bool acquired;
            try
            {
                acquired = mutex.WaitOne(timeout); // released when the other copy exits
            }
            catch (AbandonedMutexException)
            {
                acquired = true; // the other copy ended without releasing: it is gone anyway
            }

            if (acquired)
            {
                mutex.ReleaseMutex();
            }
        }
        catch (WaitHandleCannotBeOpenedException)
        {
            // Nothing is running.
        }
    }

    /// <summary>Runs <paramref name="onActivate"/> (on a thread-pool thread) when signalled.</summary>
    public static void ListenForActivation(Action onActivate) => Listen(_activateEvent, onActivate);

    /// <summary>Runs <paramref name="onExit"/> (on a thread-pool thread) when "--exit" is used.</summary>
    public static void ListenForExit(Action onExit) => Listen(_exitEvent, onExit);

    public static void Release()
    {
        foreach (var registration in WaitRegistrations)
        {
            registration.Unregister(null);
        }

        WaitRegistrations.Clear();
        _activateEvent?.Dispose();
        _exitEvent?.Dispose();
        if (_mutex is not null)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Not owned by this thread; disposing is enough.
            }

            _mutex.Dispose();
            _mutex = null;
        }
    }

    private static void Listen(EventWaitHandle? handle, Action callback)
    {
        if (handle is null)
        {
            return;
        }

        WaitRegistrations.Add(ThreadPool.RegisterWaitForSingleObject(
            handle, (_, _) => callback(), null, Timeout.Infinite, executeOnlyOnce: false));
    }
}
