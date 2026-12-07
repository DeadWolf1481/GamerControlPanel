using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Models;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;

namespace GamerControlPanel.Core.Sensors;

public readonly record struct HardwareReading(float? GpuTemperature, float? GpuLoad, float? CpuTemperature, string? GpuName);

/// <summary>
/// GPU temperature/usage and (optional) CPU temperature through LibreHardwareMonitor.
/// <list type="bullet">
/// <item>Only the needed hardware groups are opened (no motherboard, disks, network, memory
/// modules): polling those can cause stutter on some systems.</item>
/// <item>GPU data comes from the vendor's own user-mode API (NVIDIA NVAPI, AMD ADL): no driver
/// of ours, no administrator rights.</item>
/// <item>CPU temperature needs the PawnIO driver (installed separately) and administrator
/// rights, so it is off unless the user turns it on.</item>
/// </list>
/// Not thread-safe: call from one thread at a time.
/// </summary>
public sealed class HardwareSensors : IDisposable
{
    private Computer? _computer;
    private IHardware? _gpu;
    private IHardware? _cpu;

    public bool IsOpen => _computer is not null;

    /// <summary>True when the PawnIO driver (needed for CPU temperature) is installed.</summary>
    public static bool IsPawnIoInstalled
    {
        get
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO");
            return key is not null;
        }
    }

    public void Open(GpuVendorPreference vendor, bool cpuTemperature)
    {
        Close();
        try
        {
            var computer = new Computer { IsGpuEnabled = true, IsCpuEnabled = cpuTemperature };
            computer.Open();
            _computer = computer;

            var gpus = computer.Hardware.Where(h => h.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel).ToList();
            var index = PickGpu(gpus.Select(g => g.HardwareType).ToList(), vendor);
            _gpu = index >= 0 ? gpus[index] : null;
            _cpu = cpuTemperature ? computer.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu) : null;
            Log.Info($"Sensors opened: GPU {_gpu?.Name ?? "none"}, CPU temperature {(cpuTemperature ? _cpu?.Name ?? "unavailable" : "off")}.");
        }
        catch (Exception ex)
        {
            Log.Warn("Could not open hardware sensors.", ex);
            Close();
        }
    }

    public HardwareReading Read()
    {
        float? gpuTemp = null, gpuLoad = null, cpuTemp = null;
        try
        {
            if (_gpu is not null)
            {
                _gpu.Update();
                gpuTemp = Pick(_gpu, SensorType.Temperature, "GPU Core", "GPU Hot Spot");
                gpuLoad = Pick(_gpu, SensorType.Load, "GPU Core", "D3D 3D");
            }

            if (_cpu is not null)
            {
                _cpu.Update();
                cpuTemp = Pick(_cpu, SensorType.Temperature, "CPU Package", "Core (Tctl/Tdie)", "Core (Tctl)", "Core Max", "Core Average");
            }
        }
        catch (Exception ex)
        {
            Log.Warn("Reading hardware sensors failed.", ex);
        }

        return new HardwareReading(gpuTemp, gpuLoad, cpuTemp, _gpu?.Name);
    }

    public void Close()
    {
        try
        {
            _computer?.Close();
        }
        catch (Exception ex)
        {
            Log.Warn("Closing hardware sensors failed.", ex);
        }

        _computer = null;
        _gpu = null;
        _cpu = null;
    }

    public void Dispose() => Close();

    /// <summary>
    /// Index of the GPU to read: the requested vendor if present; for Auto, a dedicated card
    /// (NVIDIA, then AMD) before integrated Intel graphics. -1 when there is none.
    /// </summary>
    internal static int PickGpu(IReadOnlyList<HardwareType> gpus, GpuVendorPreference vendor)
    {
        HardwareType[] order = vendor switch
        {
            GpuVendorPreference.Nvidia => [HardwareType.GpuNvidia],
            GpuVendorPreference.Amd => [HardwareType.GpuAmd],
            GpuVendorPreference.Intel => [HardwareType.GpuIntel],
            _ => [HardwareType.GpuNvidia, HardwareType.GpuAmd, HardwareType.GpuIntel],
        };

        foreach (var type in order)
        {
            for (var i = 0; i < gpus.Count; i++)
            {
                if (gpus[i] == type)
                {
                    return i;
                }
            }
        }

        // A chosen vendor that is not installed: fall back to whatever exists.
        return gpus.Count > 0 && vendor != GpuVendorPreference.Auto ? PickGpu(gpus, GpuVendorPreference.Auto) : -1;
    }

    private static float? Pick(IHardware hardware, SensorType type, params string[] preferredNames)
    {
        var sensors = hardware.Sensors.Where(s => s.SensorType == type && s.Value is not null).ToList();
        foreach (var name in preferredNames)
        {
            var match = sensors.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return match.Value;
            }
        }

        return sensors.FirstOrDefault()?.Value;
    }
}
