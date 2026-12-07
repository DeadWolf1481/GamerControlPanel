using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using GamerControlPanel.App.Localization;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Graphics;
using GamerControlPanel.Core.Hardware;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Models;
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
    private Task? _hardwareTask;
    private bool _updatingSelection;
    private bool _loaded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHardware))]
    private HardwareInfo? _hardware;

    [ObservableProperty] private bool _hardwareLoading;
    [ObservableProperty] private GraphicsGameItem? _selectedGame;
    [ObservableProperty] private IReadOnlyList<GraphicsRecommendation> _rows = [];

    public GraphicsViewModel(
        Func<GraphicsCatalog> loadCatalog,
        GameCatalog games,
        ProfilesViewModel profiles,
        SessionViewModel session,
        SettingsService settings,
        Func<GpuVendorPreference, HardwareInfo>? readHardware = null)
    {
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
        OnPropertyChanged(nameof(SelectedProfile));
        Refresh();
    }

    partial void OnRowsChanged(IReadOnlyList<GraphicsRecommendation> value) => OnPropertyChanged(nameof(HasRows));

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
            Rows = GraphicsAdvisor.Recommend(guide, Preset, EffectiveTier, Language, tokens);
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
