using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Overlay;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.Core.Tests;

public class ScopeTests
{
    [Fact]
    public void Hold_is_scoped_exactly_while_the_key_is_down()
    {
        var scope = new ScopeTracker();
        scope.Reset(ScopeMode.Hold, isDown: false);

        Assert.False(scope.Update(false));
        Assert.True(scope.Update(true));
        Assert.True(scope.IsScoped);
        Assert.False(scope.Update(true)); // still held: nothing changed
        Assert.True(scope.IsScoped);
        Assert.True(scope.Update(false));
        Assert.False(scope.IsScoped);
    }

    [Fact]
    public void Toggle_changes_on_every_press_not_on_release()
    {
        var scope = new ScopeTracker();
        scope.Reset(ScopeMode.Toggle, isDown: false);

        Assert.True(scope.Update(true));
        Assert.False(scope.Update(true));
        Assert.False(scope.Update(false));
        Assert.True(scope.IsScoped); // released, still scoped in
        Assert.True(scope.Update(true));
        Assert.False(scope.IsScoped);
    }

    [Fact]
    public void Starting_with_the_key_already_down_only_counts_when_holding()
    {
        var scope = new ScopeTracker();
        scope.Reset(ScopeMode.Hold, isDown: true);
        Assert.True(scope.IsScoped);

        scope.Reset(ScopeMode.Toggle, isDown: true);
        Assert.False(scope.IsScoped);
        Assert.False(scope.Update(true)); // the same press
        Assert.False(scope.Update(false));
        Assert.True(scope.Update(true)); // a new one
    }

    [Fact]
    public void Reset_puts_toggle_back_to_not_scoped()
    {
        var scope = new ScopeTracker();
        scope.Reset(ScopeMode.Toggle, isDown: false);
        scope.Update(true);
        Assert.True(scope.IsScoped);

        scope.Reset(ScopeMode.Toggle, isDown: false);
        Assert.False(scope.IsScoped);
    }

    [Theory]
    [InlineData(ScopeKey.LeftButton, true)]
    [InlineData(ScopeKey.RightButton, true)]
    [InlineData(ScopeKey.SideButton2, true)]
    [InlineData('Q', true)]
    [InlineData(ScopeKey.Shift, true)]
    [InlineData(0xBA, true)]  // a letter such as Ş on Turkish keyboards
    [InlineData(0, false)]
    [InlineData(0x03, false)] // Ctrl+Break
    [InlineData(0x1B, false)] // Escape
    [InlineData(0x5B, false)] // Windows key
    [InlineData(0xFF, false)]
    [InlineData(-5, false)]
    public void Valid_scope_keys(int key, bool valid) => Assert.Equal(valid, ScopeKey.IsValid(key));

    [Fact]
    public async Task Watcher_reports_changes_and_stops_when_told()
    {
        var down = false;
        var changes = 0;
        using var watcher = new ScopeWatcher { IsKeyDown = key => key == 'Q' && Volatile.Read(ref down) };
        watcher.Changed += () => Interlocked.Increment(ref changes);

        watcher.Start('Q', ScopeMode.Hold);
        Assert.False(watcher.IsScoped);
        Volatile.Write(ref down, true);
        await WaitFor(() => watcher.IsScoped);
        watcher.Start('Q', ScopeMode.Hold); // the same key again: keeps its state
        Assert.True(watcher.IsScoped);
        Volatile.Write(ref down, false);
        await WaitFor(() => !watcher.IsScoped);
        await WaitFor(() => Volatile.Read(ref changes) == 2);

        watcher.Stop();
        Volatile.Write(ref down, true);
        await Task.Delay(100);
        Assert.False(watcher.IsScoped);
        Assert.False(watcher.IsRunning);
        Assert.Equal(2, Volatile.Read(ref changes));
    }

    private static async Task WaitFor(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await Task.Delay(10);
        }

        Assert.True(condition());
    }

    [Fact]
    public void Key_names()
    {
        Assert.Equal("Q", ScopeKey.KeyName('Q'));
        Assert.Equal("F5", ScopeKey.KeyName(0x74));
        Assert.Equal("Shift", ScopeKey.KeyName(ScopeKey.Simplify(0xA1)));
        Assert.Equal("Ctrl", ScopeKey.KeyName(ScopeKey.Simplify(0xA2)));
        Assert.Equal("Alt", ScopeKey.KeyName(ScopeKey.Simplify(0xA5)));
        Assert.Equal("Ş", ScopeKey.KeyName(0xBA, _ => 'Ş'));
        Assert.Equal("0xBA", ScopeKey.KeyName(0xBA, _ => '\0'));
    }

    [Fact]
    public void Off_with_right_click_held_by_default_and_reset_returns_there()
    {
        var settings = new CrosshairSettings { HideWhenScoped = true, ScopeKey = 'Q', ScopeMode = ScopeMode.Toggle };
        settings.ResetToDefaults();

        Assert.False(settings.HideWhenScoped);
        Assert.Equal(ScopeKey.RightButton, settings.ScopeKey);
        Assert.Equal(ScopeMode.Hold, settings.ScopeMode);
    }

    [Fact]
    public void Scope_settings_are_saved_with_the_profile_and_bad_values_are_repaired()
    {
        using var temp = new TempFolder();
        var paths = new AppPaths(temp.Path);
        paths.EnsureCreated();
        var repository = new ProfileRepository(paths);
        var profile = repository.LoadAll("Desktop")[0];
        profile.Crosshair.HideWhenScoped = true;
        profile.Crosshair.ScopeMode = ScopeMode.Toggle;
        profile.Crosshair.ScopeKey = ScopeKey.LeftButton;
        repository.Save(profile);
        File.WriteAllText(Path.Combine(paths.ProfilesDirectory, "p-hand.json"),
            """{ "name": "Hand", "crosshair": { "hideWhenScoped": true, "scopeKey": 27 } }""");

        var loaded = new ProfileRepository(paths).LoadAll("Desktop");
        var saved = loaded.Single(p => p.Id == profile.Id).Crosshair;
        Assert.True(saved.HideWhenScoped);
        Assert.Equal(ScopeMode.Toggle, saved.ScopeMode);
        Assert.Equal(ScopeKey.LeftButton, saved.ScopeKey);
        Assert.Equal(ScopeKey.Default, loaded.Single(p => p.Id == "p-hand").Crosshair.ScopeKey);
    }
}
