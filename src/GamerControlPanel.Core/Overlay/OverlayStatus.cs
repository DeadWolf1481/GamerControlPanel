namespace GamerControlPanel.Core.Overlay;

/// <summary>Where an overlay (crosshair or performance overlay) is, or why it is not shown.</summary>
public enum OverlayStatus
{
    /// <summary>Turned off in the profile.</summary>
    Off,

    /// <summary>Will show when this profile's game is in front.</summary>
    Waiting,

    /// <summary>Shown over the game now.</summary>
    Visible,

    /// <summary>The game runs but another window is in front.</summary>
    Background,

    Suspended,

    /// <summary>Crosshair only: hidden while the player looks through a scope.</summary>
    Scoped,

    Testing,
}
