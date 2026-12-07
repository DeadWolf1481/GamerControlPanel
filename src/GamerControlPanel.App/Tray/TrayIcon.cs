using System.Runtime.InteropServices;
using System.Windows.Interop;
using GamerControlPanel.App.Interop;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Localization;
using static GamerControlPanel.App.Interop.Win32;

namespace GamerControlPanel.App.Tray;

/// <summary>
/// Notification-area icon built directly on Shell_NotifyIcon. This avoids loading Windows
/// Forms only for a tray icon, which keeps the app's memory use lower.
/// Left click opens the window; right click shows Open / Best Mode / Exit.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private const int CallbackMessage = WM_APP + 0x10;
    private const uint IconId = 1;
    private const uint MenuOpen = 1;
    private const uint MenuExit = 2;
    private const uint MenuBestMode = 3;

    private readonly HwndSource _window;
    private readonly int _taskbarCreatedMessage;
    private readonly IntPtr _icon;
    private string _tooltip;
    private bool _disposed;

    public TrayIcon(string tooltip)
    {
        _tooltip = tooltip;

        // Hidden window that receives the icon's mouse messages.
        _window = new HwndSource(new HwndSourceParameters("GamerControlPanel.Tray") { WindowStyle = 0, Width = 0, Height = 0 });
        _window.AddHook(WndProc);
        _taskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");
        _icon = LoadAppIcon();

        DarkMode.EnableDarkMenus();
        Add();
    }

    public event EventHandler? OpenRequested;

    public event EventHandler? ExitRequested;

    public event EventHandler? BestModeToggleRequested;

    /// <summary>Best Mode state for the menu: (is on, can be switched now).</summary>
    public Func<(bool Active, bool Enabled)>? BestModeState { get; set; }

    public void SetTooltip(string tooltip)
    {
        _tooltip = tooltip;
        var data = CreateData(NIF_TIP | NIF_SHOWTIP);
        Shell_NotifyIcon(NIM_MODIFY, ref data);
    }

    public void ShowBalloon(string title, string text)
    {
        var data = CreateData(NIF_INFO);
        data.szInfoTitle = Truncate(title, 63);
        data.szInfo = Truncate(text, 255);
        data.dwInfoFlags = NIIF_INFO | NIIF_RESPECT_QUIET_TIME;
        Shell_NotifyIcon(NIM_MODIFY, ref data);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        var data = CreateData(0);
        Shell_NotifyIcon(NIM_DELETE, ref data);
        if (_icon != IntPtr.Zero)
        {
            DestroyIcon(_icon);
        }

        _window.RemoveHook(WndProc);
        _window.Dispose();
    }

    private static IntPtr LoadAppIcon()
    {
        // Ask for the exact small-icon size of the current DPI, so the icon is not blurry.
        var size = (uint)GetSystemMetrics(SM_CXSMICON);
        var exe = Environment.ProcessPath;
        if (exe is not null && SHDefExtractIcon(exe, 0, 0, IntPtr.Zero, out var icon, (size << 16) | size) == 0 && icon != IntPtr.Zero)
        {
            return icon;
        }

        Log.Warn("Could not load the application icon for the tray; using the default icon.");
        return LoadIcon(IntPtr.Zero, 32512); // IDI_APPLICATION
    }

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max];

    private void Add()
    {
        var data = CreateData(NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP);
        if (!Shell_NotifyIcon(NIM_ADD, ref data))
        {
            Log.Warn($"Could not add the tray icon (error {Marshal.GetLastPInvokeError()}).");
            return;
        }

        data.uTimeoutOrVersion = NOTIFYICON_VERSION_4;
        Shell_NotifyIcon(NIM_SETVERSION, ref data);
    }

    private NOTIFYICONDATAW CreateData(uint flags) => new()
    {
        cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
        hWnd = _window.Handle,
        uID = IconId,
        uFlags = flags,
        uCallbackMessage = CallbackMessage,
        hIcon = _icon,
        szTip = Truncate(_tooltip, 127),
        szInfo = "",
        szInfoTitle = "",
    };

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == CallbackMessage)
        {
            // NOTIFYICON_VERSION_4: the event is in the low word of lParam.
            switch ((int)((long)lParam & 0xFFFF))
            {
                case NIN_SELECT:
                case NIN_KEYSELECT:
                case WM_LBUTTONDBLCLK:
                    OpenRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case WM_CONTEXTMENU:
                    ShowMenu();
                    break;
            }

            handled = true;
        }
        else if (message == _taskbarCreatedMessage)
        {
            // Explorer restarted: the icon has to be added again.
            Add();
        }

        return IntPtr.Zero;
    }

    private void ShowMenu()
    {
        var menu = CreatePopupMenu();
        try
        {
            AppendMenu(menu, MF_STRING, MenuOpen, Localizer.Get("Tray.Open"));
            if (BestModeState?.Invoke() is { } bestMode)
            {
                var flags = MF_STRING | (bestMode.Active ? MF_CHECKED : 0) | (bestMode.Enabled ? 0 : MF_GRAYED);
                AppendMenu(menu, flags, MenuBestMode, Localizer.Get("Tray.BestMode"));
            }

            AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
            AppendMenu(menu, MF_STRING, MenuExit, Localizer.Get("Tray.Exit"));
            SetMenuDefaultItem(menu, MenuOpen, 0);

            GetCursorPos(out var point);
            SetForegroundWindow(_window.Handle); // required so the menu closes when clicking elsewhere
            var command = (uint)TrackPopupMenuEx(menu, TPM_RETURNCMD | TPM_NONOTIFY | TPM_RIGHTBUTTON, point.X, point.Y, _window.Handle, IntPtr.Zero);
            PostMessage(_window.Handle, WM_NULL, IntPtr.Zero, IntPtr.Zero);

            if (command == MenuOpen)
            {
                OpenRequested?.Invoke(this, EventArgs.Empty);
            }
            else if (command == MenuExit)
            {
                ExitRequested?.Invoke(this, EventArgs.Empty);
            }
            else if (command == MenuBestMode)
            {
                BestModeToggleRequested?.Invoke(this, EventArgs.Empty);
            }
        }
        finally
        {
            DestroyMenu(menu);
        }
    }
}
