using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using GamerControlPanel.Core.Platform;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.App;

public partial class App : Application
{
    private AppHost? _host;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var arguments = AppArguments.Parse(e.Args);

        // One-time elevated helper started by Settings → "Allow FPS once" (UAC prompt).
        if (arguments.GrantEtwSid is { } sid)
        {
            Shutdown(GrantFpsPermission(sid));
            return;
        }

        // The UI is drawn by the CPU instead of the GPU (Direct3D). A Direct3D device makes the
        // graphics driver reserve a lot of memory inside our process, and it would share the GPU
        // with the game. Our UI is simple and mostly static, so software drawing is cheap.
        // GCP_HARDWARE_RENDERING=1 switches back (for comparisons in the performance test).
        if (Environment.GetEnvironmentVariable("GCP_HARDWARE_RENDERING") != "1")
        {
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        }

        if (arguments.Exit)
        {
            SingleInstance.RequestRunningInstanceExit(TimeSpan.FromSeconds(15));
            Shutdown();
            return;
        }

        // The smoke test must run even if a normal copy of the app is open.
        if (arguments.SmokeTestDirectory is null)
        {
            var wait = arguments.Replace ? TimeSpan.FromSeconds(15) : TimeSpan.Zero;
            if (!SingleInstance.TryAcquire(wait))
            {
                SingleInstance.SignalRunningInstance();
                Shutdown();
                return;
            }

            // "Always run as administrator" (Settings): start an elevated copy instead. If the
            // user says no to the UAC prompt, carry on without administrator rights.
            if (!Elevation.IsElevated && WantsAdministrator(arguments))
            {
                SingleInstance.Release();
                using var elevated = Privileges.StartElevated(arguments.ToCommandLine(replace: true));
                if (elevated is not null)
                {
                    Shutdown();
                    return;
                }

                if (!SingleInstance.TryAcquire())
                {
                    SingleInstance.SignalRunningInstance();
                    Shutdown();
                    return;
                }
            }
        }

        _host = new AppHost(this, arguments);
        _host.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _host?.Dispose();
        SingleInstance.Release();
        base.OnExit(e);
    }

    private static bool WantsAdministrator(AppArguments arguments)
    {
        try
        {
            var paths = arguments.DataDirectory is { } dir ? new AppPaths(dir) : AppPaths.ForCurrentUser();
            return SettingsService.PeekRunAsAdministrator(paths);
        }
        catch
        {
            return false;
        }
    }

    private static int GrantFpsPermission(string sid)
    {
        if (!Elevation.IsElevated)
        {
            return 5; // ERROR_ACCESS_DENIED
        }

        try
        {
            return Privileges.AddToPerformanceLogUsers(sid);
        }
        catch (Exception ex) when (ex is ArgumentException or System.Security.Principal.IdentityNotMappedException or System.ComponentModel.Win32Exception)
        {
            return 87; // ERROR_INVALID_PARAMETER
        }
    }
}
