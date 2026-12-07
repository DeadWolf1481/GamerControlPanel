namespace GamerControlPanel.Core.Stats;

/// <summary>One game session, kept in play-stats.json. Values the app could not measure are null.</summary>
public sealed class SessionRecord
{
    public string GameId { get; set; } = "";

    public string GameName { get; set; } = "";

    public DateTimeOffset Start { get; set; }

    public DateTimeOffset End { get; set; }

    /// <summary>How long the game was open.</summary>
    public double OpenSeconds { get; set; }

    /// <summary>How long the game was in front (actually played).</summary>
    public double ForegroundSeconds { get; set; }

    /// <summary>Average FPS (only when the overlay counted frames).</summary>
    public double? AverageFps { get; set; }

    /// <summary>The low end of the FPS (5th percentile of the per-second values).</summary>
    public double? LowFps { get; set; }

    public float? MaxGpuTemperature { get; set; }

    public float? MaxCpuTemperature { get; set; }

    public float? MaxGpuLoad { get; set; }

    /// <summary>This app's own average CPU use during the game, in % of the whole processor.</summary>
    public double? AppCpuPercent { get; set; }

    /// <summary>This app's highest memory use (private working set) during the game.</summary>
    public long? AppMemoryBytes { get; set; }

    /// <summary>The graphics preference of the game's profile at the time ("fpsFirst", ...).</summary>
    public string? Preset { get; set; }

    public TimeSpan Open => TimeSpan.FromSeconds(OpenSeconds);

    public TimeSpan Foreground => TimeSpan.FromSeconds(ForegroundSeconds);
}

/// <summary>Running totals for one game (kept even when old sessions are dropped).</summary>
public sealed class GameTotal
{
    public string GameName { get; set; } = "";

    public double Seconds { get; set; }

    public int Sessions { get; set; }

    public DateTimeOffset LastPlayed { get; set; }
}

public sealed class PlayStatsFile
{
    public int SchemaVersion { get; set; } = 1;

    public List<SessionRecord> Sessions { get; set; } = [];

    public Dictionary<string, GameTotal> Totals { get; set; } = [];
}
