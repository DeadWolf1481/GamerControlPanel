using GamerControlPanel.Core.Display;
using GamerControlPanel.Core.Restore;

namespace GamerControlPanel.Core.Tests;

public class DisplayModeTests
{
    private static readonly DisplayMode Desktop = new(1920, 1080, 144, 32);
    private static readonly DisplayMode FourThree = new(1280, 960, 60, 32);

    [Theory]
    [InlineData(1920, 1080, "16:9")]
    [InlineData(1366, 768, "16:9")]
    [InlineData(1360, 768, "16:9")]
    [InlineData(1728, 1080, "16:10")]
    [InlineData(1680, 1050, "16:10")]
    [InlineData(1280, 960, "4:3")]
    [InlineData(1440, 1080, "4:3")]
    [InlineData(800, 600, "4:3")]
    [InlineData(1280, 1024, "5:4")]
    [InlineData(2560, 1080, "21:9")]
    [InlineData(3440, 1440, "21:9")]
    [InlineData(5120, 1440, "32:9")]
    [InlineData(1600, 1024, "25:16")]
    public void Aspect_ratios_get_their_usual_names(int width, int height, string expected) =>
        Assert.Equal(expected, DisplayModeService.AspectRatio(width, height));

    [Fact]
    public void Choices_are_one_per_size_with_the_best_refresh_rate()
    {
        using var temp = new TempFolder();
        var api = new FakeModeApi(Desktop,
            Desktop, new(1920, 1080, 60, 32), FourThree, new(1280, 960, 75, 32), new(1280, 960, 120, 16),
            new(640, 480, 60, 32), new(1080, 1920, 60, 32), new(800, 600, 60, 32));
        var service = new DisplayModeService(new RestoreJournal(temp.File("j.json")), api);

        var choices = service.Choices();

        Assert.Equal(["1920×1080", "1280×960", "800×600"], choices.Select(c => c.SizeText));
        Assert.Equal(144, choices[0].Mode.Frequency);
        Assert.Equal(75, choices[1].Mode.Frequency); // the 16-bit 120 Hz mode does not count
        Assert.Equal("4:3", choices[1].AspectRatio);
    }

    [Fact]
    public void A_mode_is_journaled_applied_and_put_back()
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("j.json"));
        var api = new FakeModeApi(Desktop, Desktop, FourThree) { HonorsStretch = true };
        var service = new DisplayModeService(journal, api);

        Assert.Equal(ModeChangeResult.Applied, service.Apply(FourThree, ModeScaling.Stretch));
        Assert.Equal(FourThree, api.Mode);
        Assert.Equal(DisplayModeService.DmdfoStretch, api.FixedOutput);
        Assert.True(api.LastSetWasTemporary);
        Assert.True(service.IsChanged);
        Assert.Equal(Desktop, service.OriginalMode);
        Assert.True(journal.HasPending);

        Assert.True(service.Revert());
        Assert.Equal(Desktop, api.Mode);
        Assert.False(service.IsChanged);
        Assert.False(journal.HasPending);
    }

    [Fact]
    public void Switching_again_keeps_the_first_original()
    {
        using var temp = new TempFolder();
        var other = new DisplayMode(1024, 768, 60, 32);
        var api = new FakeModeApi(Desktop, Desktop, FourThree, other) { HonorsStretch = true };
        var service = new DisplayModeService(new RestoreJournal(temp.File("j.json")), api);

        service.Apply(FourThree, ModeScaling.Stretch);
        service.Apply(other, ModeScaling.Stretch);
        Assert.Equal(Desktop, service.OriginalMode);

        service.Revert();
        Assert.Equal(Desktop, api.Mode);
    }

    [Fact]
    public void A_refused_mode_changes_nothing()
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("j.json"));
        var api = new FakeModeApi(Desktop, Desktop);
        var service = new DisplayModeService(journal, api);

        Assert.Equal(ModeChangeResult.NotSupported, service.Apply(FourThree, ModeScaling.Stretch));
        Assert.Equal(Desktop, api.Mode);
        Assert.False(service.IsChanged);
        Assert.False(journal.HasPending);
        Assert.Equal(0, api.SetCalls);
    }

    [Fact]
    public void A_failed_switch_leaves_nothing_pending()
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("j.json"));
        var api = new FakeModeApi(Desktop, Desktop, FourThree) { FailSet = true };
        var service = new DisplayModeService(journal, api);

        Assert.Equal(ModeChangeResult.Failed, service.Apply(FourThree, ModeScaling.Stretch));
        Assert.Equal(Desktop, api.Mode);
        Assert.False(service.IsChanged);
        Assert.False(journal.HasPending);
    }

    [Fact]
    public void A_stretch_the_driver_does_not_report_is_flagged()
    {
        using var temp = new TempFolder();
        var api = new FakeModeApi(Desktop, Desktop, FourThree, new(1280, 720, 60, 32)) { HonorsStretch = false };
        var service = new DisplayModeService(new RestoreJournal(temp.File("j.json")), api);

        Assert.Equal(ModeChangeResult.AppliedWithoutStretch, service.Apply(FourThree, ModeScaling.Stretch));
        Assert.Equal(ModeChangeResult.Applied, service.Apply(new(1280, 720, 60, 32), ModeScaling.Stretch)); // same shape: nothing to stretch
        Assert.Equal(ModeChangeResult.Applied, service.Apply(FourThree, ModeScaling.GpuDefault));
    }

    [Fact]
    public void After_a_crash_the_next_start_puts_the_desktop_back()
    {
        using var temp = new TempFolder();
        var api = new FakeModeApi(Desktop, Desktop, FourThree);
        new DisplayModeService(new RestoreJournal(temp.File("j.json")), api).Apply(FourThree, ModeScaling.Stretch);
        Assert.Equal(FourThree, api.Mode); // "crash": nothing was reverted

        var journal = new RestoreJournal(temp.File("j.json"));
        var report = new RestoreCoordinator(journal, [new DisplayModeService(journal, api)]).RestoreAll();

        Assert.True(report.AllRestored);
        Assert.Equal(Desktop, api.Mode);
        Assert.False(journal.HasPending);
    }

    [Fact]
    public void Nothing_is_switched_when_Windows_already_put_the_desktop_back()
    {
        using var temp = new TempFolder();
        var api = new FakeModeApi(Desktop, Desktop, FourThree);
        new DisplayModeService(new RestoreJournal(temp.File("j.json")), api).Apply(FourThree, ModeScaling.Stretch);
        api.ResetToSaved("x"); // e.g. the PC restarted: the temporary mode is gone
        var calls = api.SetCalls + api.ResetCalls;

        var journal = new RestoreJournal(temp.File("j.json"));
        new RestoreCoordinator(journal, [new DisplayModeService(journal, api)]).RestoreAll();

        Assert.Equal(calls, api.SetCalls + api.ResetCalls);
        Assert.False(journal.HasPending);
    }

    [Fact]
    public void A_game_profile_keeps_its_resolution_and_bad_values_are_cleared()
    {
        using var temp = new TempFolder();
        var repo = new Storage.ProfileRepository(new Storage.AppPaths(temp.Path));
        var profile = Storage.ProfileRepository.CreateForGame("cs2", "Counter-Strike 2", ["default"]);
        profile.Resolution.Set(1280, 960);
        profile.Resolution.Scaling = ModeScaling.GpuDefault;
        repo.Save(profile);

        var loaded = repo.LoadAll("Desktop").Single(p => p.Id == profile.Id);
        Assert.True(loaded.Resolution.IsSet);
        Assert.Equal((1280, 960), (loaded.Resolution.Width, loaded.Resolution.Height));
        Assert.Equal(ModeScaling.GpuDefault, loaded.Resolution.Scaling);

        var copy = Storage.ProfileRepository.Duplicate(loaded, "Copy");
        Assert.Equal(1280, copy.Resolution.Width);

        var bad = new Models.ResolutionSettings { Enabled = true, Width = 320, Height = 200, Scaling = (ModeScaling)42 };
        bad.Normalize();
        Assert.False(bad.IsSet);
        Assert.Equal(ModeScaling.Stretch, bad.Scaling);
    }

    private sealed class FakeModeApi : IDisplayModeApi
    {
        private readonly DisplayMode _saved;
        private readonly List<DisplayMode> _modes;

        public FakeModeApi(DisplayMode current, params DisplayMode[] modes)
        {
            _saved = current;
            Mode = current;
            _modes = [.. modes];
        }

        public DisplayMode Mode { get; private set; }

        public int FixedOutput { get; private set; }

        public bool HonorsStretch { get; init; }

        public bool FailSet { get; init; }

        public bool LastSetWasTemporary { get; private set; }

        public int SetCalls { get; private set; }

        public int ResetCalls { get; private set; }

        public string? PrimaryDevice() => @"\\.\DISPLAY1";

        public (DisplayMode Mode, int FixedOutput)? Current(string device) => (Mode, FixedOutput);

        public IReadOnlyList<DisplayMode> Modes(string device) => _modes;

        public int Test(string device, DisplayMode mode, int fixedOutput) => _modes.Contains(mode) ? 0 : -2;

        public int SetTemporary(string device, DisplayMode mode, int fixedOutput)
        {
            SetCalls++;
            if (FailSet || !_modes.Contains(mode))
            {
                return -1;
            }

            Mode = mode;
            FixedOutput = HonorsStretch || fixedOutput == 0 ? fixedOutput : 0;
            LastSetWasTemporary = true;
            return 0;
        }

        public int ResetToSaved(string device)
        {
            ResetCalls++;
            Mode = _saved;
            FixedOutput = 0;
            return 0;
        }
    }
}
