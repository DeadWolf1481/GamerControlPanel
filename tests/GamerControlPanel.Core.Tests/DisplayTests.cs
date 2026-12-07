using GamerControlPanel.Core.Display;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Restore;

namespace GamerControlPanel.Core.Tests;

public class DisplayMathTests
{
    private static DisplaySettings Neutral() => new() { Enabled = true };

    [Fact]
    public void Neutral_settings_keep_the_original_ramp_exactly()
    {
        // A calibrated (non-linear) original ramp must come back unchanged.
        var original = DisplayMath.IdentityRamp();
        for (var i = 0; i < 256; i++)
        {
            original[i] = (ushort)Math.Min(65535, i * 250); // a slightly "calibrated" red channel
        }

        Assert.True(DisplayMath.IsRampNeutral(Neutral()));
        Assert.Equal(original, DisplayMath.BuildRamp(Neutral(), original));
    }

    [Fact]
    public void Higher_gamma_lifts_dark_and_mid_tones_but_keeps_black_and_white()
    {
        var s = new DisplaySettings { Enabled = true, Gamma = 1.6 };
        var ramp = DisplayMath.BuildRamp(s, DisplayMath.IdentityRamp());

        Assert.Equal(0, ramp[0]);
        Assert.Equal(65535, ramp[255]);
        Assert.True(ramp[64] > 64 * 257, "dark tones should be brighter");
        Assert.True(ramp[128] > 128 * 257, "mid tones should be brighter");
    }

    [Theory]
    [InlineData(150, 100, 1.0, 0)]
    [InlineData(60, 140, 0.6, 0)]
    [InlineData(100, 50, 2.5, 100)]
    [InlineData(120, 120, 1.3, 50)]
    public void Ramps_always_rise_and_stay_in_range(int brightness, int contrast, double gamma, int night)
    {
        var s = new DisplaySettings { Enabled = true, Brightness = brightness, Contrast = contrast, Gamma = gamma, NightLight = night };
        var ramp = DisplayMath.BuildRamp(s, DisplayMath.IdentityRamp());

        for (var channel = 0; channel < 3; channel++)
        {
            for (var i = 1; i < 256; i++)
            {
                Assert.True(ramp[(channel * 256) + i] >= ramp[(channel * 256) + i - 1], $"channel {channel} must not go down at {i}");
            }
        }
    }

    [Fact]
    public void Brightness_above_100_lifts_blacks_without_clipping_whites()
    {
        var ramp = DisplayMath.BuildRamp(new DisplaySettings { Enabled = true, Brightness = 130 }, DisplayMath.IdentityRamp());
        Assert.True(ramp[0] > 0);
        Assert.Equal(65535, ramp[255]);
        Assert.True(ramp[254] < ramp[255]); // still distinguishable near white
    }

    [Fact]
    public void Night_mode_reduces_blue_most_and_keeps_red()
    {
        var ramp = DisplayMath.BuildRamp(new DisplaySettings { Enabled = true, NightLight = 100 }, DisplayMath.IdentityRamp());
        var red = ramp[255];
        var green = ramp[256 + 255];
        var blue = ramp[512 + 255];
        Assert.Equal(65535, red);
        Assert.True(green < red && blue < green);
    }

    [Fact]
    public void Strength_blends_between_no_change_and_full_effect()
    {
        var s = new DisplaySettings { Enabled = true, Gamma = 2.0 };
        var identity = DisplayMath.IdentityRamp();
        Assert.Equal(identity, DisplayMath.BuildRamp(s, identity, strength: 0));

        var half = DisplayMath.BuildRamp(s, identity, 0.5)[100];
        var full = DisplayMath.BuildRamp(s, identity, 1)[100];
        Assert.InRange(half, identity[100] + 1, full - 1);
    }

    [Fact]
    public void Color_matrix_is_identity_for_neutral_settings()
    {
        Assert.False(DisplayMath.NeedsColorMatrix(Neutral()));
        Assert.Equal(DisplayMath.IdentityColorMatrix(), DisplayMath.ColorMatrix(Neutral()));
    }

    [Theory]
    [InlineData(ColorFilterMode.Grayscale, 100)]
    [InlineData(ColorFilterMode.Protanopia, 100)]
    [InlineData(ColorFilterMode.Deuteranopia, 100)]
    [InlineData(ColorFilterMode.Tritanopia, 100)]
    [InlineData(ColorFilterMode.None, 0)]
    [InlineData(ColorFilterMode.None, 180)]
    public void Every_color_filter_keeps_white_white(ColorFilterMode filter, int saturation)
    {
        var m = DisplayMath.ColorMatrix(new DisplaySettings { Enabled = true, ColorFilter = filter, Saturation = saturation });
        for (var output = 0; output < 3; output++)
        {
            // White (1,1,1) in row-vector form: sum of column "output" over the 3 input rows.
            var value = m[output] + m[5 + output] + m[10 + output];
            Assert.Equal(1.0, value, 3);
        }
    }

    [Fact]
    public void Grayscale_makes_all_three_channels_equal()
    {
        var m = DisplayMath.ColorMatrix(new DisplaySettings { Enabled = true, ColorFilter = ColorFilterMode.Grayscale });
        for (var input = 0; input < 3; input++)
        {
            Assert.Equal(m[input * 5], m[(input * 5) + 1], 5);
            Assert.Equal(m[input * 5], m[(input * 5) + 2], 5);
        }
    }

    [Fact]
    public void Gamma_ramps_survive_the_restore_journal_encoding()
    {
        var ramp = DisplayMath.BuildRamp(new DisplaySettings { Enabled = true, Gamma = 1.4, NightLight = 30 }, DisplayMath.IdentityRamp());
        Assert.Equal(ramp, GammaRampService.Decode(GammaRampService.Encode(ramp)));
    }
}

public class HotkeyTests
{
    [Theory]
    [InlineData("Ctrl+Alt+F9", "Ctrl+Alt+F9")]
    [InlineData("alt + ctrl + f9", "Ctrl+Alt+F9")]
    [InlineData("Shift+Win+D", "Shift+Win+D")]
    [InlineData("Ctrl+NumPad5", "Ctrl+NumPad5")]
    [InlineData("Ctrl+Shift+PageUp", "Ctrl+Shift+PageUp")]
    public void Valid_shortcuts_round_trip(string text, string expected)
    {
        Assert.True(Hotkey.TryParse(text, out var hotkey));
        Assert.Equal(expected, hotkey.ToString());
        Assert.True(Hotkey.TryParse(hotkey.ToString(), out var again));
        Assert.Equal(hotkey, again);
    }

    [Theory]
    [InlineData("")]
    [InlineData("F9")]            // no modifier: would steal a key from games
    [InlineData("Ctrl+Alt")]      // no key
    [InlineData("Ctrl+F9+F10")]   // two keys
    [InlineData("Ctrl+Space")]    // unsupported key name
    public void Invalid_shortcuts_are_rejected(string text) => Assert.False(Hotkey.TryParse(text, out _));

    [Fact]
    public void Turkish_culture_does_not_break_parsing()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("tr-TR");
            Assert.True(Hotkey.TryParse("ctrl+shift+i", out var hotkey)); // 'i' is the classic Turkish-I trap
            Assert.Equal("Ctrl+Shift+I", hotkey.ToString());
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }
}

/// <summary>Changes the real screen for half a second, then restores it. Opt-in (GCP_INTEGRATION=1).</summary>
public class DisplayIntegrationTests
{
    [IntegrationFact]
    public void Gamma_and_color_filter_apply_and_restore_on_the_real_screen()
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("journal.json"));
        var gamma = new GammaRampService(journal);
        var color = new ColorEffectService(journal);
        var controller = new DisplayController(gamma, color);

        var device = Assert.Single(GammaRampService.GetDisplays().Take(1));
        Assert.True(GammaRampService.TryRead(device, out var before));

        try
        {
            var result = controller.Apply(new DisplaySettings { Enabled = true, Brightness = 108, Saturation = 90 });
            Assert.Contains(result.State, new[] { DisplayState.Applied, DisplayState.Limited });
            Assert.True(GammaRampService.TryRead(device, out var during));
            Assert.NotEqual(before, during);
            Assert.True(color.IsActive);
            Assert.True(journal.HasPending, "originals must be journaled before changing anything");
            Thread.Sleep(500);
        }
        finally
        {
            controller.Reset();
        }

        Assert.True(GammaRampService.TryRead(device, out var after));
        Assert.Equal(before, after);
        Assert.False(journal.HasPending);
    }

    [IntegrationFact]
    public void After_a_crash_the_next_start_restores_the_screen()
    {
        using var temp = new TempFolder();
        var journalFile = temp.File("journal.json");
        var device = GammaRampService.GetDisplays()[0];
        Assert.True(GammaRampService.TryRead(device, out var before));

        try
        {
            // Session 1 changes the gamma and "crashes" (nothing is reverted).
            var crashed = new GammaRampService(new RestoreJournal(journalFile));
            Assert.True(crashed.Apply(new DisplaySettings { Enabled = true, Gamma = 1.3 }).Success);
            Assert.True(GammaRampService.TryRead(device, out var changed));
            Assert.NotEqual(before, changed);

            // Session 2 starts: the journal on disk is enough to put the screen back.
            var journal = new RestoreJournal(journalFile);
            var report = new RestoreCoordinator(journal, [new GammaRampService(journal)]).RestoreAll();

            Assert.True(report.AllRestored);
            Assert.True(GammaRampService.TryRead(device, out var after));
            Assert.Equal(before, after);
            Assert.False(journal.HasPending);
        }
        finally
        {
            GammaRampService.TryWrite(device, before); // never leave the screen changed
        }
    }
}
