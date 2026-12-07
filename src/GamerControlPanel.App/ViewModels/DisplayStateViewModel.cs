using CommunityToolkit.Mvvm.ComponentModel;
using GamerControlPanel.Core.Display;
using GamerControlPanel.Core.Localization;

namespace GamerControlPanel.App.ViewModels;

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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HotkeyText), nameof(StatusText))]
    private string _hotkey = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HotkeyText))]
    private bool _hotkeyFailed;

    public DisplayStateViewModel()
    {
        Localizer.Instance.LanguageChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(HotkeyText));
        };
    }

    public bool IsWarning => !IsSuspended && Result.State is DisplayState.Limited or DisplayState.GammaFailed or DisplayState.ColorFailed;

    public string StatusText
    {
        get
        {
            if (IsSuspended)
            {
                return Localizer.Format("DisplayState.Suspended", string.IsNullOrEmpty(Hotkey) ? "—" : Hotkey);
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

    public string HotkeyText =>
        string.IsNullOrEmpty(Hotkey) ? Localizer.Get("Hotkey.None")
        : HotkeyFailed ? Localizer.Format("Hotkey.Taken", Hotkey)
        : Localizer.Format("Hotkey.Active", Hotkey);
}
