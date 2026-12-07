using GamerControlPanel.Core.Models;

namespace GamerControlPanel.Core.Hardware;

/// <summary>A graphics card as Windows reports it (DXGI).</summary>
public sealed record GpuInfo(string Name, uint VendorId, long VideoMemoryBytes, bool IsIntegrated)
{
    public const uint Nvidia = 0x10DE;
    public const uint Amd = 0x1002;
    public const uint AmdAlternate = 0x1022;
    public const uint Intel = 0x8086;
    public const uint Microsoft = 0x1414;
}

/// <summary>What this PC has, read once when the Graphics page is first opened.</summary>
public sealed record HardwareInfo
{
    /// <summary>The card games use (the user's choice in Settings, else the one with most memory).</summary>
    public GpuInfo? Gpu { get; init; }

    public IReadOnlyList<GpuInfo> Gpus { get; init; } = [];

    public string? CpuName { get; init; }

    public int LogicalProcessors { get; init; }

    /// <summary>Installed memory (RAM) in bytes; 0 if unknown.</summary>
    public long MemoryBytes { get; init; }

    public int ScreenWidth { get; init; }

    public int ScreenHeight { get; init; }

    /// <summary>Refresh rate of the main screen in Hz; 0 if unknown.</summary>
    public int RefreshRate { get; init; }
}

/// <summary>What keeps the PC below the graphics card's level.</summary>
public enum TierLimit
{
    None,
    Memory,
    Processor,
}

/// <summary>The PC's level, the card's own level, and what (if anything) lowered it.</summary>
public sealed record TierAssessment(HardwareTier Tier, HardwareTier GpuTier, TierLimit Limit);
