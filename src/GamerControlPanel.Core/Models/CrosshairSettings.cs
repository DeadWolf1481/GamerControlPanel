using CommunityToolkit.Mvvm.ComponentModel;

namespace GamerControlPanel.Core.Models;

/// <summary>Crosshair drawn in a separate click-through window (stage 4). Sizes are in pixels.</summary>
public partial class CrosshairSettings : ObservableObject
{
    public const int MinSize = 2, MaxSize = 100;
    public const int MinThickness = 1, MaxThickness = 10;
    public const int MaxGap = 30;
    public const int MinOpacity = 10, MaxOpacity = 100;
    public const int MaxOffset = 200;
    public const string DefaultColor = "#00FF66";

    [ObservableProperty] private bool _enabled;
    [ObservableProperty] private CrosshairShape _shape = CrosshairShape.Cross;
    [ObservableProperty] private string _color = DefaultColor;
    [ObservableProperty] private int _size = 20;
    [ObservableProperty] private int _thickness = 2;
    [ObservableProperty] private int _gap = 4;
    [ObservableProperty] private int _opacity = 100;
    [ObservableProperty] private bool _outline = true;
    [ObservableProperty] private int _offsetX;
    [ObservableProperty] private int _offsetY;

    /// <summary>Hide the crosshair while the player looks through a scope (it has its own).</summary>
    [ObservableProperty] private bool _hideWhenScoped;
    [ObservableProperty] private ScopeMode _scopeMode = ScopeMode.Hold;

    /// <summary>Virtual-key code, see <see cref="Models.ScopeKey"/>.</summary>
    [ObservableProperty] private int _scopeKey = Models.ScopeKey.Default;

    public void Normalize()
    {
        if (!Enum.IsDefined(Shape))
        {
            Shape = CrosshairShape.Cross;
        }

        Color = ColorHex.TryParse(Color, out var rgb) ? rgb.ToHex() : DefaultColor;
        Size = Math.Clamp(Size, MinSize, MaxSize);
        Thickness = Math.Clamp(Thickness, MinThickness, MaxThickness);
        Gap = Math.Clamp(Gap, 0, MaxGap);
        Opacity = Math.Clamp(Opacity, MinOpacity, MaxOpacity);
        OffsetX = Math.Clamp(OffsetX, -MaxOffset, MaxOffset);
        OffsetY = Math.Clamp(OffsetY, -MaxOffset, MaxOffset);
        if (!Enum.IsDefined(ScopeMode))
        {
            ScopeMode = ScopeMode.Hold;
        }

        if (!Models.ScopeKey.IsValid(ScopeKey))
        {
            ScopeKey = Models.ScopeKey.Default;
        }
    }

    public void ResetToDefaults()
    {
        var d = new CrosshairSettings();
        Enabled = d.Enabled;
        Shape = d.Shape;
        Color = d.Color;
        Size = d.Size;
        Thickness = d.Thickness;
        Gap = d.Gap;
        Opacity = d.Opacity;
        Outline = d.Outline;
        OffsetX = d.OffsetX;
        OffsetY = d.OffsetY;
        HideWhenScoped = d.HideWhenScoped;
        ScopeMode = d.ScopeMode;
        ScopeKey = d.ScopeKey;
    }
}
