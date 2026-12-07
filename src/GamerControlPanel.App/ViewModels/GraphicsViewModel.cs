using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerControlPanel.App.Localization;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Graphics;
using GamerControlPanel.Core.Hardware;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Stats;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.App.ViewModels;

/// <summary>A game in the Graphics page's list.</summary>
public sealed class GraphicsGameItem
{
    public GraphicsGameItem(GameDefinition game, bool hasGuide)
    {
        Game = game;
        HasGuide = hasGuide;
    }

    public GameDefinition Game { get; }

    public bool HasGuide { get; }

    public string Name => Game.Name;
}

/// <summary>One advised setting, with the value the user wrote down for it (only shown, never applied).</summary>
public sealed partial class GraphicsRowItem : ObservableObject
{
    private readonly Action<string, string> _save;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDifferent))]
    private string _myValue;

    public GraphicsRowItem(GraphicsRecommendation advice, string? myValue, Action<string, string> save)
    {
        Key = advice.Key;
        Name = advice.Name;
        Value = advice.Value;
        Why = advice.Why;
        _myValue = myValue ?? "";
        _save = save;
    }

    public string Key { get; }

    public string Name { get; }

    /// <summary>The recommended value.</summary>
    public string Value { get; }

    public string Why { get; }

    public int MaxLength => GraphicsSettings.MaxTextLength;

    /// <summary>The user chose something other than the advice (shown so they can compare).</summary>
    public bool IsDifferent => MyValue.Trim().Length > 0 && !string.Equals(MyValue.Trim(), Value, StringComparison.CurrentCultureIgnoreCase);

    partial void OnMyValueChanged(string value) => _save(Key, value);
}

/// <summary>A setting the user added for a game (name and value they chose).</summary>
public sealed partial class OwnSettingItem : ObservableObject
{
    private readonly Action<OwnSettingItem> _changed;
    private readonly Action<OwnSettingItem> _remove;

    [ObservableProperty] private string _name;
    [ObservableProperty] private string _value;

    public OwnSettingItem(OwnGraphicsSetting setting, Action<OwnSettingItem> changed, Action<OwnSettingItem> remove)
    {
        Setting = setting;
        _name = setting.Name;
        _value = setting.Value;
        _changed = changed;
        _remove = remove;
    }

    public OwnGraphicsSetting Setting { get; }

    public int MaxLength => GraphicsSettings.MaxTextLength;

    partial void OnNameChanged(string value) => _changed(this);

    partial void OnValueChanged(string value) => _changed(this);

    [RelayCommand]
    private void Remove() => _remove(this);
}

/// <summary>
/// Graphics recommendations (stage 7): what to choose in a game's own settings menu for the
/// user's preference and PC. Only shown: nothing is written to any game file or setting, so
/// there is nothing anti-cheat could object to.
/// </summary>
public sealed partial class GraphicsViewModel : ObservableObject
{
    private const long GB = 1024L * 1024 * 1024;

    private readonly Lazy<GraphicsCatalog> _catalog;
    private readonly GameCatalog _games;
    private readonly ProfilesViewModel _profiles;
    private readonly SessionViewModel _session;
    private readonly SettingsService _settings;
    private readonly Func<GpuVendorPreference, HardwareInfo> _readHardware;
    private readonly Func<string, SessionRecord?> _lastSessionFor;
    private Task? _hardwareTask;
    private bool _updatingSelection;
    private bool _loaded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHardware))]
    private HardwareInfo? _hardware;

    [ObservableProperty] private bool _hardwareLoading;
    [ObservableProperty] private GraphicsGameItem? _selectedGame;
    [ObservableProperty] private IReadOnlyList<GraphicsRowItem> _rows = [];

    public GraphicsViewModel(
        Func<GraphicsCatalog> loadCatalog,
        GameCatalog games,
        ProfilesViewModel profiles,
        SessionViewModel session,
        SettingsService settings,
        Func<GpuVendorPreference, HardwareInfo>? readHardware = null,
        Func<string, SessionRecord?>? lastSessionFor = null)
    {
        _lastSessionFor = lastSessionFor ?? (_ => null);
        _catalog = new Lazy<GraphicsCatalog>(loadCatalog);
        _games = games;
        _profiles = profiles;
        _session = session;
        _settings = settings;
        _readHardware = readHardware ?? HardwareInspector.Read;

        TierChoices =
        [
            new(null, () => Localizer.Format("Graphics.TierAuto", TierName(Assessment?.Tier ?? HardwareTier.Mid))),
            .. Enum.GetValues<HardwareTier>().Select(t => new OptionItem<HardwareTier?>(t, () => TierName(t))),
        ];

        // The advice (graphics.json) is only loaded when the page is first opened.
        _games.Changed += (_, _) =>
        {
            if (_loaded)
            {
                RebuildGames();
            }
        };
        Localizer.Instance.LanguageChanged += (_, _) => Refresh();
    }

    public ObservableCollection<GraphicsGameItem> Games { get; } = [];

    private GraphicsCatalog Catalog => _catalog.Value;

    public IReadOnlyList<OptionItem<HardwareTier?>> TierChoices { get; }

    public TierAssessment? Assessment { get; private set; }

    public bool HasHardware => Hardware is not null;

    /// <summary>The level the user picked; null = detected.</summary>
    public HardwareTier? TierOverride
    {
        get => _settings.Current.GraphicsTier;
        set
        {
            if (_settings.Current.GraphicsTier != value)
            {
                _settings.Current.GraphicsTier = value; // saved by the settings page's listener
                OnPropertyChanged();
                Refresh();
            }
        }
    }

    public HardwareTier EffectiveTier => TierOverride ?? Assessment?.Tier ?? HardwareTier.Mid;

    public string GpuText => Hardware?.Gpu is { } gpu
        ? gpu.IsIntegrated || gpu.VideoMemoryBytes <= 0
            ? Localizer.Format("Graphics.GpuIntegrated", gpu.Name)
            : Localizer.Format("Graphics.GpuWithMemory", gpu.Name, FormatVideoMemory(gpu.VideoMemoryBytes))
        : Localizer.Get("Graphics.GpuUnknown");

    public string CpuText => Localizer.Format("Graphics.CpuText",
        Hardware?.CpuName ?? Localizer.Get("Graphics.Unknown"), Hardware?.LogicalProcessors ?? Environment.ProcessorCount);

    public string MemoryText => Hardware is { MemoryBytes: > 0 } info
        ? Localizer.Format("Graphics.MemoryText", FormatGb(info.MemoryBytes))
        : Localizer.Get("Graphics.Unknown");

    public string ScreenText => Hardware is { ScreenWidth: > 0 } info
        ? info.RefreshRate > 0
            ? Localizer.Format("Graphics.ScreenText", info.ScreenWidth, info.ScreenHeight, info.RefreshRate)
            : Localizer.Format("Graphics.ScreenTextNoRate", info.ScreenWidth, info.ScreenHeight)
        : Localizer.Get("Graphics.Unknown");

    /// <summary>"Detected: Mid" plus what held it back, if anything.</summary>
    public string TierText
    {
        get
        {
            if (Assessment is not { } assessment)
            {
                return HardwareLoading ? Localizer.Get("Graphics.Detecting") : "";
            }

            var text = Localizer.Format("Graphics.TierDetected", TierName(assessment.Tier));
            return assessment.Limit switch
            {
                TierLimit.Memory => text + " " + Localizer.Format("Graphics.LimitMemory", TierName(assessment.GpuTier)),
                TierLimit.Processor => text + " " + Localizer.Format("Graphics.LimitProcessor", TierName(assessment.GpuTier)),
                _ => text,
            };
        }
    }

    public GameProfile? SelectedProfile => SelectedGame is { } item ? _profiles.FindForGame(item.Game.Id) : null;

    /// <summary>The way to lean for the selected game (stored in its profile).</summary>
    public GraphicsPreset Preset
    {
        get => SelectedProfile?.Graphics.Preset ?? GraphicsPreset.Balanced;
        set
        {
            if (SelectedGame is not { } item || value == Preset)
            {
                return;
            }

            _profiles.GetOrCreateForGame(item.Game).Graphics.Preset = value;
            OnPropertyChanged();
            Refresh();
        }
    }

    /// <summary>The user's own notes for the selected game (stored in its profile).</summary>
    public string Notes
    {
        get => SelectedProfile?.Graphics.Notes ?? "";
        set
        {
            value ??= "";
            if (SelectedGame is not { } item || value == Notes)
            {
                return;
            }

            if (value.Length > GraphicsSettings.MaxNotesLength)
            {
                value = value[..GraphicsSettings.MaxNotesLength];
            }

            _profiles.GetOrCreateForGame(item.Game).Graphics.Notes = value;
            OnPropertyChanged();
        }
    }

    public int MaxNotesLength => GraphicsSettings.MaxNotesLength;

    /// <summary>Settings the user added for the selected game (stored in its profile).</summary>
    public ObservableCollection<OwnSettingItem> OwnSettings { get; } = [];

    public bool CanAddOwnSetting => HasGame && OwnSettings.Count < GraphicsSettings.MaxOwnSettings;

    /// <summary>What "add the last session" would write into the notes; empty if this game has none.</summary>
    public string LastSessionText => SelectedGame is { } item && _lastSessionFor(item.Game.Id) is { } session ? DescribeSession(session) : "";

    public bool HasLastSession => LastSessionText.Length > 0;

    [RelayCommand]
    private void AddOwnSetting()
    {
        if (SelectedGame is not { } item || _profiles.GetOrCreateForGame(item.Game).Graphics.AddOwnSetting() is null)
        {
            return;
        }

        RebuildOwnSettings();
    }

    /// <summary>
    /// Writes the last session of this game (preference, play time, FPS, highest temperature)
    /// into the notes, so the effect of a change in the game can be compared later.
    /// </summary>
    [RelayCommand]
    private void AddSessionToNotes()
    {
        var line = LastSessionText;
        if (line.Length == 0)
        {
            return;
        }

        var notes = Notes.TrimEnd();
        Notes = notes.Length == 0 ? line : notes + Environment.NewLine + line;
    }

    private void SaveMyValue(string key, string value)
    {
        if (SelectedGame is { } item)
        {
            _profiles.GetOrCreateForGame(item.Game).Graphics.SetMyValue(key, value);
        }
    }

    private void RebuildOwnSettings()
    {
        OwnSettings.Clear();
        if (SelectedProfile?.Graphics is { } graphics)
        {
            foreach (var setting in graphics.OwnSettings)
            {
                OwnSettings.Add(new OwnSettingItem(setting, OnOwnSettingChanged, RemoveOwnSetting));
            }
        }

        OnPropertyChanged(nameof(CanAddOwnSetting));
    }

    private void OnOwnSettingChanged(OwnSettingItem item) => SelectedProfile?.Graphics.UpdateOwnSetting(item.Setting, item.Name, item.Value);

    private void RemoveOwnSetting(OwnSettingItem item)
    {
        SelectedProfile?.Graphics.RemoveOwnSetting(item.Setting);
        OwnSettings.Remove(item);
        OnPropertyChanged(nameof(CanAddOwnSetting));
    }

    private static string DescribeSession(SessionRecord session)
    {
        var when = session.Start.ToLocalTime().ToString("g", Localizer.Instance.Culture);
        var preset = Enum.TryParse<GraphicsPreset>(session.Preset, out var p) ? Localizer.Get($"GraphicsPreset.{p}") : "—";
        var played = StatsText.Duration(session.Foreground > TimeSpan.Zero ? session.Foreground : session.Open);
        var gpu = StatsText.Temperature(session.MaxGpuTemperature);
        return session.AverageFps is null
            ? Localizer.Format("Graphics.SessionNoteNoFps", when, preset, played, gpu)
            : Localizer.Format("Graphics.SessionNote", when, preset, played, StatsText.Fps(session.AverageFps), StatsText.Fps(session.LowFps), gpu);
    }

    public GameGraphicsGuide? Guide => SelectedGame is { } item ? Catalog.Find(item.Game.Id) ?? Catalog.General : null;

    public bool IsGeneral => SelectedGame is { HasGuide: false };

    public bool IsSpecific => SelectedGame is { HasGuide: true };

    public bool IsMediumConfidence => IsSpecific && Guide is { IsHighConfidence: false };

    public bool HasGame => SelectedGame is not null;

    public bool HasNoGames => Games.Count == 0;

    public string MenuPathText => Guide?.MenuPath is { } path
        ? Localizer.Format("Graphics.MenuPath", path.Get(Language))
        : "";

    public bool HasMenuPath => MenuPathText.Length > 0;

    public string GuideNote => Guide?.Note?.Get(Language) ?? "";

    public bool HasGuideNote => GuideNote.Length > 0;

    /// <summary>Explains when a weaker or stronger PC moved the advice one step.</summary>
    public string ShiftText
    {
        get
        {
            var effective = GraphicsAdvisor.EffectivePreset(Preset, EffectiveTier);
            if (effective == Preset)
            {
                return "";
            }

            var key = effective < Preset ? "Graphics.ShiftedLighter" : "Graphics.ShiftedHeavier";
            return Localizer.Format(key, TierName(EffectiveTier), Localizer.Get($"GraphicsPreset.{effective}"));
        }
    }

    public bool HasShift => ShiftText.Length > 0;

    public string SourceText => Catalog.Source is { } source
        ? Localizer.Format("Graphics.Source", source.Get(Language), Catalog.Updated ?? "?")
        : "";

    public bool HasRows => Rows.Count > 0;

    private static string Language => Localizer.Instance.CurrentLanguage;

    /// <summary>The page was opened: read the hardware once, pick the running game.</summary>
    public void OnShown()
    {
        if (!_loaded)
        {
            _loaded = true;
            RebuildGames();
        }

        if (_session.CurrentGame is { } running && Games.FirstOrDefault(g => g.Game.Id == running.Id) is { } item)
        {
            SelectedGame = item;
        }
        else if (SelectedGame is null)
        {
            SelectedGame = Games.FirstOrDefault(g => _profiles.FindForGame(g.Game.Id) is not null) ?? Games.FirstOrDefault();
        }

        // The preference or notes may have been changed on the Profiles page meanwhile.
        OnPropertyChanged(nameof(Preset));
        OnPropertyChanged(nameof(Notes));
        RebuildOwnSettings();
        OnPropertyChanged(nameof(LastSessionText));
        OnPropertyChanged(nameof(HasLastSession));
        Refresh();
        _hardwareTask ??= ReadHardwareAsync();
    }

    /// <summary>Opens the advice for a game (from its profile's Graphics tab).</summary>
    public void SelectGame(string? gameId)
    {
        if (gameId is not null && Games.FirstOrDefault(g => g.Game.Id == gameId) is { } item)
        {
            SelectedGame = item;
        }
    }

    /// <summary>For the smoke test: waits until the hardware has been read.</summary>
    internal Task HardwareReady => _hardwareTask ?? Task.CompletedTask;

    partial void OnSelectedGameChanged(GraphicsGameItem? value)
    {
        if (_updatingSelection)
        {
            return;
        }

        OnPropertyChanged(nameof(Preset));
        OnPropertyChanged(nameof(Notes));
        RebuildOwnSettings();
        OnPropertyChanged(nameof(LastSessionText));
        OnPropertyChanged(nameof(HasLastSession));
        OnPropertyChanged(nameof(SelectedProfile));
        Refresh();
    }

    partial void OnRowsChanged(IReadOnlyList<GraphicsRowItem> value) => OnPropertyChanged(nameof(HasRows));

    partial void OnHardwareLoadingChanged(bool value) => OnPropertyChanged(nameof(TierText));

    private async Task ReadHardwareAsync()
    {
        HardwareLoading = true;
        try
        {
            var vendor = _settings.Current.GpuVendor;
            var info = await Task.Run(() => _readHardware(vendor));
            Assessment = HardwareTiers.Classify(info);
            Hardware = info;
            Log.Info($"Hardware: GPU {info.Gpu?.Name ?? "none"} ({FormatGb(info.Gpu?.VideoMemoryBytes ?? 0)} GB), " +
                     $"{info.LogicalProcessors} threads, {FormatGb(info.MemoryBytes)} GB RAM, {info.ScreenWidth}x{info.ScreenHeight} @ {info.RefreshRate} Hz → {Assessment.Tier}.");
        }
        catch (Exception ex)
        {
            Log.Warn("Could not read the hardware for graphics advice.", ex);
        }
        finally
        {
            HardwareLoading = false;
        }

        TierChoices[0].RefreshDisplay();
        OnPropertyChanged(nameof(Assessment));
        OnPropertyChanged(nameof(GpuText));
        OnPropertyChanged(nameof(CpuText));
        OnPropertyChanged(nameof(MemoryText));
        OnPropertyChanged(nameof(ScreenText));
        OnPropertyChanged(nameof(TierText));
        Refresh();
    }

    private void RebuildGames()
    {
        var selectedId = SelectedGame?.Game.Id;
        _updatingSelection = true;
        try
        {
            Games.Clear();
            foreach (var game in _games.All.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                Games.Add(new GraphicsGameItem(game, Catalog.Find(game.Id) is not null));
            }
        }
        finally
        {
            _updatingSelection = false;
        }

        SelectedGame = Games.FirstOrDefault(g => g.Game.Id == selectedId) ?? (selectedId is null ? null : Games.FirstOrDefault());
        OnPropertyChanged(nameof(HasNoGames));
        OnSelectedGameChanged(SelectedGame);
    }

    /// <summary>Recomputes the advice and every text that depends on it.</summary>
    private void Refresh()
    {
        if (!_loaded)
        {
            return;
        }

        if (Guide is { } guide)
        {
            var tokens = GraphicsAdvisor.ScreenTokens(
                Hardware?.RefreshRate ?? 0, Hardware?.ScreenWidth ?? 0, Hardware?.ScreenHeight ?? 0,
                Localizer.Get("Graphics.UnknownRefresh"), Localizer.Get("Graphics.UnknownResolution"));
            var mine = SelectedProfile?.Graphics;
            Rows = GraphicsAdvisor.Recommend(guide, Preset, EffectiveTier, Language, tokens)
                .Select(advice => new GraphicsRowItem(advice, mine?.MyValue(advice.Key), SaveMyValue))
                .ToArray();
        }
        else
        {
            Rows = [];
        }

        OnPropertyChanged(nameof(EffectiveTier));
        OnPropertyChanged(nameof(Guide));
        OnPropertyChanged(nameof(IsGeneral));
        OnPropertyChanged(nameof(IsSpecific));
        OnPropertyChanged(nameof(IsMediumConfidence));
        OnPropertyChanged(nameof(HasGame));
        OnPropertyChanged(nameof(MenuPathText));
        OnPropertyChanged(nameof(HasMenuPath));
        OnPropertyChanged(nameof(GuideNote));
        OnPropertyChanged(nameof(HasGuideNote));
        OnPropertyChanged(nameof(ShiftText));
        OnPropertyChanged(nameof(HasShift));
        OnPropertyChanged(nameof(SourceText));
        OnPropertyChanged(nameof(TierText));
        OnPropertyChanged(nameof(GpuText));
        OnPropertyChanged(nameof(CpuText));
        OnPropertyChanged(nameof(MemoryText));
        OnPropertyChanged(nameof(ScreenText));
    }

    private static string TierName(HardwareTier tier) => Localizer.Get($"HardwareTier.{tier}");

    /// <summary>Cards report a little less than their size (a 4 GB card shows ~3.9 GB).</summary>
    private static string FormatVideoMemory(long bytes)
    {
        var gb = bytes / (double)GB;
        return gb >= 1.5 ? Math.Round(gb, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.CurrentCulture) : FormatGb(bytes);
    }

    private static string FormatGb(long bytes)
    {
        var gb = bytes / (double)GB;
        return gb >= 10 || Math.Abs(gb - Math.Round(gb)) < 0.05
            ? Math.Round(gb).ToString("0", CultureInfo.CurrentCulture)
            : gb.ToString("0.#", CultureInfo.CurrentCulture);
    }
}
