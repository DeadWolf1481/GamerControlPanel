using System.Runtime.InteropServices;
using System.Text;

namespace GamerControlPanel.Core.Detection;

public sealed record ProcessEntry(int ProcessId, string ExeName);

/// <summary>What the game watcher needs to know about the desktop. Faked in tests.</summary>
public interface IDesktopInspector
{
    /// <summary>All running processes (id + exe file name).</summary>
    IReadOnlyList<ProcessEntry> GetProcesses();

    int GetWindowProcessId(IntPtr window);

    string GetWindowTitle(IntPtr window);

    bool IsWindowAlive(IntPtr window);

    /// <summary>A visible, unowned top-level window of the process, or zero.</summary>
    IntPtr FindMainWindow(int processId);
}

/// <summary>
/// Reads the process list and window information WITHOUT opening any process handle:
/// the process list comes from a Toolhelp snapshot (the same list Task Manager reads) and the
/// rest from the window manager. Nothing is injected into or read from a game's memory, which
/// keeps this safe with anti-cheat systems.
/// </summary>
public sealed class WindowsDesktopInspector : IDesktopInspector
{
    public IReadOnlyList<ProcessEntry> GetProcesses()
    {
        var result = new List<ProcessEntry>(400);
        var snapshot = Native.CreateToolhelp32Snapshot(Native.TH32CS_SNAPPROCESS, 0);
        if (snapshot == Native.InvalidHandle)
        {
            return result;
        }

        try
        {
            var entry = new Native.PROCESSENTRY32W { dwSize = (uint)Marshal.SizeOf<Native.PROCESSENTRY32W>() };
            if (!Native.Process32First(snapshot, ref entry))
            {
                return result;
            }

            do
            {
                result.Add(new ProcessEntry((int)entry.th32ProcessID, entry.szExeFile));
            }
            while (Native.Process32Next(snapshot, ref entry));
        }
        finally
        {
            Native.CloseHandle(snapshot);
        }

        return result;
    }

    public int GetWindowProcessId(IntPtr window)
    {
        Native.GetWindowThreadProcessId(window, out var processId);
        return (int)processId;
    }

    public string GetWindowTitle(IntPtr window)
    {
        // InternalGetWindowText never sends a message to the window's process.
        var buffer = new StringBuilder(256);
        var length = Native.InternalGetWindowText(window, buffer, buffer.Capacity);
        return length > 0 ? buffer.ToString(0, length) : "";
    }

    public bool IsWindowAlive(IntPtr window) => window != IntPtr.Zero && Native.IsWindow(window);

    public IntPtr FindMainWindow(int processId)
    {
        var found = IntPtr.Zero;
        Native.EnumWindows((window, _) =>
        {
            Native.GetWindowThreadProcessId(window, out var pid);
            if (pid == processId && Native.IsWindowVisible(window) && Native.GetWindow(window, Native.GW_OWNER) == IntPtr.Zero)
            {
                found = window;
                return false; // stop
            }

            return true;
        }, IntPtr.Zero);
        return found;
    }

    internal static class Native
    {
        internal const uint TH32CS_SNAPPROCESS = 0x2;
        internal const uint GW_OWNER = 4;
        internal static readonly IntPtr InvalidHandle = new(-1);

        internal delegate bool EnumWindowsProc(IntPtr window, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct PROCESSENTRY32W
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID;
            public uint cntThreads;
            public uint th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExeFile;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool Process32First(IntPtr snapshot, ref PROCESSENTRY32W entry);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool Process32Next(IntPtr snapshot, ref PROCESSENTRY32W entry);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CloseHandle(IntPtr handle);

        [DllImport("user32.dll")]
        internal static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern int InternalGetWindowText(IntPtr window, StringBuilder text, int maxCount);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsWindow(IntPtr window);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetWindow(IntPtr window, uint command);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
    }
}
