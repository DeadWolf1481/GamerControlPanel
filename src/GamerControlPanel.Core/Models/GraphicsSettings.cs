using CommunityToolkit.Mvvm.ComponentModel;

namespace GamerControlPanel.Core.Models;

/// <summary>Graphics recommendation preference for a profile (stage 7).</summary>
public partial class GraphicsSettings : ObservableObject
{
    [ObservableProperty] private GraphicsPreset _preset = GraphicsPreset.Balanced;

    public void Normalize()
    {
        if (!Enum.IsDefined(Preset))
        {
            Preset = GraphicsPreset.Balanced;
        }
    }

    public void ResetToDefaults() => Preset = new GraphicsSettings().Preset;
}
