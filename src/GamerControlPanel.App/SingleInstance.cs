using System.Runtime.InteropServices;
using GamerControlPanel.App.Interop;
using GamerControlPanel.Core.Platform;
using Microsoft.Win32.SafeHandles;

namespace GamerControlPanel.App;

/// <summary>
/// Only one copy runs per Windows session. Starting the app again brings the running copy's
/// window to the front instead of starting a second background process. "--exit" asks the
/// running copy to quit cleanly (used by the installer and uninstaller).
/// <para>
/// The named objects grant access to the signed-in user explicitly, so a normal copy can still
/// reach a copy that runs as administrator (an elevated process would otherwise create them
/// with an administrators-only default ACL).
/// </para>
/// </summary>
internal static class SingleInstance
{
    private const string MutexName = @"Local\GamerControlPanel.SingleInstance";
    private const string ActivateEventName = @"Local\GamerControlPanel.Activate";
    private const string ExitEventName = @"Local\GamerControlPanel.Exit";

    private static NativeHandle? _mutex;
    private static NativeHandle? _activateEvent;
    private static NativeHandle? _exitEvent;
    private static readonly List<RegisteredWaitHandle> WaitRegistrations = [];

    /// <summary>
    /// Becomes the running copy. With <paramref name="wait"/>, keeps trying while another copy
    /// is exiting (used when the app restarts itself as administrator).
    /// </summary>
    public static bool TryAcquire(TimeSpan wait = default)
    {
        var deadline = Environment.TickCount64 + (long)wait.TotalMilliseconds;
        while (true)
        {
            var mutex = CreateNamed(MutexName, isMutex: true, out var createdNew);
            if (mutex is not null && createdNew)
            {
                _mutex = mutex;
                _activateEvent = CreateNamed(ActivateEventName, isMutex: false, out _);
                _exitEvent = CreateNamed(ExitEventName, isMutex: false, out _);
                return true;
            }

            mutex?.Dispose(); // exists (or exists but belongs to a copy we may not open)
            if (Environment.TickCount64 >= deadline)
            {
                return false;
            }

            Thread.Sleep(250);
        }
    }

    /// <summary>Asks the already running copy to show its window.</summary>
    public static void SignalRunningInstance()
    {
        using var activate = Open(ActivateEventName, EVENT_MODIFY_STATE);
        if (activate is null)
        {
            return; // the other copy is still starting or just exited
        }

        Win32.AllowSetForegroundWindow(-1); // let the running copy take the foreground
        SetEvent(activate.SafeWaitHandle);
    }

    /// <summary>
    /// Asks the running copy to exit (it restores everything it changed) and waits until it
    /// has. Returns immediately when no copy is running.
    /// </summary>
    public static void RequestRunningInstanceExit(TimeSpan timeout)
    {
        using var exit = Open(ExitEventName, EVENT_MODIFY_STATE);
        using var mutex = Open(MutexName, SYNCHRONIZE | MUTEX_MODIFY_STATE);
        if (exit is null || mutex is null)
        {
            return; // nothing is running
        }

        SetEvent(exit.SafeWaitHandle);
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
            ReleaseMutex(mutex.SafeWaitHandle);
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
        _activateEvent = null;
        _exitEvent?.Dispose();
        _exitEvent = null;
        if (_mutex is not null)
        {
            ReleaseMutex(_mutex.SafeWaitHandle); // fails harmlessly if not owned by this thread
            _mutex.Dispose();
            _mutex = null;
        }
    }

    private static void Listen(NativeHandle? handle, Action callback)
    {
        if (handle is null)
        {
            return;
        }

        WaitRegistrations.Add(ThreadPool.RegisterWaitForSingleObject(
            handle, (_, _) => callback(), null, Timeout.Infinite, executeOnlyOnce: false));
    }

    private static NativeHandle? CreateNamed(string name, bool isMutex, out bool createdNew)
    {
        createdNew = false;

        // SYSTEM, Administrators and the signed-in user get full access; nobody else.
        var sddl = $"D:(A;;GA;;;SY)(A;;GA;;;BA)(A;;GA;;;{Privileges.CurrentUserSid})";
        if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(sddl, 1, out var descriptor, out _))
        {
            descriptor = IntPtr.Zero; // fall back to the default ACL
        }

        try
        {
            var attributes = new SECURITY_ATTRIBUTES
            {
                nLength = Marshal.SizeOf<SECURITY_ATTRIBUTES>(),
                lpSecurityDescriptor = descriptor,
            };
            var handle = isMutex
                ? CreateMutexExW(ref attributes, name, CREATE_MUTEX_INITIAL_OWNER, MUTEX_ALL_ACCESS)
                : CreateEventExW(ref attributes, name, 0 /* auto-reset, not signalled */, EVENT_ALL_ACCESS);
            var error = Marshal.GetLastPInvokeError();
            if (handle.IsInvalid)
            {
                handle.Dispose();
                return null; // e.g. access denied: the object exists and belongs to someone else
            }

            createdNew = error != ERROR_ALREADY_EXISTS;
            return new NativeHandle(handle);
        }
        finally
        {
            if (descriptor != IntPtr.Zero)
            {
                LocalFree(descriptor);
            }
        }
    }

    private static NativeHandle? Open(string name, uint access)
    {
        var handle = name == MutexName ? OpenMutexW(access, false, name) : OpenEventW(access, false, name);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            return null;
        }

        return new NativeHandle(handle);
    }

    /// <summary>A kernel handle usable with <see cref="WaitHandle"/> APIs.</summary>
    private sealed class NativeHandle : WaitHandle
    {
        public NativeHandle(SafeWaitHandle handle) => SafeWaitHandle = handle;
    }

    private const uint CREATE_MUTEX_INITIAL_OWNER = 0x1;
    private const uint SYNCHRONIZE = 0x00100000;
    private const uint MUTEX_MODIFY_STATE = 0x0001;
    private const uint MUTEX_ALL_ACCESS = 0x001F0001;
    private const uint EVENT_MODIFY_STATE = 0x0002;
    private const uint EVENT_ALL_ACCESS = 0x001F0003;
    private const int ERROR_ALREADY_EXISTS = 183;

    [StructLayout(LayoutKind.Sequential)]
    private struct SECURITY_ATTRIBUTES
    {
        public int nLength;
        public IntPtr lpSecurityDescriptor;
        public int bInheritHandle;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptorW(string sddl, uint revision, out IntPtr descriptor, out uint size);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeWaitHandle CreateMutexExW(ref SECURITY_ATTRIBUTES attributes, string name, uint flags, uint access);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeWaitHandle CreateEventExW(ref SECURITY_ATTRIBUTES attributes, string name, uint flags, uint access);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeWaitHandle OpenMutexW(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, string name);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeWaitHandle OpenEventW(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, string name);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetEvent(SafeWaitHandle handle);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReleaseMutex(SafeWaitHandle handle);
}
