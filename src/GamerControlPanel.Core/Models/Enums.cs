namespace GamerControlPanel.Core.Models;

/// <summary>Full-screen color filter, applied with a color matrix (stage 3).</summary>
public enum ColorFilterMode
{
    None,
    Protanopia,
    Deuteranopia,
    Tritanopia,
    Grayscale,
}

public enum CrosshairShape
{
    Cross,
    Dot,
    Circle,
}

public enum OverlayPosition
{
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight,
}

public enum GraphicsPreset
{
    FpsFirst,
    Balanced,
    QualityFirst,
}

public enum GamePriorityLevel
{
    AboveNormal,
    High,
}

/// <summary>Which graphics card the overlay reads. Auto prefers a dedicated NVIDIA/AMD card.</summary>
public enum GpuVendorPreference
{
    Auto,
    Nvidia,
    Amd,
    Intel,
}
