using CommunityToolkit.Mvvm.ComponentModel;

namespace GamerControlPanel.Core.Models;

/// <summary>Small performance overlay (stage 5). Redrawn only when a shown value changes.</summary>
public partial class OverlaySettings : ObservableObject
{
    public const int MinScale = 75, MaxScale = 200;

    [ObservableProperty] private bool _enabled;
    [ObservableProperty] private OverlayPosition _position = OverlayPosition.TopLeft;
    [ObservableProperty] private int _scale = 100;
    [ObservableProperty] private int _backgroundOpacity = 70;
    [ObservableProperty] private bool _showFps = true;
    [ObservableProperty] private bool _showCpuTemp = true;
    [ObservableProperty] private bool _showCpuLoad = true;
    [ObservableProperty] private bool _showGpuTemp = true;
    [ObservableProperty] private bool _showGpuLoad = true;
    [ObservableProperty] private bool _showRam = true;
    [ObservableProperty] private bool _showAppLoad = true;

    public void Normalize()
    {
        if (!Enum.IsDefined(Position))
        {
            Position = OverlayPosition.TopLeft;
        }

        Scale = Math.Clamp(Scale, MinScale, MaxScale);
        BackgroundOpacity = Math.Clamp(BackgroundOpacity, 0, 100);
    }

    public void ResetToDefaults()
    {
        var d = new OverlaySettings();
        Enabled = d.Enabled;
        Position = d.Position;
        Scale = d.Scale;
        BackgroundOpacity = d.BackgroundOpacity;
        ShowFps = d.ShowFps;
        ShowCpuTemp = d.ShowCpuTemp;
        ShowCpuLoad = d.ShowCpuLoad;
        ShowGpuTemp = d.ShowGpuTemp;
        ShowGpuLoad = d.ShowGpuLoad;
        ShowRam = d.ShowRam;
        ShowAppLoad = d.ShowAppLoad;
    }
}
