using CommunityToolkit.Mvvm.ComponentModel;
using GamerControlPanel.Core.Display;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Overlay;

namespace GamerControlPanel.App.ViewModels;

/// <summary>A global shortcut and whether it could be registered.</summary>
public sealed partial class HotkeyStatusViewModel : ObservableObject
{
    private readonly string _activeTextKey;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Text))]
    private string _hotkey = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Text))]
    private bool _failed;

    /// <param name="activeTextKey">Text shown when registered; {0} is the shortcut.</param>
    public HotkeyStatusViewModel(string activeTextKey)
    {
        _activeTextKey = activeTextKey;
        Localizer.Instance.LanguageChanged += (_, _) => OnPropertyChanged(nameof(Text));
    }

    public string Text =>
        string.IsNullOrEmpty(Hotkey) ? Localizer.Get("Hotkey.None")
        : Failed ? Localizer.Format("Hotkey.Taken", Hotkey)
        : Localizer.Format(_activeTextKey, Hotkey);

    /// <summary>The shortcut for messages like "press {0}", or a dash when none is set.</summary>
    public string HotkeyOrDash => string.IsNullOrEmpty(Hotkey) ? "—" : Hotkey;
}

/// <summary>What the display adjustments are doing right now, for the UI.</summary>
public sealed partial class DisplayStateViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(IsWarning))]
    private DisplayResult _result;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(IsWarning))]
    private bool _isSuspended;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    private bool _isPreview;

    public DisplayStateViewModel()
    {
        Shortcut.PropertyChanged += (_, _) => OnPropertyChanged(nameof(StatusText));
        Localizer.Instance.LanguageChanged += (_, _) => OnPropertyChanged(nameof(StatusText));
    }

    public HotkeyStatusViewModel Shortcut { get; } = new("Hotkey.Active");

    public bool IsWarning => !IsSuspended && Result.State is DisplayState.Limited or DisplayState.GammaFailed or DisplayState.ColorFailed;

    public string StatusText
    {
        get
        {
            if (IsSuspended)
            {
                return Localizer.Format("DisplayState.Suspended", Shortcut.HotkeyOrDash);
            }

            var text = Result.State switch
            {
                DisplayState.Applied => Localizer.Get("DisplayState.Applied"),
                DisplayState.Limited => Localizer.Format("DisplayState.Limited", Math.Round(Result.GammaStrength * 100)),
                DisplayState.GammaFailed => Localizer.Get("DisplayState.GammaFailed"),
                DisplayState.ColorFailed => Localizer.Get("DisplayState.ColorFailed"),
                _ => Localizer.Get("DisplayState.Off"),
            };
            return IsPreview && Result.State != DisplayState.Off ? Localizer.Get("DisplayState.PreviewPrefix") + " " + text : text;
        }
    }
}

/// <summary>
/// Status of an overlay (crosshair or performance overlay) for the profile shown in the editor.
/// Texts: "&lt;prefix&gt;.&lt;OverlayStatus&gt;".
/// </summary>
public sealed partial class OverlayStateViewModel : ObservableObject
{
    private readonly string _textPrefix;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    private OverlayStatus _status;

    public OverlayStateViewModel(string textPrefix, string hotkeyTextKey)
    {
        _textPrefix = textPrefix;
        Shortcut = new HotkeyStatusViewModel(hotkeyTextKey);
        Shortcut.PropertyChanged += (_, _) => OnPropertyChanged(nameof(StatusText));
        Localizer.Instance.LanguageChanged += (_, _) => OnPropertyChanged(nameof(StatusText));
    }

    public static OverlayStateViewModel ForCrosshair() => new("CrosshairState", "Hotkey.ActiveCrosshair");

    public static OverlayStateViewModel ForPerformance() => new("OverlayState", "Hotkey.ActiveOverlay");

    public HotkeyStatusViewModel Shortcut { get; }

    public string StatusText => Status == OverlayStatus.Suspended
        ? Localizer.Format(_textPrefix + ".Suspended", Shortcut.HotkeyOrDash)
        : Localizer.Get(_textPrefix + "." + Status);
}
