using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerControlPanel.App.Services;
using GamerControlPanel.Core.Detection;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Storage;
using Microsoft.Win32;

namespace GamerControlPanel.App.ViewModels;

/// <summary>One row of the game list.</summary>
public sealed partial class GameItemViewModel : ObservableObject
{
    [ObservableProperty] private bool _hasProfile;
    [ObservableProperty] private bool _isRunning;

    public GameItemViewModel(GameDefinition game)
    {
        Game = game;
    }

    public GameDefinition Game { get; }

    public string Name => Game.Name;

    public string ExecutablesText => string.Join(", ", Game.Executables);

    public bool IsCustom => Game.IsCustom;

    public bool AntiCheat => Game.AntiCheat;

    public bool NoAntiCheat => !Game.AntiCheat;

    public string AntiCheatName => Game.AntiCheatName ?? "";

    public bool LowConfidence => Game.IsLowConfidence;

    public string? Note => Game.Note;
}

public sealed partial class GamesViewModel : ObservableObject
{
    private readonly GameCatalog _catalog;
    private readonly ProfilesViewModel _profiles;
    private readonly SessionViewModel _session;
    private readonly IDialogService _dialogs;

    [ObservableProperty] private string _newName = "";
    [ObservableProperty] private string _newExePath = "";
    [ObservableProperty] private bool _newHasAntiCheat = true;
    [ObservableProperty] private string _addError = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLastSeen), nameof(LastSeenKnownAs), nameof(LastSeenIsLauncher), nameof(CanUseLastSeen))]
    private ForegroundApp? _lastSeen;

    public GamesViewModel(GameCatalog catalog, ProfilesViewModel profiles, SessionViewModel session, IDialogService dialogs, GameWatcher watcher)
    {
        _catalog = catalog;
        _profiles = profiles;
        _session = session;
        _dialogs = dialogs;

        watcher.ForegroundChanged += (_, _) => LastSeen = watcher.LastUnknownForeground;
        _catalog.Changed += (_, _) =>
        {
            Refresh();
            OnPropertyChanged(nameof(LastSeenKnownAs));
            OnPropertyChanged(nameof(CanUseLastSeen));
        };
        _profiles.Profiles.CollectionChanged += (_, _) => UpdateRowStates();
        _session.PropertyChanged += OnSessionChanged;
        Localizer.Instance.LanguageChanged += (_, _) => OnPropertyChanged(nameof(SourceText));
        Refresh();
    }

    /// <summary>Set by the main view model: shows a profile on the Profiles page.</summary>
    public Action<GameProfile>? OpenProfileRequested { get; set; }

    public ObservableCollection<GameItemViewModel> Games { get; } = [];

    public string SourceText => Localizer.Format("Games.Source", _catalog.BuiltInUpdated ?? "?");

    public string? SourceDetails => _catalog.BuiltInSource;

    public bool HasLastSeen => LastSeen is not null;

    /// <summary>Name of the listed game that already uses this exe, if any (then detection should work).</summary>
    public string? LastSeenKnownAs =>
        LastSeen is { } app ? _catalog.All.FirstOrDefault(g => g.Executables.Exists(e => string.Equals(e, app.ExeName, StringComparison.OrdinalIgnoreCase)))?.Name : null;

    /// <summary>Steam, Epic, Riot Client...: the game itself is another program.</summary>
    public bool LastSeenIsLauncher => LastSeen is { } app && NonGamePrograms.Classify(app.ExeName) == NonGameKind.Launcher;

    public bool CanUseLastSeen => LastSeen is not null && !LastSeenIsLauncher && LastSeenKnownAs is null;

    /// <summary>Adds the last program that was in front as a game (anti-cheat assumed: the safe side).</summary>
    [RelayCommand]
    private void UseLastSeen()
    {
        if (LastSeen is not { } app)
        {
            return;
        }

        NewExePath = app.ExeName;
        var title = app.Title.Trim();
        NewName = title.Length is > 0 and <= GameDefinition.MaxNameLength ? title : Path.GetFileNameWithoutExtension(app.ExeName);
        NewHasAntiCheat = true;
        AddGame();
    }

    [RelayCommand]
    private void Browse()
    {
        var dialog = new OpenFileDialog
        {
            Filter = Localizer.Get("Games.ExeFilter") + "|*.exe",
            CheckFileExists = true,
            Title = Localizer.Get("Games.Exe"),
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        NewExePath = dialog.FileName;
        if (string.IsNullOrWhiteSpace(NewName))
        {
            NewName = SuggestName(dialog.FileName);
        }
    }

    [RelayCommand]
    private void AddGame()
    {
        var (game, error) = _catalog.AddCustom(NewName, NewExePath, NewHasAntiCheat);
        if (game is null)
        {
            AddError = Localizer.Get("Games.Error." + error);
            return;
        }

        _profiles.GetOrCreateForGame(game); // every game gets its own saved profile
        AddError = "";
        NewName = "";
        NewExePath = "";
        NewHasAntiCheat = true;
    }

    [RelayCommand]
    private void OpenProfile(GameItemViewModel? item)
    {
        if (item is not null)
        {
            OpenProfileRequested?.Invoke(_profiles.GetOrCreateForGame(item.Game));
        }
    }

    [RelayCommand]
    private void Remove(GameItemViewModel? item)
    {
        if (item is null || !item.IsCustom)
        {
            return;
        }

        var confirmed = _dialogs.Confirm(
            Localizer.Get("Games.RemoveTitle"),
            Localizer.Format("Games.RemoveMessage", item.Name),
            Localizer.Get("Dialog.Delete"),
            destructive: true);
        if (confirmed && _catalog.RemoveCustom(item.Game.Id))
        {
            _profiles.DeleteForGame(item.Game.Id);
        }
    }

    /// <summary>Product name from the exe's version info, else the file name.</summary>
    private static string SuggestName(string exePath)
    {
        try
        {
            var product = FileVersionInfo.GetVersionInfo(exePath).ProductName?.Trim();
            if (!string.IsNullOrEmpty(product) && product.Length <= GameDefinition.MaxNameLength)
            {
                return product;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Fall back to the file name.
        }

        return Path.GetFileNameWithoutExtension(exePath);
    }

    private void Refresh()
    {
        Games.Clear();
        foreach (var game in _catalog.All.OrderBy(g => g.IsCustom).ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            Games.Add(new GameItemViewModel(game));
        }

        UpdateRowStates();
    }

    private void UpdateRowStates()
    {
        foreach (var row in Games)
        {
            row.HasProfile = _profiles.FindForGame(row.Game.Id) is not null;
            row.IsRunning = _session.CurrentGame?.Id == row.Game.Id;
        }
    }

    private void OnSessionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SessionViewModel.CurrentGame))
        {
            UpdateRowStates();
        }
    }
}
