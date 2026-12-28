using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Models;

namespace GamerControlPanel.Core.Tests;

public class LocalizerTests
{
    private static Localizer CreateWithSampleLanguages()
    {
        var localizer = new Localizer();
        localizer.AddLanguage(new LanguageInfo("en", "English", "English"), new Dictionary<string, string>
        {
            ["Hello"] = "Hello",
            ["OnlyEnglish"] = "Fallback text",
            ["Percent"] = "{0}%",
        });
        localizer.AddLanguage(new LanguageInfo("tr", "Türkçe", "Turkish"), new Dictionary<string, string>
        {
            ["Hello"] = "Merhaba",
            ["Percent"] = "%{0}",
        });
        return localizer;
    }

    [Fact]
    public void Translations_of_a_key_come_from_every_language_that_has_it()
    {
        var localizer = CreateWithSampleLanguages();
        Assert.Equal(["Hello", "Merhaba"], localizer.TranslationsOf("Hello").Order());
        Assert.Equal(["Fallback text"], localizer.TranslationsOf("OnlyEnglish"));
        Assert.Empty(localizer.TranslationsOf("Nothing"));
    }

    [Fact]
    public void Missing_translation_falls_back_to_english_then_to_the_key()
    {
        var localizer = CreateWithSampleLanguages();
        localizer.SetLanguage("tr");

        Assert.Equal("Merhaba", localizer["Hello"]);
        Assert.Equal("Fallback text", localizer["OnlyEnglish"]);
        Assert.Equal("Unknown.Key", localizer["Unknown.Key"]);
    }

    [Fact]
    public void Switching_language_notifies_bindings()
    {
        var localizer = CreateWithSampleLanguages();
        var changed = new List<string?>();
        localizer.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        var events = 0;
        localizer.LanguageChanged += (_, _) => events++;

        localizer.SetLanguage("en");

        Assert.Contains(nameof(Localizer.Revision), changed);
        Assert.Contains("Item[]", changed);
        Assert.Equal(1, events);
    }

    [Fact]
    public void Format_uses_the_language_culture()
    {
        var localizer = CreateWithSampleLanguages();
        localizer.SetLanguage("tr");
        Assert.Equal("%1,5", localizer.FormatText("Percent", 1.5));

        localizer.SetLanguage("en");
        Assert.Equal("1.5%", localizer.FormatText("Percent", 1.5));
    }

    [Fact]
    public void LoadLanguage_reads_a_stream_and_rejects_bad_json_without_throwing()
    {
        var localizer = new Localizer();
        using var good = new MemoryStream("""{ "code": "de", "name": "Deutsch", "strings": { "Hello": "Hallo" } }"""u8.ToArray());
        using var bad = new MemoryStream("""{ not json"""u8.ToArray());

        Assert.True(localizer.LoadLanguage(good, "de.json"));
        Assert.False(localizer.LoadLanguage(bad, "broken.json"));

        localizer.SetLanguage("de");
        Assert.Equal("Hallo", localizer["Hello"]);
    }

    [Theory]
    [InlineData("tr", "en-US", "tr")]       // explicit choice wins
    [InlineData("", "tr-TR", "tr")]         // auto: tr-TR → tr
    [InlineData(null, "de-DE", "en")]       // unknown language → English
    [InlineData("xx", "tr-TR", "tr")]       // unavailable choice → system language
    [InlineData("TR", "en-US", "tr")]       // case-insensitive
    public void ResolveLanguage_picks_the_best_match(string? requested, string uiCulture, string expected)
    {
        var resolved = Localizer.ResolveLanguage(requested, CultureInfo.GetCultureInfo(uiCulture), ["en", "tr"]);
        Assert.Equal(expected, resolved);
    }
}

/// <summary>Checks the real language files shipped with the app.</summary>
public class LanguageFileTests
{
    private static readonly string LanguagesDirectory = Path.Combine(AppContext.BaseDirectory, "Languages");

    private static Localizer LoadShipped()
    {
        var localizer = new Localizer();
        localizer.LoadFrom(LanguagesDirectory);
        return localizer;
    }

    private static IReadOnlyDictionary<string, string> StringsOf(string code)
    {
        var path = Path.Combine(LanguagesDirectory, code + ".json");
        Assert.True(Storage.JsonFile.TryLoad<LanguageFile>(path, out var file), $"{code}.json could not be parsed");
        return file.Strings;
    }

    [Fact]
    public void English_and_Turkish_are_available()
    {
        var codes = LoadShipped().Available.Select(l => l.Code).ToArray();
        Assert.Contains("en", codes);
        Assert.Contains("tr", codes);
    }

    [Fact]
    public void Every_language_has_exactly_the_english_keys()
    {
        var english = StringsOf("en").Keys.ToHashSet();
        foreach (var file in Directory.GetFiles(LanguagesDirectory, "*.json"))
        {
            var code = Path.GetFileNameWithoutExtension(file);
            var keys = StringsOf(code).Keys.ToHashSet();
            Assert.True(english.SetEquals(keys),
                $"{code}.json missing: [{string.Join(", ", english.Except(keys))}] extra: [{string.Join(", ", keys.Except(english))}]");
        }
    }

    [Fact]
    public void Every_key_used_in_the_ui_exists()
    {
        var english = StringsOf("en");
        var appDirectory = Path.Combine(RepositoryRoot(), "src", "GamerControlPanel.App");
        var patterns = new[]
        {
            new Regex(@"\{l:Tr\s+([A-Za-z0-9_.]+)\}"),                                   // XAML
            new Regex(@"Localizer\.(?:Get|Format)\(\s*""([^""]+)"""),                   // C#
            new Regex(@"new (?:NavItem|PlaceholderViewModel)\(\s*""([^""]+)"""),        // C#
        };

        var missing = new List<string>();
        foreach (var file in Directory.EnumerateFiles(appDirectory, "*.*", SearchOption.AllDirectories)
                     .Where(f => (f.EndsWith(".xaml") || f.EndsWith(".cs")) && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
        {
            var text = File.ReadAllText(file);
            foreach (var pattern in patterns)
            {
                foreach (Match match in pattern.Matches(text))
                {
                    var key = match.Groups[1].Value;
                    // Keys ending in "." are prefixes completed at runtime (checked by the enum test).
                    if (!key.Contains('{') && !key.EndsWith('.') && !english.ContainsKey(key))
                    {
                        missing.Add($"{Path.GetFileName(file)}: {key}");
                    }
                }
            }
        }

        Assert.True(missing.Count == 0, "Missing keys: " + string.Join(", ", missing));
    }

    [Fact]
    public void Every_enum_choice_has_a_label()
    {
        var english = StringsOf("en");
        var expected = Enum.GetNames<ColorFilterMode>().Select(n => "ColorFilter." + n)
            .Concat(Enum.GetNames<CrosshairShape>().Select(n => "CrosshairShape." + n))
            .Concat(Enum.GetNames<OverlayPosition>().Select(n => "OverlayPosition." + n))
            .Concat(Enum.GetNames<GraphicsPreset>().Select(n => "GraphicsPreset." + n))
            .Concat(Enum.GetNames<GamePriorityLevel>().Select(n => "GamePriority." + n))
            .Concat(Enum.GetNames<Storage.AddGameError>().Where(n => n != "None").Select(n => "Games.Error." + n))
            .Concat(Enum.GetNames<Overlay.OverlayStatus>().Select(n => "CrosshairState." + n))
            .Concat(Enum.GetNames<Overlay.OverlayStatus>().Select(n => "OverlayState." + n).Where(k => k != "OverlayState.Scoped")) // crosshair only
            .Concat(Enum.GetNames<ScopeMode>().Select(n => "ScopeMode." + n))
            .Concat(Enum.GetNames<GpuVendorPreference>().Select(n => "GpuVendor." + n))
            .Concat(Enum.GetNames<BackgroundAppAction>().Select(n => "AppAction." + n))
            .Concat(Enum.GetNames<HardwareTier>().Select(n => "HardwareTier." + n))
            .Concat(Enum.GetNames<Boost.BestModeItem>().Select(n => "BestMode.Item." + n))
            .Concat(Enum.GetNames<Boost.BestModeResult>().Select(n => "BestMode.Result." + n));

        var missing = expected.Where(k => !english.ContainsKey(k)).ToList();
        Assert.True(missing.Count == 0, "Missing labels: " + string.Join(", ", missing));
    }

    [Fact]
    public void Every_best_mode_note_has_a_text()
    {
        // The Best Mode steps (Core) carry localization keys for their notes.
        var english = StringsOf("en");
        var boostDirectory = Path.Combine(RepositoryRoot(), "src", "GamerControlPanel.Core", "Boost");
        var keys = Directory.EnumerateFiles(boostDirectory, "*.cs")
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"""(BestMode.Note.[A-Za-z]+)""").Select(m => m.Groups[1].Value))
            .Distinct()
            .ToList();

        Assert.NotEmpty(keys);
        var missing = keys.Where(k => !english.ContainsKey(k)).ToList();
        Assert.True(missing.Count == 0, "Missing notes: " + string.Join(", ", missing));
    }

    private static string RepositoryRoot([CallerFilePath] string thisFile = "")
    {
        var directory = new DirectoryInfo(Path.GetDirectoryName(thisFile)!);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "GamerControlPanel.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }
}
