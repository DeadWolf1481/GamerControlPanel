using System.Diagnostics;
using GamerControlPanel.Core.Boost;
using GamerControlPanel.Core.Detection;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Platform;
using GamerControlPanel.Core.Restore;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.Core.Tests;

public class BestModeOptionsTests
{
    [Theory]
    [InlineData("explorer.exe")]          // the desktop
    [InlineData("steam.exe")]             // launchers keep the game running
    [InlineData("EpicGamesLauncher.exe")]
    [InlineData("vgc.exe")]               // Riot Vanguard
    [InlineData("BEService.exe")]         // BattlEye
    [InlineData("EasyAntiCheat_EOS.exe")]
    [InlineData("SomeGame_AntiCheat.exe")]
    [InlineData("MsMpEng.exe")]           // Microsoft Defender
    [InlineData("audiodg.exe")]
    [InlineData("GamerControlPanel.exe")]
    [InlineData("")]
    public void Protected_programs_are_never_touched(string exe)
    {
        Assert.True(ProtectedProcesses.IsProtected(exe));
        Assert.False(new BestModeOptions().SetAction(exe, BackgroundAppAction.Close));
    }

    [Theory]
    [InlineData("Discord.exe")]
    [InlineData("Spotify.exe")]
    [InlineData("chrome.exe")]
    [InlineData("research.exe")] // contains "esea" but is not the ESEA client
    public void Ordinary_apps_can_be_chosen(string exe)
    {
        Assert.False(ProtectedProcesses.IsProtected(exe));
        var options = new BestModeOptions();
        Assert.True(options.SetAction(exe, BackgroundAppAction.Lower));
        Assert.Equal(BackgroundAppAction.Lower, options.GetAction(exe.ToUpperInvariant()));

        options.SetAction(exe, BackgroundAppAction.None); // "leave alone" removes it from the list
        Assert.Empty(options.Apps);
    }

    [Fact]
    public void Normalize_drops_broken_duplicate_and_protected_entries()
    {
        var options = new BestModeOptions
        {
            Apps =
            [
                new() { ExeName = "Discord.exe", Action = BackgroundAppAction.Lower },
                new() { ExeName = "discord.EXE", Action = BackgroundAppAction.Close }, // later entry wins
                new() { ExeName = "explorer.exe", Action = BackgroundAppAction.Close },
                new() { ExeName = @"..\evil.exe", Action = BackgroundAppAction.Close },
                new() { ExeName = "notes.txt", Action = BackgroundAppAction.Close },
                new() { ExeName = "Spotify.exe", Action = BackgroundAppAction.None },
                new() { ExeName = "Spotify.exe", Action = (BackgroundAppAction)42 },
                null!,
            ],
        };

        options.Normalize();

        var rule = Assert.Single(options.Apps);
        Assert.Equal("discord.EXE", rule.ExeName);
        Assert.Equal(BackgroundAppAction.Close, rule.Action);
    }

    [Fact]
    public void Choices_are_saved_with_the_settings()
    {
        using var temp = new TempFolder();
        var paths = new AppPaths(temp.Path);
        paths.EnsureCreated();
        var service = new SettingsService(paths);
        service.Current.BestMode.CleanTemp = true;
        service.Current.BestMode.SetAction("Discord.exe", BackgroundAppAction.Close);
        Assert.True(service.TrySave());

        var loaded = new SettingsService(paths).Current.BestMode;

        Assert.True(loaded.CleanTemp);
        Assert.Equal(BackgroundAppAction.Close, loaded.GetAction("Discord.exe"));
        Assert.Equal(["Discord.exe"], BestModePlan.From(loaded).CloseExes);
    }
}

public class PowerModeTests
{
    private sealed class FakePowerApi : IPowerApi
    {
        public Guid? Active { get; set; } = PowerModeService.BalancedScheme;
        public bool HasPowerMode { get; set; } = true;
        public bool HasHighPerformance { get; set; }
        public Guid PluggedIn { get; set; } = Guid.Empty; // Balanced mode
        public Guid OnBattery { get; set; } = Guid.Empty;

        public Guid? GetActiveScheme() => Active;

        public bool SetActiveScheme(Guid scheme)
        {
            Active = scheme;
            return true;
        }

        public bool SchemeExists(Guid scheme) => scheme == PowerModeService.HighPerformanceScheme ? HasHighPerformance : scheme == PowerModeService.BalancedScheme;

        public bool TryGetPowerMode(out Guid pluggedIn, out Guid onBattery)
        {
            pluggedIn = PluggedIn;
            onBattery = OnBattery;
            return HasPowerMode;
        }

        public bool SetPowerMode(Guid pluggedIn, Guid onBattery)
        {
            PluggedIn = pluggedIn;
            OnBattery = onBattery;
            return true;
        }
    }

    private static readonly Guid BestEfficiency = new("961cc777-2547-4f9d-8174-7d86181b8a7a");

    [Fact]
    public void Balanced_plan_gets_best_performance_and_goes_back()
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("j.json"));
        var api = new FakePowerApi { OnBattery = BestEfficiency };
        var power = new PowerModeService(journal, api);

        var step = power.Apply();

        Assert.Equal(BestModeResult.Applied, step.Result);
        Assert.Equal(PowerModeService.BestPerformanceMode, api.PluggedIn);
        Assert.Equal(PowerModeService.BestPerformanceMode, api.OnBattery);
        Assert.Single(journal.Entries);

        var report = new RestoreCoordinator(journal, [power]).RestoreAll();

        Assert.Equal(1, report.Restored);
        Assert.Equal(Guid.Empty, api.PluggedIn);
        Assert.Equal(BestEfficiency, api.OnBattery);
        Assert.False(journal.HasPending);
    }

    [Fact]
    public void Nothing_is_recorded_when_already_set()
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("j.json"));
        var api = new FakePowerApi { PluggedIn = PowerModeService.BestPerformanceMode, OnBattery = PowerModeService.BestPerformanceMode };

        Assert.Equal(BestModeResult.AlreadyOn, new PowerModeService(journal, api).Apply().Result);
        Assert.Equal(BestModeResult.AlreadyOn, new PowerModeService(journal, new FakePowerApi { Active = PowerModeService.HighPerformanceScheme }).Apply().Result);
        Assert.False(journal.HasPending);
    }

    [Fact]
    public void A_mode_the_user_changed_meanwhile_is_kept()
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("j.json"));
        var api = new FakePowerApi();
        var power = new PowerModeService(journal, api);
        power.Apply();

        api.PluggedIn = BestEfficiency; // the user picked another mode in Windows Settings
        new RestoreCoordinator(journal, [power]).RestoreAll();

        Assert.Equal(BestEfficiency, api.PluggedIn); // kept
        Assert.Equal(Guid.Empty, api.OnBattery);     // ours: put back
    }

    [Fact]
    public void Another_plan_switches_to_high_performance_if_it_exists()
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("j.json"));
        var powerSaver = new Guid("a1841308-3541-4fab-bc81-f71556f20b4a");
        var api = new FakePowerApi { Active = powerSaver, HasHighPerformance = true };
        var power = new PowerModeService(journal, api);

        Assert.Equal(BestModeResult.Applied, power.Apply().Result);
        Assert.Equal(PowerModeService.HighPerformanceScheme, api.Active);

        new RestoreCoordinator(journal, [power]).RestoreAll();
        Assert.Equal(powerSaver, api.Active);

        var noPlan = new FakePowerApi { Active = powerSaver, HasHighPerformance = false };
        Assert.Equal(BestModeResult.NotAvailable, new PowerModeService(journal, noPlan).Apply().Result);
    }

    [Fact]
    public void A_crashed_session_is_restored_at_the_next_start()
    {
        using var temp = new TempFolder();
        var path = temp.File("j.json");
        var api = new FakePowerApi();
        new PowerModeService(new RestoreJournal(path), api).Apply(); // app "crashes" here

        var journal = new RestoreJournal(path); // next start
        var report = new RestoreCoordinator(journal, [new PowerModeService(journal, api)]).RestoreAll();

        Assert.Equal(1, report.Restored);
        Assert.Equal(Guid.Empty, api.PluggedIn);
    }
}

public class WindowsGameModeTests
{
    private sealed class FakeStore : IGameModeStore
    {
        public int? Value { get; set; }

        public int? Read() => Value;

        public void Write(int value) => Value = value;
    }

    [Theory]
    [InlineData(null)] // never set = on (the Windows default)
    [InlineData(1)]
    public void Game_mode_that_is_on_is_left_alone(int? value)
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("j.json"));
        var store = new FakeStore { Value = value };

        Assert.Equal(BestModeResult.AlreadyOn, new WindowsGameModeSetting(journal, store).Apply().Result);
        Assert.Equal(value, store.Value);
        Assert.False(journal.HasPending);
    }

    [Fact]
    public void Game_mode_turned_off_by_the_user_is_turned_on_then_off_again()
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("j.json"));
        var store = new FakeStore { Value = 0 };
        var setting = new WindowsGameModeSetting(journal, store);

        Assert.Equal(BestModeResult.Applied, setting.Apply().Result);
        Assert.Equal(1, store.Value);

        new RestoreCoordinator(journal, [setting]).RestoreAll();
        Assert.Equal(0, store.Value);
        Assert.False(journal.HasPending);
    }
}

/// <summary>Uses real (harmless) child processes: "ping" waiting on localhost.</summary>
public sealed class ProcessBoostTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly List<Process> _children = [];
    private readonly int _session = Process.GetCurrentProcess().SessionId;

    public void Dispose()
    {
        foreach (var child in _children)
        {
            try
            {
                if (!child.HasExited)
                {
                    child.Kill();
                }
            }
            catch (InvalidOperationException)
            {
            }

            child.Dispose();
        }

        _temp.Dispose();
    }

    private Process StartPing()
    {
        var process = Process.Start(new ProcessStartInfo("ping.exe", "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;
        _children.Add(process);
        return process;
    }

    private static IReadOnlyList<ProcessEntry> Processes() => new WindowsDesktopInspector().GetProcesses();

    [Fact]
    public void Chosen_apps_are_lowered_and_put_back()
    {
        var ping = StartPing();
        var journal = new RestoreJournal(_temp.File("j.json"));
        var priority = new ProcessPriorityService(journal);

        var step = priority.LowerApps(["PING.EXE"], Processes(), _session);

        Assert.Equal(BestModeResult.Applied, step.Result);
        ping.Refresh();
        Assert.Equal(ProcessPriorityClass.BelowNormal, ping.PriorityClass);

        new RestoreCoordinator(journal, [priority]).RestoreAll();
        ping.Refresh();
        Assert.Equal(ProcessPriorityClass.Normal, ping.PriorityClass);
        Assert.False(journal.HasPending);
    }

    [Fact]
    public void Apps_not_chosen_or_not_running_are_not_touched()
    {
        var ping = StartPing();
        var priority = new ProcessPriorityService(new RestoreJournal(_temp.File("j.json")));

        Assert.Equal(BestModeResult.NothingToDo, priority.LowerApps([], Processes(), _session).Result);
        Assert.Equal(BestModeResult.NothingToDo, priority.LowerApps(["not-running-app.exe"], Processes(), _session).Result);
        ping.Refresh();
        Assert.Equal(ProcessPriorityClass.Normal, ping.PriorityClass);
    }

    [Fact]
    public void Game_priority_is_never_changed_for_anti_cheat_games()
    {
        var ping = StartPing();
        var journal = new RestoreJournal(_temp.File("j.json"));
        var priority = new ProcessPriorityService(journal);
        var game = new BestModeGame(ping.Id, "PING.EXE", "Test game", AntiCheat: true, RaisePriority: true, GamePriorityLevel.High);

        Assert.Equal(BestModeResult.NotAllowed, priority.RaiseGame(game).Result);
        ping.Refresh();
        Assert.Equal(ProcessPriorityClass.Normal, ping.PriorityClass);
        Assert.False(journal.HasPending);

        Assert.Equal(BestModeResult.Applied, priority.RaiseGame(game with { AntiCheat = false, Priority = GamePriorityLevel.AboveNormal }).Result);
        ping.Refresh();
        Assert.Equal(ProcessPriorityClass.AboveNormal, ping.PriorityClass);

        new RestoreCoordinator(journal, [priority]).RestoreAll();
        ping.Refresh();
        Assert.Equal(ProcessPriorityClass.Normal, ping.PriorityClass);
    }

    [Fact]
    public void A_new_process_with_a_reused_id_is_not_changed_on_restore()
    {
        var ping = StartPing();
        var journal = new RestoreJournal(_temp.File("j.json"));
        var priority = new ProcessPriorityService(journal);
        priority.LowerApps(["PING.EXE"], Processes(), _session);

        // Pretend the recorded process was a different one (other start time).
        var entry = Assert.Single(journal.Entries);
        journal.Complete(entry.Key);
        var forged = entry.Payload.Replace("\"creationTime\": ", "\"creationTime\": 1", StringComparison.Ordinal);
        Assert.NotEqual(entry.Payload, forged);
        journal.Record(new RestoreEntry { Key = entry.Key, Category = entry.Category, Payload = forged });

        new RestoreCoordinator(journal, [priority]).RestoreAll();
        ping.Refresh();
        Assert.Equal(ProcessPriorityClass.BelowNormal, ping.PriorityClass); // left alone
        Assert.False(journal.HasPending);
    }

    [Fact]
    public void Chosen_apps_are_closed_even_if_they_have_no_window()
    {
        var ping = StartPing();
        var (step, closed) = new AppCloser().Close(["ping.exe"], Processes(), _session, TimeSpan.FromMilliseconds(300));

        Assert.Equal(BestModeResult.Applied, step.Result);
        Assert.True(ping.WaitForExit(3000));
        var app = Assert.Single(closed);
        Assert.EndsWith("ping.exe", app.Path, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Reopen_reports_apps_that_cannot_be_started()
    {
        var step = AppCloser.Reopen([new ClosedApp("gone.exe", @"C:\does\not\exist\gone.exe")], Processes());
        Assert.Equal(BestModeResult.Failed, step.Result);

        var running = AppCloser.Reopen([new ClosedApp("svchost.exe", @"C:\Windows\System32\svchost.exe")], Processes());
        Assert.Equal(BestModeResult.NothingToDo, running.Result); // already running: not started twice
    }
}

public class SystemCleanupTests
{
    [Fact]
    public void Only_old_files_in_the_temp_folder_are_deleted()
    {
        using var temp = new TempFolder();
        var root = Directory.CreateDirectory(temp.File("Temp")).FullName;
        var old = Path.Combine(root, "old.tmp");
        var fresh = Path.Combine(root, "fresh.tmp");
        var oldFolder = Directory.CreateDirectory(Path.Combine(root, "old-folder")).FullName;
        File.WriteAllBytes(old, new byte[2048]);
        File.WriteAllBytes(fresh, new byte[10]);
        var twoDaysAgo = DateTime.UtcNow.AddDays(-2);
        File.SetCreationTimeUtc(old, twoDaysAgo);
        File.SetLastWriteTimeUtc(old, twoDaysAgo);
        Directory.SetLastWriteTimeUtc(oldFolder, twoDaysAgo);

        var step = SystemCleanup.CleanTemp(root);

        Assert.Equal(BestModeResult.Applied, step.Result);
        Assert.Equal(1, step.Count);
        Assert.Equal(2048, step.Bytes);
        Assert.False(File.Exists(old));
        Assert.True(File.Exists(fresh));
        Assert.False(Directory.Exists(oldFolder));
    }

    [Fact]
    public void Folders_that_are_not_a_temp_folder_are_refused()
    {
        using var temp = new TempFolder();
        Assert.False(SystemCleanup.IsSafeTempFolder(@"C:\"));
        Assert.False(SystemCleanup.IsSafeTempFolder(Environment.GetFolderPath(Environment.SpecialFolder.Windows)));
        Assert.False(SystemCleanup.IsSafeTempFolder(temp.Path)); // not named "Temp"
        Assert.Equal(BestModeResult.NotAvailable, SystemCleanup.CleanTemp(temp.Path).Result);
        Assert.True(SystemCleanup.IsSafeTempFolder(Path.GetTempPath()));
    }

    [Fact]
    public void Standby_purge_needs_administrator_rights()
    {
        if (Elevation.IsElevated)
        {
            return; // covered when the tests run as a normal user
        }

        Assert.Equal(BestModeResult.NeedsAdmin, SystemCleanup.PurgeStandbyList().Result);
    }
}

public class BestModeServiceTests
{
    private sealed class NoProcesses : IDesktopInspector
    {
        public IReadOnlyList<ProcessEntry> GetProcesses() => [];

        public int GetWindowProcessId(IntPtr window) => 0;

        public string GetWindowTitle(IntPtr window) => "";

        public bool IsWindowAlive(IntPtr window) => false;

        public IntPtr FindMainWindow(int processId) => IntPtr.Zero;
    }

    private sealed class Store : IGameModeStore
    {
        public int? Value { get; set; } = 0;

        public int? Read() => Value;

        public void Write(int value) => Value = value;
    }

    private sealed class Power : IPowerApi
    {
        public Guid Mode { get; set; }

        public Guid? GetActiveScheme() => PowerModeService.BalancedScheme;

        public bool SetActiveScheme(Guid scheme) => true;

        public bool SchemeExists(Guid scheme) => false;

        public bool TryGetPowerMode(out Guid pluggedIn, out Guid onBattery)
        {
            pluggedIn = onBattery = Mode;
            return true;
        }

        public bool SetPowerMode(Guid pluggedIn, Guid onBattery)
        {
            Mode = pluggedIn;
            return true;
        }
    }

    private static readonly BestModePlan PowerAndGameMode = new(
        PowerMode: true, GameMode: true, LowerApps: true, CloseApps: true, ReopenClosedApps: true,
        CleanTemp: false, PurgeStandby: false, LowerExes: [], CloseExes: []);

    [Fact]
    public void Turning_off_puts_back_everything_and_only_best_mode_changes()
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("j.json"));
        var api = new Power();
        var store = new Store();
        var power = new PowerModeService(journal, api);
        var gameMode = new WindowsGameModeSetting(journal, store);
        var priority = new ProcessPriorityService(journal);
        var restore = new RestoreCoordinator(journal, [power, gameMode, priority]);
        journal.Record(new RestoreEntry { Key = "gamma:test", Category = "gamma", Payload = "{}" }); // display: not ours
        var service = new BestModeService(restore, power, gameMode, priority, new NoProcesses());

        var on = service.Activate(PowerAndGameMode, null, new HashSet<string>());

        Assert.True(service.IsActive);
        Assert.Contains(on, s => s is { Item: BestModeItem.PowerMode, Result: BestModeResult.Applied });
        Assert.Contains(on, s => s is { Item: BestModeItem.GameMode, Result: BestModeResult.Applied });
        Assert.Contains(on, s => s is { Item: BestModeItem.LowerApps, Result: BestModeResult.NothingToDo });
        Assert.Equal(3, journal.Entries.Count);

        var off = service.Deactivate();

        Assert.False(service.IsActive);
        var restored = Assert.Single(off);
        Assert.Equal(BestModeResult.Applied, restored.Result);
        Assert.Equal(2, restored.Count);
        Assert.Equal(Guid.Empty, api.Mode);
        Assert.Equal(0, store.Value);
        Assert.Equal("gamma:test", Assert.Single(journal.Entries).Key); // the display entry stays
    }

    [Fact]
    public void After_shutdown_nothing_is_changed_any_more()
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("j.json"));
        var api = new Power();
        var power = new PowerModeService(journal, api);
        var gameMode = new WindowsGameModeSetting(journal, new Store());
        var priority = new ProcessPriorityService(journal);
        var service = new BestModeService(new RestoreCoordinator(journal, [power, gameMode, priority]), power, gameMode, priority, new NoProcesses());

        service.Activate(PowerAndGameMode, null, new HashSet<string>());
        service.ShutDown(); // app exit: everything back

        Assert.False(service.IsActive);
        Assert.Equal(Guid.Empty, api.Mode);
        Assert.Empty(service.Activate(PowerAndGameMode, null, new HashSet<string>()));
        Assert.Equal(Guid.Empty, api.Mode);
        Assert.False(journal.HasPending);
    }
}

/// <summary>Changes the real Windows power mode for a moment and puts it back. Opt-in (GCP_INTEGRATION=1).</summary>
public class BestModeIntegrationTests
{
    [IntegrationFact]
    public void The_real_power_mode_is_set_and_restored()
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("j.json"));
        var api = new WindowsPowerApi();
        var schemeBefore = api.GetActiveScheme();
        Assert.True(api.TryGetPowerMode(out var acBefore, out var dcBefore) || schemeBefore != PowerModeService.BalancedScheme);
        var power = new PowerModeService(journal, api);

        var step = power.Apply();
        try
        {
            Assert.NotEqual(BestModeResult.Failed, step.Result);
            if (step.Result == BestModeResult.Applied && schemeBefore == PowerModeService.BalancedScheme)
            {
                Assert.True(api.TryGetPowerMode(out var ac, out var dc));
                Assert.Equal(PowerModeService.BestPerformanceMode, ac);
                Assert.Equal(PowerModeService.BestPerformanceMode, dc);
            }
        }
        finally
        {
            new RestoreCoordinator(journal, [power]).RestoreAll();
        }

        Assert.Equal(schemeBefore, api.GetActiveScheme());
        if (api.TryGetPowerMode(out var acAfter, out var dcAfter))
        {
            Assert.Equal(acBefore, acAfter);
            Assert.Equal(dcBefore, dcAfter);
        }
    }

    [IntegrationFact]
    public void The_real_game_mode_setting_can_be_read()
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("j.json"));
        var store = new RegistryGameModeStore();
        var before = store.Read();

        var step = new WindowsGameModeSetting(journal, store).Apply();
        new RestoreCoordinator(journal, [new WindowsGameModeSetting(journal, store)]).RestoreAll();

        Assert.Equal(before == 0 ? BestModeResult.Applied : BestModeResult.AlreadyOn, step.Result);
        Assert.Equal(before, store.Read());
    }
}
