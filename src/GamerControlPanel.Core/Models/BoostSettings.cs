using CommunityToolkit.Mvvm.ComponentModel;

namespace GamerControlPanel.Core.Models;

/// <summary>
/// Per-game part of Best Mode (stage 6). What Best Mode does is chosen once for all games on
/// the Game Mode page (<see cref="BestModeOptions"/>); a profile only says whether it turns on
/// by itself when the game starts, and whether the game's own priority is raised.
/// </summary>
public partial class BoostSettings : ObservableObject
{
    /// <summary>Turn Best Mode on automatically when this profile's game starts (off again when it closes).</summary>
    [ObservableProperty] private bool _enabled;

    /// <summary>Never applied to games protected by anti-cheat (no handle is opened to them).</summary>
    [ObservableProperty] private bool _raiseGamePriority;

    [ObservableProperty] private GamePriorityLevel _gamePriority = GamePriorityLevel.AboveNormal;

    public void Normalize()
    {
        if (!Enum.IsDefined(GamePriority))
        {
            GamePriority = GamePriorityLevel.AboveNormal;
        }
    }

    public void ResetToDefaults()
    {
        var d = new BoostSettings();
        Enabled = d.Enabled;
        RaiseGamePriority = d.RaiseGamePriority;
        GamePriority = d.GamePriority;
    }
}
