using System.Runtime.InteropServices;

namespace GamerControlPanel.Core.Sensors;

public readonly record struct MemoryUsage(double UsedGb, double TotalGb, double Percent);

/// <summary>
/// Whole-system CPU and RAM usage from two cheap Windows calls (GetSystemTimes,
/// GlobalMemoryStatusEx). No driver, no administrator rights.
/// </summary>
public sealed class SystemUsage
{
    private long _lastIdle;
    private long _lastTotal;

    /// <summary>CPU usage since the previous call, 0-100; null on the very first call.</summary>
    public double? SampleCpuPercent()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user))
        {
            return null;
        }

        var total = kernel + user; // kernel time includes idle time
        double? result = null;
        if (_lastTotal != 0 && total > _lastTotal)
        {
            var busy = (total - _lastTotal) - (idle - _lastIdle);
            result = Math.Clamp(busy * 100.0 / (total - _lastTotal), 0, 100);
        }

        _lastIdle = idle;
        _lastTotal = total;
        return result;
    }

    public static MemoryUsage? Memory()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref status) || status.ullTotalPhys == 0)
        {
            return null;
        }

        const double Gb = 1024.0 * 1024 * 1024;
        var used = status.ullTotalPhys - status.ullAvailPhys;
        return new MemoryUsage(used / Gb, status.ullTotalPhys / Gb, used * 100.0 / status.ullTotalPhys);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out long idleTime, out long kernelTime, out long userTime);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);
}
