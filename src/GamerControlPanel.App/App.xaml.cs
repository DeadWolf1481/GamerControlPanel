using System.Windows;

namespace GamerControlPanel.App;

public partial class App : Application
{
    private AppHost? _host;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var arguments = AppArguments.Parse(e.Args);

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
