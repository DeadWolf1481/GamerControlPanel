using System.Runtime.InteropServices;
using GamerControlPanel.Core.Diagnostics;

namespace GamerControlPanel.Core.Launch;

/// <summary>
/// Opens a file or link through the desktop's own Explorer, so it runs as the signed-in user
/// without administrator rights even when this app runs as administrator. This is Microsoft's
/// documented way ("Execute In Explorer": IShellDispatch2::ShellExecute of the desktop's shell
/// view), and unlike "explorer.exe &lt;path&gt;" it takes arguments.
/// </summary>
public static class ExplorerLauncher
{
    private const int CsidlDesktop = 0;
    private const int SwcDesktop = 8;
    private const int SwfoNeedDispatch = 1;
    private const uint SvgioBackground = 0;

    private static readonly Guid ClsidShellWindows = new("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
    private static readonly Guid SidTopLevelBrowser = new("4C96BE40-915C-11CF-99D3-00AA004AE837");
    private static readonly Guid IidShellBrowser = new("000214E2-0000-0000-C000-000000000046");
    private static readonly Guid IidDispatch = new("00020400-0000-0000-C000-000000000046");

    /// <summary>Opens <paramref name="file"/> (a path or link) with <paramref name="arguments"/>. False when it could not.</summary>
    /// <param name="show">SW_SHOWNORMAL (1) for games; 0 hides a window.</param>
    public static bool ShellExecute(string file, string? arguments, string? workingDirectory, int show = 1)
    {
        object? shellWindows = null;
        try
        {
            var type = Type.GetTypeFromCLSID(ClsidShellWindows, throwOnError: true)!;
            shellWindows = Activator.CreateInstance(type);
            var windows = (IShellWindows)shellWindows!;
            object location = CsidlDesktop;
            object empty = Type.Missing;
            var desktop = windows.FindWindowSW(ref location, ref empty, SwcDesktop, out _, SwfoNeedDispatch);
            if (desktop is not IServiceProvider provider)
            {
                return false;
            }

            var service = SidTopLevelBrowser;
            var iid = IidShellBrowser;
            if (provider.QueryService(ref service, ref iid, out var browserObject) != 0 || browserObject is not IShellBrowser browser
                || browser.QueryActiveShellView(out var view) != 0 || view is null)
            {
                return false;
            }

            var dispatch = IidDispatch;
            if (view.GetItemObject(SvgioBackground, ref dispatch, out var folderView) != 0 || folderView is null)
            {
                return false;
            }

            // IShellFolderViewDual.Application → IShellDispatch2 (Explorer's, in Explorer's process).
            dynamic shell = ((dynamic)folderView).Application;
            shell.ShellExecute(file, arguments ?? "", workingDirectory ?? "", "open", show);
            return true;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or InvalidComObjectException
                                       or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or TypeLoadException)
        {
            Log.Warn("Could not open the game through Explorer.", ex);
            return false;
        }
        finally
        {
            if (shellWindows is not null && Marshal.IsComObject(shellWindows))
            {
                Marshal.FinalReleaseComObject(shellWindows);
            }
        }
    }

    [ComImport]
    [Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85")]
    [InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IShellWindows
    {
        int Count { get; }

        [return: MarshalAs(UnmanagedType.IDispatch)]
        object Item(object index);

        [return: MarshalAs(UnmanagedType.IUnknown)]
        object _NewEnum();

        int Register([MarshalAs(UnmanagedType.IDispatch)] object pid, int hwnd, int swClass);

        int RegisterPending(int threadId, ref object location, ref object locationRoot, int swClass);

        void Revoke(int cookie);

        void OnNavigate(int cookie, ref object location);

        void OnActivated(int cookie, [MarshalAs(UnmanagedType.VariantBool)] bool active);

        [return: MarshalAs(UnmanagedType.IDispatch)]
        object FindWindowSW(ref object location, ref object locationRoot, int swClass, out int hwnd, int options);

        void OnCreated(int cookie, [MarshalAs(UnmanagedType.IUnknown)] object unknown);

        void ProcessAttachDetach([MarshalAs(UnmanagedType.VariantBool)] bool attach);
    }

    [ComImport]
    [Guid("6D5140C1-7436-11CE-8034-00AA006009FA")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IServiceProvider
    {
        [PreserveSig]
        int QueryService(ref Guid service, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out object? result);
    }

    [ComImport]
    [Guid("000214E2-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellBrowser
    {
        // IOleWindow
        void GetWindow();

        void ContextSensitiveHelp();

        // IShellBrowser, in order; only QueryActiveShellView is called.
        void InsertMenusSB();

        void SetMenuSB();

        void RemoveMenusSB();

        void SetStatusTextSB();

        void EnableModelessSB();

        void TranslateAcceleratorSB();

        void BrowseObject();

        void GetViewStateStream();

        void GetControlWindow();

        void SendControlMsg();

        [PreserveSig]
        int QueryActiveShellView([MarshalAs(UnmanagedType.Interface)] out IShellView? view);
    }

    [ComImport]
    [Guid("000214E3-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellView
    {
        // IOleWindow
        void GetWindow();

        void ContextSensitiveHelp();

        // IShellView, in order; only GetItemObject is called.
        void TranslateAccelerator();

        void EnableModeless();

        void UIActivate();

        void Refresh();

        void CreateViewWindow();

        void DestroyViewWindow();

        void GetCurrentInfo();

        void AddPropertySheetPages();

        void SaveViewState();

        void SelectItem();

        [PreserveSig]
        int GetItemObject(uint item, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object? result);
    }
}
