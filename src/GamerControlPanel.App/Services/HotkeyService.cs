using System.Runtime.InteropServices;
using System.Windows.Interop;
using GamerControlPanel.Core.Models;

namespace GamerControlPanel.App.Services;

/// <summary>
/// Global shortcuts via RegisterHotKey: Windows delivers WM_HOTKEY to our hidden window. This is
/// not a keyboard hook; nothing watches the keyboard. The same hidden window also tells us when
/// the display configuration changes (WM_DISPLAYCHANGE).
/// </summary>
internal sealed class HotkeyService : IDisposable
{
    private const int WM_HOTKEY = 0x0312;
    private const int WM_DISPLAYCHANGE = 0x007E;
    private const uint MOD_NOREPEAT = 0x4000;

    private readonly HwndSource _window;
    private readonly HashSet<int> _registered = [];

    public HotkeyService()
    {
        _window = new HwndSource(new HwndSourceParameters("GamerControlPanel.Hotkeys") { WindowStyle = 0, Width = 0, Height = 0 });
        _window.AddHook(WndProc);
    }

    public event EventHandler<int>? HotkeyPressed;

    public event EventHandler? DisplayChanged;

    /// <summary>Registers (or re-registers) a shortcut. False if another app already uses it.</summary>
    public bool Register(int id, Hotkey hotkey)
    {
        Unregister(id);
        if (!hotkey.IsValid)
        {
            return false;
        }

        if (!RegisterHotKey(_window.Handle, id, (uint)hotkey.Modifiers | MOD_NOREPEAT, (uint)hotkey.VirtualKey))
        {
            return false;
        }

        _registered.Add(id);
        return true;
    }

    public void Unregister(int id)
    {
        if (_registered.Remove(id))
        {
            UnregisterHotKey(_window.Handle, id);
        }
    }

    public void Dispose()
    {
        foreach (var id in _registered.ToArray())
        {
            Unregister(id);
        }

        _window.RemoveHook(WndProc);
        _window.Dispose();
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WM_HOTKEY)
        {
            HotkeyPressed?.Invoke(this, (int)wParam);
            handled = true;
        }
        else if (message == WM_DISPLAYCHANGE)
        {
            DisplayChanged?.Invoke(this, EventArgs.Empty);
        }

        return IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}
