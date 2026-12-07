using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Platform;
using GamerControlPanel.Core.Rendering;

namespace GamerControlPanel.Core.Tests;

public class ColorHexTests
{
    [Theory]
    [InlineData("#00FF66", 0x00, 0xFF, 0x66)]
    [InlineData("00ff66", 0x00, 0xFF, 0x66)]
    [InlineData(" #f0a ", 0xFF, 0x00, 0xAA)]
    public void Parses_valid_colors(string text, int r, int g, int b)
    {
        Assert.True(ColorHex.TryParse(text, out var color));
        Assert.Equal(new RgbColor((byte)r, (byte)g, (byte)b), color);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("#12345")]
    [InlineData("#GG0000")]
    [InlineData("red")]
    public void Rejects_invalid_colors(string? text) => Assert.False(ColorHex.TryParse(text, out _));
}

public class SettingsModelTests
{
    [Fact]
    public void ResetToDefaults_restores_every_section_in_place()
    {
        var profile = new GameProfile();
        var display = profile.Display;
        display.Brightness = 140;
        display.ColorFilter = ColorFilterMode.Tritanopia;
        profile.Crosshair.Size = 77;
        profile.Overlay.ShowFps = false;
        profile.Boost.RaiseGamePriority = true;
        profile.Graphics.Preset = GraphicsPreset.QualityFirst;

        profile.Display.ResetToDefaults();
        profile.Crosshair.ResetToDefaults();
        profile.Overlay.ResetToDefaults();
        profile.Boost.ResetToDefaults();
        profile.Graphics.ResetToDefaults();

        Assert.Same(display, profile.Display); // same object: UI bindings keep working
        Assert.Equal(100, profile.Display.Brightness);
        Assert.Equal(ColorFilterMode.None, profile.Display.ColorFilter);
        Assert.Equal(20, profile.Crosshair.Size);
        Assert.True(profile.Overlay.ShowFps);
        Assert.False(profile.Boost.RaiseGamePriority);
        Assert.Equal(GraphicsPreset.Balanced, profile.Graphics.Preset);
    }

    [Fact]
    public void Risky_boost_options_are_off_by_default()
    {
        var boost = new BoostSettings();
        Assert.False(boost.Enabled);
        Assert.False(boost.RaiseGamePriority);
        Assert.Equal(GamePriorityLevel.AboveNormal, boost.GamePriority);

        // Irreversible / administrator-only Best Mode steps are off until the user turns them on,
        // and no app is closed or lowered until the user picks it.
        var options = new BestModeOptions();
        Assert.False(options.CleanTemp);
        Assert.False(options.PurgeStandby);
        Assert.Empty(options.Apps);
    }
}

public class CrosshairGeometryTests
{
    private static CrosshairSettings Cross(int size, int thickness, int gap, bool outline = false) =>
        new() { Shape = CrosshairShape.Cross, Size = size, Thickness = thickness, Gap = gap, Outline = outline };

    [Fact]
    public void Cross_arms_are_symmetric_around_the_center_pixel()
    {
        var shapes = CrosshairGeometry.Build(Cross(size: 20, thickness: 1, gap: 4), 100, 100);

        Assert.Equal(4, shapes.Count);
        var left = shapes[0];
        var right = shapes[1];
        Assert.Equal(100 - left.X - left.Width, right.X - 101); // same distance from pixel 100 on both sides
        Assert.Equal(left.Width, right.Width);
    }

    [Fact]
    public void Cross_without_gap_fills_the_center()
    {
        var shapes = CrosshairGeometry.Build(Cross(size: 20, thickness: 3, gap: 0), 50, 50);
        Assert.Equal(5, shapes.Count);
        Assert.Contains(shapes, s => s is { X: 49, Y: 49, Width: 3, Height: 3 });
    }

    [Fact]
    public void Outline_adds_a_black_copy_behind_every_shape()
    {
        var shapes = CrosshairGeometry.Build(Cross(size: 20, thickness: 2, gap: 3, outline: true), 0, 0);

        Assert.Equal(8, shapes.Count);
        Assert.All(shapes.Take(4), s => Assert.True(s.IsOutline));
        Assert.All(shapes.Skip(4), s => Assert.False(s.IsOutline));
        Assert.Equal(shapes[4].Width + 2, shapes[0].Width);
    }

    [Fact]
    public void Dot_and_circle_have_sensible_sizes()
    {
        var dot = Assert.Single(CrosshairGeometry.Build(new CrosshairSettings { Shape = CrosshairShape.Dot, Size = 2, Outline = false }, 0, 0));
        Assert.True(dot.Width >= 2);

        var circle = Assert.Single(CrosshairGeometry.Build(new CrosshairSettings { Shape = CrosshairShape.Circle, Size = 30, Thickness = 2, Outline = false }, 0, 0));
        Assert.Equal(CrosshairPrimitiveKind.StrokeEllipse, circle.Kind);
        Assert.Equal(30, circle.Width);
        Assert.Equal(2, circle.Stroke);
    }
}

public class AppLoadMonitorTests
{
    [Fact]
    public void Reports_this_process_memory_and_a_valid_cpu_percentage()
    {
        var monitor = new AppLoadMonitor();
        monitor.Sample();
        Thread.Sleep(50);
        var sample = monitor.Sample();

        Assert.InRange(sample.CpuPercent, 0, 100);
        Assert.True(sample.RamBytes > 1_000_000, "RAM should be at least 1 MB");
    }
}
