using System.Text.RegularExpressions;
using GamerControlPanel.Core.Models;

namespace GamerControlPanel.Core.Hardware;

/// <summary>
/// Puts a PC into one of three levels from the graphics card's model name, then lowers it when
/// memory or the processor would hold games back. A rough guide on purpose: the user can always
/// pick the level by hand on the Graphics page.
/// </summary>
public static partial class HardwareTiers
{
    private const long GB = 1024L * 1024 * 1024;

    public static TierAssessment Classify(HardwareInfo info)
    {
        var gpuTier = ClassifyGpu(info.Gpu);
        var tier = gpuTier;
        var limit = TierLimit.None;

        // Windows reports slightly less than what is installed (8 GB shows as ~7.8 GB).
        if (info.MemoryBytes > 0)
        {
            var memoryCap = info.MemoryBytes < 7 * GB ? HardwareTier.Entry
                : info.MemoryBytes < 14 * GB ? HardwareTier.Mid
                : HardwareTier.High;
            if (memoryCap < tier)
            {
                tier = memoryCap;
                limit = TierLimit.Memory;
            }
        }

        if (info.LogicalProcessors > 0)
        {
            var processorCap = info.LogicalProcessors < 4 ? HardwareTier.Entry
                : info.LogicalProcessors < 8 ? HardwareTier.Mid
                : HardwareTier.High;
            if (processorCap < tier)
            {
                tier = processorCap;
                limit = TierLimit.Processor;
            }
        }

        return new TierAssessment(tier, gpuTier, limit);
    }

    /// <summary>The graphics card's level; no card found counts as the middle level.</summary>
    public static HardwareTier ClassifyGpu(GpuInfo? gpu)
    {
        if (gpu is null)
        {
            return HardwareTier.Mid;
        }

        if (gpu.IsIntegrated)
        {
            return HardwareTier.Entry;
        }

        var name = gpu.Name;
        return Nvidia(name, gpu.VideoMemoryBytes) ?? Amd(name) ?? IntelArc(name) ?? ByMemory(gpu.VideoMemoryBytes);
    }

    /// <summary>
    /// Integrated graphics (part of the processor) share the PC's memory. DXGI does not say so
    /// directly, so this goes by the name and the small amount of own video memory.
    /// </summary>
    public static bool LooksIntegrated(string name, uint vendorId, long dedicatedBytes)
    {
        if (vendorId == GpuInfo.Intel)
        {
            return !IntelArcModel().IsMatch(name); // "Arc A770" is a card; "Arc Graphics", "Iris Xe", "UHD" are not
        }

        if (vendorId is GpuInfo.Amd or GpuInfo.AmdAlternate)
        {
            // Cards: "Radeon RX 7600", "Radeon Pro", "Radeon VII", "Vega 64". Processors: "Radeon(TM) Graphics", "Radeon 780M Graphics".
            return !Regex.IsMatch(name, @"\bRX\b|\bPro\b|Radeon\s+VII|Vega\s+(56|64)\b|Frontier", RegexOptions.IgnoreCase);
        }

        return dedicatedBytes > 0 && dedicatedBytes < 1 * GB && vendorId != GpuInfo.Nvidia;
    }

    private static HardwareTier? Nvidia(string name, long memory)
    {
        var laptop = Regex.IsMatch(name, @"Laptop|Max-Q|Mobile|\d{3,4}M\b", RegexOptions.IgnoreCase);

        if (RtxModel().Match(name) is { Success: true } rtx)
        {
            var number = int.Parse(rtx.Groups[1].Value);
            if (number % 100 == 0)
            {
                return null; // workstation cards ("RTX 4000 Ada"): judged by memory
            }

            // A laptop chip is roughly one model below its desktop namesake (laptop 4070 ≈ desktop 4060),
            // but even the smallest RTX 30/40/50 laptop chips (3050, 4050) are like a GTX 1660: mid.
            var generation = number / 100;
            var model = number % 100 - (laptop ? 10 : 0);
            return model switch
            {
                >= 70 when generation >= 30 => HardwareTier.High,
                >= 80 => HardwareTier.Mid,      // RTX 2080 / 2080 Ti
                >= 60 => HardwareTier.Mid,
                >= 50 when generation >= 30 => HardwareTier.Mid,
                >= 40 when generation >= 30 && laptop => HardwareTier.Mid,
                _ => HardwareTier.Entry,         // RTX 2050, ...
            };
        }

        if (GtxModel().Match(name) is { Success: true } gtx)
        {
            var number = int.Parse(gtx.Groups[1].Value);
            if (laptop)
            {
                return HardwareTier.Entry;
            }

            return number switch
            {
                >= 1660 and < 1700 => HardwareTier.Mid,
                >= 1600 and < 1700 => HardwareTier.Entry,   // 1630, 1650
                >= 1070 and < 1100 => HardwareTier.Mid,
                >= 1060 and < 1070 => memory >= 5 * GB ? HardwareTier.Mid : HardwareTier.Entry,
                _ => HardwareTier.Entry,                    // 1050, 9xx and older
            };
        }

        if (Regex.IsMatch(name, @"\bMX\s*\d{3}|GeForce\s+\d{3}M?\b|\bGT\s*\d{3,4}", RegexOptions.IgnoreCase))
        {
            return HardwareTier.Entry;
        }

        return null;
    }

    private static HardwareTier? Amd(string name)
    {
        if (Regex.IsMatch(name, @"Vega\s+(56|64)\b|Radeon\s+VII", RegexOptions.IgnoreCase))
        {
            return HardwareTier.Mid;
        }

        if (RxModel().Match(name) is not { Success: true } rx)
        {
            return null;
        }

        var number = int.Parse(rx.Groups[1].Value);
        var laptop = rx.Groups[2].Success; // "RX 6700M"
        if (number < 1000)
        {
            // RX 4xx / 5xx / 6xx (2016-2019): RX 580 / 590 are like a GTX 1060.
            return number is >= 580 and < 600 && !laptop ? HardwareTier.Mid : HardwareTier.Entry;
        }

        var series = number / 1000;
        if (series >= 9)
        {
            var model = number % 100 - (laptop ? 10 : 0); // RX 9070 -> 70, RX 9060 -> 60
            return model >= 70 ? HardwareTier.High : model >= 60 ? HardwareTier.Mid : HardwareTier.Entry;
        }

        var digit = number % 1000 / 100 - (laptop ? 1 : 0); // RX 6700 -> 7, RX 7600 -> 6
        return series switch
        {
            5 => digit >= 6 ? HardwareTier.Mid : HardwareTier.Entry,
            6 or 7 or 8 => digit >= 7 ? HardwareTier.High : digit == 6 ? HardwareTier.Mid : HardwareTier.Entry,
            _ => null,
        };
    }

    private static HardwareTier? IntelArc(string name)
    {
        if (IntelArcModel().Match(name) is not { Success: true } arc)
        {
            return null;
        }

        var family = char.ToUpperInvariant(arc.Groups[1].Value[0]);
        var number = int.Parse(arc.Groups[2].Value);
        return number switch
        {
            < 500 => HardwareTier.Entry,                                   // A310, A380, B3xx
            >= 700 when family >= 'C' => HardwareTier.High,
            _ => HardwareTier.Mid,                                          // A580, A750, A770, B570, B580
        };
    }

    /// <summary>Unknown model: judge by video memory.</summary>
    internal static HardwareTier ByMemory(long bytes) => bytes switch
    {
        <= 0 => HardwareTier.Mid,
        < 4 * GB => HardwareTier.Entry,
        < 10 * GB => HardwareTier.Mid,
        _ => HardwareTier.High,
    };

    [GeneratedRegex(@"RTX\s*(\d{4})", RegexOptions.IgnoreCase)]
    private static partial Regex RtxModel();

    [GeneratedRegex(@"GTX\s*(\d{3,4})", RegexOptions.IgnoreCase)]
    private static partial Regex GtxModel();

    [GeneratedRegex(@"\bRX\s*(\d{3,4})\s*(M\b)?", RegexOptions.IgnoreCase)]
    private static partial Regex RxModel();

    [GeneratedRegex(@"Arc.*?\b([A-Z])(\d{3})\b", RegexOptions.IgnoreCase)]
    private static partial Regex IntelArcModel();
}
