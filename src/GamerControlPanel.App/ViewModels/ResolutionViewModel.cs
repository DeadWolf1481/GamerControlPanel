using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerControlPanel.App.Localization;
using GamerControlPanel.App.Services;
using GamerControlPanel.Core.Detection;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Display;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Overlay;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.App.ViewModels;

/// <summary>One resolution button.</summary>
public sealed partial class ResolutionItem : ObservableObject
{
    public ResolutionItem(ModeChoice choice) => Choice = choice;

    public ModeChoice Choice { get; }

    public string SizeText => Choice.SizeText;

    public string RateText => $"{Choice.Mode.Frequency} Hz";

    /// <summary>On screen now because the user picked it.</summary>
    [ObservableProperty] private bool _isActive;

    /// <summary>The user's normal desktop resolution.</summary>
    [ObservableProperty] private bool _isDesktop;
}

/// <summary>The resolutions of one aspect ratio ("4:3": 1440×1080, 1280×960...).</summary>
public sealed record ResolutionGroup(string AspectRatio, IReadOnlyList<ResolutionItem> Items);

/// <summary>
/// Resolution page: the player picks a resolution (e.g. 4:3 stretched) before starting a game.
/// It is switched at once (temporary, main screen only), confirmed within 15 seconds like in
/// Windows, and put back when the game closes, when the app exits, or after a crash at the next
/// start. Optionally the desktop resolution comes back while the player is Alt+Tabbed out.
/// Nothing touches the game: this is what Windows' display settings do.
/// </summary>
public sealed partial class ResolutionViewModel : ObservableObject, IDisposable
{
    public const int ConfirmSeconds = 15;

    /// <summary>
    /// After Play, how long to wait for the game before the desktop resolution is put back, unless
    /// one of the game's processes is running (anti-cheat start-up, shader compiling...).
    /// </summary>
    internal TimeSpan LaunchGrace { get; set; } = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan AltTabDelay = TimeSpan.FromSeconds(1);

    private readonly DisplayModeService _modes;
    private readonly SettingsService _settings;
    private readonly IDialogService _dialogs;
    private readonly Func<GameSession?> _currentGame;
    private readonly DispatcherTimer _altTabTimer;

    /// <summary>The mode the player picked (kept while Alt+Tabbed out to the desktop).</summary>
    private DisplayMode? _picked;

    /// <summary>Stretched or black bars for <see cref="_picked"/> (the page's choice or the game profile's).</summary>
    private ModeScaling _pickedScaling;

    /// <summary>The game that is played with the picked mode; its end puts the desktop back.</summary>
    private int? _gameProcessId;

    private bool _outForAltTab;

    /// <summary>Play was pressed and the profile's resolution is on, but the game has not shown up yet.</summary>
    private (string GameId, DateTime Since, Func<bool> StillStarting)? _launching;

    private readonly DispatcherTimer _launchTimer;
    private IntPtr _lastForeground;

    [ObservableProperty] private string _currentText = "";
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private bool _statusIsWarning;
    [ObservableProperty] private bool _isChanged;

    public ResolutionViewModel(DisplayModeService modes, SettingsService settings, IDialogService dialogs, Func<GameSession?> currentGame)
    {
        _modes = modes;
        _settings = settings;
        _dialogs = dialogs;
        _currentGame = currentGame;
        _altTabTimer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = AltTabDelay };
        _altTabTimer.Tick += (_, _) =>
        {
            _altTabTimer.Stop();
            FollowForeground();
        };
        _launchTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(10) };
        _launchTimer.Tick += (_, _) => CheckLaunch();
        _settings.Current.PropertyChanged += OnSettingsChanged;
        Localizer.Instance.LanguageChanged += (_, _) => UpdateCurrentText();
    }

    public ObservableCollection<ResolutionGroup> Groups { get; } = [];

    public bool HasNoModes => Groups.Count == 0;

    public AppSettings Settings => _settings.Current;

    public IReadOnlyList<OptionItem<ModeScaling>> ScalingChoices => Options.ResolutionScalings;

    public IReadOnlyList<OptionItem<bool>> AltTabChoices { get; } =
    [
        new(false, () => Localizer.Get("Resolution.AltTab.Keep")),
        new(true, () => Localizer.Get("Resolution.AltTab.Desktop")),
    ];

    public bool DetectionOff => !_settings.Current.GameDetectionEnabled;

    /// <summary>Asks the player to keep the new mode. Replaced by the smoke test.</summary>
    public Func<bool>? ConfirmChange { get; set; }

    /// <summary>The page was opened: read the modes again (a monitor may have been plugged in).</summary>
    public void OnShown() => Reload();

    [RelayCommand]
    private void Apply(ResolutionItem? item)
    {
        if (item is null)
        {
            return;
        }

        // The desktop's own size: back to normal (or nothing to do).
        if (item.IsDesktop)
        {
            if (_modes.IsChanged || _picked is not null)
            {
                Revert();
            }

            return;
        }

        var result = _modes.Apply(item.Choice.Mode, _settings.Current.ResolutionScaling);
        switch (result)
        {
            case ModeChangeResult.Applied or ModeChangeResult.AppliedWithoutStretch:
                if (!(ConfirmChange ?? AskToKeep)())
                {
                    _picked = null;
                    PutBack("Resolution.NotConfirmed");
                    return;
                }

                StopLaunchWait();
                _picked = item.Choice.Mode;
                _pickedScaling = _settings.Current.ResolutionScaling;
                _outForAltTab = false;
                var game = _currentGame();
                _gameProcessId = game?.ProcessId;
                if (result == ModeChangeResult.AppliedWithoutStretch)
                {
                    SetStatus(Localizer.Get("Resolution.NoStretch"), warning: true);
                }
                else
                {
                    SetStatus(Localizer.Format(game is null ? "Resolution.Applied" : "Resolution.AppliedInGame", item.SizeText), warning: game is not null);
                }

                break;
            case ModeChangeResult.NotSupported:
                SetStatus(Localizer.Get("Resolution.NotSupported"), warning: true);
                break;
            case ModeChangeResult.NeedsRestart:
                SetStatus(Localizer.Get("Resolution.NeedsRestart"), warning: true);
                break;
            default:
                SetStatus(Localizer.Get("Resolution.Failed"), warning: true);
                break;
        }

        Reload();
    }

    [RelayCommand]
    private void Revert()
    {
        StopLaunchWait();
        _picked = null;
        _outForAltTab = false;
        _gameProcessId = null;
        PutBack("Resolution.Reverted");
    }

    /// <summary>
    /// A game started. A resolution picked on this page just before wins; otherwise the game
    /// profile's resolution (Profiles → Display) is switched to now, without asking: the player
    /// chose it for this game and it is undone when the game closes.
    /// </summary>
    public void OnGameStarted(GameSession session, GameProfile profile)
    {
        StopLaunchWait();
        if (_picked is not null)
        {
            _gameProcessId = session.ProcessId;
            return;
        }

        if (ApplyProfileResolution(session.Game.Name, profile))
        {
            _gameProcessId = session.ProcessId;
        }
    }

    /// <summary>
    /// Play was pressed in this app: the game profile's resolution is switched to before the game
    /// starts, so it opens with it (no restart needed in "windowed fullscreen"). The desktop
    /// resolution comes back when the game closes, or if the game does not start.
    /// Nothing happens when a resolution was already picked, a game is running, or game
    /// detection is off (then the game's end could not be noticed).
    /// </summary>
    /// <param name="stillStarting">True while one of the game's processes runs (it is loading).</param>
    /// <returns>True when the resolution was switched.</returns>
    public bool PrepareLaunch(GameDefinition game, GameProfile profile, Func<bool> stillStarting)
    {
        if (_picked is not null || _currentGame() is not null || DetectionOff)
        {
            return false;
        }

        if (!ApplyProfileResolution(game.Name, profile))
        {
            return false;
        }

        _launching = (game.Id, DateTime.UtcNow, stillStarting);
        _launchTimer.Start();
        return true;
    }

    /// <summary>The launch wait: gives up (desktop back) when the game did not start in time.</summary>
    internal void CheckLaunch()
    {
        if (_launching is not { } launching || _gameProcessId is not null || _picked is null)
        {
            StopLaunchWait();
            return;
        }

        if (DateTime.UtcNow - launching.Since < LaunchGrace || launching.StillStarting())
        {
            return;
        }

        Log.Info("The game did not start after Play; the desktop resolution is put back.");
        StopLaunchWait();
        _picked = null;
        _outForAltTab = false;
        PutBack("Resolution.LaunchGaveUp");
    }

    /// <summary>Play failed to start the game: the resolution switched for it is put back.</summary>
    public void CancelLaunch()
    {
        if (_launching is null)
        {
            return;
        }

        StopLaunchWait();
        _picked = null;
        _outForAltTab = false;
        PutBack("Resolution.Reverted");
    }

    private void StopLaunchWait()
    {
        _launchTimer.Stop();
        _launching = null;
    }

    /// <summary>Switches to the profile's resolution, if it has one. True when it was switched.</summary>
    private bool ApplyProfileResolution(string gameName, GameProfile profile)
    {
        if (profile.IsDefault || profile.Resolution is not { IsSet: true } wanted)
        {
            return false;
        }

        var choice = _modes.Choices().FirstOrDefault(c => c.Mode.Width == wanted.Width && c.Mode.Height == wanted.Height);
        var size = $"{wanted.Width}×{wanted.Height}";
        if (choice is null)
        {
            Log.Warn($"Profile '{profile.Name}' wants {size}, which this screen does not list.");
            SetStatus(Localizer.Format("Resolution.ProfileNotAvailable", gameName, size), warning: true);
            Reload();
            return false;
        }

        if (_modes.CurrentMode is { } desktop && desktop.SameSize(choice.Mode))
        {
            return false; // already this size
        }

        var result = _modes.Apply(choice.Mode, wanted.Scaling);
        var applied = result is ModeChangeResult.Applied or ModeChangeResult.AppliedWithoutStretch;
        if (applied)
        {
            _picked = choice.Mode;
            _pickedScaling = wanted.Scaling;
            _outForAltTab = false;
            SetStatus(
                result == ModeChangeResult.AppliedWithoutStretch
                    ? Localizer.Get("Resolution.NoStretch")
                    : Localizer.Format("Resolution.AppliedForGame", size, gameName),
                warning: result != ModeChangeResult.Applied);
        }
        else
        {
            SetStatus(Localizer.Format("Resolution.ProfileNotAvailable", gameName, size), warning: true);
        }

        Reload();
        return applied;
    }

    /// <summary>The game closed: the desktop resolution comes back.</summary>
    public void OnGameStopped(GameSession session)
    {
        _altTabTimer.Stop();
        if (_picked is null || _gameProcessId != session.ProcessId)
        {
            return;
        }

        _picked = null;
        _outForAltTab = false;
        _gameProcessId = null;
        PutBack("Resolution.RevertedGameClosed");
    }

    /// <summary>Any window came to the front (Alt+Tab). Acted on after a short pause, so a quick Alt+Tab does not flicker.</summary>
    public void OnForegroundChanged(IntPtr window)
    {
        _lastForeground = window;
        if (_picked is null || _gameProcessId is null || !_settings.Current.ResolutionDesktopOnAltTab)
        {
            return;
        }

        _altTabTimer.Stop();
        _altTabTimer.Start();
    }

    public void Dispose()
    {
        _altTabTimer.Stop();
        _launchTimer.Stop();
        _settings.Current.PropertyChanged -= OnSettingsChanged;
    }

    private void FollowForeground()
    {
        if (_picked is not { } picked || _gameProcessId is not { } gamePid || !_settings.Current.ResolutionDesktopOnAltTab)
        {
            return;
        }

        var gameInFront = _lastForeground != IntPtr.Zero && ScreenGeometry.ProcessIdOf(_lastForeground) == gamePid;
        if (!gameInFront && !_outForAltTab)
        {
            if (_modes.Revert())
            {
                _outForAltTab = true;
                SetStatus(Localizer.Format("Resolution.OutForAltTab", Size(picked)), warning: false);
            }
        }
        else if (gameInFront && _outForAltTab)
        {
            _outForAltTab = false;
            var result = _modes.Apply(picked, _pickedScaling);
            SetStatus(
                result is ModeChangeResult.Applied or ModeChangeResult.AppliedWithoutStretch
                    ? Localizer.Format("Resolution.BackInGame", Size(picked))
                    : Localizer.Get("Resolution.Failed"),
                warning: result is not ModeChangeResult.Applied);
        }

        Reload();
    }

    private void PutBack(string messageKey)
    {
        if (_modes.Revert())
        {
            SetStatus(Localizer.Get(messageKey), warning: false);
        }
        else
        {
            SetStatus(Localizer.Get("Resolution.RevertFailed"), warning: true);
        }

        Reload();
    }

    private bool AskToKeep() =>
        _dialogs.ConfirmWithCountdown(
            Localizer.Get("Resolution.ConfirmTitle"),
            seconds => Localizer.Format("Resolution.ConfirmText", seconds),
            Localizer.Get("Resolution.Keep"),
            Localizer.Get("Resolution.Undo"),
            ConfirmSeconds);

    private void Reload()
    {
        var desktop = _modes.OriginalMode ?? _modes.CurrentMode;
        var active = _modes.IsChanged ? _modes.CurrentMode : null;
        Groups.Clear();
        var choices = _modes.Choices();
        var order = new[] { "16:9", "16:10", "4:3", "5:4", "21:9", "32:9", "3:2" };
        foreach (var group in choices.GroupBy(c => c.AspectRatio)
                     .OrderBy(g => Array.IndexOf(order, g.Key) is var i && i >= 0 ? i : order.Length))
        {
            Groups.Add(new ResolutionGroup(group.Key, group.Select(c => new ResolutionItem(c)
            {
                IsDesktop = desktop is { } d && c.Mode.SameSize(d),
                IsActive = active is { } a && c.Mode.SameSize(a),
            }).ToList()));
        }

        IsChanged = _modes.IsChanged;
        OnPropertyChanged(nameof(HasNoModes));
        UpdateCurrentText();
    }

    private void UpdateCurrentText()
    {
        var now = _modes.CurrentMode;
        if (now is not { } mode)
        {
            CurrentText = "";
            return;
        }

        var text = $"{Size(mode)} · {DisplayModeService.AspectRatio(mode.Width, mode.Height)} · {mode.Frequency} Hz";
        CurrentText = _modes.OriginalMode is { } original
            ? Localizer.Format("Resolution.NowChanged", text, Size(original))
            : Localizer.Format("Resolution.NowDesktop", text);
    }

    private void SetStatus(string text, bool warning)
    {
        StatusText = text;
        StatusIsWarning = warning;
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppSettings.GameDetectionEnabled))
        {
            OnPropertyChanged(nameof(DetectionOff));
        }
    }

    private static string Size(DisplayMode mode) => $"{mode.Width}×{mode.Height}";
}
