namespace GamerControlPanel.Core.Overlay;

/// <summary>Where the crosshair is (or why it is not shown). UI text key: "CrosshairState.&lt;name&gt;".</summary>
public enum CrosshairStatus
{
    /// <summary>The profile's crosshair is turned off.</summary>
    Off,

    /// <summary>Will show when this profile's game is in front.</summary>
    Waiting,

    /// <summary>Shown over the game now.</summary>
    Visible,

    /// <summary>The desktop profile: shown in the middle of the screen all the time.</summary>
    VisibleDesktop,

    /// <summary>The game runs but another window is in front.</summary>
    Background,

    Suspended,

    Testing,
}
