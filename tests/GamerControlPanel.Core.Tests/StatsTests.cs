using GamerControlPanel.Core.Stats;

namespace GamerControlPanel.Core.Tests;

public class SessionAccumulatorTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 7, 20, 0, 0, TimeSpan.FromHours(3));

    [Fact]
    public void Open_and_in_front_time_are_counted_separately()
    {
        var session = new SessionAccumulator("valorant", "VALORANT", T0, TimeSpan.Zero, inFront: true);
        session.SetInFront(false, T0.AddMinutes(10)); // alt-tab
        session.SetInFront(false, T0.AddMinutes(12)); // repeated: no effect
        session.SetInFront(true, T0.AddMinutes(15));
        Assert.Equal(TimeSpan.FromMinutes(20), session.ForegroundSoFar(T0.AddMinutes(25)));

        var record = session.Finish(T0.AddMinutes(30), TimeSpan.Zero, 8, "Balanced");
        Assert.Equal(TimeSpan.FromMinutes(30), record.Open);
        Assert.Equal(TimeSpan.FromMinutes(25), record.Foreground);
        Assert.Equal("Balanced", record.Preset);
    }

    [Fact]
    public void A_game_started_in_the_background_counts_only_from_when_it_comes_to_the_front()
    {
        var session = new SessionAccumulator("cs2", "Counter-Strike 2", T0, TimeSpan.Zero, inFront: false);
        session.SetInFront(true, T0.AddMinutes(1));
        var record = session.Finish(T0.AddMinutes(11), TimeSpan.Zero, 8, null);
        Assert.Equal(TimeSpan.FromMinutes(10), record.Foreground);
    }

    [Fact]
    public void Highest_temperatures_ignore_missing_and_impossible_values()
    {
        var session = new SessionAccumulator("cs2", "CS2", T0, TimeSpan.Zero, inFront: true);
        session.Add(new PerformanceSample(null, 61f, null, 80f));
        session.Add(new PerformanceSample(null, 74.5f, 70f, 99f));
        session.Add(new PerformanceSample(null, null, null, null));
        session.Add(new PerformanceSample(null, 255f, -5f, 140f)); // sensor glitches
        session.Add(new PerformanceSample(null, 0f, 0f, null));

        Assert.Equal(74.5f, session.MaxGpuTemperature);
        var record = session.Finish(T0.AddMinutes(5), TimeSpan.Zero, 8, null);
        Assert.Equal(74.5f, record.MaxGpuTemperature);
        Assert.Equal(70f, record.MaxCpuTemperature);
        Assert.Equal(99f, record.MaxGpuLoad);
    }

    [Fact]
    public void No_readings_leave_the_values_empty()
    {
        var session = new SessionAccumulator("lol", "League of Legends", T0, TimeSpan.Zero, inFront: true);
        var record = session.Finish(T0.AddMinutes(5), TimeSpan.Zero, 8, null);
        Assert.Null(record.MaxGpuTemperature);
        Assert.Null(record.MaxCpuTemperature);
        Assert.Null(record.AverageFps);
        Assert.Null(record.LowFps);
        Assert.Null(record.AppMemoryBytes);
    }

    [Fact]
    public void Fps_counts_only_while_the_game_is_in_front()
    {
        var session = new SessionAccumulator("cs2", "CS2", T0, TimeSpan.Zero, inFront: true);
        for (var i = 1; i <= 100; i++)
        {
            session.Add(new PerformanceSample(i, null, null, null)); // 1..100
        }

        session.SetInFront(false, T0.AddMinutes(2));
        session.Add(new PerformanceSample(5000, null, null, null)); // behind: ignored
        session.SetInFront(true, T0.AddMinutes(3));
        session.Add(new PerformanceSample(0, null, null, null));    // impossible: ignored
        session.Add(new PerformanceSample(3000, null, null, null)); // impossible: ignored

        Assert.Equal(100, session.FpsSampleCount);
        var record = session.Finish(T0.AddMinutes(5), TimeSpan.Zero, 8, null);
        Assert.Equal(50.5, record.AverageFps);
        Assert.Equal(5, record.LowFps); // 5th percentile of 1..100
    }

    [Fact]
    public void App_cpu_is_the_share_of_all_cores_over_the_session()
    {
        var session = new SessionAccumulator("cs2", "CS2", T0, TimeSpan.FromSeconds(10), inFront: true);
        // 6 s of CPU in 10 minutes on 10 logical processors = 0.1 %.
        var record = session.Finish(T0.AddMinutes(10), TimeSpan.FromSeconds(16), 10, null);
        Assert.Equal(0.1, record.AppCpuPercent!.Value, 3);
    }

    [Fact]
    public void App_memory_keeps_the_highest_value()
    {
        var session = new SessionAccumulator("cs2", "CS2", T0, TimeSpan.Zero, inFront: true);
        session.AddAppMemory(80_000_000);
        session.AddAppMemory(95_000_000);
        session.AddAppMemory(70_000_000);
        Assert.Equal(95_000_000, session.Finish(T0.AddMinutes(1), TimeSpan.Zero, 8, null).AppMemoryBytes);
    }

    [Fact]
    public void A_clock_going_backwards_never_gives_negative_times()
    {
        var session = new SessionAccumulator("cs2", "CS2", T0, TimeSpan.FromSeconds(5), inFront: true);
        var record = session.Finish(T0.AddMinutes(-1), TimeSpan.FromSeconds(1), 8, null);
        Assert.Equal(TimeSpan.Zero, record.Open);
        Assert.Equal(TimeSpan.Zero, record.Foreground);
        Assert.Null(record.AppCpuPercent);
    }
}

public class PlayStatsStoreTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 7, 20, 0, 0, TimeSpan.FromHours(3));

    private static SessionRecord Session(string id, DateTimeOffset start, TimeSpan length, float? gpu = null) => new()
    {
        GameId = id,
        GameName = id.ToUpperInvariant(),
        Start = start,
        End = start + length,
        OpenSeconds = length.TotalSeconds,
        ForegroundSeconds = length.TotalSeconds,
        MaxGpuTemperature = gpu,
    };

    [Fact]
    public void Sessions_and_totals_survive_a_restart()
    {
        using var folder = new TempFolder();
        var path = folder.File("play-stats.json");
        var store = new PlayStatsStore(path);
        Assert.True(store.Add(Session("cs2", T0, TimeSpan.FromHours(1), 72f)));
        Assert.True(store.Add(Session("cs2", T0.AddHours(2), TimeSpan.FromMinutes(30))));
        Assert.True(store.Add(Session("valorant", T0.AddHours(3), TimeSpan.FromMinutes(20))));

        var reloaded = new PlayStatsStore(path);
        Assert.Equal(3, reloaded.Sessions.Count);
        Assert.Equal("valorant", reloaded.Last!.GameId);
        Assert.Equal(72f, reloaded.Sessions[0].MaxGpuTemperature);
        Assert.Equal(T0.AddHours(2), reloaded.LastFor("cs2")!.Start);
        var top = reloaded.TopGames(5);
        Assert.Equal("cs2", top[0].GameId);
        Assert.Equal(5400, top[0].Total.Seconds);
        Assert.Equal(2, top[0].Total.Sessions);
        Assert.Equal("valorant", top[1].GameId);
    }

    [Fact]
    public void Very_short_sessions_are_not_kept()
    {
        using var folder = new TempFolder();
        var store = new PlayStatsStore(folder.File("play-stats.json"));
        var changed = 0;
        store.Changed += (_, _) => changed++;
        Assert.False(store.Add(Session("cs2", T0, TimeSpan.FromSeconds(4))));
        Assert.False(store.Add(Session("", T0, TimeSpan.FromMinutes(5))));
        Assert.Empty(store.Sessions);
        Assert.Equal(0, changed);
    }

    [Fact]
    public void Only_the_last_sessions_are_kept_but_totals_keep_counting()
    {
        using var folder = new TempFolder();
        var store = new PlayStatsStore(folder.File("play-stats.json"));
        for (var i = 0; i < PlayStatsStore.MaxSessions + 25; i++)
        {
            store.Add(Session("cs2", T0.AddHours(i), TimeSpan.FromMinutes(1)));
        }

        Assert.Equal(PlayStatsStore.MaxSessions, store.Sessions.Count);
        Assert.Equal(T0.AddHours(25), store.Sessions[0].Start);
        Assert.Equal(PlayStatsStore.MaxSessions + 25, store.TopGames(1)[0].Total.Sessions);
    }

    [Fact]
    public void Play_time_since_a_moment_cuts_sessions_that_started_before_it()
    {
        using var folder = new TempFolder();
        var store = new PlayStatsStore(folder.File("play-stats.json"));
        store.Add(Session("cs2", T0.AddHours(-30), TimeSpan.FromHours(1)));       // before
        store.Add(Session("cs2", T0.AddMinutes(-30), TimeSpan.FromHours(1)));     // half after
        store.Add(Session("valorant", T0.AddHours(1), TimeSpan.FromMinutes(45))); // after
        Assert.Equal(TimeSpan.FromMinutes(75), store.PlayedSince(T0));
    }

    [Fact]
    public void Clear_removes_everything_and_saves()
    {
        using var folder = new TempFolder();
        var path = folder.File("play-stats.json");
        var store = new PlayStatsStore(path);
        store.Add(Session("cs2", T0, TimeSpan.FromHours(1)));
        store.Clear();
        Assert.Empty(new PlayStatsStore(path).Sessions);
        Assert.Empty(new PlayStatsStore(path).TopGames(3));
    }

    [Fact]
    public void A_damaged_file_starts_an_empty_history()
    {
        using var folder = new TempFolder();
        var path = folder.File("play-stats.json");
        File.WriteAllText(path, "{ this is not json");
        var store = new PlayStatsStore(path);
        Assert.Empty(store.Sessions);
        Assert.True(store.Add(Session("cs2", T0, TimeSpan.FromMinutes(5))));
    }
}

public class LoadVerdictTests
{
    private const long Mb = 1024 * 1024;

    [Theory]
    [InlineData(0.0, 80, LoadLevel.VeryLight)]
    [InlineData(0.3, 80, LoadLevel.VeryLight)]
    [InlineData(0.31, 80, LoadLevel.Light)]
    [InlineData(1.0, 80, LoadLevel.Light)]
    [InlineData(1.01, 80, LoadLevel.High)]
    [InlineData(0.05, 251, LoadLevel.High)] // too much memory, however light the processor use
    [InlineData(0.05, 250, LoadLevel.VeryLight)]
    public void Load_is_rated_by_processor_share_and_memory(double cpuPercent, long memoryMb, LoadLevel expected) =>
        Assert.Equal(expected, LoadVerdict.For(cpuPercent, memoryMb * Mb));

    [Fact]
    public void Processor_share_is_measured_over_all_cores()
    {
        // 0.4 s of processor time in 10 s on 8 cores: 0.5 % of the whole processor.
        Assert.Equal(0.5, LoadVerdict.CpuPercent(TimeSpan.FromSeconds(0.4), TimeSpan.FromSeconds(10), 8), 6);
        Assert.Equal(0, LoadVerdict.CpuPercent(TimeSpan.FromSeconds(1), TimeSpan.Zero, 8));
        Assert.Equal(0, LoadVerdict.CpuPercent(TimeSpan.FromSeconds(-1), TimeSpan.FromSeconds(10), 8));
    }

    [Fact]
    public void Share_converts_to_milliseconds_per_second()
    {
        // 0.5 % of 8 cores = 40 ms of processor time every second.
        Assert.Equal(40, LoadVerdict.MillisecondsPerSecond(0.5, 8), 6);
        Assert.Equal(1000, LoadVerdict.MillisecondsPerSecond(100, 1), 6);
        Assert.Equal(0, LoadVerdict.MillisecondsPerSecond(-3, 8));
    }

    [Fact]
    public void The_summary_is_the_worst_step()
    {
        Assert.Equal(LoadLevel.VeryLight, LoadVerdict.Worst([]));
        Assert.Equal(LoadLevel.Light, LoadVerdict.Worst([LoadLevel.VeryLight, LoadLevel.Light, LoadLevel.VeryLight]));
        Assert.Equal(LoadLevel.High, LoadVerdict.Worst([LoadLevel.High, LoadLevel.VeryLight]));
    }
}
