using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;
using GamerControlPanel.Core.Display;

namespace GamerControlPanel.Core.Models;

/// <summary>
/// A game profile's resolution: switched to when the game starts, put back when it closes.
/// The refresh rate is not stored: the best one Windows lists for the size is used.
/// </summary>
public partial class ResolutionSettings : ObservableObject
{
    [ObservableProperty] private bool _enabled;
    [ObservableProperty] private int _width;
    [ObservableProperty] private int _height;
    [ObservableProperty] private ModeScaling _scaling = ModeScaling.Stretch;

    /// <summary>A size is set and turned on.</summary>
    [JsonIgnore]
    public bool IsSet => Enabled && Width > 0 && Height > 0;

    public void Set(int width, int height)
    {
        Width = width;
        Height = height;
        Enabled = true;
    }

    public void Clear()
    {
        Enabled = false;
        Width = 0;
        Height = 0;
    }

    public void Normalize()
    {
        if (!Enum.IsDefined(Scaling))
        {
            Scaling = ModeScaling.Stretch;
        }

        if (Width < DisplayModeService.MinWidth || Height < DisplayModeService.MinHeight || Width > 16384 || Height > 16384)
        {
            Clear();
        }
    }
}
