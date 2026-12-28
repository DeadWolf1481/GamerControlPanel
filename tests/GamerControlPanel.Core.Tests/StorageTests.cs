using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.Core.Tests;

public class JsonFileTests
{
    [Fact]
    public void Save_then_load_round_trips_values()
    {
        using var temp = new TempFolder();
        var path = temp.File("settings.json");
        var settings = new AppSettings { Language = "tr", StartMinimized = true, CloseToTray = false };

        JsonFile.Save(path, settings);
        var loaded = JsonFile.LoadOrCreate(path, () => new AppSettings());

        Assert.Equal("tr", loaded.Language);
        Assert.True(loaded.StartMinimized);
        Assert.False(loaded.CloseToTray);
    }

    [Fact]
    public void Missing_file_returns_defaults()
    {
        using var temp = new TempFolder();
        var loaded = JsonFile.LoadOrCreate(temp.File("nope.json"), () => new AppSettings());
        Assert.True(loaded.CloseToTray);
    }

    [Fact]
    public void The_first_start_is_in_English_and_a_saved_language_is_kept()
    {
        using var temp = new TempFolder();
        Assert.Equal("en", JsonFile.LoadOrCreate(temp.File("nope.json"), () => new AppSettings()).Language);

        // Older versions saved "" (follow Windows): an update must not change the language.
        var old = temp.File("settings.json");
        File.WriteAllText(old, """{ "schemaVersion": 1, "language": "" }""");
        Assert.Equal("", JsonFile.LoadOrCreate(old, () => new AppSettings()).Language);
    }

    [Fact]
    public void Corrupt_file_is_quarantined_and_defaults_are_used()
    {
        using var temp = new TempFolder();
        var path = temp.File("settings.json");
        File.WriteAllText(path, "{ this is not json");

        var loaded = JsonFile.LoadOrCreate(path, () => new AppSettings());

        Assert.True(loaded.CloseToTray);
        Assert.False(File.Exists(path));
        Assert.Single(Directory.GetFiles(temp.Path, "settings.json.corrupt-*"));
    }

    [Fact]
    public void Save_overwrites_atomically_and_leaves_no_temp_file()
    {
        using var temp = new TempFolder();
        var path = temp.File("settings.json");
        JsonFile.Save(path, new AppSettings { Language = "en" });
        JsonFile.Save(path, new AppSettings { Language = "tr" });

        Assert.Equal("tr", JsonFile.LoadOrCreate(path, () => new AppSettings()).Language);
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void Enums_are_written_as_readable_text()
    {
        using var temp = new TempFolder();
        var path = temp.File("p.json");
        var profile = new GameProfile { Id = "x", Name = "Masaüstü" };
        profile.Crosshair.Shape = CrosshairShape.Circle;

        JsonFile.Save(path, profile);
        var text = File.ReadAllText(path);

        Assert.Contains("\"circle\"", text);
        Assert.Contains("Masaüstü", text); // non-ASCII stays readable
    }
}

public class ProfileRepositoryTests
{
    [Fact]
    public void LoadAll_creates_the_default_profile_on_first_run()
    {
        using var temp = new TempFolder();
        var repo = new ProfileRepository(new AppPaths(temp.Path));

        var profiles = repo.LoadAll("Desktop");

        var only = Assert.Single(profiles);
        Assert.True(only.IsDefault);
        Assert.Equal("Desktop", only.Name);
        Assert.True(File.Exists(Path.Combine(temp.Path, "profiles", "default.json")));
    }

    [Fact]
    public void Saved_profiles_load_back_with_all_sections_default_first()
    {
        using var temp = new TempFolder();
        var repo = new ProfileRepository(new AppPaths(temp.Path));
        repo.LoadAll("Desktop");

        var profile = ProfileRepository.CreateNew("Valorant");
        profile.Display.Enabled = true;
        profile.Display.Gamma = 1.35;
        profile.Crosshair.Color = "#ff0000";
        profile.Overlay.Position = OverlayPosition.BottomRight;
        profile.Boost.RaiseGamePriority = true;
        profile.Graphics.Preset = GraphicsPreset.FpsFirst;
        repo.Save(profile);

        var loaded = repo.LoadAll("Desktop");

        Assert.Equal(2, loaded.Count);
        Assert.True(loaded[0].IsDefault);
        var back = loaded[1];
        Assert.Equal(profile.Id, back.Id);
        Assert.True(back.Display.Enabled);
        Assert.Equal(1.35, back.Display.Gamma);
        Assert.Equal("#FF0000", back.Crosshair.Color); // normalized on load
        Assert.Equal(OverlayPosition.BottomRight, back.Overlay.Position);
        Assert.True(back.Boost.RaiseGamePriority);
        Assert.Equal(GraphicsPreset.FpsFirst, back.Graphics.Preset);
    }

    [Fact]
    public void Delete_moves_the_file_to_backups()
    {
        using var temp = new TempFolder();
        var repo = new ProfileRepository(new AppPaths(temp.Path));
        var profile = ProfileRepository.CreateNew("CS2");
        repo.Save(profile);

        repo.Delete(profile.Id);

        Assert.False(File.Exists(Path.Combine(temp.Path, "profiles", profile.Id + ".json")));
        Assert.Single(Directory.GetFiles(Path.Combine(temp.Path, "backups", "profiles"), profile.Id + "-*.json"));
    }

    [Fact]
    public void Default_profile_cannot_be_deleted()
    {
        using var temp = new TempFolder();
        var repo = new ProfileRepository(new AppPaths(temp.Path));
        Assert.Throws<InvalidOperationException>(() => repo.Delete(GameProfile.DefaultId));
    }

    [Theory]
    [InlineData("../evil")]
    [InlineData("a/b")]
    [InlineData("UPPER")]
    [InlineData("")]
    [InlineData("con:")]
    public void Unsafe_ids_are_rejected(string id)
    {
        Assert.False(ProfileRepository.IsValidId(id));
        using var temp = new TempFolder();
        var repo = new ProfileRepository(new AppPaths(temp.Path));
        Assert.Throws<ArgumentException>(() => repo.Save(new GameProfile { Id = id, Name = "x" }));
    }

    [Fact]
    public void Duplicate_copies_settings_with_a_new_id_and_no_game()
    {
        var source = ProfileRepository.CreateNew("Apex");
        source.GameId = "apex";
        source.Crosshair.Size = 42;

        var copy = ProfileRepository.Duplicate(source, "Apex (copy)");

        Assert.NotEqual(source.Id, copy.Id);
        Assert.True(ProfileRepository.IsValidId(copy.Id));
        Assert.Null(copy.GameId);
        Assert.Equal(42, copy.Crosshair.Size);
        Assert.NotSame(source.Crosshair, copy.Crosshair);
    }

    [Fact]
    public void Out_of_range_values_from_hand_edited_files_are_clamped()
    {
        using var temp = new TempFolder();
        var paths = new AppPaths(temp.Path);
        paths.EnsureCreated();
        File.WriteAllText(Path.Combine(paths.ProfilesDirectory, "p-hand.json"), """
            {
              "name": "  ",
              "display": { "brightness": 999, "gamma": -3, "colorFilter": "grayscale" },
              "crosshair": { "color": "not-a-color", "size": 5000, "opacity": 0 },
              "overlay": null
            }
            """);

        var profile = new ProfileRepository(paths).LoadAll("Desktop").Single(p => p.Id == "p-hand");

        Assert.Equal("p-hand", profile.Name);
        Assert.Equal(DisplaySettings.MaxBrightness, profile.Display.Brightness);
        Assert.Equal(DisplaySettings.MinGamma, profile.Display.Gamma);
        Assert.Equal(ColorFilterMode.Grayscale, profile.Display.ColorFilter);
        Assert.Equal(CrosshairSettings.DefaultColor, profile.Crosshair.Color);
        Assert.Equal(CrosshairSettings.MaxSize, profile.Crosshair.Size);
        Assert.Equal(CrosshairSettings.MinOpacity, profile.Crosshair.Opacity);
        Assert.NotNull(profile.Overlay);
    }
}

public class SettingsServiceTests
{
    [Fact]
    public void Administrator_mode_is_off_by_default_and_read_back_when_chosen()
    {
        using var temp = new TempFolder();
        var paths = new AppPaths(temp.Path);
        paths.EnsureCreated();
        Assert.False(SettingsService.PeekRunAsAdministrator(paths)); // no file yet

        var settings = new SettingsService(paths);
        Assert.False(settings.Current.RunAsAdministrator);
        Assert.False(settings.Current.CpuTemperatureEnabled);
        settings.Current.RunAsAdministrator = true;
        Assert.True(settings.TrySave());

        Assert.True(SettingsService.PeekRunAsAdministrator(paths));
    }

    [Fact]
    public void Peeking_a_damaged_file_says_no_and_leaves_the_file_alone()
    {
        using var temp = new TempFolder();
        var paths = new AppPaths(temp.Path);
        paths.EnsureCreated();
        File.WriteAllText(paths.SettingsFile, "{ not json");

        Assert.False(SettingsService.PeekRunAsAdministrator(paths));
        Assert.True(File.Exists(paths.SettingsFile)); // repair is left to the normal start-up
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(9, 2)]
    public void Sensor_interval_is_kept_between_one_and_two_seconds(int stored, int expected)
    {
        var settings = new AppSettings { SensorIntervalSeconds = stored };
        settings.Normalize();
        Assert.Equal(expected, settings.SensorIntervalSeconds);
    }
}
