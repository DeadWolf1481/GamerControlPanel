using System.Runtime.InteropServices;

namespace GamerControlPanel.Core.Overlay;

/// <summary>
/// Where things are on screen, from the window manager only (no process access). Coordinates
/// are physical pixels (the app is per-monitor DPI aware).
/// </summary>
public static class ScreenGeometry
{
    public static IntPtr ForegroundWindow => GetForegroundWindow();

    public static int ProcessIdOf(IntPtr window)
    {
        GetWindowThreadProcessId(window, out var processId);
        return (int)processId;
    }

    /// <summary>Center of a window's client area (the part a game draws into).</summary>
    public static bool TryGetClientCenter(IntPtr window, out int x, out int y)
    {
        x = y = 0;
        if (window == IntPtr.Zero || IsIconic(window) || !GetClientRect(window, out var client))
        {
            return false;
        }

        var origin = new POINT();
        if (!ClientToScreen(window, ref origin) || client.Right <= 0 || client.Bottom <= 0)
        {
            return false;
        }

        x = origin.X + (client.Right / 2);
        y = origin.Y + (client.Bottom / 2);
        return true;
    }

    /// <summary>Center of the monitor showing <paramref name="window"/> (primary monitor for zero).</summary>
    public static (int X, int Y) MonitorCenter(IntPtr window)
    {
        var monitor = window == IntPtr.Zero
            ? MonitorFromPoint(new POINT(), MONITOR_DEFAULTTOPRIMARY)
            : MonitorFromWindow(window, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            return (0, 0);
        }

        var r = info.rcMonitor;
        return ((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2);
    }

    private const uint MONITOR_DEFAULTTOPRIMARY = 1;
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(IntPtr window, out RECT rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClientToScreen(IntPtr window, ref POINT point);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr window);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT point, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
}
