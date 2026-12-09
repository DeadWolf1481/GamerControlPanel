using System.Runtime.InteropServices;
using System.Text.Json;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Restore;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.Core.Display;

/// <summary>One display mode as Windows reports it.</summary>
public readonly record struct DisplayMode(int Width, int Height, int Frequency, int BitsPerPixel)
{
    public bool SameSize(DisplayMode other) => Width == other.Width && Height == other.Height;

    public override string ToString() => $"{Width}×{Height} {Frequency} Hz";
}

/// <summary>How a mode with another shape than the screen fills it.</summary>
public enum ModeScaling
{
    /// <summary>The picture is stretched to fill the screen (the "4:3 stretched" look).</summary>
    Stretch,

    /// <summary>The graphics card's own setting, usually black bars that keep the shape.</summary>
    GpuDefault,
}

public enum ModeChangeResult
{
    Applied,

    /// <summary>The mode is on, but the graphics card did not take the stretch request (black bars).</summary>
    AppliedWithoutStretch,

    /// <summary>The graphics card or monitor refused the mode; nothing changed.</summary>
    NotSupported,

    /// <summary>Windows wants a restart for this mode; nothing changed.</summary>
    NeedsRestart,

    Failed,
}

/// <summary>A resolution the user can pick, with the best refresh rate Windows lists for it.</summary>
public sealed record ModeChoice(DisplayMode Mode, string AspectRatio)
{
    public string SizeText => $"{Mode.Width}×{Mode.Height}";
}

/// <summary>The Windows display-mode calls. Faked in tests and in the smoke test.</summary>
public interface IDisplayModeApi
{
    /// <summary>Device name of the main screen (e.g. \\.\DISPLAY1), or null.</summary>
    string? PrimaryDevice();

    /// <summary>The mode in use and its scaling flag (DMDFO_*), or null.</summary>
    (DisplayMode Mode, int FixedOutput)? Current(string device);

    /// <summary>Modes the monitor accepts (what Windows' display settings would list).</summary>
    IReadOnlyList<DisplayMode> Modes(string device);

    /// <summary>Asks whether the mode would work, without changing anything. Returns DISP_CHANGE_*.</summary>
    int Test(string device, DisplayMode mode, int fixedOutput);

    /// <summary>Switches temporarily (not saved in Windows' settings). Returns DISP_CHANGE_*.</summary>
    int SetTemporary(string device, DisplayMode mode, int fixedOutput);

    /// <summary>Back to the mode saved in Windows' settings. Returns DISP_CHANGE_*.</summary>
    int ResetToSaved(string device);
}

/// <summary>
/// Switches the main screen to another resolution for a game (e.g. 4:3 stretched) and back.
/// This is the same as picking a resolution in Windows' display settings or the graphics card's
/// control panel: no game process or file is touched. The change is temporary (CDS_FULLSCREEN:
/// never written to Windows' settings, gone after a restart or sign-out), and the original mode
/// is journaled first, so a crash is undone at the next start.
/// </summary>
public sealed class DisplayModeService : IRestoreHandler
{
    public const string RestoreCategory = "display-mode";
    private const string Key = "display-mode";

    public const int DispChangeSuccessful = 0;
    public const int DispChangeRestart = 1;
    public const int DmdfoDefault = 0;
    public const int DmdfoStretch = 1;

    /// <summary>Smaller modes are useless for games and do not fit Windows' own dialogs.</summary>
    public const int MinWidth = 800, MinHeight = 600;

    private static readonly (string Name, double Ratio)[] KnownRatios =
    [
        ("16:9", 16.0 / 9), ("16:10", 16.0 / 10), ("4:3", 4.0 / 3), ("5:4", 5.0 / 4),
        ("21:9", 21.0 / 9), ("21:9", 64.0 / 27), ("21:9", 43.0 / 18), ("32:9", 32.0 / 9), ("3:2", 3.0 / 2),
    ];

    private readonly RestoreJournal _journal;
    private readonly IDisplayModeApi _api;
    private ModePayload? _original;

    public DisplayModeService(RestoreJournal journal, IDisplayModeApi? api = null)
    {
        _journal = journal;
        _api = api ?? new WindowsDisplayModeApi();
    }

    public string Category => RestoreCategory;

    /// <summary>True while a mode set by this app is on screen.</summary>
    public bool IsChanged => _original is not null;

    /// <summary>The mode the screen had before the change (while <see cref="IsChanged"/>).</summary>
    public DisplayMode? OriginalMode => _original?.Mode;

    public DisplayMode? CurrentMode => _api.PrimaryDevice() is { } device ? _api.Current(device)?.Mode : null;

    /// <summary>Resolutions to offer: one entry per size, best refresh rate, biggest first.</summary>
    public IReadOnlyList<ModeChoice> Choices()
    {
        if (_api.PrimaryDevice() is not { } device)
        {
            return [];
        }

        var bpp = (_original?.Mode ?? _api.Current(device)?.Mode)?.BitsPerPixel ?? 32;
        return _api.Modes(device)
            .Where(m => m.Width >= MinWidth && m.Height >= MinHeight && m.Width >= m.Height && m.BitsPerPixel == bpp)
            .GroupBy(m => (m.Width, m.Height))
            .Select(g => g.MaxBy(m => m.Frequency))
            .OrderByDescending(m => m.Width).ThenByDescending(m => m.Height)
            .Select(m => new ModeChoice(m, AspectRatio(m.Width, m.Height)))
            .ToList();
    }

    /// <summary>"16:9", "4:3"... (1366×768 counts as 16:9, 1728×1080 as 16:10).</summary>
    public static string AspectRatio(int width, int height)
    {
        var ratio = (double)width / height;
        foreach (var (name, known) in KnownRatios)
        {
            if (Math.Abs(ratio - known) / known < 0.012)
            {
                return name;
            }
        }

        var gcd = Gcd(width, height);
        return $"{width / gcd}:{height / gcd}";
    }

    /// <summary>Switches the main screen to <paramref name="mode"/>. The original mode is kept for <see cref="Revert"/>.</summary>
    public ModeChangeResult Apply(DisplayMode mode, ModeScaling scaling)
    {
        if (_api.PrimaryDevice() is not { } device || _api.Current(device) is not { } current)
        {
            return ModeChangeResult.Failed;
        }

        var fixedOutput = scaling == ModeScaling.Stretch ? DmdfoStretch : DmdfoDefault;
        var test = _api.Test(device, mode, fixedOutput);
        if (test == DispChangeRestart)
        {
            return ModeChangeResult.NeedsRestart;
        }

        if (test != DispChangeSuccessful)
        {
            Log.Warn($"Display mode {mode} refused by the driver (test: {test}).");
            return ModeChangeResult.NotSupported;
        }

        var firstChange = _original is null;
        if (firstChange)
        {
            var payload = new ModePayload { Device = device, Mode = current.Mode, FixedOutput = current.FixedOutput };
            if (!_journal.Record(Entry(payload)))
            {
                return ModeChangeResult.Failed; // never change what we could not undo after a crash
            }

            _original = payload;
        }

        var result = _api.SetTemporary(device, mode, fixedOutput);
        if (result != DispChangeSuccessful)
        {
            Log.Warn($"Could not switch the display to {mode} (result {result}).");
            if (firstChange)
            {
                Revert();
            }

            return result == DispChangeRestart ? ModeChangeResult.NeedsRestart : ModeChangeResult.Failed;
        }

        Log.Info($"Display switched to {mode} ({scaling}), was {_original!.Mode}.");
        var after = _api.Current(device);
        if (after is not { } now || !now.Mode.SameSize(mode))
        {
            return ModeChangeResult.Failed;
        }

        var needsStretch = scaling == ModeScaling.Stretch && AspectRatio(mode.Width, mode.Height) != AspectRatio(_original.Mode.Width, _original.Mode.Height);
        return needsStretch && now.FixedOutput != DmdfoStretch ? ModeChangeResult.AppliedWithoutStretch : ModeChangeResult.Applied;
    }

    /// <summary>Puts the original mode back. True if the screen is (again) as it was.</summary>
    public bool Revert()
    {
        if (_original is not { } original)
        {
            return true;
        }

        var ok = PutBack(original);
        if (ok)
        {
            _journal.Complete(Key);
            _original = null;
            Log.Info($"Display mode restored to {original.Mode}.");
        }

        return ok;
    }

    /// <summary>Restore handler (crash recovery at the next start).</summary>
    public void Restore(RestoreEntry entry)
    {
        var payload = JsonSerializer.Deserialize<ModePayload>(entry.Payload, JsonFile.Options) ?? throw new InvalidDataException("Empty display mode payload.");
        if (!PutBack(payload))
        {
            throw new IOException($"Could not put the display mode back to {payload.Mode}.");
        }
    }

    private bool PutBack(ModePayload original)
    {
        // Usually Windows already undid a temporary change (restart, sign-out): nothing to do.
        if (_api.Current(original.Device) is { } now && now.Mode == original.Mode && now.FixedOutput == original.FixedOutput)
        {
            return true;
        }

        // The mode saved in Windows' settings is the user's desktop. If that is not what we
        // found (it was itself a temporary mode), set the recorded one directly.
        if (_api.ResetToSaved(original.Device) == DispChangeSuccessful
            && _api.Current(original.Device) is { } reset && reset.Mode.SameSize(original.Mode))
        {
            return true;
        }

        return _api.SetTemporary(original.Device, original.Mode, original.FixedOutput) == DispChangeSuccessful;
    }

    private static RestoreEntry Entry(ModePayload payload) => new()
    {
        Key = Key,
        Category = RestoreCategory,
        Payload = JsonSerializer.Serialize(payload, JsonFile.Options),
        Description = "Display resolution",
    };

    private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);

    private sealed class ModePayload
    {
        public string Device { get; set; } = "";

        public DisplayMode Mode { get; set; }

        public int FixedOutput { get; set; }
    }
}

/// <summary>ChangeDisplaySettingsEx / EnumDisplaySettings on the main screen. Needs no administrator rights.</summary>
public sealed class WindowsDisplayModeApi : IDisplayModeApi
{
    private const int ENUM_CURRENT_SETTINGS = -1;
    private const int DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x1;
    private const int DISPLAY_DEVICE_PRIMARY_DEVICE = 0x4;
    private const int DM_DISPLAYFLAGS_INTERLACED = 0x2;
    private const int DM_BITSPERPEL = 0x40000;
    private const int DM_PELSWIDTH = 0x80000;
    private const int DM_PELSHEIGHT = 0x100000;
    private const int DM_DISPLAYFREQUENCY = 0x400000;
    private const int DM_DISPLAYFIXEDOUTPUT = 0x20000000;
    private const uint CDS_TEST = 0x2;
    private const uint CDS_FULLSCREEN = 0x4;

    public string? PrimaryDevice()
    {
        for (uint i = 0; i < 16; i++)
        {
            var device = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
            if (!EnumDisplayDevices(null, i, ref device, 0))
            {
                break;
            }

            if ((device.StateFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0 && (device.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0)
            {
                return device.DeviceName;
            }
        }

        return null;
    }

    public (DisplayMode Mode, int FixedOutput)? Current(string device)
    {
        var mode = NewDevMode();
        return EnumDisplaySettings(device, ENUM_CURRENT_SETTINGS, ref mode) ? (ToMode(mode), mode.dmDisplayFixedOutput) : null;
    }

    public IReadOnlyList<DisplayMode> Modes(string device)
    {
        var result = new List<DisplayMode>();
        for (var i = 0; i < 2000; i++)
        {
            var mode = NewDevMode();
            if (!EnumDisplaySettings(device, i, ref mode))
            {
                break;
            }

            if ((mode.dmDisplayFlags & DM_DISPLAYFLAGS_INTERLACED) == 0 && mode.dmDisplayOrientation == 0)
            {
                result.Add(ToMode(mode));
            }
        }

        return result;
    }

    public int Test(string device, DisplayMode mode, int fixedOutput)
    {
        var devMode = ToDevMode(mode, fixedOutput);
        return ChangeDisplaySettingsEx(device, ref devMode, IntPtr.Zero, CDS_TEST | CDS_FULLSCREEN, IntPtr.Zero);
    }

    public int SetTemporary(string device, DisplayMode mode, int fixedOutput)
    {
        var devMode = ToDevMode(mode, fixedOutput);
        return ChangeDisplaySettingsEx(device, ref devMode, IntPtr.Zero, CDS_FULLSCREEN, IntPtr.Zero);
    }

    public int ResetToSaved(string device) => ChangeDisplaySettingsEx(device, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);

    private static DEVMODE NewDevMode() => new() { dmSize = (short)Marshal.SizeOf<DEVMODE>(), dmDeviceName = "", dmFormName = "" };

    private static DisplayMode ToMode(DEVMODE mode) => new(mode.dmPelsWidth, mode.dmPelsHeight, mode.dmDisplayFrequency, mode.dmBitsPerPel);

    private static DEVMODE ToDevMode(DisplayMode mode, int fixedOutput)
    {
        var devMode = NewDevMode();
        devMode.dmPelsWidth = mode.Width;
        devMode.dmPelsHeight = mode.Height;
        devMode.dmBitsPerPel = mode.BitsPerPixel;
        devMode.dmDisplayFrequency = mode.Frequency;
        devMode.dmDisplayFixedOutput = fixedOutput;
        devMode.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_BITSPERPEL | DM_DISPLAYFREQUENCY | DM_DISPLAYFIXEDOUTPUT;
        return devMode;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplayDevicesW")]
    private static extern bool EnumDisplayDevices(string? device, uint deviceNumber, ref DISPLAY_DEVICE displayDevice, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplaySettingsW")]
    private static extern bool EnumDisplaySettings(string device, int modeNumber, ref DEVMODE mode);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "ChangeDisplaySettingsExW")]
    private static extern int ChangeDisplaySettingsEx(string device, ref DEVMODE mode, IntPtr window, uint flags, IntPtr parameter);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "ChangeDisplaySettingsExW")]
    private static extern int ChangeDisplaySettingsEx(string device, IntPtr mode, IntPtr window, uint flags, IntPtr parameter);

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

    // The display-device layout of DEVMODEW (the union holds position, orientation, fixed output).
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
        public int dmICMMethod;
        public int dmICMIntent;
        public int dmMediaType;
        public int dmDitherType;
        public int dmReserved1;
        public int dmReserved2;
        public int dmPanningWidth;
        public int dmPanningHeight;
    }
}
