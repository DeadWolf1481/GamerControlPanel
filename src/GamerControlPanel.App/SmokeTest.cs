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
            var hasStandardName = vm.Profiles.DefaultProfile.Name == Localizer.Get("Profiles.DefaultName");
            await File.WriteAllTextAsync(Path.Combine(outputDirectory, "language.txt"), "started in: " + originalLanguage);

            foreach (var language in new[] { "tr", "en" })
            {
                Localizer.Instance.SetLanguage(language);
                if (hasStandardName && vm.Profiles.DefaultProfile.Name != Localizer.Get("Profiles.DefaultName"))
                {
                    throw new InvalidOperationException("The desktop profile kept its name from another language: " + vm.Profiles.DefaultProfile.Name);
                }

                for (var i = 0; i < vm.NavItems.Count; i++)
                {
                    vm.SelectedNav = vm.NavItems[i];
                    if (vm.NavItems[i].Page is GameModeViewModel)
                    {
                        await Task.Delay(1000); // the running apps are listed in the background
                    }
                    else if (vm.NavItems[i].Page is GraphicsViewModel graphicsPage)
                    {
                        await graphicsPage.HardwareReady; // read in the background on first open
                    }

                    await Capture(window, outputDirectory, $"{language}-{i}-{vm.NavItems[i].TitleKey}");

                    if (vm.NavItems[i].Page is SettingsViewModel or GameModeViewModel or GraphicsViewModel or ResolutionViewModel or SensitivityViewModel or GamesViewModel
                        && FindChild<System.Windows.Controls.ScrollViewer>(window) is { } scroller)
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
                        for (var tab = 0; tab < 6; tab++)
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

            // Graphics tab of a game profile: preference, notes, "see the advice".
            if (gamesPage.Games.FirstOrDefault(g => g.Game.Id == "cs2") is { } cs2)
            {
                vm.ShowProfile(vm.Profiles.GetOrCreateForGame(cs2.Game));
                vm.Profiles.SelectedTab = 4;
                await Capture(window, outputDirectory, "graphics-tab");
            }

            vm.Profiles.SelectedTab = 0;
            vm.Profiles.Selected = vm.Profiles.DefaultProfile;

            await CheckGraphicsAsync(host, window, outputDirectory);
            await CheckPlayStatsAsync(host, window, outputDirectory);
            await CheckPerformanceTestAsync(host, window, outputDirectory);
            await CheckResolutionAsync(host, window, outputDirectory);
            await CheckLaunchAsync(host, window, outputDirectory);
            await CheckSensitivityAsync(host, window, outputDirectory);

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

            // Hide while scoped: "hold" follows the key, "toggle" changes on each press. The key is
            // simulated, nothing is pressed.
            var keyDown = false;
            var realKeys = host.Crosshair.Scope.IsKeyDown;
            host.Crosshair.Scope.IsKeyDown = key => key == Core.Models.ScopeKey.LeftButton && keyDown;
            var scopeSettings = new Core.Models.CrosshairSettings { Enabled = true, HideWhenScoped = true, ScopeKey = Core.Models.ScopeKey.LeftButton };
            var scopeSteps = new List<bool>();
            async Task Press(bool down)
            {
                keyDown = down;
                await Task.Delay(80);
                scopeSteps.Add(overlay.IsVisible && overlay.IsFaded);
            }

            host.Crosshair.ShowTest(scopeSettings);
            await Press(false);
            await Press(true);
            await Press(false);
            host.Crosshair.CancelTest();
            scopeSettings.ScopeMode = Core.Models.ScopeMode.Toggle;
            host.Crosshair.ShowTest(scopeSettings);
            await Press(true);
            await Press(false);
            await Press(true);
            await Press(false);
            host.Crosshair.CancelTest();
            host.Crosshair.Scope.IsKeyDown = realKeys;
            bool[] expectedSteps = [false, true, false, true, true, false, false];
            await File.WriteAllTextAsync(Path.Combine(outputDirectory, "scope.txt"), "hidden: " + string.Join(", ", scopeSteps));
            if (!scopeSteps.SequenceEqual(expectedSteps) || overlay.IsVisible)
            {
                throw new InvalidOperationException("The crosshair did not follow the scope key: " + string.Join(", ", scopeSteps));
            }

            var scopeProfile = gameProfile.Crosshair;
            scopeProfile.Enabled = true;
            scopeProfile.HideWhenScoped = true;
            await Capture(window, outputDirectory, "crosshair-scope-hold");
            scopeProfile.ScopeMode = Core.Models.ScopeMode.Toggle;
            scopeProfile.ScopeKey = 0xBA;
            await Capture(window, outputDirectory, "crosshair-scope-toggle");

            // Choosing the scope key: click the box, then press a button or key; Escape keeps the old one.
            var keyBox = FindChild<Controls.ScopeKeyBox>(window) ?? throw new InvalidOperationException("The scope key box is missing.");
            void Click(System.Windows.Input.MouseButton button) => keyBox.RaiseEvent(
                new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, button) { RoutedEvent = System.Windows.Input.Mouse.PreviewMouseDownEvent });
            void Type(System.Windows.Input.Key key) => keyBox.RaiseEvent(
                new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, System.Windows.PresentationSource.FromVisual(keyBox)!, 0, key) { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent });
            var picked = new List<string>();
            foreach (var press in new Action[]
            {
                () => Click(System.Windows.Input.MouseButton.Left),
                () => Click(System.Windows.Input.MouseButton.XButton1),
                () => Type(System.Windows.Input.Key.LeftShift),
                () => Type(System.Windows.Input.Key.Escape),
                () => Type(System.Windows.Input.Key.Q),
            })
            {
                Click(System.Windows.Input.MouseButton.Left); // start choosing
                press();
                picked.Add($"{scopeProfile.ScopeKey} {keyBox.Text}");
            }

            Click(System.Windows.Input.MouseButton.Right); // not choosing: nothing changes
            picked.Add($"{scopeProfile.ScopeKey} {keyBox.Text}");
            await File.AppendAllTextAsync(Path.Combine(outputDirectory, "scope.txt"), Environment.NewLine + "picked: " + string.Join(" | ", picked));
            if (!picked.Select(p => p.Split(' ')[0]).SequenceEqual(["1", "5", "16", "16", "81", "81"]))
            {
                throw new InvalidOperationException("Choosing the scope key went wrong: " + string.Join(" | ", picked));
            }

            scopeProfile.ResetToDefaults();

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

    /// <summary>Performance Test page: runs the self-test (about 20 s) and writes perf.txt.</summary>
    private static async Task CheckPerformanceTestAsync(AppHost host, Window window, string outputDirectory)
    {
        var vm = host.MainViewModel;
        var page = (PerformanceTestViewModel)vm.NavItems.First(n => n.Page is PerformanceTestViewModel).Page;
        vm.SelectedNav = vm.NavItems.First(n => n.Page == page);
        var start = DateTimeOffset.Now.AddHours(-2);
        host.Stats.Store.Add(new Core.Stats.SessionRecord
        {
            GameId = "cs2", GameName = "Counter-Strike 2", Start = start, End = start.AddMinutes(64),
            OpenSeconds = 64 * 60, ForegroundSeconds = 60 * 60, AppCpuPercent = 0.031, AppMemoryBytes = 88L * 1024 * 1024,
        });
        page.OnShown();
        await page.RunCommand.ExecuteAsync(null);
        await Capture(window, outputDirectory, "perftest");
        var lines = page.Results.Select(r => $"{r.Name}: {r.CpuText}, {r.RamText}, {r.VerdictText}").ToList();
        lines.Add(page.SummaryText);
        lines.Add($"last game: {page.LastSessionTitle}: {page.LastSessionCpu}, {page.LastSessionRam}, {page.LastSessionVerdict}");
        await File.WriteAllLinesAsync(Path.Combine(outputDirectory, "perf.txt"), lines);
        var finished = page.Results.Count == 3 && page.HasSummary && page.HasLastSession;
        host.Stats.Store.Clear();
        if (!finished)
        {
            throw new InvalidOperationException("The performance self-test did not finish.");
        }
    }

    /// <summary>Play history card: two recorded sessions, shown in both languages, then cleared.</summary>
    private static async Task CheckPlayStatsAsync(AppHost host, Window window, string outputDirectory)
    {
        var vm = host.MainViewModel;
        var store = host.Stats.Store;
        var originalLanguage = Localizer.Instance.CurrentLanguage;
        var now = DateTimeOffset.Now;
        Core.Stats.SessionRecord Record(string id, string name, DateTimeOffset start, TimeSpan open, TimeSpan front, float? gpu, float? cpu, double? fps) => new()
        {
            GameId = id, GameName = name, Start = start, End = start + open,
            OpenSeconds = open.TotalSeconds, ForegroundSeconds = front.TotalSeconds,
            MaxGpuTemperature = gpu, MaxCpuTemperature = cpu, AverageFps = fps, LowFps = fps * 0.7,
            AppCpuPercent = 0.04, AppMemoryBytes = 92L * 1024 * 1024, Preset = "Balanced",
        };

        store.Add(Record("cs2", "Counter-Strike 2", now.AddDays(-2), TimeSpan.FromMinutes(95), TimeSpan.FromMinutes(88), 71f, null, null));
        store.Add(Record("valorant", "VALORANT", now.AddHours(-3), TimeSpan.FromMinutes(83), TimeSpan.FromMinutes(76), 74.4f, 81f, 212.6));
        vm.SelectedNav = vm.NavItems[0];
        vm.Dashboard.PlayStats.Refresh();
        if (vm.Dashboard.PlayStats.LastGpuTemp.StartsWith("74", StringComparison.Ordinal) is false || !vm.Dashboard.PlayStats.HasHistory)
        {
            throw new InvalidOperationException("The play history card does not show the last session.");
        }

        foreach (var language in new[] { "tr", "en" })
        {
            Localizer.Instance.SetLanguage(language);
            vm.Dashboard.PlayStats.Refresh();
            await Capture(window, outputDirectory, $"dashboard-stats-{language}");
        }

        Localizer.Instance.SetLanguage(originalLanguage);

        await File.WriteAllTextAsync(Path.Combine(outputDirectory, "stats.txt"),
            $"last: {vm.Dashboard.PlayStats.LastTitle}; open {vm.Dashboard.PlayStats.LastOpen}; front {vm.Dashboard.PlayStats.LastInFront}; gpu {vm.Dashboard.PlayStats.LastGpuTemp}; fps {vm.Dashboard.PlayStats.LastFps}; today {vm.Dashboard.PlayStats.TodayText}; week {vm.Dashboard.PlayStats.WeekText}");
        store.Clear();
        if (vm.Dashboard.PlayStats.HasHistory)
        {
            throw new InvalidOperationException("The play history was not cleared.");
        }
    }

    /// <summary>
    /// Graphics tips: the detected PC, advice for games with their own guide (high and medium
    /// confidence) and for one without (general tips), every preference, notes, and a
    /// hand-picked PC level. Writes graphics.txt; fails if a game shows no advice.
    /// </summary>
    private static async Task CheckGraphicsAsync(AppHost host, Window window, string outputDirectory)
    {
        var vm = host.MainViewModel;
        var graphics = (GraphicsViewModel)vm.NavItems.First(n => n.Page is GraphicsViewModel).Page;
        var (custom, addError) = host.Games.AddCustom("Smoke Custom Game", @"C:\Games\SmokeCustom\smokecustom.exe", antiCheat: true);
        vm.SelectedNav = vm.NavItems.First(n => n.Page == graphics);
        await graphics.HardwareReady;

        var report = new System.Text.StringBuilder();
        report.AppendLine($"gpu: {graphics.GpuText}");
        report.AppendLine($"cpu: {graphics.CpuText}");
        report.AppendLine($"memory: {graphics.MemoryText}");
        report.AppendLine($"screen: {graphics.ScreenText}");
        report.AppendLine($"tier: {graphics.TierText} (used: {graphics.EffectiveTier})");
        report.AppendLine($"custom game: {custom?.Id ?? addError.ToString()}");
        var problems = new List<string>();

        foreach (var id in new[] { "valorant", "cs2", "fortnite", "minecraft", "cyberpunk", "wuwa", custom?.Id })
        {
            if (id is null)
            {
                continue;
            }

            graphics.SelectGame(id);
            if (graphics.SelectedGame?.Game.Id != id)
            {
                problems.Add($"{id}: not in the list");
                continue;
            }

            foreach (var preset in Enum.GetValues<Core.Models.GraphicsPreset>())
            {
                graphics.Preset = preset;
                report.AppendLine($"== {graphics.SelectedGame.Name} / {preset} / {(graphics.IsGeneral ? "general" : "specific")} {graphics.ShiftText}");
                foreach (var row in graphics.Rows)
                {
                    report.AppendLine($"   {row.Name}: {row.Value}");
                }

                if (graphics.Rows.Count == 0)
                {
                    problems.Add($"{id} / {preset}: no advice");
                }
            }

            graphics.Preset = Core.Models.GraphicsPreset.Balanced;
            await Capture(window, outputDirectory, $"graphics-{id}");
            if (FindChild<System.Windows.Controls.ScrollViewer>(window) is { } scroller)
            {
                scroller.ScrollToVerticalOffset(scroller.ViewportHeight * 0.8);
                await Capture(window, outputDirectory, $"graphics-{id}-advice");
                scroller.ScrollToTop();
            }
        }

        if (custom is not null && !graphics.IsGeneral)
        {
            problems.Add("a game without its own guide did not get the general tips");
        }

        // Every built-in game has its own advice for every preset (no screenshots).
        var builtIn = graphics.Games.Where(g => !g.Game.IsCustom).Select(g => g.Game.Id).ToList();
        foreach (var id in builtIn)
        {
            graphics.SelectGame(id);
            if (graphics.IsGeneral)
            {
                problems.Add($"{id}: no guide of its own");
                continue;
            }

            foreach (var preset in Enum.GetValues<Core.Models.GraphicsPreset>())
            {
                graphics.Preset = preset;
                if (graphics.Rows.Count == 0 || graphics.Rows.Any(r => string.IsNullOrWhiteSpace(r.Value) || r.Value.Contains('{')))
                {
                    problems.Add($"{id} / {preset}: empty or unfilled advice");
                }
            }

            graphics.Preset = Core.Models.GraphicsPreset.Balanced;
        }

        report.AppendLine($"built-in games checked: {builtIn.Count}");

        // Notes land in the game's profile.
        graphics.SelectGame("cs2");
        graphics.Notes = "Smoke note";
        if (vm.Profiles.FindForGame("cs2")?.Graphics.Notes != "Smoke note")
        {
            problems.Add("notes were not stored in the profile");
        }

        // A hand-picked level moves the advice one step.
        graphics.TierOverride = Core.Models.HardwareTier.Entry;
        graphics.Preset = Core.Models.GraphicsPreset.QualityFirst;
        report.AppendLine($"entry + quality first: {graphics.ShiftText}");
        if (!graphics.HasShift)
        {
            problems.Add("no note when the entry level lightens the advice");
        }

        await Capture(window, outputDirectory, "graphics-entry-override");
        graphics.TierOverride = null;
        graphics.Preset = Core.Models.GraphicsPreset.Balanced;
        graphics.Notes = "";

        // A game the user added: general tips, their own values and settings, the last session in the notes.
        if (custom is not null)
        {
            graphics.SelectGame(custom.Id);
            var first = graphics.Rows[0];
            first.MyValue = "Smoke value";
            graphics.AddOwnSettingCommand.Execute(null);
            graphics.OwnSettings[^1].Name = "Smoke setting";
            graphics.OwnSettings[^1].Value = "Ultra";
            var stored = vm.Profiles.FindForGame(custom.Id)?.Graphics;
            if (stored?.MyValue(first.Key) != "Smoke value" || stored.OwnSettings.LastOrDefault()?.Name != "Smoke setting")
            {
                problems.Add("own values or settings were not stored in the profile");
            }

            var start = DateTimeOffset.Now.AddHours(-1);
            host.Stats.Store.Add(new Core.Stats.SessionRecord
            {
                GameId = custom.Id, GameName = custom.Name, Start = start, End = start.AddMinutes(42),
                OpenSeconds = 42 * 60, ForegroundSeconds = 40 * 60, AverageFps = 118.4, LowFps = 91, MaxGpuTemperature = 69f, Preset = "Balanced",
            });
            graphics.OnShown();
            graphics.AddSessionToNotesCommand.Execute(null);
            report.AppendLine($"session note: {graphics.Notes}");
            if (!graphics.HasLastSession || !graphics.Notes.Contains("118", StringComparison.Ordinal))
            {
                problems.Add("the last session was not added to the notes");
            }

            if (FindChild<System.Windows.Controls.ScrollViewer>(window) is { } scroller)
            {
                for (var part = 0; part <= 3; part++)
                {
                    scroller.ScrollToVerticalOffset(part * scroller.ViewportHeight * 0.85);
                    await Capture(window, outputDirectory, $"graphics-custom-part{part}");
                }

                scroller.ScrollToTop();
            }

            host.Stats.Store.Clear();
            graphics.Notes = "";
            host.Games.RemoveCustom(custom.Id);
        }

        report.AppendLine(problems.Count == 0 ? "OK" : "PROBLEMS: " + string.Join("; ", problems));
        await File.WriteAllTextAsync(Path.Combine(outputDirectory, "graphics.txt"), report.ToString());
        if (problems.Count > 0)
        {
            throw new InvalidOperationException("Graphics tips: " + string.Join("; ", problems));
        }
    }

    /// <summary>
    /// Resolution page. The real Windows calls are only asked (CDS_TEST), never applied: the smoke
    /// test must not switch the screen. The page itself runs against a simulated screen.
    /// </summary>
    /// <summary>
    /// The Play button: a shortcut stands in for a store (nothing is really started), the game
    /// profile's resolution is switched before the "game" starts and put back when it closes or
    /// never shows up. The real store scan runs too (read-only).
    /// </summary>
    private static async Task CheckLaunchAsync(AppHost host, Window window, string outputDirectory)
    {
        var report = new System.Text.StringBuilder();
        var problems = new List<string>();
        var vm = host.MainViewModel;
        var launcher = host.Launcher;
        var resolution = (ResolutionViewModel)vm.NavItems.First(n => n.Page is ResolutionViewModel).Page;
        var gamesPage = (GamesViewModel)vm.NavItems.First(n => n.Page is GamesViewModel).Page;

        // Real scan of this PC's stores: only reads their lists.
        await launcher.RefreshAsync();
        report.AppendLine($"stores on this PC: {string.Join(", ", launcher.Stores)}; installed games found: {gamesPage.InstalledGames.Count(g => g.SourceText is "Steam" or "Epic Games" or "Riot Client")}");

        // The administrator path (opening through the desktop's Explorer) on a harmless, hidden command.
        var viaExplorer = Core.Launch.ExplorerLauncher.ShellExecute("cmd.exe", "/c exit", null, show: 0);
        report.AppendLine($"open through Explorer (used when running as administrator): {viaExplorer}");
        if (!viaExplorer)
        {
            problems.Add("opening through Explorer failed");
        }

        var (game, addError) = host.Games.AddCustom("Smoke Launch Game", @"C:\Games\SmokeLaunch\smokelaunch.exe", antiCheat: true);
        if (game is null)
        {
            throw new InvalidOperationException("Launch: could not add the smoke game: " + addError);
        }

        var started = new List<Core.Launch.LaunchTarget>();
        launcher.StartOverride = started.Add;
        var shortcut = Path.Combine(outputDirectory, "Smoke Launch Game.lnk");
        await File.WriteAllTextAsync(shortcut, "not a real shortcut: never opened");
        try
        {
            if (!launcher.SetShortcut(game, shortcut) || launcher.SetShortcut(game, Path.Combine(outputDirectory, "result.txt")))
            {
                problems.Add("the shortcut was not taken, or a .txt file was");
            }

            var profile = vm.Profiles.GetOrCreateForGame(game);
            profile.Resolution.Set(1280, 960);
            var session = new Core.Detection.GameSession { Game = game, ProcessId = Environment.ProcessId, ExeName = "smokelaunch.exe", Window = IntPtr.Zero };

            // 1. Play: resolution first, then the game starts and closes.
            vm.SelectedNav = vm.NavItems.First(n => n.Page == gamesPage);
            var row = gamesPage.InstalledGames.FirstOrDefault(g => g.Game.Id == game.Id);
            gamesPage.PlayCommand.Execute(row);
            var switchedBeforeStart = resolution.IsChanged;
            report.AppendLine($"play: started={started.Count} ({started.LastOrDefault()?.Source}), resolution switched before start={switchedBeforeStart} · {launcher.Message}");
            await Task.Delay(300);
            await Capture(window, outputDirectory, "games-play");
            if (row is null || started.Count != 1 || started[0].FileOrUri != shortcut || !switchedBeforeStart)
            {
                problems.Add("Play did not switch the resolution first and start the shortcut");
            }

            resolution.OnGameStarted(session, profile);
            resolution.OnGameStopped(session);
            report.AppendLine($"game closed: changed={resolution.IsChanged} · {resolution.StatusText}");
            if (resolution.IsChanged)
            {
                problems.Add("the resolution stayed after the game closed");
            }

            // 2. Play, but the game never shows up: given up, desktop back.
            launcher.Play(game);
            var grace = resolution.LaunchGrace;
            resolution.LaunchGrace = TimeSpan.Zero;
            resolution.CheckLaunch();
            resolution.LaunchGrace = grace;
            report.AppendLine($"never started: changed={resolution.IsChanged} · {resolution.StatusText}");
            if (resolution.IsChanged || started.Count != 2)
            {
                problems.Add("the resolution was not put back when the game did not start");
            }

            // 3. The store fails to start: nothing stays changed.
            launcher.StartOverride = _ => throw new System.ComponentModel.Win32Exception(2);
            launcher.Play(game);
            report.AppendLine($"start failed: changed={resolution.IsChanged} · {launcher.Message}");
            if (resolution.IsChanged || !launcher.MessageIsWarning)
            {
                problems.Add("a failed start left the resolution changed or said nothing");
            }

            // 4. The profile page's Play button.
            vm.ShowProfile(profile);
            report.AppendLine($"profile page: can play={vm.Profiles.SelectedCanPlay}");
            await Task.Delay(200);
            await Capture(window, outputDirectory, "profile-play");
            if (!vm.Profiles.SelectedCanPlay)
            {
                problems.Add("the profile page shows no Play button for a launchable game");
            }

            profile.Resolution.Clear();
        }
        finally
        {
            launcher.StartOverride = null;
            launcher.RemoveShortcut(game);
            vm.Profiles.Selected = vm.Profiles.DefaultProfile;
            vm.Profiles.DeleteForGame(game.Id);
            host.Games.RemoveCustom(game.Id);
        }

        await File.WriteAllTextAsync(Path.Combine(outputDirectory, "launch.txt"), report.ToString());
        if (problems.Count > 0)
        {
            throw new InvalidOperationException("Launch: " + string.Join("; ", problems));
        }
    }

    /// <summary>The sensitivity converter: CS2 → Valorant and back, the every-game table and a bad input.</summary>
    private static async Task CheckSensitivityAsync(AppHost host, Window window, string outputDirectory)
    {
        var vm = host.MainViewModel;
        var page = (SensitivityViewModel)vm.NavItems.First(n => n.Page is SensitivityViewModel).Page;
        var report = new System.Text.StringBuilder();
        var problems = new List<string>();
        vm.SelectedNav = vm.NavItems.First(n => n.Page == page);
        report.AppendLine($"games: {page.Games.Count} ({string.Join(", ", page.Games.Select(g => g.Id))})");

        page.FromGame = page.Games.FirstOrDefault(g => g.Id == "cs2");
        page.ToGame = page.Games.FirstOrDefault(g => g.Id == "valorant");
        page.DpiText = "800";
        page.SensitivityText = "1,0"; // a Turkish keyboard's decimal comma
        report.AppendLine($"cs2 1.0 @800 → valorant: {page.ResultText} · {page.TurnText} · {page.EdpiText}");
        if (page.ResultText != "0.314" || page.AllGames.Count != page.Games.Count)
        {
            problems.Add($"CS2 1.0 at 800 DPI should be 0.314 in Valorant, not {page.ResultText}");
        }

        await Task.Delay(200);
        await Capture(window, outputDirectory, "sensitivity-result");
        page.SwapCommand.Execute(null);
        report.AppendLine($"swapped: {page.FromGame?.Id} {page.SensitivityText} → {page.ToGame?.Id} {page.ResultText}");
        if (page.FromGame?.Id != "valorant" || page.ResultText != "0.999")
        {
            problems.Add($"swapping back should give 0.999 in CS2, not {page.ResultText}");
        }

        page.SensitivityText = "abc";
        report.AppendLine($"bad input: has result={page.HasResult} · {page.InputError}");
        if (page.HasResult || page.InputError.Length == 0)
        {
            problems.Add("a bad sensitivity gave a result");
        }

        page.SwapCommand.Execute(null);
        page.SensitivityText = "1";
        await File.WriteAllTextAsync(Path.Combine(outputDirectory, "sensitivity.txt"), report.ToString());
        if (problems.Count > 0)
        {
            throw new InvalidOperationException("Sensitivity: " + string.Join("; ", problems));
        }
    }

    private static async Task CheckResolutionAsync(AppHost host, Window window, string outputDirectory)
    {
        var report = new System.Text.StringBuilder();
        var problems = new List<string>();

        // Real API, read-only: the DEVMODE layout, the mode list and a test of the current mode.
        var api = new Core.Display.WindowsDisplayModeApi();
        var device = api.PrimaryDevice();
        var current = device is null ? null : api.Current(device);
        var modes = device is null ? [] : api.Modes(device);
        report.AppendLine($"real device: {device}, current: {current?.Mode} (fixed output {current?.FixedOutput}), modes: {modes.Count}");
        if (device is null || current is null || modes.Count == 0)
        {
            problems.Add("the real display modes could not be read");
        }
        else
        {
            var testCurrent = api.Test(device, current.Value.Mode, current.Value.FixedOutput);
            report.AppendLine($"real test of the current mode: {testCurrent}");
            if (testCurrent != Core.Display.DisplayModeService.DispChangeSuccessful)
            {
                problems.Add($"testing the current mode returned {testCurrent}");
            }

            var sizes = modes.Where(m => m.BitsPerPixel == current.Value.Mode.BitsPerPixel)
                .Select(m => $"{m.Width}×{m.Height}@{m.Frequency}").Distinct();
            report.AppendLine($"real modes: {string.Join(", ", sizes)}");
            foreach (var fourThree in modes.Where(m => m.BitsPerPixel == current.Value.Mode.BitsPerPixel
                         && Core.Display.DisplayModeService.AspectRatio(m.Width, m.Height) == "4:3" && m.Width >= 800)
                         .GroupBy(m => (m.Width, m.Height)).Select(g => g.MaxBy(m => m.Frequency)).Take(3))
            {
                report.AppendLine($"real test of {fourThree} stretched: {api.Test(device, fourThree, Core.Display.DisplayModeService.DmdfoStretch)}");
            }
        }

        // The page, on the simulated screen.
        var vm = host.MainViewModel;
        var page = (ResolutionViewModel)vm.NavItems.First(n => n.Page is ResolutionViewModel).Page;
        vm.SelectedNav = vm.NavItems.First(n => n.Page == page);
        report.AppendLine($"groups: {string.Join(" | ", page.Groups.Select(g => g.AspectRatio + ": " + string.Join(", ", g.Items.Select(i => i.SizeText))))}");
        var target = page.Groups.FirstOrDefault(g => g.AspectRatio == "4:3")?.Items.FirstOrDefault(i => !i.IsDesktop);
        if (target is null)
        {
            problems.Add("no 4:3 choice on the simulated screen");
        }
        else
        {
            var game = new Core.Models.GameDefinition { Id = "c-smoke-res", Name = "Smoke Game", Executables = ["smoke.exe"], IsCustom = true };
            var session = new Core.Detection.GameSession { Game = game, ProcessId = Environment.ProcessId, ExeName = "smoke.exe", Window = IntPtr.Zero };
            var gameProfile = vm.Profiles.GetOrCreateForGame(game); // no resolution of its own yet

            // 1. Not confirmed: back at once.
            page.ConfirmChange = () => false;
            page.ApplyCommand.Execute(target);
            report.AppendLine($"not confirmed: changed={page.IsChanged} · {page.StatusText}");
            if (page.IsChanged)
            {
                problems.Add("a change that was not confirmed stayed");
            }

            // 2. Confirmed, then a game runs and closes: the desktop comes back.
            page.ConfirmChange = () => true;
            target = page.Groups.First(g => g.AspectRatio == "4:3").Items.First(i => !i.IsDesktop);
            page.ApplyCommand.Execute(target);
            await Capture(window, outputDirectory, "resolution-applied");
            report.AppendLine($"applied: changed={page.IsChanged} · {page.CurrentText} · {page.StatusText}");
            page.OnGameStarted(session, gameProfile);
            page.OnGameStopped(session);
            report.AppendLine($"game closed: changed={page.IsChanged} · {page.StatusText}");
            if (page.Groups.SelectMany(g => g.Items).Count(i => i.IsActive) != 0 || page.IsChanged)
            {
                problems.Add("closing the game did not put the desktop resolution back");
            }

            // 3. Alt+Tab with "desktop resolution while Alt+Tabbed": this app's window stands in for the game.
            var settings = page.Settings;
            settings.ResolutionDesktopOnAltTab = true;
            target = page.Groups.First(g => g.AspectRatio == "4:3").Items.First(i => !i.IsDesktop);
            page.ApplyCommand.Execute(target);
            page.OnGameStarted(session, gameProfile);
            page.OnForegroundChanged(IntPtr.Zero); // something else in front
            await WaitUntil(() => !page.IsChanged);
            var outForAltTab = !page.IsChanged;
            var gameWindow = new System.Windows.Interop.WindowInteropHelper(window).Handle;
            page.OnForegroundChanged(gameWindow); // back in the "game"
            await WaitUntil(() => page.IsChanged);
            var backInGame = page.IsChanged;
            page.OnGameStopped(session);
            settings.ResolutionDesktopOnAltTab = false;
            report.AppendLine($"alt+tab: desktop while out={outForAltTab}, picked mode back in game={backInGame}, after game={page.IsChanged}");
            if (!outForAltTab || !backInGame || page.IsChanged)
            {
                problems.Add("the Alt+Tab option did not switch back and forth");
            }

            // 4. The game profile's own resolution (Profiles → Display): switched when the game starts, no question asked.
            vm.ShowProfile(gameProfile);
            vm.Profiles.SelectedTab = 5;
            vm.Profiles.SelectedResolution = "1280x960";
            vm.Profiles.Selected!.Resolution.Scaling = Core.Display.ModeScaling.Stretch;
            await Capture(window, outputDirectory, "profile-resolution");
            report.AppendLine($"profile choices: {vm.Profiles.ResolutionChoices.Count}, selected: {vm.Profiles.SelectedResolution}");
            page.ConfirmChange = () => throw new InvalidOperationException("a profile resolution must not ask");
            page.OnGameStarted(session, gameProfile);
            var profileApplied = page.IsChanged;
            report.AppendLine($"profile: changed={profileApplied} · {page.CurrentText} · {page.StatusText}");
            page.OnGameStopped(session);
            report.AppendLine($"profile game closed: changed={page.IsChanged} · {page.StatusText}");
            if (!profileApplied || page.IsChanged || vm.Profiles.SelectedResolution != "1280x960")
            {
                problems.Add("the game profile's resolution was not switched to and back");
            }

            vm.Profiles.SelectedResolution = "";
            vm.Profiles.SelectedTab = 0;
            vm.Profiles.Selected = vm.Profiles.DefaultProfile;
            page.ConfirmChange = null;
        }

        await File.WriteAllTextAsync(Path.Combine(outputDirectory, "resolution.txt"), report.ToString());
        if (problems.Count > 0)
        {
            throw new InvalidOperationException("Resolution: " + string.Join("; ", problems));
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

/// <summary>A 1080p screen in memory, so the smoke test never switches the real one.</summary>
internal sealed class SimulatedDisplayModeApi : Core.Display.IDisplayModeApi
{
    private static readonly Core.Display.DisplayMode Desktop = new(1920, 1080, 144, 32);

    private readonly List<Core.Display.DisplayMode> _modes =
    [
        Desktop, new(1920, 1080, 60, 32), new(1680, 1050, 60, 32), new(1600, 900, 144, 32), new(1440, 1080, 60, 32),
        new(1280, 1024, 75, 32), new(1280, 960, 60, 32), new(1280, 720, 144, 32), new(1024, 768, 60, 32),
        new(800, 600, 60, 32), new(640, 480, 60, 32),
    ];

    private (Core.Display.DisplayMode Mode, int FixedOutput) _current = (Desktop, 0);

    public string? PrimaryDevice() => @"\.\SIMULATED1";

    public (Core.Display.DisplayMode Mode, int FixedOutput)? Current(string device) => _current;

    public IReadOnlyList<Core.Display.DisplayMode> Modes(string device) => _modes;

    public int Test(string device, Core.Display.DisplayMode mode, int fixedOutput) => _modes.Contains(mode) ? 0 : -2;

    public int SetTemporary(string device, Core.Display.DisplayMode mode, int fixedOutput)
    {
        if (!_modes.Contains(mode))
        {
            return -2;
        }

        _current = (mode, fixedOutput);
        return 0;
    }

    public int ResetToSaved(string device)
    {
        _current = (Desktop, 0);
        return 0;
    }
}
