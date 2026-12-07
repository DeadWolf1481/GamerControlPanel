using System.Text.Json;
using System.Text.RegularExpressions;
using GamerControlPanel.Core.Graphics;
using GamerControlPanel.Core.Hardware;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.Core.Tests;

public class LocalizedTextTests
{
    private static LocalizedText Parse(string json) => JsonSerializer.Deserialize<LocalizedText>(json, JsonFile.Options)!;

    [Fact]
    public void A_plain_string_is_the_same_in_every_language()
    {
        var text = Parse("\"Off\"");
        Assert.True(text.IsLanguageNeutral);
        Assert.Equal("Off", text.Get("tr"));
        Assert.Equal("Off", text.Get("en"));
        Assert.True(text.Has("de"));
    }

    [Fact]
    public void An_object_has_one_text_per_language_and_falls_back_to_english()
    {
        var text = Parse("""{ "tr": "Kapalı", "en": "Off" }""");
        Assert.False(text.IsLanguageNeutral);
        Assert.Equal("Kapalı", text.Get("tr"));
        Assert.Equal("Off", text.Get("en"));
        Assert.Equal("Off", text.Get("de"));
        Assert.False(text.Has("de"));
    }

    [Fact]
    public void Without_english_any_text_is_better_than_none()
    {
        Assert.Equal("Yalnızca", Parse("""{ "tr": "Yalnızca" }""").Get("en"));
        Assert.True(Parse("\"  \"").IsEmpty);
        Assert.True(Parse("""{ "tr": "" }""").IsEmpty);
    }

    [Fact]
    public void Round_trips_through_json()
    {
        var neutral = JsonSerializer.Serialize(Parse("\"High\""), JsonFile.Options);
        Assert.Equal("\"High\"", neutral);
        var localized = Parse(JsonSerializer.Serialize(Parse("""{ "tr": "Yüksek", "en": "High" }"""), JsonFile.Options));
        Assert.Equal("Yüksek", localized.Get("tr"));
        Assert.Equal("High", localized.Get("en"));
    }

    [Fact]
    public void A_number_is_rejected()
    {
        Assert.Throws<JsonException>(() => Parse("42"));
    }
}

public class GraphicsGuideTests
{
    private static readonly string ShippedGuide = Path.Combine(AppContext.BaseDirectory, "Data", "graphics.json");
    private static readonly string[] Languages = ["tr", "en"];
    private static readonly string[] KnownTokens = [GraphicsAdvisor.RefreshToken, GraphicsAdvisor.ResolutionToken];

    internal static GraphicsCatalog LoadShipped()
    {
        var catalog = new GraphicsCatalog();
        using var stream = File.OpenRead(ShippedGuide);
        Assert.True(catalog.Load(stream, "graphics.json"));
        return catalog;
    }

    private static IEnumerable<GameGraphicsGuide> AllGuides(GraphicsCatalog catalog) => [catalog.General!, .. catalog.Games];

    [Fact]
    public void Shipped_guide_loads_with_source_date_and_general_tips()
    {
        var catalog = LoadShipped();

        Assert.NotNull(catalog.General);
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}$", catalog.Updated);
        Assert.NotNull(catalog.Source);
        foreach (var language in Languages)
        {
            Assert.True(catalog.Source!.Has(language), $"source text in '{language}'");
        }
    }

    [Fact]
    public void Every_built_in_game_has_its_own_advice()
    {
        using var temp = new TempFolder();
        var games = GameCatalogTests.LoadShipped(temp);
        var catalog = LoadShipped();

        var missing = games.All.Where(g => catalog.Find(g.Id) is null).Select(g => g.Id).ToList();
        Assert.True(missing.Count == 0, "No advice for: " + string.Join(", ", missing));
        var unknown = catalog.Games.Where(g => games.Find(g.GameId) is null).Select(g => g.GameId).ToList();
        Assert.True(unknown.Count == 0, "Advice for games not in games.json: " + string.Join(", ", unknown));
    }

    [Fact]
    public void Every_text_is_written_in_every_language()
    {
        var problems = new List<string>();
        foreach (var guide in AllGuides(LoadShipped()))
        {
            var id = guide.GameId.Length == 0 ? "general" : guide.GameId;
            Check($"{id} menu path", guide.MenuPath, mayBeMissing: true);
            Check($"{id} note", guide.Note, mayBeMissing: true);
            foreach (var setting in guide.Settings)
            {
                var name = $"{id}/{setting.Name.Get("en")}";
                Check(name + " name", setting.Name);
                Check(name + " fps", setting.Fps);
                Check(name + " balanced", setting.Balanced);
                Check(name + " quality", setting.Quality);
                foreach (var (tier, values) in new[] { ("entry", setting.Entry), ("high", setting.High) })
                {
                    Check($"{name} {tier} fps", values?.Fps, mayBeMissing: true);
                    Check($"{name} {tier} balanced", values?.Balanced, mayBeMissing: true);
                    Check($"{name} {tier} quality", values?.Quality, mayBeMissing: true);
                }

                // The reason is always explained in the user's language.
                if (setting.Why is not { IsLanguageNeutral: false } why || Languages.Any(l => !why.Has(l)))
                {
                    problems.Add(name + " why: needs tr and en");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));

        void Check(string what, LocalizedText? text, bool mayBeMissing = false)
        {
            if (text is null)
            {
                if (!mayBeMissing)
                {
                    problems.Add(what + ": missing");
                }

                return;
            }

            if (text.IsEmpty || Languages.Any(l => !text.Has(l)))
            {
                problems.Add(what + ": needs one text or tr and en");
            }

            foreach (var language in Languages)
            {
                foreach (Match token in Regex.Matches(text.Get(language), @"\{[^}]*\}"))
                {
                    if (!KnownTokens.Contains(token.Value))
                    {
                        problems.Add($"{what}: unknown token {token.Value}");
                    }
                }
            }
        }
    }

    [Fact]
    public void Setting_names_are_unique_within_a_game()
    {
        foreach (var guide in AllGuides(LoadShipped()))
        {
            Assert.True(guide.Settings.Count >= 3, $"{guide.GameId}: too few settings");
            var duplicates = guide.Settings.GroupBy(s => s.Name.Get("en")).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Assert.True(duplicates.Count == 0, $"{guide.GameId}: duplicate {string.Join(", ", duplicates)}");
        }
    }

    [Fact]
    public void Every_game_gives_a_complete_answer_for_every_choice()
    {
        var tokens = GraphicsAdvisor.ScreenTokens(144, 2560, 1440, "?", "?");
        foreach (var guide in AllGuides(LoadShipped()))
        {
            foreach (var preset in Enum.GetValues<GraphicsPreset>())
            {
                foreach (var tier in Enum.GetValues<HardwareTier>())
                {
                    foreach (var language in Languages)
                    {
                        var rows = GraphicsAdvisor.Recommend(guide, preset, tier, language, tokens);
                        Assert.Equal(guide.Settings.Count, rows.Count);
                        Assert.All(rows, r =>
                        {
                            Assert.False(string.IsNullOrWhiteSpace(r.Name));
                            Assert.False(string.IsNullOrWhiteSpace(r.Value));
                            Assert.False(string.IsNullOrWhiteSpace(r.Why));
                            Assert.DoesNotContain("{", r.Value + r.Why + r.Name);
                        });
                    }
                }
            }
        }
    }

    [Fact]
    public void Medium_confidence_games_say_why()
    {
        foreach (var guide in LoadShipped().Games)
        {
            Assert.True(guide.Confidence is "high" or "medium", $"{guide.GameId}: confidence '{guide.Confidence}'");
            Assert.NotNull(guide.MenuPath);
        }
    }

    [Fact]
    public void Invalid_entries_are_skipped()
    {
        const string json = """
            {
              "games": [
                { "gameId": "ok", "settings": [ { "name": "V-Sync", "fps": "Off", "balanced": "Off", "quality": "Off" } ] },
                { "gameId": "no-quality", "settings": [ { "name": "V-Sync", "fps": "Off", "balanced": "Off" } ] },
                { "gameId": "", "settings": [ { "name": "V-Sync", "fps": "Off", "balanced": "Off", "quality": "Off" } ] },
                { "gameId": "empty", "settings": [] },
                { "gameId": "ok", "settings": [ { "name": "Twice", "fps": "Off", "balanced": "Off", "quality": "Off" } ] }
              ]
            }
            """;
        var catalog = new GraphicsCatalog();
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));

        Assert.True(catalog.Load(stream, "test"));
        Assert.Single(catalog.Games);
        Assert.Equal("V-Sync", catalog.Find("OK")!.Settings[0].Name.Get("en"));
        Assert.Null(catalog.General);
    }

    [Fact]
    public void Broken_json_is_refused()
    {
        var catalog = new GraphicsCatalog();
        using var stream = new MemoryStream("{ not json"u8.ToArray());
        Assert.False(catalog.Load(stream, "test"));
        Assert.False(catalog.IsLoaded);
    }
}

public class GraphicsAdvisorTests
{
    [Theory]
    [InlineData(GraphicsPreset.FpsFirst, HardwareTier.Entry, GraphicsPreset.FpsFirst)]
    [InlineData(GraphicsPreset.Balanced, HardwareTier.Entry, GraphicsPreset.FpsFirst)]
    [InlineData(GraphicsPreset.QualityFirst, HardwareTier.Entry, GraphicsPreset.Balanced)]
    [InlineData(GraphicsPreset.FpsFirst, HardwareTier.Mid, GraphicsPreset.FpsFirst)]
    [InlineData(GraphicsPreset.Balanced, HardwareTier.Mid, GraphicsPreset.Balanced)]
    [InlineData(GraphicsPreset.QualityFirst, HardwareTier.Mid, GraphicsPreset.QualityFirst)]
    [InlineData(GraphicsPreset.FpsFirst, HardwareTier.High, GraphicsPreset.FpsFirst)]
    [InlineData(GraphicsPreset.Balanced, HardwareTier.High, GraphicsPreset.QualityFirst)]
    [InlineData(GraphicsPreset.QualityFirst, HardwareTier.High, GraphicsPreset.QualityFirst)]
    public void A_weaker_pc_leans_to_fps_and_a_stronger_one_to_quality(GraphicsPreset chosen, HardwareTier tier, GraphicsPreset expected)
    {
        Assert.Equal(expected, GraphicsAdvisor.EffectivePreset(chosen, tier));
    }

    private static GameGraphicsGuide Guide() => new()
    {
        GameId = "test",
        Settings =
        [
            new GraphicsSettingAdvice
            {
                Name = new("Shadows"),
                Fps = new("Low"),
                Balanced = new("Medium"),
                Quality = new("High"),
                Entry = new TierValues { Fps = new("Off") },
                High = new TierValues { Quality = new("Ultra") },
                Why = new(new Dictionary<string, string> { ["tr"] = "Ağır.", ["en"] = "Heavy." }),
            },
            new GraphicsSettingAdvice
            {
                Name = new("Max FPS"),
                Fps = new(new Dictionary<string, string> { ["tr"] = "Sınırsız", ["en"] = "Unlimited" }),
                Balanced = new("{hz}"),
                Quality = new("{hz}"),
                Why = new(new Dictionary<string, string> { ["tr"] = "Ekranın {hz} Hz, {res}.", ["en"] = "Screen: {hz} Hz, {res}." }),
            },
        ],
    };

    [Fact]
    public void Tier_values_replace_the_usual_ones()
    {
        var shadows = Guide().Settings[0];
        Assert.Equal("Off", GraphicsAdvisor.ValueFor(shadows, GraphicsPreset.FpsFirst, HardwareTier.Entry)!.Get("en"));
        Assert.Equal("Medium", GraphicsAdvisor.ValueFor(shadows, GraphicsPreset.Balanced, HardwareTier.Entry)!.Get("en"));
        Assert.Equal("Low", GraphicsAdvisor.ValueFor(shadows, GraphicsPreset.FpsFirst, HardwareTier.Mid)!.Get("en"));
        Assert.Equal("Ultra", GraphicsAdvisor.ValueFor(shadows, GraphicsPreset.QualityFirst, HardwareTier.High)!.Get("en"));
        Assert.Equal("High", GraphicsAdvisor.ValueFor(shadows, GraphicsPreset.QualityFirst, HardwareTier.Mid)!.Get("en"));
    }

    [Fact]
    public void Recommend_applies_the_shift_and_the_tier_values()
    {
        // Entry PC asking for balanced: FPS column, then the entry value.
        var rows = GraphicsAdvisor.Recommend(Guide(), GraphicsPreset.Balanced, HardwareTier.Entry, "tr");
        Assert.Equal("Off", rows[0].Value);
        Assert.Equal("Ağır.", rows[0].Why);
        Assert.Equal("Sınırsız", rows[1].Value);

        // High PC asking for balanced: quality column, then the high value.
        rows = GraphicsAdvisor.Recommend(Guide(), GraphicsPreset.Balanced, HardwareTier.High, "en");
        Assert.Equal("Ultra", rows[0].Value);
    }

    [Fact]
    public void Screen_values_fill_the_tokens()
    {
        var tokens = GraphicsAdvisor.ScreenTokens(165, 2560, 1440, "?", "?");
        var rows = GraphicsAdvisor.Recommend(Guide(), GraphicsPreset.Balanced, HardwareTier.Mid, "tr", tokens);
        Assert.Equal("165", rows[1].Value);
        Assert.Equal("Ekranın 165 Hz, 2560×1440.", rows[1].Why);
    }

    [Fact]
    public void Unknown_screen_values_use_the_fallback_words()
    {
        var tokens = GraphicsAdvisor.ScreenTokens(0, 0, 0, "ekranının Hz değeri", "kendi çözünürlüğü");
        var rows = GraphicsAdvisor.Recommend(Guide(), GraphicsPreset.QualityFirst, HardwareTier.Mid, "tr", tokens);
        Assert.Equal("ekranının Hz değeri", rows[1].Value);
        Assert.Contains("kendi çözünürlüğü", rows[1].Why);
    }
}

public class HardwareTierTests
{
    private const long GB = 1024L * 1024 * 1024;

    private static GpuInfo Card(string name, double gb = 8, uint vendor = 0) => new(name, vendor, (long)(gb * GB), false);

    [Theory]
    [InlineData("NVIDIA GeForce GTX 1050 Ti", 4, HardwareTier.Entry)]
    [InlineData("NVIDIA GeForce GTX 1650", 4, HardwareTier.Entry)]
    [InlineData("NVIDIA GeForce MX450", 2, HardwareTier.Entry)]
    [InlineData("NVIDIA GeForce GTX 1060 3GB", 3, HardwareTier.Entry)]
    [InlineData("NVIDIA GeForce RTX 2050", 4, HardwareTier.Entry)]
    [InlineData("NVIDIA GeForce GTX 1650 Ti with Max-Q Design", 4, HardwareTier.Entry)]
    [InlineData("AMD Radeon RX 6500 XT", 4, HardwareTier.Entry)]
    [InlineData("AMD Radeon RX 570 Series", 4, HardwareTier.Entry)]
    [InlineData("Intel(R) Arc(TM) A380 Graphics", 6, HardwareTier.Entry)]
    [InlineData("NVIDIA GeForce GTX 1660 SUPER", 6, HardwareTier.Mid)]
    [InlineData("NVIDIA GeForce GTX 1060 6GB", 6, HardwareTier.Mid)]
    [InlineData("NVIDIA GeForce GTX 1080 Ti", 11, HardwareTier.Mid)]
    [InlineData("NVIDIA GeForce RTX 2060", 6, HardwareTier.Mid)]
    [InlineData("NVIDIA GeForce RTX 2080 SUPER", 8, HardwareTier.Mid)]
    [InlineData("NVIDIA GeForce RTX 3050", 8, HardwareTier.Mid)]
    [InlineData("NVIDIA GeForce RTX 3060", 12, HardwareTier.Mid)]
    [InlineData("NVIDIA GeForce RTX 4060 Laptop GPU", 8, HardwareTier.Mid)]
    [InlineData("NVIDIA GeForce RTX 3050 Laptop GPU", 4, HardwareTier.Mid)]
    [InlineData("NVIDIA GeForce RTX 4050 Laptop GPU", 6, HardwareTier.Mid)]
    [InlineData("NVIDIA GeForce RTX 4070 Laptop GPU", 8, HardwareTier.Mid)]
    [InlineData("NVIDIA GeForce RTX 5060", 8, HardwareTier.Mid)]
    [InlineData("AMD Radeon RX 580 2048SP", 8, HardwareTier.Mid)]
    [InlineData("AMD Radeon RX 5700 XT", 8, HardwareTier.Mid)]
    [InlineData("AMD Radeon RX 6600", 8, HardwareTier.Mid)]
    [InlineData("AMD Radeon RX 6700M", 10, HardwareTier.Mid)]
    [InlineData("AMD Radeon RX 7600", 8, HardwareTier.Mid)]
    [InlineData("AMD Radeon RX 9060 XT", 16, HardwareTier.Mid)]
    [InlineData("Radeon RX Vega 64", 8, HardwareTier.Mid)]
    [InlineData("Intel(R) Arc(TM) A770 Graphics", 16, HardwareTier.Mid)]
    [InlineData("Intel(R) Arc(TM) B580 Graphics", 12, HardwareTier.Mid)]
    [InlineData("NVIDIA GeForce RTX 3070", 8, HardwareTier.High)]
    [InlineData("NVIDIA GeForce RTX 3080 Ti Laptop GPU", 16, HardwareTier.High)]
    [InlineData("NVIDIA GeForce RTX 4080 Laptop GPU", 12, HardwareTier.High)]
    [InlineData("NVIDIA GeForce RTX 4090", 24, HardwareTier.High)]
    [InlineData("NVIDIA GeForce RTX 5070 Ti", 16, HardwareTier.High)]
    [InlineData("AMD Radeon RX 6800 XT", 16, HardwareTier.High)]
    [InlineData("AMD Radeon RX 7900 XTX", 24, HardwareTier.High)]
    [InlineData("AMD Radeon RX 9070 XT", 16, HardwareTier.High)]
    [InlineData("NVIDIA RTX 4000 Ada Generation", 20, HardwareTier.High)]
    [InlineData("Unknown Future Card", 8, HardwareTier.Mid)]
    [InlineData("Unknown Old Card", 2, HardwareTier.Entry)]
    [InlineData("Unknown Big Card", 16, HardwareTier.High)]
    public void Cards_are_placed_by_their_model(string name, double gb, HardwareTier expected)
    {
        Assert.Equal(expected, HardwareTiers.ClassifyGpu(Card(name, gb)));
    }

    [Fact]
    public void Integrated_graphics_and_no_card_are_handled()
    {
        Assert.Equal(HardwareTier.Entry, HardwareTiers.ClassifyGpu(new GpuInfo("AMD Radeon(TM) Graphics", GpuInfo.Amd, 512L * 1024 * 1024, true)));
        Assert.Equal(HardwareTier.Mid, HardwareTiers.ClassifyGpu(null));
    }

    [Theory]
    [InlineData("Intel(R) UHD Graphics 770", GpuInfo.Intel, 0.125, true)]
    [InlineData("Intel(R) Iris(R) Xe Graphics", GpuInfo.Intel, 0.125, true)]
    [InlineData("Intel(R) Arc(TM) Graphics", GpuInfo.Intel, 0.125, true)]
    [InlineData("Intel(R) Arc(TM) 140V GPU (16GB)", GpuInfo.Intel, 0.125, true)]
    [InlineData("Intel(R) Arc(TM) A770 Graphics", GpuInfo.Intel, 16, false)]
    [InlineData("AMD Radeon(TM) Graphics", GpuInfo.Amd, 0.5, true)]
    [InlineData("AMD Radeon 780M Graphics", GpuInfo.Amd, 2, true)]
    [InlineData("AMD Radeon(TM) Vega 8 Graphics", GpuInfo.Amd, 2, true)]
    [InlineData("AMD Radeon RX 7800 XT", GpuInfo.Amd, 16, false)]
    [InlineData("AMD Radeon PRO W7600", GpuInfo.Amd, 8, false)]
    [InlineData("NVIDIA GeForce RTX 4070", GpuInfo.Nvidia, 12, false)]
    public void Integrated_graphics_are_recognized(string name, uint vendor, double gb, bool expected)
    {
        Assert.Equal(expected, HardwareTiers.LooksIntegrated(name, vendor, (long)(gb * GB)));
    }

    private static HardwareInfo Pc(string gpu, double gpuGb, double ramGb, int threads) => new()
    {
        Gpu = Card(gpu, gpuGb),
        MemoryBytes = (long)(ramGb * GB),
        LogicalProcessors = threads,
    };

    [Fact]
    public void A_strong_card_with_little_memory_is_held_back()
    {
        var result = HardwareTiers.Classify(Pc("NVIDIA GeForce RTX 4070", 12, 8, 16));
        Assert.Equal(new TierAssessment(HardwareTier.Mid, HardwareTier.High, TierLimit.Memory), result);

        result = HardwareTiers.Classify(Pc("NVIDIA GeForce RTX 3060", 12, 4, 16));
        Assert.Equal(new TierAssessment(HardwareTier.Entry, HardwareTier.Mid, TierLimit.Memory), result);
    }

    [Fact]
    public void A_strong_card_with_few_cores_is_held_back()
    {
        var result = HardwareTiers.Classify(Pc("NVIDIA GeForce RTX 4070", 12, 32, 6));
        Assert.Equal(new TierAssessment(HardwareTier.Mid, HardwareTier.High, TierLimit.Processor), result);
    }

    [Fact]
    public void A_balanced_pc_keeps_its_card_level()
    {
        Assert.Equal(new TierAssessment(HardwareTier.High, HardwareTier.High, TierLimit.None),
            HardwareTiers.Classify(Pc("AMD Radeon RX 7800 XT", 16, 32, 12)));

        // 16 GB shows up as ~15.9 GB: still the top level.
        Assert.Equal(HardwareTier.High, HardwareTiers.Classify(Pc("NVIDIA GeForce RTX 4070", 12, 15.9, 12)).Tier);

        // Unknown memory and cores do not lower anything.
        Assert.Equal(HardwareTier.High, HardwareTiers.Classify(Pc("NVIDIA GeForce RTX 4070", 12, 0, 0)).Tier);
    }

    [Fact]
    public void The_dedicated_card_or_the_chosen_brand_is_used()
    {
        var integrated = new GpuInfo("Intel(R) UHD Graphics 770", GpuInfo.Intel, 128L * 1024 * 1024, true);
        var dedicated = new GpuInfo("NVIDIA GeForce RTX 3060", GpuInfo.Nvidia, 12 * GB, false);
        GpuInfo[] both = [integrated, dedicated];

        Assert.Same(dedicated, HardwareInspector.PickGpu(both, GpuVendorPreference.Auto));
        Assert.Same(integrated, HardwareInspector.PickGpu(both, GpuVendorPreference.Intel));
        Assert.Same(dedicated, HardwareInspector.PickGpu(both, GpuVendorPreference.Amd)); // no AMD card: automatic
        Assert.Null(HardwareInspector.PickGpu([], GpuVendorPreference.Auto));
    }
}

public class GraphicsSettingsTests
{
    [Fact]
    public void Notes_are_kept_short_and_never_null()
    {
        var settings = new GraphicsSettings { Notes = new string('a', GraphicsSettings.MaxNotesLength + 50) };
        settings.Normalize();
        Assert.Equal(GraphicsSettings.MaxNotesLength, settings.Notes.Length);

        settings.Notes = null!;
        settings.Normalize();
        Assert.Equal("", settings.Notes);
    }

    [Fact]
    public void Reset_keeps_the_users_notes()
    {
        var settings = new GraphicsSettings { Preset = GraphicsPreset.QualityFirst, Notes = "Gölgeler Low" };
        settings.ResetToDefaults();
        Assert.Equal(GraphicsPreset.Balanced, settings.Preset);
        Assert.Equal("Gölgeler Low", settings.Notes);
    }

    [Fact]
    public void Profile_graphics_round_trip()
    {
        using var temp = new TempFolder();
        var path = temp.File("p.json");
        var profile = new GameProfile { Id = "cs2", Name = "CS2", GameId = "cs2" };
        profile.Graphics.Preset = GraphicsPreset.FpsFirst;
        profile.Graphics.Notes = "MSAA 4X";

        JsonFile.Save(path, profile);
        var loaded = JsonFile.LoadOrCreate(path, () => new GameProfile());

        Assert.Equal(GraphicsPreset.FpsFirst, loaded.Graphics.Preset);
        Assert.Equal("MSAA 4X", loaded.Graphics.Notes);
    }

    [Fact]
    public void The_users_own_values_and_settings_survive_a_save_and_reset()
    {
        using var temp = new TempFolder();
        var path = temp.File("p.json");
        var profile = new GameProfile { Id = "mygame", Name = "My game", GameId = "mygame" };
        var changes = 0;
        profile.Graphics.PropertyChanged += (_, _) => changes++;

        profile.Graphics.SetMyValue("Shadows", "  Medium ");
        var own = profile.Graphics.AddOwnSetting()!;
        profile.Graphics.UpdateOwnSetting(own, "Crowd density", "Low");
        Assert.Equal(3, changes); // each change asks the profile to be saved

        JsonFile.Save(path, profile);
        var loaded = JsonFile.LoadOrCreate(path, () => new GameProfile());
        loaded.Normalize("My game");
        Assert.Equal("Medium", loaded.Graphics.MyValue("Shadows"));
        Assert.Equal("Crowd density", Assert.Single(loaded.Graphics.OwnSettings).Name);

        loaded.Graphics.ResetToDefaults(); // the user's own text stays
        Assert.Equal("Medium", loaded.Graphics.MyValue("Shadows"));
        Assert.Single(loaded.Graphics.OwnSettings);
    }

    [Fact]
    public void An_empty_value_removes_it_and_unchanged_values_do_not_resave()
    {
        var settings = new GraphicsSettings();
        var changes = 0;
        settings.PropertyChanged += (_, _) => changes++;

        settings.SetMyValue("Textures", "High");
        settings.SetMyValue("Textures", "High");
        settings.SetMyValue("Textures", "   ");
        settings.SetMyValue("Unknown", "");
        settings.SetMyValue("", "Value");

        Assert.Null(settings.MyValue("Textures"));
        Assert.Equal(2, changes);
    }

    [Fact]
    public void Own_values_and_settings_are_limited()
    {
        var settings = new GraphicsSettings();
        settings.SetMyValue("Shadows", new string('x', 500) + "\nline");
        Assert.Equal(GraphicsSettings.MaxTextLength, settings.MyValue("Shadows")!.Length);

        for (var i = 0; i < GraphicsSettings.MaxMyValues + 5; i++)
        {
            settings.SetMyValue($"Setting {i}", "On");
        }

        Assert.Equal(GraphicsSettings.MaxMyValues, settings.MyValues.Count);

        for (var i = 0; i < GraphicsSettings.MaxOwnSettings; i++)
        {
            Assert.NotNull(settings.AddOwnSetting());
        }

        Assert.Null(settings.AddOwnSetting());
        settings.RemoveOwnSetting(settings.OwnSettings[0]);
        Assert.NotNull(settings.AddOwnSetting());
    }

    [Fact]
    public void Loading_drops_empty_and_broken_entries()
    {
        var settings = new GraphicsSettings
        {
            MyValues = new Dictionary<string, string> { ["Shadows"] = "Low", ["Bloom"] = " ", [" "] = "On" },
            OwnSettings = [new OwnGraphicsSetting { Name = "", Value = "" }, null!, new OwnGraphicsSetting { Name = "Fog", Value = "" }],
        };
        settings.Normalize();
        Assert.Equal(["Shadows"], settings.MyValues.Keys);
        Assert.Equal("Fog", Assert.Single(settings.OwnSettings).Name);

        var missing = new GraphicsSettings { MyValues = null!, OwnSettings = null! };
        missing.Normalize();
        Assert.Empty(missing.MyValues);
        Assert.Empty(missing.OwnSettings);
    }

    [Fact]
    public void Advice_rows_have_a_key_that_is_the_same_in_every_language()
    {
        var guide = GraphicsGuideTests.LoadShipped().General!;
        var tr = GraphicsAdvisor.Recommend(guide, GraphicsPreset.Balanced, HardwareTier.Mid, "tr");
        var en = GraphicsAdvisor.Recommend(guide, GraphicsPreset.Balanced, HardwareTier.Mid, "en");
        Assert.Equal(en.Select(r => r.Key), tr.Select(r => r.Key));
        Assert.Equal(en.Select(r => r.Name), en.Select(r => r.Key));
        Assert.Contains(tr, r => r.Name != r.Key); // Turkish names differ, keys do not
    }

    [Fact]
    public void The_chosen_pc_level_is_saved_and_checked()
    {
        using var temp = new TempFolder();
        var path = temp.File("settings.json");
        Assert.Null(new AppSettings().GraphicsTier);

        JsonFile.Save(path, new AppSettings { GraphicsTier = HardwareTier.High });
        Assert.Contains("\"graphicsTier\": \"high\"", File.ReadAllText(path));
        Assert.Equal(HardwareTier.High, JsonFile.LoadOrCreate(path, () => new AppSettings()).GraphicsTier);

        var invalid = new AppSettings { GraphicsTier = (HardwareTier)7 };
        invalid.Normalize();
        Assert.Null(invalid.GraphicsTier);
    }
}

/// <summary>Reads this PC's real hardware. Opt-in (GCP_INTEGRATION=1).</summary>
public class HardwareIntegrationTests
{
    [IntegrationFact]
    public void The_real_hardware_is_read()
    {
        var info = HardwareInspector.Read(GpuVendorPreference.Auto);

        Assert.True(info.LogicalProcessors > 0);
        Assert.True(info.MemoryBytes > 1024L * 1024 * 1024);
        Assert.True(info.ScreenWidth > 0 && info.ScreenHeight > 0);
        Assert.NotEmpty(info.Gpus);
        Assert.NotNull(info.Gpu);
        Assert.DoesNotContain(info.Gpus, g => g.VendorId == GpuInfo.Microsoft);
        Assert.False(string.IsNullOrWhiteSpace(info.CpuName));
        _ = HardwareTiers.Classify(info);
    }
}
