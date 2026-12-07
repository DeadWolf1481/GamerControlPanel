namespace GamerControlPanel.Core.Stats;

public enum LoadLevel
{
    /// <summary>Too little to affect a game at all.</summary>
    VeryLight,

    /// <summary>Small; runs fine next to a game.</summary>
    Light,

    /// <summary>More than this app should ever need: worth reporting.</summary>
    High,
}

/// <summary>How heavy this app's own load is, as shown on the Performance Test page.</summary>
public static class LoadVerdict
{
    /// <summary>Share of all processor cores (percent) up to which the load is "very light".</summary>
    public const double VeryLightPercent = 0.3;

    /// <summary>Share of all processor cores (percent) up to which the load is "light".</summary>
    public const double LightPercent = 1.0;

    /// <summary>Private memory up to which RAM use is fine (the app's goal is well below this).</summary>
    public const long MemoryLimitBytes = 250L * 1024 * 1024;

    public static LoadLevel For(double cpuPercentOfAllCores, long memoryBytes)
    {
        var level = cpuPercentOfAllCores <= VeryLightPercent ? LoadLevel.VeryLight
            : cpuPercentOfAllCores <= LightPercent ? LoadLevel.Light
            : LoadLevel.High;
        return memoryBytes > MemoryLimitBytes ? LoadLevel.High : level;
    }

    /// <summary>Processor time used per second, in milliseconds (easier to picture than a percentage).</summary>
    public static double MillisecondsPerSecond(double cpuPercentOfAllCores, int processorCount) =>
        Math.Max(0, cpuPercentOfAllCores) / 100.0 * Math.Max(1, processorCount) * 1000.0;

    /// <summary>The share of all cores used between two readings of the process CPU time.</summary>
    public static double CpuPercent(TimeSpan cpuTime, TimeSpan wallTime, int processorCount) =>
        wallTime <= TimeSpan.Zero ? 0 : Math.Max(0, cpuTime.TotalSeconds / wallTime.TotalSeconds / Math.Max(1, processorCount) * 100.0);

    public static LoadLevel Worst(IEnumerable<LoadLevel> levels) => levels.DefaultIfEmpty(LoadLevel.VeryLight).Max();
}
