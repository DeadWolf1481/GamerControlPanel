using System.Diagnostics;
using System.Runtime.InteropServices;
using static GamerControlPanel.Core.Platform.NativeMethods;

namespace GamerControlPanel.Core.Platform;

public readonly record struct AppLoadSample(double CpuPercent, long PrivateWorkingSetBytes, long WorkingSetBytes)
{
    /// <summary>The number Task Manager shows as "Memory" (private working set).</summary>
    public long RamBytes => PrivateWorkingSetBytes > 0 ? PrivateWorkingSetBytes : WorkingSetBytes;
}

/// <summary>
/// Measures this app's own CPU and RAM use ("app load"). Uses two cheap system calls on the
/// current process only; System.Diagnostics.Process would snapshot every process on the PC.
/// </summary>
public sealed class AppLoadMonitor
{
    private long _lastCpuTime;
    private long _lastTimestamp;

    /// <summary>CPU time this process has used so far (kernel + user).</summary>
    public static TimeSpan ProcessCpuTime()
    {
        GetProcessTimes(GetCurrentProcess(), out _, out _, out var kernel, out var user);
        return TimeSpan.FromTicks(kernel + user);
    }

    public AppLoadSample Sample()
    {
        var process = GetCurrentProcess();
        var now = Stopwatch.GetTimestamp();
        GetProcessTimes(process, out _, out _, out var kernel, out var user);
        var cpuTime = kernel + user; // 100 ns units

        var cpuPercent = 0.0;
        if (_lastTimestamp != 0)
        {
            var wall = (now - _lastTimestamp) * 10_000_000.0 / Stopwatch.Frequency;
            if (wall > 0)
            {
                cpuPercent = (cpuTime - _lastCpuTime) / wall / Environment.ProcessorCount * 100.0;
            }
        }

        _lastCpuTime = cpuTime;
        _lastTimestamp = now;

        var counters = new PROCESS_MEMORY_COUNTERS_EX2 { cb = (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS_EX2>() };
        if (!GetProcessMemoryInfo(process, ref counters, (int)counters.cb))
        {
            // Windows older than 10 1809 does not know the EX2 layout.
            counters = new PROCESS_MEMORY_COUNTERS_EX2 { cb = (uint)ProcessMemoryCountersExSize };
            GetProcessMemoryInfo(process, ref counters, ProcessMemoryCountersExSize);
        }

        return new AppLoadSample(
            Math.Clamp(cpuPercent, 0, 100),
            (long)counters.PrivateWorkingSetSize,
            (long)counters.WorkingSetSize);
    }
}
