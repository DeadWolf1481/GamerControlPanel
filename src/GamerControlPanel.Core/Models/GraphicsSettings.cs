using CommunityToolkit.Mvvm.ComponentModel;

namespace GamerControlPanel.Core.Models;

/// <summary>A setting the user wrote down for a game (name and the value they chose).</summary>
public sealed class OwnGraphicsSetting
{
    public string Name { get; set; } = "";

    public string Value { get; set; } = "";
}

/// <summary>
/// Graphics recommendations for a profile (stage 7): which way to lean, what the user actually
/// set in the game, and their own notes. Recommendations are only shown; nothing is written to
/// any game file.
/// </summary>
public partial class GraphicsSettings : ObservableObject
{
    public const int MaxNotesLength = 2000;
    public const int MaxTextLength = 60;
    public const int MaxMyValues = 100;
    public const int MaxOwnSettings = 30;

    [ObservableProperty] private GraphicsPreset _preset = GraphicsPreset.Balanced;

    /// <summary>Free text: what the user set in the game, what worked.</summary>
    [ObservableProperty] private string _notes = "";

    /// <summary>
    /// The value the user chose in the game for an advised setting, keyed by the setting's
    /// English name. Lets them keep their own value next to the advice (e.g. for a game they
    /// added themselves, where only general advice exists).
    /// </summary>
    public Dictionary<string, string> MyValues { get; set; } = [];

    /// <summary>Settings the advice does not list, added by the user.</summary>
    public List<OwnGraphicsSetting> OwnSettings { get; set; } = [];

    public string? MyValue(string key) => MyValues.TryGetValue(key, out var value) ? value : null;

    /// <summary>Stores (or with an empty value removes) the user's value for an advised setting.</summary>
    public void SetMyValue(string key, string? value)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        var clean = Clean(value);
        if (clean.Length == 0)
        {
            if (!MyValues.Remove(key))
            {
                return;
            }
        }
        else if (MyValue(key) == clean || (!MyValues.ContainsKey(key) && MyValues.Count >= MaxMyValues))
        {
            return;
        }
        else
        {
            MyValues[key] = clean;
        }

        OnPropertyChanged(nameof(MyValues));
    }

    /// <summary>Adds an empty row; null when the limit is reached.</summary>
    public OwnGraphicsSetting? AddOwnSetting()
    {
        if (OwnSettings.Count >= MaxOwnSettings)
        {
            return null;
        }

        var setting = new OwnGraphicsSetting();
        OwnSettings.Add(setting);
        OnPropertyChanged(nameof(OwnSettings));
        return setting;
    }

    public void UpdateOwnSetting(OwnGraphicsSetting setting, string? name, string? value)
    {
        if (!OwnSettings.Contains(setting))
        {
            return;
        }

        setting.Name = Clean(name);
        setting.Value = Clean(value);
        OnPropertyChanged(nameof(OwnSettings));
    }

    public void RemoveOwnSetting(OwnGraphicsSetting setting)
    {
        if (OwnSettings.Remove(setting))
        {
            OnPropertyChanged(nameof(OwnSettings));
        }
    }

    public void Normalize()
    {
        if (!Enum.IsDefined(Preset))
        {
            Preset = GraphicsPreset.Balanced;
        }

        Notes ??= "";
        if (Notes.Length > MaxNotesLength)
        {
            Notes = Notes[..MaxNotesLength];
        }

        var values = MyValues ?? [];
        MyValues = values
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Key) && !string.IsNullOrWhiteSpace(pair.Value))
            .Take(MaxMyValues)
            .ToDictionary(pair => pair.Key, pair => Clean(pair.Value));

        OwnSettings = (OwnSettings ?? [])
            .Where(s => s is not null && (!string.IsNullOrWhiteSpace(s.Name) || !string.IsNullOrWhiteSpace(s.Value)))
            .Take(MaxOwnSettings)
            .Select(s => new OwnGraphicsSetting { Name = Clean(s.Name), Value = Clean(s.Value) })
            .ToList();
    }

    /// <summary>
    /// Back to the default preference. The notes, values and settings the user wrote are their
    /// own text and stay.
    /// </summary>
    public void ResetToDefaults() => Preset = new GraphicsSettings().Preset;

    private static string Clean(string? text)
    {
        var value = (text ?? "").Trim().ReplaceLineEndings(" ");
        return value.Length > MaxTextLength ? value[..MaxTextLength] : value;
    }
}
