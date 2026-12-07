using System.Runtime.InteropServices;
using System.Text.Json;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Restore;

namespace GamerControlPanel.Core.Display;

/// <summary>Result of applying a gamma ramp to all displays.</summary>
/// <param name="Strength">1 = full effect; lower when Windows only accepted a weaker curve.</param>
public readonly record struct GammaResult(bool Success, double Strength);

/// <summary>
/// Changes the display gamma ramp (GDI SetDeviceGammaRamp). The original ramp of each display is
/// written to the restore journal before the first change, and restored when the effect is
/// turned off, on exit, or on the next start after a crash.
/// </summary>
public sealed class GammaRampService : IRestoreHandler
{
    public const string RestoreCategory = "gamma";

    private readonly RestoreJournal _journal;
    private readonly Dictionary<string, ushort[]> _originals = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ushort[]> _applied = new(StringComparer.OrdinalIgnoreCase);

    public GammaRampService(RestoreJournal journal)
    {
        _journal = journal;
    }

    public string Category => RestoreCategory;

    public bool IsActive => _applied.Count > 0;

    /// <summary>Device names ("\\.\DISPLAY1") of the displays that are part of the desktop.</summary>
    public static IReadOnlyList<string> GetDisplays()
    {
        var result = new List<string>();
        var device = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        for (uint i = 0; EnumDisplayDevices(null, i, ref device, 0); i++)
        {
            if ((device.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0)
            {
                result.Add(device.DeviceName);
            }

            device.cb = Marshal.SizeOf<DISPLAY_DEVICE>();
        }

        return result;
    }

    public static bool TryRead(string device, out ushort[] ramp)
    {
        ramp = new ushort[DisplayMath.RampSize * 3];
        var dc = CreateDC(device, null, null, IntPtr.Zero);
        if (dc == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            return GetDeviceGammaRamp(dc, ramp);
        }
        finally
        {
            DeleteDC(dc);
        }
    }

    public static bool TryWrite(string device, ushort[] ramp)
    {
        var dc = CreateDC(device, null, null, IntPtr.Zero);
        if (dc == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            return SetDeviceGammaRamp(dc, ramp);
        }
        finally
        {
            DeleteDC(dc);
        }
    }

    /// <summary>
    /// Applies the settings to every display. Windows refuses ramps that differ "too much" from
    /// a straight line; in that case the strongest accepted version is used and reported.
    /// </summary>
    public GammaResult Apply(DisplaySettings settings)
    {
        var displays = GetDisplays();
        if (displays.Count == 0)
        {
            return new GammaResult(false, 0);
        }

        var success = true;
        var weakest = 1.0;
        foreach (var device in displays)
        {
            var original = GetOriginal(device);
            if (original is null)
            {
                success = false;
                continue;
            }

            var strength = WriteStrongestAccepted(device, settings, original);
            if (strength <= 0)
            {
                success = false;
            }

            weakest = Math.Min(weakest, Math.Max(strength, 0));
        }

        return new GammaResult(success, weakest);
    }

    /// <summary>Puts every changed display back to its original ramp.</summary>
    public void RestoreAll()
    {
        foreach (var (device, original) in _originals)
        {
            if (TryWrite(device, original) || !GetDisplays().Contains(device, StringComparer.OrdinalIgnoreCase))
            {
                _journal.Complete(KeyFor(device));
            }
            else
            {
                Log.Warn($"Could not restore the gamma ramp of {device}; it stays in the restore journal.");
            }
        }

        _originals.Clear();
        _applied.Clear();
    }

    /// <summary>
    /// Re-applies our ramp if something replaced it (some games and drivers reset the ramp when
    /// switching display mode). One read per display; called rarely.
    /// </summary>
    public void Reassert()
    {
        foreach (var (device, ramp) in _applied)
        {
            if (TryRead(device, out var current) && !current.AsSpan().SequenceEqual(ramp))
            {
                TryWrite(device, ramp);
            }
        }
    }

    /// <summary>Restore journal handler: used on start-up after a crash.</summary>
    public void Restore(RestoreEntry entry)
    {
        var payload = JsonSerializer.Deserialize<RampPayload>(entry.Payload)
            ?? throw new InvalidDataException("Empty gamma payload.");
        if (!GetDisplays().Contains(payload.Device, StringComparer.OrdinalIgnoreCase))
        {
            Log.Info($"Display {payload.Device} is gone; nothing to restore.");
            return;
        }

        if (!TryWrite(payload.Device, Decode(payload.Ramp)))
        {
            throw new InvalidOperationException($"SetDeviceGammaRamp failed for {payload.Device}.");
        }
    }

    internal static string Encode(ushort[] ramp) => Convert.ToBase64String(MemoryMarshal.AsBytes(ramp.AsSpan()));

    internal static ushort[] Decode(string base64)
    {
        var bytes = Convert.FromBase64String(base64);
        var ramp = MemoryMarshal.Cast<byte, ushort>(bytes).ToArray();
        return ramp.Length == DisplayMath.RampSize * 3 ? ramp : throw new InvalidDataException("Bad gamma ramp length.");
    }

    internal static string KeyFor(string device) => "gamma:" + device;

    private ushort[]? GetOriginal(string device)
    {
        if (_originals.TryGetValue(device, out var known))
        {
            return known;
        }

        // A journal entry can survive from a session whose restore failed: that value is the
        // true original, the current ramp may still be ours.
        var key = KeyFor(device);
        var pending = _journal.Entries.FirstOrDefault(e => e.Key == key);
        ushort[] original;
        if (pending is not null)
        {
            original = Decode(JsonSerializer.Deserialize<RampPayload>(pending.Payload)!.Ramp);
        }
        else
        {
            if (!TryRead(device, out original))
            {
                Log.Warn($"Could not read the gamma ramp of {device}.");
                return null;
            }

            try
            {
                _journal.Record(new RestoreEntry
                {
                    Key = key,
                    Category = RestoreCategory,
                    Payload = JsonSerializer.Serialize(new RampPayload(device, Encode(original))),
                    Description = $"Gamma ramp of {device}",
                });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Error("Could not write the restore journal; the gamma ramp is left unchanged.", ex);
                return null;
            }
        }

        _originals[device] = original;
        return original;
    }

    private double WriteStrongestAccepted(string device, DisplaySettings settings, ushort[] original)
    {
        var full = DisplayMath.BuildRamp(settings, original);
        if (TryWrite(device, full))
        {
            _applied[device] = full;
            return 1;
        }

        // Binary search for the strongest version Windows accepts.
        double low = 0, high = 1;
        ushort[]? best = null;
        for (var i = 0; i < 6; i++)
        {
            var mid = (low + high) / 2;
            var ramp = DisplayMath.BuildRamp(settings, original, mid);
            if (TryWrite(device, ramp))
            {
                low = mid;
                best = ramp;
            }
            else
            {
                high = mid;
            }
        }

        if (best is null)
        {
            Log.Warn($"Windows refused every gamma ramp for {device} (HDR may be on).");
            return 0;
        }

        TryWrite(device, best);
        _applied[device] = best;
        return low;
    }

    private sealed record RampPayload(string Device, string Ramp);

    private const int DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x1;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplayDevicesW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayDevices(string? device, uint index, ref DISPLAY_DEVICE displayDevice, uint flags);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateDCW")]
    private static extern IntPtr CreateDC(string driver, string? device, string? output, IntPtr initData);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDeviceGammaRamp(IntPtr dc, [Out] ushort[] ramp);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetDeviceGammaRamp(IntPtr dc, [In] ushort[] ramp);
}
