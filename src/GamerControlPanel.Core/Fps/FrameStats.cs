namespace GamerControlPanel.Core.Fps;

public readonly record struct FrameSummary(double AverageFps, double OnePercentLowFps, int Frames);

/// <summary>
/// Present timestamps (milliseconds) of the game, in a fixed ring buffer: no allocation per
/// frame. Thread-safe: frames are added by the ETW thread and read by the UI.
/// </summary>
public sealed class FrameStats
{
    private readonly double[] _times;
    private readonly object _gate = new();
    private int _next;
    private int _count;

    public FrameStats(int capacity = 8192)
    {
        _times = new double[capacity];
    }

    public void Add(double timestampMs)
    {
        lock (_gate)
        {
            _times[_next] = timestampMs;
            _next = (_next + 1) % _times.Length;
            _count = Math.Min(_count + 1, _times.Length);
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _next = 0;
            _count = 0;
        }
    }

    /// <summary>Timestamp of the newest frame, or null when there is none.</summary>
    public double? Latest
    {
        get
        {
            lock (_gate)
            {
                return _count == 0 ? null : _times[(_next - 1 + _times.Length) % _times.Length];
            }
        }
    }

    /// <summary>Frames per second over the last second before <paramref name="nowMs"/>.</summary>
    public double? Fps(double nowMs, double windowMs = 1000)
    {
        lock (_gate)
        {
            if (_count == 0)
            {
                return null;
            }

            var frames = 0;
            for (var i = 0; i < _count; i++)
            {
                var t = _times[(_next - 1 - i + _times.Length) % _times.Length];
                if (t < nowMs - windowMs)
                {
                    break; // older than the window (timestamps are added in order)
                }

                if (t <= nowMs)
                {
                    frames++;
                }
            }

            return frames * 1000.0 / windowMs;
        }
    }

    /// <summary>Average FPS and 1 % low over the frames of the last <paramref name="windowMs"/>.</summary>
    public FrameSummary? Summarize(double nowMs, double windowMs)
    {
        double[] times;
        lock (_gate)
        {
            times = new double[_count];
            for (var i = 0; i < _count; i++)
            {
                times[_count - 1 - i] = _times[(_next - 1 - i + _times.Length) % _times.Length];
            }
        }

        var recent = times.Where(t => t >= nowMs - windowMs && t <= nowMs).ToArray();
        if (recent.Length < 3)
        {
            return null;
        }

        var intervals = new double[recent.Length - 1];
        for (var i = 1; i < recent.Length; i++)
        {
            intervals[i - 1] = recent[i] - recent[i - 1];
        }

        var span = recent[^1] - recent[0];
        var average = span > 0 ? intervals.Length * 1000.0 / span : 0;

        // 1 % low: the frame rate of the slowest 1 % of frames (99th percentile frame time).
        Array.Sort(intervals);
        var p99 = intervals[Math.Min(intervals.Length - 1, (int)Math.Ceiling(intervals.Length * 0.99) - 1)];
        var low = p99 > 0 ? 1000.0 / p99 : 0;
        return new FrameSummary(average, low, recent.Length);
    }
}
