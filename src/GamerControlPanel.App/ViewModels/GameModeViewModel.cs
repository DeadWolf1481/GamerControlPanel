using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerControlPanel.Core.Boost;
using GamerControlPanel.Core.Detection;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Platform;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.App.ViewModels;

public enum StepTone
{
    Good,
    Neutral,
    Warning,
}

/// <summary>One line of the "what Best Mode did" list.</summary>
public sealed class BestModeStepViewModel
{
    public BestModeStepViewModel(BestModeStep step)
    {
        Title = Localizer.Get("BestMode.Item." + step.Item);
        Result = Localizer.Get("BestMode.Result." + step.Result);
        Tone = step.Result switch
        {
            BestModeResult.Applied or BestModeResult.AlreadyOn => StepTone.Good,
            BestModeResult.NeedsAdmin or BestModeResult.Failed => StepTone.Warning,
            _ => StepTone.Neutral,
        };

        var parts = new List<string>();
        if (step.Names.Count > 0)
        {
            parts.Add(string.Join(", ", step.Names));
        }

        if (step.Item == BestModeItem.CleanTemp && step.Count > 0)
        {
            parts.Add(Localizer.Format("BestMode.Files", step.Count, FormatBytes(step.Bytes)));
        }
        else if (step.Bytes > 0)
        {
            parts.Add(Localizer.Format("BestMode.Freed", FormatBytes(step.Bytes)));
        }
        else if (step.Item == BestModeItem.Restore && step.Count > 0)
        {
            parts.Add(Localizer.Format("BestMode.Reverted", step.Count));
        }

        if (step.Note is { } note)
        {
            parts.Add(Localizer.Get(note));
        }

        Detail = string.Join(" · ", parts);
    }

    public string Title { get; }

    public string Result { get; }

    public string Detail { get; }

    public bool HasDetail => Detail.Length > 0;

    public StepTone Tone { get; }

    internal static string FormatBytes(long bytes) => bytes >= 1L << 30
        ? $"{bytes / (double)(1L << 30):0.0} GB"
        : $"{Math.Max(1, bytes / (1L << 20))} MB";
}

/// <summary>A row of the background app list: the user picks what Best Mode does with it.</summary>
public sealed partial class BackgroundAppViewModel : ObservableObject
{
    private readonly Action<BackgroundAppViewModel> _changed;

    [ObservableProperty] private BackgroundAppAction _action;

    public BackgroundAppViewModel(string exeName, string displayName, int processCount, bool isRunning, BackgroundAppAction action, Action<BackgroundAppViewModel> changed)
    {
        ExeName = exeName;
        DisplayName = displayName;
        ProcessCount = processCount;
        IsRunning = isRunning;
        _action = action;
        _changed = changed;
    }

    public string ExeName { get; }

    public string DisplayName { get; }

    public int ProcessCount { get; }

    public bool IsRunning { get; }

    public string Details => IsRunning
        ? ProcessCount > 1 ? Localizer.Format("GameMode.AppProcesses", ExeName, ProcessCount) : ExeName
        : Localizer.Format("GameMode.AppNotRunning", ExeName);

    partial void OnActionChanged(BackgroundAppAction value) => _changed(this);
}

/// <summary>
/// Game Mode page: "Best Mode" on/off, what it does, and which background apps it may touch.
/// All system work runs on a background thread, one operation at a time.
/// </summary>
public sealed partial class GameModeViewModel : ObservableObject
{
    private readonly BestModeService _service;
    private readonly SettingsService _settings;
    private readonly IDesktopInspector _inspector;
    private readonly Func<ISet<string>> _gameExes;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly int _sessionId = Process.GetCurrentProcess().SessionId;

    /// <summary>The game Best Mode was turned on for automatically (turned off again when it closes).</summary>
    private string? _autoGameId;
    private bool _shutDown;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(CanToggle))]
    [NotifyCanExecuteChangedFor(nameof(ActivateCommand), nameof(DeactivateCommand), nameof(ToggleCommand))]
    private bool _isActive;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(CanToggle))]
    [NotifyCanExecuteChangedFor(nameof(ActivateCommand), nameof(DeactivateCommand), nameof(ToggleCommand))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    private string _busyKey = "GameMode.Applying";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    private string? _activeGameName;

    [ObservableProperty] private string _stepsTitle = "";
    [ObservableProperty] private bool _appsLoading;
    [ObservableProperty] private bool _hasNoApps;

    public GameModeViewModel(BestModeService service, SettingsService settings, IDesktopInspector inspector, Func<ISet<string>> gameExes)
    {
        _service = service;
        _settings = settings;
        _inspector = inspector;
        _gameExes = gameExes;
        Options.PropertyChanged += (_, _) => _settings.TrySave();
        Localizer.Instance.LanguageChanged += (_, _) => OnPropertyChanged(nameof(StatusText));
    }

    public BestModeOptions Options => _settings.Current.BestMode;

    public ObservableCollection<BestModeStepViewModel> Steps { get; } = [];

    public ObservableCollection<BackgroundAppViewModel> Apps { get; } = [];

    public bool HasSteps => Steps.Count > 0;

    public bool IsElevated => Elevation.IsElevated;

    public bool CanToggle => !IsBusy;

    public string StatusText =>
        IsBusy ? Localizer.Get(BusyKey)
        : !IsActive ? Localizer.Get("GameMode.StateOff")
        : ActiveGameName is { } game ? Localizer.Format("GameMode.StateAuto", game)
        : Localizer.Get("GameMode.StateManual");

    /// <summary>Raised on the UI thread whenever Best Mode turns on or off (tray menu, dashboard).</summary>
    public event EventHandler? StateChanged;

    [RelayCommand(CanExecute = nameof(CanActivate))]
    private Task Activate() => RunExclusiveAsync(() => ActivateCoreAsync(null, null));

    private bool CanActivate() => !IsActive && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanDeactivate))]
    private Task Deactivate() => RunExclusiveAsync(DeactivateCoreAsync);

    private bool CanDeactivate() => IsActive && !IsBusy;

    /// <summary>Tray menu / dashboard: one click turns it on or off.</summary>
    [RelayCommand(CanExecute = nameof(CanToggle))]
    private Task Toggle() => RunExclusiveAsync(() => IsActive ? DeactivateCoreAsync() : ActivateCoreAsync(null, null));

    [RelayCommand]
    private async Task RefreshApps()
    {
        AppsLoading = true;
        try
        {
            var gameExes = _gameExes();
            var found = await Task.Run(() => BackgroundAppScanner.Scan(_inspector.GetProcesses(), gameExes, _sessionId));
            Apps.Clear();
            foreach (var app in found)
            {
                Apps.Add(new BackgroundAppViewModel(app.ExeName, app.DisplayName, app.ProcessCount, true, Options.GetAction(app.ExeName), OnAppActionChanged));
            }

            // Apps the user chose an action for that are not running now stay visible (and changeable).
            foreach (var rule in Options.Apps.Where(r => !found.Any(a => string.Equals(a.ExeName, r.ExeName, StringComparison.OrdinalIgnoreCase))))
            {
                Apps.Add(new BackgroundAppViewModel(rule.ExeName, System.IO.Path.GetFileNameWithoutExtension(rule.ExeName), 0, false, rule.Action, OnAppActionChanged));
            }

            HasNoApps = Apps.Count == 0;
        }
        catch (Exception ex)
        {
            Log.Warn("Could not list background apps.", ex);
        }
        finally
        {
            AppsLoading = false;
        }
    }

    [RelayCommand]
    private static void OpenNotificationSettings() => OpenUri("ms-settings:notifications");

    [RelayCommand]
    private static void OpenGamingSettings() => OpenUri("ms-settings:gaming-gamemode");

    /// <summary>A game started. Best Mode turns on if its profile asks for it.</summary>
    public void OnGameStarted(GameDefinition game, GameSession session, GameProfile profile)
    {
        var request = new BestModeGame(session.ProcessId, session.ExeName, game.Name, game.AntiCheat, profile.Boost.RaiseGamePriority, profile.Boost.GamePriority);
        var auto = profile.Boost.Enabled;
        _ = RunExclusiveAsync(async () =>
        {
            if (IsActive)
            {
                // Already on (turned on by hand or for another game): keep it, add the game's priority.
                await AddGamePriorityCoreAsync(request);
            }
            else if (auto)
            {
                await ActivateCoreAsync(request, game.Id);
            }
        });
    }

    /// <summary>A game closed: if Best Mode was turned on for it, everything is put back.</summary>
    public void OnGameStopped(GameDefinition game) => _ = RunExclusiveAsync(async () =>
    {
        if (IsActive && _autoGameId == game.Id)
        {
            await DeactivateCoreAsync();
        }
    });

    /// <summary>App exit: puts everything back now (blocks until done). Later requests are ignored.</summary>
    public void ShutDown()
    {
        _shutDown = true;
        _service.ShutDown();
    }

    /// <summary>Runs one Best Mode operation at a time (clicks, game start/stop), on the UI thread between awaits.</summary>
    private async Task RunExclusiveAsync(Func<Task> operation)
    {
        await _gate.WaitAsync();
        try
        {
            if (!_shutDown)
            {
                await operation();
            }
        }
        catch (Exception ex)
        {
            Log.Error("Best Mode operation failed.", ex);
            IsActive = _service.IsActive;
            ShowSteps("GameMode.LastOn", [new BestModeStep(BestModeItem.General, BestModeResult.Failed) { Note = "BestMode.Note.Error" }]);
        }
        finally
        {
            IsBusy = false;
            _gate.Release();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private async Task ActivateCoreAsync(BestModeGame? game, string? autoGameId)
    {
        if (IsActive)
        {
            return;
        }

        BusyKey = "GameMode.Applying";
        IsBusy = true;
        var plan = BestModePlan.From(Options);
        var gameExes = _gameExes();
        var steps = await Task.Run(() => _service.Activate(plan, game, gameExes));
        if (_shutDown)
        {
            return;
        }

        _autoGameId = autoGameId;
        ActiveGameName = game?.Name;
        IsActive = true;
        ShowSteps("GameMode.LastOn", steps);
    }

    private async Task DeactivateCoreAsync()
    {
        if (!IsActive)
        {
            return;
        }

        BusyKey = "GameMode.Restoring";
        IsBusy = true;
        var steps = await Task.Run(_service.Deactivate);
        _autoGameId = null;
        ActiveGameName = null;
        IsActive = false;
        ShowSteps("GameMode.LastOff", steps);
    }

    private async Task AddGamePriorityCoreAsync(BestModeGame game)
    {
        if (await Task.Run(() => _service.ApplyGamePriority(game)) is { } step)
        {
            Steps.Add(new BestModeStepViewModel(step));
            OnPropertyChanged(nameof(HasSteps));
        }
    }

    private void ShowSteps(string titleKey, IReadOnlyList<BestModeStep> steps)
    {
        StepsTitle = Localizer.Format(titleKey, DateTime.Now.ToString("HH:mm"));
        Steps.Clear();
        foreach (var step in steps)
        {
            Steps.Add(new BestModeStepViewModel(step));
        }

        OnPropertyChanged(nameof(HasSteps));
    }

    private void OnAppActionChanged(BackgroundAppViewModel app)
    {
        if (Options.SetAction(app.ExeName, app.Action))
        {
            _settings.TrySave();
        }
    }

    private static void OpenUri(string uri)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            Log.Warn($"Could not open {uri}.", ex);
        }
    }
}
