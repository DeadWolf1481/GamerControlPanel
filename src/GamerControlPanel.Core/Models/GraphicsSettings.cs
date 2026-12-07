using CommunityToolkit.Mvvm.ComponentModel;

namespace GamerControlPanel.Core.Models;

/// <summary>
/// Graphics recommendations for a profile (stage 7): which way to lean, and the user's own notes.
/// Recommendations are only shown; nothing is written to any game file.
/// </summary>
public partial class GraphicsSettings : ObservableObject
{
    public const int MaxNotesLength = 2000;

    [ObservableProperty] private GraphicsPreset _preset = GraphicsPreset.Balanced;

    /// <summary>Free text: what the user set in the game, what worked.</summary>
    [ObservableProperty] private string _notes = "";

    public void Normalize()
    {
        if (!Enum.IsDefined(Preset))
        {
            Preset = GraphicsPreset.Balanced;
        }

        Notes ??= "";
        if (Notes.Length > MaxNotesLength)
        {
            Notes = Notes[..MaxNotesLength];
        }
    }

    /// <summary>Back to the default preference. The notes are the user's own text and stay.</summary>
    public void ResetToDefaults() => Preset = new GraphicsSettings().Preset;
}
