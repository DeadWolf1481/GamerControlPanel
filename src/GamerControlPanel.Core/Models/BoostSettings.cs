using CommunityToolkit.Mvvm.ComponentModel;

namespace GamerControlPanel.Core.Models;

/// <summary>
/// "Best Mode" options for a profile (stage 6). Every change is recorded in the restore journal
/// before it is made and reverted when the game closes. Defaults are deliberately conservative.
/// </summary>
public partial class BoostSettings : ObservableObject
{
    /// <summary>Apply Best Mode automatically when this profile's game starts.</summary>
    [ObservableProperty] private bool _enabled;

    [ObservableProperty] private bool _highPerformancePowerPlan = true;
    [ObservableProperty] private bool _windowsGameMode = true;
    [ObservableProperty] private bool _silenceNotifications = true;

    /// <summary>Lower the priority of background apps the user approved on the Game Mode page.</summary>
    [ObservableProperty] private bool _lowerBackgroundApps = true;

    /// <summary>Close only the apps the user explicitly marked as "close".</summary>
    [ObservableProperty] private bool _closeApprovedApps;

    /// <summary>Deleting temporary files cannot be undone, so it is off by default.</summary>
    [ObservableProperty] private bool _cleanTempFiles;

    /// <summary>Frees the standby memory list. Requires administrator rights.</summary>
    [ObservableProperty] private bool _purgeStandbyMemory;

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
        HighPerformancePowerPlan = d.HighPerformancePowerPlan;
        WindowsGameMode = d.WindowsGameMode;
        SilenceNotifications = d.SilenceNotifications;
        LowerBackgroundApps = d.LowerBackgroundApps;
        CloseApprovedApps = d.CloseApprovedApps;
        CleanTempFiles = d.CleanTempFiles;
        PurgeStandbyMemory = d.PurgeStandbyMemory;
        RaiseGamePriority = d.RaiseGamePriority;
        GamePriority = d.GamePriority;
    }
}
