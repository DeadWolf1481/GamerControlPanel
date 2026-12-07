using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace GamerControlPanel.App;

public partial class App : Application
{
    private AppHost? _host;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var arguments = AppArguments.Parse(e.Args);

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
        if (arguments.SmokeTestDirectory is null && !SingleInstance.TryAcquire())
        {
            SingleInstance.SignalRunningInstance();
            Shutdown();
            return;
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
}
