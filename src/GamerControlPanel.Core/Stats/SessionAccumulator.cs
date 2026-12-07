namespace GamerControlPanel.Core.Stats;

/// <summary>A reading taken while a game runs (any value may be missing).</summary>
public readonly record struct PerformanceSample(double? Fps, float? GpuTemperature, float? CpuTemperature, float? GpuLoad);

/// <summary>
/// Collects what happens during one game session: time open and in front, FPS, temperatures,
/// and this app's own load. Pure bookkeeping; the caller feeds it.
/// </summary>
public sealed class SessionAccumulator
{
    private const int MaxFpsSamples = 50_000; // ~14 hours at one value per second

    private readonly List<double> _fps = [];
    private readonly TimeSpan _cpuAtStart;
    private DateTimeOffset? _foregroundSince;
    private TimeSpan _foreground;
    private float? _maxGpuTemperature;
    private float? _maxCpuTemperature;
    private float? _maxGpuLoad;
    private long _maxAppMemory;

    public SessionAccumulator(string gameId, string gameName, DateTimeOffset start, TimeSpan appCpuTimeAtStart, bool inFront)
    {
        GameId = gameId;
        GameName = gameName;
        Start = start;
        _cpuAtStart = appCpuTimeAtStart;
        if (inFront)
        {
            _foregroundSince = start;
        }
    }

    public string GameId { get; }

    public string GameName { get; }

    public DateTimeOffset Start { get; }

    public bool InFront => _foregroundSince is not null;

    public int FpsSampleCount => _fps.Count;

    /// <summary>Highest values so far (for a live display).</summary>
    public float? MaxGpuTemperature => _maxGpuTemperature;

    public float? MaxCpuTemperature => _maxCpuTemperature;

    public double? AverageFps => _fps.Count > 0 ? _fps.Average() : null;

    /// <summary>The game came to the front or went behind another window.</summary>
    public void SetInFront(bool inFront, DateTimeOffset now)
    {
        if (inFront && _foregroundSince is null)
        {
            _foregroundSince = now;
        }
        else if (!inFront && _foregroundSince is { } since)
        {
            _foreground += Positive(now - since);
            _foregroundSince = null;
        }
    }

    public void Add(PerformanceSample sample)
    {
        // FPS counts only while the game is in front (behind other windows games often idle).
        if (sample.Fps is > 0 and < 2000 && InFront && _fps.Count < MaxFpsSamples)
        {
            _fps.Add(sample.Fps.Value);
        }

        _maxGpuTemperature = Max(_maxGpuTemperature, Plausible(sample.GpuTemperature));
        _maxCpuTemperature = Max(_maxCpuTemperature, Plausible(sample.CpuTemperature));
        _maxGpuLoad = Max(_maxGpuLoad, sample.GpuLoad is >= 0 and <= 100 ? sample.GpuLoad : null);
    }

    public void AddAppMemory(long bytes) => _maxAppMemory = Math.Max(_maxAppMemory, bytes);

    /// <summary>Time in front so far (for a live display).</summary>
    public TimeSpan ForegroundSoFar(DateTimeOffset now) => _foreground + (_foregroundSince is { } since ? Positive(now - since) : TimeSpan.Zero);

    public SessionRecord Finish(DateTimeOffset end, TimeSpan appCpuTimeAtEnd, int processorCount, string? preset)
    {
        SetInFront(false, end);
        var open = Positive(end - Start);
        double? appCpu = null;
        if (open.TotalSeconds >= 1 && processorCount > 0 && appCpuTimeAtEnd >= _cpuAtStart)
        {
            appCpu = (appCpuTimeAtEnd - _cpuAtStart).TotalSeconds / open.TotalSeconds / processorCount * 100.0;
        }

        return new SessionRecord
        {
            GameId = GameId,
            GameName = GameName,
            Start = Start,
            End = end,
            OpenSeconds = Math.Round(open.TotalSeconds),
            ForegroundSeconds = Math.Round(Math.Min(_foreground.TotalSeconds, open.TotalSeconds)),
            AverageFps = _fps.Count > 0 ? Math.Round(_fps.Average(), 1) : null,
            LowFps = _fps.Count > 0 ? Math.Round(Percentile(_fps, 0.05), 1) : null,
            MaxGpuTemperature = _maxGpuTemperature,
            MaxCpuTemperature = _maxCpuTemperature,
            MaxGpuLoad = _maxGpuLoad,
            AppCpuPercent = appCpu is { } cpu ? Math.Round(cpu, 3) : null,
            AppMemoryBytes = _maxAppMemory > 0 ? _maxAppMemory : null,
            Preset = preset,
        };
    }

    internal static double Percentile(List<double> values, double fraction)
    {
        var sorted = values.Order().ToArray();
        var index = (int)Math.Floor(fraction * (sorted.Length - 1));
        return sorted[Math.Clamp(index, 0, sorted.Length - 1)];
    }

    private static TimeSpan Positive(TimeSpan value) => value < TimeSpan.Zero ? TimeSpan.Zero : value;

    private static float? Plausible(float? temperature) => temperature is > 0 and < 150 ? temperature : null;

    private static float? Max(float? current, float? value) =>
        value is null ? current : current is null ? value : Math.Max(current.Value, value.Value);
}
