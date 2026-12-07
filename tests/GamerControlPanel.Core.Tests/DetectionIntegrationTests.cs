using System.Diagnostics;
using GamerControlPanel.Core.Detection;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.Core.Tests;

/// <summary>Runs only with GCP_INTEGRATION=1, because it briefly opens a window on the desktop.</summary>
public sealed class IntegrationFactAttribute : FactAttribute
{
    public IntegrationFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("GCP_INTEGRATION") != "1")
        {
            Skip = "Set GCP_INTEGRATION=1 to run (opens Character Map for a few seconds).";
        }
    }
}

public class DetectionIntegrationTests
{
    [IntegrationFact]
    public void Detects_a_real_program_and_notices_when_it_closes()
    {
        const string exe = "charmap.exe"; // classic Win32 program present on every Windows
        using var temp = new TempFolder();
        var catalog = new GameCatalog(temp.File("custom-games.json"));
        var (game, error) = catalog.AddCustom("Test game", Path.Combine(Environment.SystemDirectory, exe), antiCheat: false);
        Assert.Equal(AddGameError.None, error);

        var desktop = new WindowsDesktopInspector();
        var before = desktop.GetProcesses().Where(p => p.ExeName.Equals(exe, StringComparison.OrdinalIgnoreCase)).Select(p => p.ProcessId).ToHashSet();
        using var watcher = new GameWatcher(catalog, desktop, TimeSpan.FromHours(1));

        using var launched = Process.Start(Path.Combine(Environment.SystemDirectory, exe))!;
        try
        {
            // Find its window the same way the app does: process list + window manager only.
            var window = IntPtr.Zero;
            for (var i = 0; i < 50 && window == IntPtr.Zero; i++)
            {
                Thread.Sleep(100);
                var process = desktop.GetProcesses().FirstOrDefault(p =>
                    p.ExeName.Equals(exe, StringComparison.OrdinalIgnoreCase) && !before.Contains(p.ProcessId));
                if (process is not null)
                {
                    window = desktop.FindMainWindow(process.ProcessId);
                }
            }

            Assert.NotEqual(IntPtr.Zero, window);
            watcher.OnForegroundChanged(window);
            Assert.Equal(game!.Id, watcher.Current?.Game.Id);

            watcher.CheckSession();
            Assert.NotNull(watcher.Current); // still running

            launched.Kill();
            launched.WaitForExit(5000);
            Thread.Sleep(200);
            watcher.CheckSession();
            Assert.Null(watcher.Current);
        }
        finally
        {
            if (!launched.HasExited)
            {
                launched.Kill();
            }
        }
    }
}
