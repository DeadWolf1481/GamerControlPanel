using System.Runtime.InteropServices;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Models;
using Microsoft.Win32;

namespace GamerControlPanel.Core.Hardware;

/// <summary>
/// Reads the graphics card, processor, memory and screen. Only standard Windows queries
/// (DXGI adapter list, registry, display settings): no driver, no admin rights, nothing touches
/// a game. Takes a few milliseconds; done once, off the UI thread, when the Graphics page opens.
/// </summary>
public static class HardwareInspector
{
    public static HardwareInfo Read(GpuVendorPreference vendor)
    {
        var gpus = ReadGpus();
        var (width, height, refresh) = ReadScreen();
        return new HardwareInfo
        {
            Gpus = gpus,
            Gpu = PickGpu(gpus, vendor),
            CpuName = ReadCpuName(),
            LogicalProcessors = Environment.ProcessorCount,
            MemoryBytes = ReadMemory(),
            ScreenWidth = width,
            ScreenHeight = height,
            RefreshRate = refresh,
        };
    }

    /// <summary>The user's chosen brand if present, else the card with the most own memory.</summary>
    internal static GpuInfo? PickGpu(IReadOnlyList<GpuInfo> gpus, GpuVendorPreference vendor)
    {
        if (gpus.Count == 0)
        {
            return null;
        }

        IEnumerable<GpuInfo> candidates = gpus;
        var wanted = vendor switch
        {
            GpuVendorPreference.Nvidia => gpus.Where(g => g.VendorId == GpuInfo.Nvidia),
            GpuVendorPreference.Amd => gpus.Where(g => g.VendorId is GpuInfo.Amd or GpuInfo.AmdAlternate),
            GpuVendorPreference.Intel => gpus.Where(g => g.VendorId == GpuInfo.Intel),
            _ => [],
        };
        if (wanted.Any())
        {
            candidates = wanted;
        }

        return candidates
            .OrderBy(g => g.IsIntegrated)
            .ThenByDescending(g => g.VideoMemoryBytes)
            .First();
    }

    private static IReadOnlyList<GpuInfo> ReadGpus()
    {
        var result = new List<GpuInfo>();
        IntPtr factoryPointer = IntPtr.Zero;
        IDXGIFactory1? factory = null;
        try
        {
            var iid = typeof(IDXGIFactory1).GUID;
            if (CreateDXGIFactory1(ref iid, out factoryPointer) < 0 || factoryPointer == IntPtr.Zero)
            {
                return result;
            }

            factory = (IDXGIFactory1)Marshal.GetObjectForIUnknown(factoryPointer);
            for (uint index = 0; index < 16; index++)
            {
                if (factory.EnumAdapters1(index, out var adapter) < 0 || adapter is null)
                {
                    break; // DXGI_ERROR_NOT_FOUND: no more adapters
                }

                try
                {
                    if (adapter.GetDesc1(out var desc) < 0)
                    {
                        continue;
                    }

                    // Skip "Microsoft Basic Render Driver" and other software adapters.
                    if ((desc.Flags & DXGI_ADAPTER_FLAG_SOFTWARE) != 0 || desc.VendorId == GpuInfo.Microsoft)
                    {
                        continue;
                    }

                    var name = (desc.Description ?? "").Trim();
                    var memory = (long)desc.DedicatedVideoMemory;
                    if (name.Length > 0 && !result.Exists(g => g.Name == name && g.VideoMemoryBytes == memory))
                    {
                        result.Add(new GpuInfo(name, desc.VendorId, memory, HardwareTiers.LooksIntegrated(name, desc.VendorId, memory)));
                    }
                }
                finally
                {
                    Marshal.ReleaseComObject(adapter);
                }
            }
        }
        catch (Exception ex) when (ex is COMException or DllNotFoundException or EntryPointNotFoundException or InvalidCastException)
        {
            Log.Warn("Could not read the graphics cards.", ex);
        }
        finally
        {
            if (factory is not null)
            {
                Marshal.ReleaseComObject(factory);
            }

            if (factoryPointer != IntPtr.Zero)
            {
                Marshal.Release(factoryPointer);
            }
        }

        return result;
    }

    private static string? ReadCpuName()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            var name = (key?.GetValue("ProcessorNameString") as string)?.Trim();
            return string.IsNullOrEmpty(name) ? null : string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static long ReadMemory()
    {
        // Installed memory ("16 GB"); Windows' usable total is a bit lower.
        if (GetPhysicallyInstalledSystemMemory(out var kilobytes) && kilobytes > 0)
        {
            return (long)kilobytes * 1024;
        }

        var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        return GlobalMemoryStatusEx(ref status) ? (long)status.ullTotalPhys : 0;
    }

    private static (int Width, int Height, int Refresh) ReadScreen()
    {
        var mode = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
        if (!EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref mode))
        {
            return (0, 0, 0);
        }

        // 0 and 1 mean "the hardware default"; not a real rate.
        var refresh = mode.dmDisplayFrequency > 1 ? mode.dmDisplayFrequency : 0;
        return (mode.dmPelsWidth, mode.dmPelsHeight, refresh);
    }

    private const uint DXGI_ADAPTER_FLAG_SOFTWARE = 2;
    private const int ENUM_CURRENT_SETTINGS = -1;

    [DllImport("dxgi.dll")]
    private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr factory);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPhysicallyInstalledSystemMemory(out ulong totalMemoryInKilobytes);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplaySettings(string? deviceName, int modeNumber, ref DEVMODE mode);

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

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

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DXGI_ADAPTER_DESC1
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
        public uint VendorId;
        public uint DeviceId;
        public uint SubSysId;
        public uint Revision;
        public nuint DedicatedVideoMemory;
        public nuint DedicatedSystemMemory;
        public nuint SharedSystemMemory;
        public uint AdapterLuidLow;
        public int AdapterLuidHigh;
        public uint Flags;
    }

    // COM interfaces list every method in vtable order; only the last ones are called.
    [ComImport]
    [Guid("770aae78-f26f-4dba-a829-253c83d1b387")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDXGIFactory1
    {
        // IDXGIObject
        void SetPrivateData();
        void SetPrivateDataInterface();
        void GetPrivateData();
        void GetParent();

        // IDXGIFactory
        void EnumAdapters();
        void MakeWindowAssociation();
        void GetWindowAssociation();
        void CreateSwapChain();
        void CreateSoftwareAdapter();

        // IDXGIFactory1
        [PreserveSig]
        int EnumAdapters1(uint index, out IDXGIAdapter1? adapter);
    }

    [ComImport]
    [Guid("29038f61-3839-4626-91fd-086879011a05")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDXGIAdapter1
    {
        // IDXGIObject
        void SetPrivateData();
        void SetPrivateDataInterface();
        void GetPrivateData();
        void GetParent();

        // IDXGIAdapter
        void EnumOutputs();
        void GetDesc();
        void CheckInterfaceSupport();

        // IDXGIAdapter1
        [PreserveSig]
        int GetDesc1(out DXGI_ADAPTER_DESC1 desc);
    }
}
