using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GamerControlPanel.App.ViewModels;
using GamerControlPanel.Core.Localization;

namespace GamerControlPanel.App;

/// <summary>
/// Developer check (--smoke-test &lt;dir&gt;): opens every page and every profile tab in both
/// languages, saves a PNG of each, and exits with 0 on success or 1 on any error. Catches
/// XAML problems that only appear at runtime (missing resources, broken templates).
/// </summary>
internal static class SmokeTest
{
    public static async Task RunAsync(AppHost host, string outputDirectory)
    {
        try
        {
            Directory.CreateDirectory(outputDirectory);
            var window = host.ShowMainWindow();
            var vm = host.MainViewModel;
            var originalLanguage = Localizer.Instance.CurrentLanguage;

            foreach (var language in new[] { "tr", "en" })
            {
                Localizer.Instance.SetLanguage(language);
                for (var i = 0; i < vm.NavItems.Count; i++)
                {
                    vm.SelectedNav = vm.NavItems[i];
                    if (vm.NavItems[i].Page is GameModeViewModel)
                    {
                        await Task.Delay(1000); // the running apps are listed in the background
                    }

                    await Capture(window, outputDirectory, $"{language}-{i}-{vm.NavItems[i].TitleKey}");

                    if (vm.NavItems[i].Page is SettingsViewModel or GameModeViewModel && FindChild<System.Windows.Controls.ScrollViewer>(window) is { } scroller)
                    {
                        // Long pages: capture the lower parts too.
                        for (var part = 1; part <= 3; part++)
                        {
                            scroller.ScrollToVerticalOffset(part * scroller.ViewportHeight * 0.9);
                            await Capture(window, outputDirectory, $"{language}-{i}-page-part{part}");
                        }

                        scroller.ScrollToTop();
                    }

                    if (vm.NavItems[i].Page is ProfilesViewModel profiles)
                    {
                        for (var tab = 0; tab < 5; tab++)
                        {
                            profiles.SelectedTab = tab;
                            await Capture(window, outputDirectory, $"{language}-{i}-profiles-tab{tab}");
                        }

                        profiles.SelectedTab = 0;
                    }
                }
            }

            Localizer.Instance.SetLanguage(originalLanguage);

            // Per-game Best Mode tab: a game without anti-cheat and one with it.
            var gamesPage = (GamesViewModel)vm.NavItems.First(n => n.Page is GamesViewModel).Page;
            foreach (var item in new[] { gamesPage.Games.FirstOrDefault(g => !g.AntiCheat), gamesPage.Games.FirstOrDefault(g => g.AntiCheat) })
            {
                if (item is not null)
                {
                    vm.ShowProfile(vm.Profiles.GetOrCreateForGame(item.Game));
                    vm.Profiles.SelectedTab = 3;
                    await Capture(window, outputDirectory, item.AntiCheat ? "boost-tab-anticheat" : "boost-tab-no-anticheat");
                }
            }

            vm.Profiles.SelectedTab = 0;
            vm.Profiles.Selected = vm.Profiles.DefaultProfile;

            // Best Mode: turn it on and off once with the default options (power mode, Game Mode).
            // Everything it changes is put back by "off".
            var gameMode = (GameModeViewModel)vm.NavItems.First(n => n.Page is GameModeViewModel).Page;
            vm.SelectedNav = vm.NavItems.First(n => n.Page == gameMode);
            await gameMode.ActivateCommand.ExecuteAsync(null);
            var bestModeOn = gameMode.IsActive;
            var stepsOn = string.Join(" | ", gameMode.Steps.Select(s => $"{s.Title}: {s.Result} {s.Detail}"));
            await Capture(window, outputDirectory, "gamemode-on");
            await gameMode.DeactivateCommand.ExecuteAsync(null);
            var stepsOff = string.Join(" | ", gameMode.Steps.Select(s => $"{s.Title}: {s.Result} {s.Detail}"));
            await Capture(window, outputDirectory, "gamemode-off");
            await File.WriteAllTextAsync(Path.Combine(outputDirectory, "gamemode.txt"),
                $"on: {bestModeOn}\nsteps on: {stepsOn}\noff: {!gameMode.IsActive}\nsteps off: {stepsOff}\n"
                + $"apps: {string.Join(", ", gameMode.Apps.Select(a => a.ExeName))}\n");
            if (!bestModeOn || gameMode.IsActive)
            {
                throw new InvalidOperationException("Best Mode did not turn on and off.");
            }

            // Automatic Best Mode: a game whose profile asks for it turns it on, closing the game turns
            // it off. Character Map stands in for a game without anti-cheat (its priority is raised).
            using (var fakeGame = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "charmap.exe")) { UseShellExecute = true }))
            {
                if (fakeGame is not null)
                {
                    var before = fakeGame.PriorityClass; // inherits this app's below-normal priority
                    var game = new Core.Models.GameDefinition { Id = "c-smoke", Name = "Smoke Game", Executables = ["charmap.exe"], AntiCheat = false, IsCustom = true };
                    var profile = vm.Profiles.GetOrCreateForGame(game);
                    profile.Boost.Enabled = true;
                    profile.Boost.RaiseGamePriority = true;
                    var session = new Core.Detection.GameSession { Game = game, ProcessId = fakeGame.Id, ExeName = "charmap.exe", Window = IntPtr.Zero };
                    gameMode.OnGameStarted(game, session, profile);
                    await WaitUntil(() => gameMode.IsActive && !gameMode.IsBusy);
                    fakeGame.Refresh();
                    var raised = fakeGame.PriorityClass;
                    var status = gameMode.StatusText;
                    var autoSteps = string.Join(" | ", gameMode.Steps.Select(s => $"{s.Title}: {s.Result} {s.Detail}"));
                    await Capture(window, outputDirectory, "gamemode-auto-on");

                    gameMode.OnGameStopped(game);
                    await WaitUntil(() => !gameMode.IsActive && !gameMode.IsBusy);
                    fakeGame.Refresh();
                    var after = fakeGame.PriorityClass;
                    fakeGame.Kill();
                    await File.WriteAllTextAsync(Path.Combine(outputDirectory, "gamemode-auto.txt"),
                        $"status: {status}\nsteps: {autoSteps}\ngame priority before: {before}, while on: {raised}, after: {after}\n");
                    if (raised != System.Diagnostics.ProcessPriorityClass.AboveNormal || after != before)
                    {
                        throw new InvalidOperationException($"Automatic Best Mode: priority {raised} / {after}.");
                    }

                    // A closed app that Best Mode starts again must run at normal priority, not at
                    // this app's below-normal one.
                    fakeGame.WaitForExit(3000);
                    var charmap = Path.Combine(Environment.SystemDirectory, "charmap.exe");
                    var reopen = Core.Boost.AppCloser.Reopen([new Core.Boost.ClosedApp("charmap.exe", charmap)], new Core.Detection.WindowsDesktopInspector().GetProcesses());
                    await Task.Delay(1500);
                    var reopened = System.Diagnostics.Process.GetProcessesByName("charmap");
                    var reopenedPriority = reopened.FirstOrDefault()?.PriorityClass;
                    foreach (var process in reopened)
                    {
                        process.Kill();
                        process.Dispose();
                    }

                    await File.AppendAllTextAsync(Path.Combine(outputDirectory, "gamemode-auto.txt"),
                        $"own priority: {System.Diagnostics.Process.GetCurrentProcess().PriorityClass}, reopen: {reopen.Result}, reopened priority: {reopenedPriority}\n");
                    if (reopen.Result != Core.Boost.BestModeResult.Applied || reopenedPriority != System.Diagnostics.ProcessPriorityClass.Normal)
                    {
                        throw new InvalidOperationException($"Reopened app: {reopen.Result}, priority {reopenedPriority}.");
                    }
                }
            }

            // Live preview: turning a display setting on must reach the screen, and turning it
            // off must put the screen back. A tiny 3 % brightness change keeps this unnoticeable.
            var profilePage = vm.Profiles;
            vm.SelectedNav = vm.NavItems.First(n => n.Page == profilePage);
            profilePage.SelectedTab = 0;

            // The desktop profile never changes the screen.
            profilePage.Selected = profilePage.DefaultProfile;
            await Task.Delay(300);
            if (host.DisplayState.Result.State != Core.Display.DisplayState.Off)
            {
                throw new InvalidOperationException("The desktop profile changed the screen.");
            }

            // A game profile's Display tab previews live.
            var gameProfile = profilePage.GetOrCreateForGame(new Core.Models.GameDefinition { Id = "smoke-test", Name = "Smoke test", Executables = ["smoke-test.exe"] });
            profilePage.Selected = gameProfile;
            var display = gameProfile.Display;
            display.Enabled = true;
            display.Brightness = 103;
            await Task.Delay(400);
            var appliedState = host.DisplayState.Result.State;
            display.Brightness = 100;
            display.Enabled = false;
            await Task.Delay(400);
            if (appliedState == Core.Display.DisplayState.Off)
            {
                throw new InvalidOperationException("Live preview did not apply the display settings.");
            }

            if (host.DisplayState.Result.State != Core.Display.DisplayState.Off)
            {
                throw new InvalidOperationException("Display settings were not turned off again.");
            }

            await File.WriteAllTextAsync(Path.Combine(outputDirectory, "display.txt"), $"preview state: {appliedState}");

            // Crosshair: the "show on screen" test must create the click-through window and
            // Windows must accept its pixels. Shown for ~0.3 s.
            var overlay = host.Crosshair.Overlay;
            profilePage.SelectedTab = 1;
            host.Crosshair.ShowTest(new Core.Models.CrosshairSettings { Enabled = true });
            await Task.Delay(300);
            var crosshairShown = overlay.IsVisible && overlay.LastUpdateSucceeded;
            var bounds = overlay.Window is { } w && w.TryGetBounds(out var bx, out var by, out var bw, out var bh) ? $"{bw}x{bh} at {bx},{by}" : "none";
            await Capture(window, outputDirectory, "crosshair-test-status");
            host.Crosshair.CancelTest();
            await Task.Delay(100);
            if (!crosshairShown)
            {
                throw new InvalidOperationException("The crosshair window could not be shown.");
            }

            if (overlay.IsVisible)
            {
                throw new InvalidOperationException("The crosshair stayed on screen after the test.");
            }

            await File.WriteAllTextAsync(Path.Combine(outputDirectory, "crosshair.txt"), $"crosshair window: {bounds}");

            // Performance overlay: the test shows it with live values (sensors opened in the
            // background), then it must disappear and release everything again.
            profilePage.SelectedTab = 2;
            var perf = host.Overlay;
            var overlaySettings = new Core.Models.OverlaySettings
            {
                Enabled = true, ShowFps = true, ShowCpuLoad = true, ShowGpuLoad = true, ShowGpuTemp = true, ShowRam = true, ShowAppLoad = true,
            };
            perf.ShowTest(overlaySettings);
            await Task.Delay(TimeSpan.FromSeconds(2.5)); // GPU sensors open in the background, then the next sample shows them
            var perfShown = perf.IsVisible;
            var perfBounds = perf.Window is { } pw && pw.TryGetBounds(out var px, out var py, out var pwidth, out var pheight) ? $"{pwidth}x{pheight} at {px},{py}" : "none";
            await Capture(window, outputDirectory, "overlay-test-status");
            await SaveOverlayBitmap(outputDirectory, overlaySettings);
            perf.CancelTest();
            await Task.Delay(200);
            if (!perfShown)
            {
                throw new InvalidOperationException("The performance overlay could not be shown.");
            }

            if (perf.IsVisible)
            {
                throw new InvalidOperationException("The performance overlay stayed on screen after the test.");
            }

            await File.WriteAllTextAsync(Path.Combine(outputDirectory, "overlay.txt"), $"overlay window: {perfBounds}");

            // Memory with the window open on the dashboard, after it has settled.
            vm.SelectedNav = vm.NavItems[0];
            await Task.Delay(TimeSpan.FromSeconds(4));
            await File.WriteAllTextAsync(Path.Combine(outputDirectory, "memory.txt"), DescribeMemory());

            await File.WriteAllTextAsync(Path.Combine(outputDirectory, "result.txt"), "OK");
            host.Shutdown(0);
        }
        catch (Exception ex)
        {
            Fail(outputDirectory, ex);
            Application.Current.Shutdown(1);
        }
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        var timeout = DateTime.UtcNow.AddSeconds(20);
        while (!condition() && DateTime.UtcNow < timeout)
        {
            await Task.Delay(100);
        }
    }

    private static T? FindChild<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match && (child is not System.Windows.Controls.ScrollViewer sv || sv.ScrollableHeight > 0))
            {
                return match;
            }

            if (FindChild<T>(child) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }

    /// <summary>Saves what the overlay draws (sample values) so its look can be checked.</summary>
    private static async Task SaveOverlayBitmap(string directory, Core.Models.OverlaySettings settings)
    {
        Overlay.OverlayLine[] lines =
        [
            new("FPS", "144", Highlight: true),
            new("CPU", Localizer.Format("Format.Percent", 23) + "  61°C"),
            new("GPU", Localizer.Format("Format.Percent", 97) + "  68°C"),
            new("RAM", "9.4 / 16 GB"),
            new(Localizer.Get("Overlay.LineApp"), Localizer.Format("Format.Percent", 0) + "  " + Localizer.Format("Format.Megabytes", 41)),
        ];
        var (width, height, pixels) = Overlay.PerformanceOverlayRenderer.Render(lines, 1.5, settings.BackgroundOpacity);
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels.Select(p => unchecked((int)p)).ToArray(), width * 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        await using var file = File.Create(Path.Combine(directory, "overlay-render.png"));
        encoder.Save(file);
    }

    private static string DescribeMemory()
    {
        var sample = new Core.Platform.AppLoadMonitor().Sample();
        var gc = GC.GetGCMemoryInfo();
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        const double MB = 1024 * 1024;
        return string.Join(Environment.NewLine,
            $"render mode: {System.Windows.Media.RenderOptions.ProcessRenderMode}",
            $"private working set (Task Manager): {sample.PrivateWorkingSetBytes / MB:F1} MB",
            $"working set: {sample.WorkingSetBytes / MB:F1} MB",
            $"private bytes (commit): {process.PrivateMemorySize64 / MB:F1} MB",
            $"managed heap: {gc.HeapSizeBytes / MB:F1} MB (committed {gc.TotalCommittedBytes / MB:F1} MB)");
    }

    public static void Fail(string outputDirectory, Exception ex)
    {
        try
        {
            Directory.CreateDirectory(outputDirectory);
            File.WriteAllText(Path.Combine(outputDirectory, "result.txt"), "FAILED" + Environment.NewLine + ex);
        }
        catch
        {
            // The exit code still reports the failure.
        }
    }

    private static async Task Capture(Window window, string directory, string name)
    {
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        window.UpdateLayout();

        if (window.Content is not FrameworkElement root || root.ActualWidth <= 0)
        {
            throw new InvalidOperationException($"Nothing was rendered for '{name}'.");
        }

        var dpi = VisualTreeHelper.GetDpi(window);
        var width = root.ActualWidth;
        var height = root.ActualHeight;

        var background = new DrawingVisual();
        using (var dc = background.RenderOpen())
        {
            dc.DrawRectangle(window.Background, null, new Rect(0, 0, width, height));
        }

        // Render the real visual tree at its real size (no scaling), on top of the background.
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(width * dpi.DpiScaleX), (int)Math.Ceiling(height * dpi.DpiScaleY),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        bitmap.Render(background);
        bitmap.Render(root);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        var safeName = string.Concat(name.Split(Path.GetInvalidFileNameChars()));
        await using var file = File.Create(Path.Combine(directory, safeName + ".png"));
        encoder.Save(file);
    }
}
