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
    [NotifyCanExecuteChangedFor(nameof(DuplicateCommand))]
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
    }

    public ObservableCollection<GameProfile> Profiles { get; }

    /// <summary>Live status of the display adjustments (shown on the Display tab).</summary>
    public DisplayStateViewModel DisplayState { get; set; } = new();

    /// <summary>Crosshair status of the selected profile (shown on the Crosshair tab).</summary>
    public CrosshairStateViewModel CrosshairState { get; set; } = new();

    /// <summary>Set by the app: shows a crosshair on screen for a few seconds.</summary>
    public Action<CrosshairSettings>? TestCrosshairRequested { get; set; }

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

    /// <summary>Removes a game's profile without asking (the caller already confirmed).</summary>
    public void DeleteForGame(string gameId)
    {
        if (FindForGame(gameId) is { } profile)
        {
            RemoveProfile(profile);
        }
    }

    [RelayCommand]
    private void NewProfile() => Add(ProfileRepository.CreateNew(Localizer.Format("Profiles.NewName", Profiles.Count)));

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Duplicate()
    {
        if (Selected is { } source)
        {
            Add(ProfileRepository.Duplicate(source, Localizer.Format("Profiles.CopyName", source.Name)));
        }
    }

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

    private bool HasSelection() => Selected is not null;

    private bool CanDelete() => Selected is { IsDefault: false };

    private void Add(GameProfile profile)
    {
        Profiles.Add(profile);
        Track(profile);
        LastSaveFailed = !TrySave(profile);
        Selected = profile;
    }

    private void Track(GameProfile profile)
    {
        PropertyChangedEventHandler handler = (_, _) => QueueSave(profile);
        INotifyPropertyChanged[] sources = [profile, profile.Display, profile.Crosshair, profile.Overlay, profile.Boost, profile.Graphics];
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
