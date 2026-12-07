using System.Diagnostics;
using System.Runtime.InteropServices;
using GamerControlPanel.Core.Diagnostics;
using static GamerControlPanel.Core.Platform.NativeMethods;

namespace GamerControlPanel.Core.Platform;

/// <summary>
/// Keeps this app out of the game's way:
/// <list type="bullet">
/// <item>Process priority is always Below Normal.</item>
/// <item>While no window is open, Windows 11 EcoQoS ("efficiency mode") is on: the scheduler
/// prefers efficiency cores and low clocks for our threads, and our memory is trimmed first
/// under pressure.</item>
/// </list>
/// </summary>
public static class ProcessTuning
{
    public static void ApplyBaseline()
    {
        try
        {
            using var self = Process.GetCurrentProcess();
            self.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (Exception ex)
        {
            Log.Warn("Could not lower the process priority.", ex);
        }
    }

    /// <summary>Called when the main window closes and the app goes to the tray.</summary>
    public static void EnterBackgroundMode()
    {
        SetEcoQoS(true);
        SetMemoryPriority(MEMORY_PRIORITY_LOW);
        TrimMemory();
    }

    /// <summary>Called when the main window opens, so the UI stays responsive.</summary>
    public static void EnterForegroundMode()
    {
        SetEcoQoS(false);
        SetMemoryPriority(MEMORY_PRIORITY_NORMAL);
    }

    /// <summary>
    /// Releases managed memory left behind by closed windows and returns unused pages to Windows.
    /// Done once when going to the background, never in a loop.
    /// </summary>
    public static void TrimMemory()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        EmptyWorkingSet(GetCurrentProcess());
    }

    private static void SetEcoQoS(bool enabled)
    {
        var state = new PROCESS_POWER_THROTTLING_STATE
        {
            Version = PROCESS_POWER_THROTTLING_CURRENT_VERSION,
            // ControlMask 0 = let Windows decide again; StateMask set = throttle (EcoQoS).
            ControlMask = enabled ? PROCESS_POWER_THROTTLING_EXECUTION_SPEED : 0,
            StateMask = enabled ? PROCESS_POWER_THROTTLING_EXECUTION_SPEED : 0,
        };

        if (!SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, ref state, Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>()))
        {
            // Not supported before Windows 10 1709; harmless.
            Log.Info($"EcoQoS not available (error {Marshal.GetLastPInvokeError()}).");
        }
    }

    private static void SetMemoryPriority(uint priority)
    {
        var info = new MEMORY_PRIORITY_INFORMATION { MemoryPriority = priority };
        SetProcessMemoryPriority(GetCurrentProcess(), ProcessMemoryPriority, ref info, Marshal.SizeOf<MEMORY_PRIORITY_INFORMATION>());
    }
}
