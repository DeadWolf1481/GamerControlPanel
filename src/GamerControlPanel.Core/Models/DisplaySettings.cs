using CommunityToolkit.Mvvm.ComponentModel;

namespace GamerControlPanel.Core.Models;

/// <summary>
/// Per-profile display adjustments. Brightness, contrast, gamma and night mode go through the
/// display gamma ramp (a lookup table in the display pipeline: no rendering cost). Saturation and
/// color filters need a full-screen color matrix. Both are implemented in stage 3.
/// </summary>
public partial class DisplaySettings : ObservableObject
{
    public const int MinBrightness = 50, MaxBrightness = 150;
    public const int MinContrast = 50, MaxContrast = 150;
    public const double MinGamma = 0.5, MaxGamma = 2.5;
    public const int MinSaturation = 0, MaxSaturation = 200;
    public const int MaxNightLight = 100;

    [ObservableProperty] private bool _enabled;
    [ObservableProperty] private int _brightness = 100;
    [ObservableProperty] private int _contrast = 100;
    [ObservableProperty] private double _gamma = 1.0;
    [ObservableProperty] private int _saturation = 100;
    [ObservableProperty] private int _nightLight;
    [ObservableProperty] private ColorFilterMode _colorFilter = ColorFilterMode.None;

    /// <summary>Clamps values that may come from a hand-edited file.</summary>
    public void Normalize()
    {
        Brightness = Math.Clamp(Brightness, MinBrightness, MaxBrightness);
        Contrast = Math.Clamp(Contrast, MinContrast, MaxContrast);
        Gamma = double.IsFinite(Gamma) ? Math.Round(Math.Clamp(Gamma, MinGamma, MaxGamma), 2) : 1.0;
        Saturation = Math.Clamp(Saturation, MinSaturation, MaxSaturation);
        NightLight = Math.Clamp(NightLight, 0, MaxNightLight);
        if (!Enum.IsDefined(ColorFilter))
        {
            ColorFilter = ColorFilterMode.None;
        }
    }

    public void ResetToDefaults()
    {
        var d = new DisplaySettings();
        Enabled = d.Enabled;
        Brightness = d.Brightness;
        Contrast = d.Contrast;
        Gamma = d.Gamma;
        Saturation = d.Saturation;
        NightLight = d.NightLight;
        ColorFilter = d.ColorFilter;
    }
}
