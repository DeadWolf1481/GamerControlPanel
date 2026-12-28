using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerControlPanel.App.Services;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.App.ViewModels;

/// <summary>
/// Profile list and editor. Changes are saved automatically: 600 ms after the last edit, so a
/// moving slider causes one write, not hundreds.
/// </summary>
public sealed partial class ProfilesViewModel : ObservableObject
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(600);

    private readonly ProfileRepository _repository;
    private readonly IDialogService _dialogs;
    private readonly DispatcherTimer _saveTimer;
    private readonly HashSet<GameProfile> _pending = [];
    private readonly Dictionary<GameProfile, Action> _untrack = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    [NotifyPropertyChangedFor(nameof(SelectedIsGame), nameof(SelectedHasAntiCheat), nameof(CanRaiseGamePriority))]
    private GameProfile? _selected;

    [ObservableProperty] private int _selectedTab;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSaved))]
    [NotifyPropertyChangedFor(nameof(IsSaveFailed))]
    private bool _isSaving;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSaved))]
    [NotifyPropertyChangedFor(nameof(IsSaveFailed))]
    private bool _lastSaveFailed;

    public ProfilesViewModel(ProfileRepository repository, IDialogService dialogs)
    {
        _repository = repository;
        _dialogs = dialogs;
        _saveTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = SaveDelay };
        _saveTimer.Tick += (_, _) => FlushPendingSaves();

        Profiles = new ObservableCollection<GameProfile>(repository.LoadAll(Localizer.Get("Profiles.DefaultName")));
        foreach (var profile in Profiles)
        {
            Track(profile);
        }

        DefaultProfile = Profiles[0];
        _selected = DefaultProfile;
        Localizer.Instance.LanguageChanged += (_, _) =>
        {
            RefreshResolutionChoices();

            // The desktop profile was named in the language of the first start: unless the user
            // renamed it, its name follows the language.
            if (Localizer.Instance.TranslationsOf("Profiles.DefaultName").Contains(DefaultProfile.Name))
            {
                DefaultProfile.Name = Localizer.Get("Profiles.DefaultName");
            }
        };
    }

    public ObservableCollection<GameProfile> Profiles { get; }

    /// <summary>Live status of the display adjustments (shown on the Display tab).</summary>
    public DisplayStateViewModel DisplayState { get; set; } = new();

    /// <summary>Crosshair status of the selected profile (shown on the Crosshair tab).</summary>
    public OverlayStateViewModel CrosshairState { get; set; } = OverlayStateViewModel.ForCrosshair();

    /// <summary>Set by the app: shows a crosshair on screen for a few seconds.</summary>
    public Action<CrosshairSettings>? TestCrosshairRequested { get; set; }

    /// <summary>Performance overlay status of the selected profile (shown on the Overlay tab).</summary>
    public OverlayStateViewModel OverlayState { get; set; } = OverlayStateViewModel.ForPerformance();

    /// <summary>What the overlay may read on this PC (FPS permission, CPU temperature).</summary>
    public SensorAccessViewModel? Access { get; set; }

    /// <summary>Set by the app: shows the performance overlay on screen for a few seconds.</summary>
    public Action<OverlaySettings>? TestOverlayRequested { get; set; }

    /// <summary>Set by the main view model: opens the Settings page.</summary>
    public Action? OpenSettingsRequested { get; set; }

    /// <summary>The desktop profile, used while no game is running.</summary>
    public GameProfile DefaultProfile { get; }

    public bool IsSaved => !IsSaving && !LastSaveFailed;

    public bool IsSaveFailed => !IsSaving && LastSaveFailed;

    /// <summary>Writes pending changes now (window closing, app exit).</summary>
    public void FlushPendingSaves()
    {
        _saveTimer.Stop();
        if (_pending.Count == 0)
        {
            IsSaving = false;
            return;
        }

        var failed = false;
        foreach (var profile in _pending.ToArray())
        {
            failed |= !TrySave(profile);
        }

        _pending.Clear();
        LastSaveFailed = failed;
        IsSaving = false;
    }

    public GameProfile? FindForGame(string gameId) => Profiles.FirstOrDefault(p => p.GameId == gameId);

    /// <summary>The game's profile; created (with every feature off) the first time it is needed.</summary>
    public GameProfile GetOrCreateForGame(GameDefinition game)
    {
        if (FindForGame(game.Id) is { } existing)
        {
            return existing;
        }

        var profile = ProfileRepository.CreateForGame(game.Id, game.Name, Profiles.Select(p => p.Id));
        Profiles.Add(profile);
        Track(profile);
        LastSaveFailed = !TrySave(profile);
        return profile;
    }

    /// <summary>
    /// A game the user added by hand is now built in: its profile (with the user's settings) moves
    /// to the built-in entry. If that already has a profile, it stays as a normal profile.
    /// </summary>
    public void MoveGameProfile(string fromGameId, string toGameId)
    {
        if (FindForGame(fromGameId) is not { } profile)
        {
            return;
        }

        profile.GameId = FindForGame(toGameId) is null ? toGameId : null;
        LastSaveFailed = !TrySave(profile);
    }

    /// <summary>Removes a game's profile without asking (the caller already confirmed).</summary>
    public void DeleteForGame(string gameId)
    {
        if (FindForGame(gameId) is { } profile)
        {
            RemoveProfile(profile);
        }
    }

    /// <summary>Set by the main view model: opens the Games page.</summary>
    public Action? OpenGamesRequested { get; set; }

    [RelayCommand]
    private void OpenGames() => OpenGamesRequested?.Invoke();

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private void Delete()
    {
        var target = Selected;
        if (target is null || target.IsDefault)
        {
            return;
        }

        var confirmed = _dialogs.Confirm(
            Localizer.Get("Profiles.DeleteTitle"),
            Localizer.Format("Profiles.DeleteMessage", target.Name),
            Localizer.Get("Dialog.Delete"),
            destructive: true);
        if (confirmed)
        {
            RemoveProfile(target);
        }
    }

    private void RemoveProfile(GameProfile target)
    {
        try
        {
            _repository.Delete(target.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error($"Could not delete profile {target.Id}.", ex);
            LastSaveFailed = true;
            return;
        }

        _pending.Remove(target);
        Untrack(target);
        var index = Profiles.IndexOf(target);
        Profiles.Remove(target);
        if (Selected is null || Selected == target)
        {
            Selected = Profiles[Math.Clamp(index - 1, 0, Profiles.Count - 1)];
        }
    }

    [RelayCommand]
    private void TestCrosshair()
    {
        if (Selected is { } profile)
        {
            TestCrosshairRequested?.Invoke(profile.Crosshair);
        }
    }

    /// <summary>Set by the app: finds a game in the list (its name, whether it has anti-cheat).</summary>
    public Func<string, GameDefinition?>? GameLookup { get; set; }

    /// <summary>A game profile (not the desktop profile).</summary>
    public bool SelectedIsGame => Selected is { IsDefault: false };

    /// <summary>Unknown counts as "has anti-cheat" (the safe side).</summary>
    public bool SelectedHasAntiCheat => Selected?.GameId is not { } id || GameLookup?.Invoke(id)?.AntiCheat != false;

    /// <summary>The game's priority may only be raised for games without anti-cheat.</summary>
    public bool CanRaiseGamePriority => SelectedIsGame && !SelectedHasAntiCheat;

    /// <summary>Set by the main view model: opens the Game Mode page.</summary>
    public Action? OpenGameModeRequested { get; set; }

    [RelayCommand]
    private void OpenGameMode() => OpenGameModeRequested?.Invoke();

    /// <summary>Set by the main view model: opens the Graphics page for a game (its id, or null).</summary>
    public Action<string?>? OpenGraphicsRequested { get; set; }

    [RelayCommand]
    private void OpenGraphics() => OpenGraphicsRequested?.Invoke(Selected?.GameId);

    /// <summary>Set by the main view model: opens the Resolution page (to try a resolution first).</summary>
    public Action? OpenResolutionRequested { get; set; }

    [RelayCommand]
    private void OpenResolution() => OpenResolutionRequested?.Invoke();

    /// <summary>Set by the app: the resolutions the main screen lists (read when a profile is shown).</summary>
    public Func<IReadOnlyList<Core.Display.ModeChoice>>? ResolutionSource { get; set; }

    /// <summary>"Do not change" + every listed resolution, for the selected profile's Display tab.</summary>
    public ObservableCollection<ResolutionChoiceItem> ResolutionChoices { get; } = [];

    /// <summary>The selected profile's resolution as "1280x960", or "" for "do not change".</summary>
    public string SelectedResolution
    {
        get => Selected?.Resolution is { IsSet: true } r ? ResolutionChoiceItem.KeyOf(r.Width, r.Height) : "";
        set
        {
            // WPF sends null while the list is being rebuilt: never clear the setting because of that.
            if (Selected is not { } profile || value is null)
            {
                return;
            }

            if (value.Length == 0)
            {
                profile.Resolution.Clear();
            }
            else if (ResolutionChoiceItem.TryParse(value, out var width, out var height))
            {
                profile.Resolution.Set(width, height);
            }

            OnPropertyChanged();
        }
    }

    partial void OnSelectedChanged(GameProfile? value)
    {
        RefreshResolutionChoices();
        RefreshPlay();
    }

    /// <summary>Set by the app: finds installed games and starts them (the Play button).</summary>
    public GameLaunchService? Launcher
    {
        get => _launcher;
        set
        {
            _launcher = value;
            if (value is not null)
            {
                value.Changed += (_, _) => RefreshPlay();
            }

            RefreshPlay();
        }
    }

    private GameLaunchService? _launcher;

    /// <summary>The selected game profile's game can be started from here.</summary>
    [ObservableProperty] private bool _selectedCanPlay;

    /// <summary>The page was opened: look for installed games (at most once a minute).</summary>
    public void OnShown() => _launcher?.RefreshIfStale();

    /// <summary>Prepares this profile (its resolution first), then starts the game through its store.</summary>
    [RelayCommand]
    private void Play()
    {
        if (_launcher is not null && SelectedGame() is { } game)
        {
            _launcher.Play(game);
        }
    }

    private void RefreshPlay() =>
        SelectedCanPlay = _launcher is not null && SelectedGame() is { } game && _launcher.TargetFor(game) is not null;

    private GameDefinition? SelectedGame() =>
        Selected is { IsDefault: false, GameId: { } id } ? GameLookup?.Invoke(id) : null;

    private void RefreshResolutionChoices()
    {
        var choices = ResolutionSource?.Invoke() ?? [];
        ResolutionChoices.Clear();
        ResolutionChoices.Add(new ResolutionChoiceItem("", Localizer.Get("Profiles.Resolution.None")));
        foreach (var choice in choices)
        {
            ResolutionChoices.Add(new ResolutionChoiceItem(
                ResolutionChoiceItem.KeyOf(choice.Mode.Width, choice.Mode.Height),
                $"{choice.SizeText} · {choice.AspectRatio} · {choice.Mode.Frequency} Hz"));
        }

        // Saved on another screen (or a monitor that is not connected now): keep it visible.
        if (Selected?.Resolution is { IsSet: true } saved
            && !choices.Any(c => c.Mode.Width == saved.Width && c.Mode.Height == saved.Height))
        {
            ResolutionChoices.Add(new ResolutionChoiceItem(
                ResolutionChoiceItem.KeyOf(saved.Width, saved.Height),
                Localizer.Format("Profiles.Resolution.NotOnThisScreen", $"{saved.Width}×{saved.Height}")));
        }

        OnPropertyChanged(nameof(SelectedResolution));
    }

    /// <summary>Gives the selected profile its standard name back (desktop, or the game's name).</summary>
    [RelayCommand]
    private void ResetName()
    {
        if (Selected is not { } profile)
        {
            return;
        }

        var standard = profile.IsDefault ? Localizer.Get("Profiles.DefaultName")
            : profile.GameId is { } gameId ? GameLookup?.Invoke(gameId)?.Name : null;
        if (!string.IsNullOrWhiteSpace(standard))
        {
            profile.Name = standard;
        }
    }

    [RelayCommand]
    private void TestOverlay()
    {
        if (Selected is { } profile)
        {
            TestOverlayRequested?.Invoke(profile.Overlay);
        }
    }

    [RelayCommand]
    private void OpenSettings() => OpenSettingsRequested?.Invoke();

    [RelayCommand]
    private void ResetSection(string? section)
    {
        var profile = Selected;
        switch (section)
        {
            case "display": profile?.Display.ResetToDefaults(); break;
            case "crosshair": profile?.Crosshair.ResetToDefaults(); break;
            case "overlay": profile?.Overlay.ResetToDefaults(); break;
            case "boost": profile?.Boost.ResetToDefaults(); break;
            case "graphics": profile?.Graphics.ResetToDefaults(); break;
        }
    }

    private bool CanDelete() => Selected is { IsDefault: false };

    private void Track(GameProfile profile)
    {
        PropertyChangedEventHandler handler = (_, _) => QueueSave(profile);
        INotifyPropertyChanged[] sources = [profile, profile.Display, profile.Crosshair, profile.Overlay, profile.Boost, profile.Graphics, profile.Resolution];
        foreach (var source in sources)
        {
            source.PropertyChanged += handler;
        }

        _untrack[profile] = () =>
        {
            foreach (var source in sources)
            {
                source.PropertyChanged -= handler;
            }
        };
    }

    private void Untrack(GameProfile profile)
    {
        if (_untrack.Remove(profile, out var untrack))
        {
            untrack();
        }
    }

    private void QueueSave(GameProfile profile)
    {
        _pending.Add(profile);
        IsSaving = true;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private bool TrySave(GameProfile profile)
    {
        try
        {
            _repository.Save(profile);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Log.Error($"Could not save profile {profile.Id}.", ex);
            return false;
        }
    }
}

/// <summary>One entry of a profile's resolution list: key "1280x960" ("" = do not change) and its text.</summary>
public sealed record ResolutionChoiceItem(string Key, string Display)
{
    public static string KeyOf(int width, int height) => $"{width}x{height}";

    public static bool TryParse(string key, out int width, out int height)
    {
        width = height = 0;
        var parts = key.Split('x');
        return parts.Length == 2 && int.TryParse(parts[0], out width) && int.TryParse(parts[1], out height) && width > 0 && height > 0;
    }
}
