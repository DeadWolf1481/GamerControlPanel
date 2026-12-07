using GamerControlPanel.Core.Fps;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Platform;
using GamerControlPanel.Core.Sensors;
using LibreHardwareMonitor.Hardware;

namespace GamerControlPanel.Core.Tests;

public class SensorTests
{
    [Theory]
    [InlineData(GpuVendorPreference.Auto, new[] { HardwareType.GpuIntel, HardwareType.GpuNvidia }, 1)]   // dedicated first
    [InlineData(GpuVendorPreference.Auto, new[] { HardwareType.GpuIntel, HardwareType.GpuAmd }, 1)]
    [InlineData(GpuVendorPreference.Auto, new[] { HardwareType.GpuIntel }, 0)]
    [InlineData(GpuVendorPreference.Intel, new[] { HardwareType.GpuIntel, HardwareType.GpuNvidia }, 0)]  // user's choice wins
    [InlineData(GpuVendorPreference.Amd, new[] { HardwareType.GpuNvidia }, 0)]                           // missing vendor → fallback
    [InlineData(GpuVendorPreference.Auto, new HardwareType[0], -1)]
    public void The_right_graphics_card_is_chosen(GpuVendorPreference vendor, HardwareType[] gpus, int expected) =>
        Assert.Equal(expected, HardwareSensors.PickGpu(gpus, vendor));

    [Fact]
    public void Cpu_usage_needs_two_samples_and_stays_in_range()
    {
        var usage = new SystemUsage();
        Assert.Null(usage.SampleCpuPercent());
        Thread.Sleep(100);
        Assert.InRange(usage.SampleCpuPercent() ?? -1, 0, 100);
    }

    [Fact]
    public void Memory_usage_is_plausible()
    {
        var memory = SystemUsage.Memory();
        Assert.NotNull(memory);
        Assert.True(memory.Value.TotalGb > 0.5);
        Assert.InRange(memory.Value.UsedGb, 0.1, memory.Value.TotalGb);
        Assert.InRange(memory.Value.Percent, 1, 100);
    }

    [Fact]
    public void Running_as_this_test_without_rights_reports_that_fps_needs_permission()
    {
        using var counter = new FpsCounter();
        var state = counter.Start(Environment.ProcessId);
        if (Privileges.CanReadFrameEvents)
        {
            Assert.Equal(FpsCounterState.Running, state); // elevated or already in the group
        }
        else
        {
            Assert.Equal(FpsCounterState.NeedsPermission, state);
            Assert.Null(counter.CurrentFps());
        }
    }
}

public class FrameStatsTests
{
    [Fact]
    public void Fps_counts_frames_in_the_last_second()
    {
        var stats = new FrameStats();
        for (var i = 0; i <= 300; i++)
        {
            stats.Add(i * (1000.0 / 144)); // 144 FPS for ~2 s
        }

        Assert.InRange(stats.Fps(stats.Latest!.Value) ?? 0, 143, 145);
    }

    [Fact]
    public void One_percent_low_reflects_stutters()
    {
        var stats = new FrameStats();
        var t = 0.0;
        for (var i = 0; i < 1000; i++)
        {
            t += i % 100 == 99 ? 50 : 10; // 100 FPS with a 50 ms hitch every 100 frames
            stats.Add(t);
        }

        var summary = stats.Summarize(t, 20_000)!.Value;
        Assert.InRange(summary.AverageFps, 90, 100);
        Assert.InRange(summary.OnePercentLowFps, 19, 21); // 1000 / 50 ms
    }

    [Fact]
    public void Ring_buffer_keeps_the_newest_frames()
    {
        var stats = new FrameStats(capacity: 10);
        for (var i = 0; i < 25; i++)
        {
            stats.Add(i);
        }

        Assert.Equal(24, stats.Latest);
        Assert.Equal(10, stats.Summarize(24, 1000)!.Value.Frames);
    }
}

/// <summary>Reads the real graphics card. Opt-in (GCP_INTEGRATION=1).</summary>
public class SensorIntegrationTests
{
    [IntegrationFact]
    public void Reads_the_graphics_card_without_administrator_rights()
    {
        using var sensors = new HardwareSensors();
        sensors.Open(GpuVendorPreference.Auto, cpuTemperature: false);
        sensors.Read(); // first read primes some sensors
        Thread.Sleep(300);
        var reading = sensors.Read();

        Assert.False(string.IsNullOrEmpty(reading.GpuName), "no graphics card found");
        Assert.True(reading.GpuLoad is not null || reading.GpuTemperature is not null, $"no GPU sensor on {reading.GpuName}");
        Console.WriteLine($"GPU {reading.GpuName}: {reading.GpuLoad}% {reading.GpuTemperature}°C, PawnIO installed: {HardwareSensors.IsPawnIoInstalled}");
    }
}
