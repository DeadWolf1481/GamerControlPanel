using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.Core.Localization;

public sealed record LanguageInfo(string Code, string Name, string EnglishName);

/// <summary>Shape of a Languages/*.json file.</summary>
internal sealed class LanguageFile
{
    public string Code { get; set; } = "";

    public string Name { get; set; } = "";

    public string EnglishName { get; set; } = "";

    public Dictionary<string, string> Strings { get; set; } = [];
}

/// <summary>
/// UI text lookup. Languages are plain JSON files (Languages/en.json, Languages/tr.json, ...)
/// so a new language can be added without touching code. Missing keys fall back to English,
/// then to the key itself. The language can be switched at runtime.
/// </summary>
public sealed class Localizer : INotifyPropertyChanged
{
    public const string FallbackLanguage = "en";

    private static readonly IReadOnlyDictionary<string, string> NoStrings = new Dictionary<string, string>();

    private readonly Dictionary<string, (LanguageInfo Info, IReadOnlyDictionary<string, string> Strings)> _packs =
        new(StringComparer.OrdinalIgnoreCase);

    private IReadOnlyDictionary<string, string> _current = NoStrings;
    private IReadOnlyDictionary<string, string> _fallback = NoStrings;

    public static Localizer Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler? LanguageChanged;

    public IReadOnlyList<LanguageInfo> Available =>
        _packs.Values.Select(p => p.Info).OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();

    public string CurrentLanguage { get; private set; } = FallbackLanguage;

    /// <summary>Culture used to format numbers in the current language.</summary>
    public CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo(FallbackLanguage);

    /// <summary>Incremented on every language switch. UI bindings listen to it.</summary>
    public int Revision { get; private set; }

    public string this[string key] => Lookup(key);

    public static string Get(string key) => Instance.Lookup(key);

    public static string Format(string key, params object?[] args) => Instance.FormatText(key, args);

    /// <summary>
    /// Loads every *.json language file in a folder. A file whose code matches an already loaded
    /// language replaces it, so translators can test a file without rebuilding the app.
    /// A missing folder is not an error.
    /// </summary>
    public void LoadFrom(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(directory, "*.json"))
        {
            try
            {
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
                LoadLanguage(stream, file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Warn($"Could not read language file {file}.", ex);
            }
        }
    }

    /// <summary>Loads one language file (for example an embedded resource). Never throws on bad JSON.</summary>
    public bool LoadLanguage(Stream stream, string source)
    {
        try
        {
            var pack = JsonSerializer.Deserialize<LanguageFile>(stream, JsonFile.Options);
            if (pack is null || string.IsNullOrWhiteSpace(pack.Code))
            {
                Log.Warn($"Skipping language file without a code: {source}");
                return false;
            }

            var name = string.IsNullOrWhiteSpace(pack.Name) ? pack.Code : pack.Name;
            AddLanguage(new LanguageInfo(pack.Code, name, pack.EnglishName), pack.Strings ?? []);
            return true;
        }
        catch (JsonException ex)
        {
            Log.Warn($"Skipping invalid language file: {source}", ex);
            return false;
        }
    }

    public void AddLanguage(LanguageInfo info, IReadOnlyDictionary<string, string> strings) =>
        _packs[info.Code] = (info, new Dictionary<string, string>(strings, StringComparer.Ordinal));

    /// <summary>The text of a key in every language, for recognizing a standard name saved in another one.</summary>
    public IEnumerable<string> TranslationsOf(string key) =>
        _packs.Values.Where(p => p.Strings.ContainsKey(key)).Select(p => p.Strings[key]);

    public string Lookup(string key)
    {
        if (_current.TryGetValue(key, out var text) || _fallback.TryGetValue(key, out text))
        {
            return text;
        }

        return key;
    }

    public string FormatText(string key, params object?[] args)
    {
        var template = Lookup(key);
        try
        {
            return string.Format(Culture, template, args);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    /// <summary>Switches the language. Null or empty follows the Windows display language.</summary>
    public void SetLanguage(string? requested)
    {
        var code = ResolveLanguage(requested, CultureInfo.CurrentUICulture, _packs.Keys);
        _fallback = _packs.TryGetValue(FallbackLanguage, out var fallback) ? fallback.Strings : NoStrings;
        _current = _packs.TryGetValue(code, out var pack) ? pack.Strings : _fallback;
        CurrentLanguage = code;
        Culture = TryGetCulture(code);
        Revision++;

        Raise(nameof(CurrentLanguage));
        Raise(nameof(Culture));
        Raise(nameof(Revision));
        Raise("Item[]");
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Picks the requested language if available, otherwise the closest match for the UI
    /// culture (tr-TR → tr), otherwise English.
    /// </summary>
    public static string ResolveLanguage(string? requested, CultureInfo uiCulture, IEnumerable<string> available)
    {
        var set = new HashSet<string>(available, StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(requested) && set.TryGetValue(requested.Trim(), out var exact))
        {
            return exact;
        }

        for (var culture = uiCulture; !string.IsNullOrEmpty(culture.Name); culture = culture.Parent)
        {
            if (set.TryGetValue(culture.Name, out var match))
            {
                return match;
            }
        }

        return FallbackLanguage;
    }

    private static CultureInfo TryGetCulture(string code)
    {
        try
        {
            return CultureInfo.GetCultureInfo(code);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }

    private void Raise(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
