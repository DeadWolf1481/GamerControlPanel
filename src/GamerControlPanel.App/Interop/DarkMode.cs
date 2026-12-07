using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using GamerControlPanel.Core.Diagnostics;

namespace GamerControlPanel.App.Interop;

/// <summary>Dark window title bars and dark native menus (tray menu).</summary>
internal static class DarkMode
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19; // Windows 10 before 20H1
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_CAPTION_COLOR = 35;               // Windows 11 only

    private const int ForceDark = 2;

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int SetPreferredAppModeFn(int mode);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void FlushMenuThemesFn();

    /// <summary>Dark title bar; on Windows 11 the caption also takes the window color.</summary>
    public static void ApplyToWindow(Window window, int captionColorRef)
    {
        var hwnd = new WindowInteropHelper(window).EnsureHandle();
        var enabled = 1;
        if (Win32.DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref enabled, sizeof(int)) != 0)
        {
            Win32.DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref enabled, sizeof(int));
        }

        Win32.DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref captionColorRef, sizeof(int));
    }

    /// <summary>
    /// Makes native popup menus dark. Uses uxtheme ordinals 135/136, which have no public
    /// name but are what Windows' own apps use (Windows 10 1903+). Failure is harmless.
    /// </summary>
    public static void EnableDarkMenus()
    {
        try
        {
            var uxtheme = Win32.LoadLibrary("uxtheme.dll");
            if (uxtheme == IntPtr.Zero)
            {
                return;
            }

            var setMode = Win32.GetProcAddress(uxtheme, 135);
            var flush = Win32.GetProcAddress(uxtheme, 136);
            if (setMode == IntPtr.Zero || flush == IntPtr.Zero)
            {
                return;
            }

            Marshal.GetDelegateForFunctionPointer<SetPreferredAppModeFn>(setMode)(ForceDark);
            Marshal.GetDelegateForFunctionPointer<FlushMenuThemesFn>(flush)();
        }
        catch (Exception ex)
        {
            Log.Info($"Dark menus not available: {ex.Message}");
        }
    }
}
