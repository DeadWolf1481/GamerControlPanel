using GamerControlPanel.Core.Detection;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.Core.Tests;

public class GameCatalogTests
{
    private static readonly string ShippedList = Path.Combine(AppContext.BaseDirectory, "Data", "games.json");

    internal static GameCatalog LoadShipped(TempFolder temp)
    {
        var catalog = new GameCatalog(temp.File("custom-games.json"));
        using var stream = File.OpenRead(ShippedList);
        Assert.True(catalog.LoadBuiltIn(stream, "games.json"));
        return catalog;
    }

    [Fact]
    public void Shipped_list_has_the_twenty_games_with_source_and_date()
    {
        using var temp = new TempFolder();
        var catalog = LoadShipped(temp);

        Assert.Equal(20, catalog.All.Count);
        Assert.False(string.IsNullOrWhiteSpace(catalog.BuiltInSource));
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}$", catalog.BuiltInUpdated);
        foreach (var name in new[] { "Roblox", "PUBG", "League of Legends", "Valorant", "Counter-Strike 2", "Fortnite", "Grand Theft Auto V", "Minecraft", "Apex Legends", "Dota 2",
            "Marvel Rivals", "Overwatch", "Rainbow Six Siege", "Call of Duty", "Rocket League", "Rust", "Escape from Tarkov", "THE FINALS", "Battlefield 6", "ARC Raiders" })
        {
            Assert.Contains(catalog.All, g => g.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void No_exe_name_belongs_to_two_games()
    {
        using var temp = new TempFolder();
        var duplicates = LoadShipped(temp).All
            .SelectMany(g => g.Executables)
            .GroupBy(e => e, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key);
        Assert.Empty(duplicates);
    }

    [Fact]
    public void Only_minecraft_is_without_anti_cheat_and_uncertain_entries_explain_why()
    {
        using var temp = new TempFolder();
        var games = LoadShipped(temp).All;

        Assert.Equal(["minecraft"], games.Where(g => !g.AntiCheat).Select(g => g.Id));
        Assert.All(games.Where(g => g.IsLowConfidence), g => Assert.False(string.IsNullOrWhiteSpace(g.Note)));
    }

    [Theory]
    [InlineData("cs2.exe", "", "cs2")]
    [InlineData("CS2.EXE", "", "cs2")]                                       // case-insensitive
    [InlineData("VALORANT-WIN64-SHIPPING.EXE", "", "valorant")]                // Turkish-I safe
    [InlineData("javaw.exe", "Minecraft 1.21.4", "minecraft")]
    [InlineData("RustClient.exe", "", "rust")]
    [InlineData("Marvel-Win64-Shipping.exe", "", "marvelrivals")]
    [InlineData("Overwatch Launcher.exe", "", null)]                         // the launcher is not the game
    [InlineData("javaw.exe", "Some other Java tool", null)]                   // generic host
    [InlineData("notepad.exe", "", null)]
    public void Match_finds_the_right_game(string exe, string title, string? expectedId)
    {
        using var temp = new TempFolder();
        Assert.Equal(expectedId, LoadShipped(temp).Match(exe, () => title)?.Id);
    }

    [Fact]
    public void Custom_games_are_validated_saved_and_removed()
    {
        using var temp = new TempFolder();
        var catalog = LoadShipped(temp);

        Assert.Equal(AddGameError.NameMissing, catalog.AddCustom("  ", @"C:\Games\x.exe", true).Error);
        Assert.Equal(AddGameError.NameTooLong, catalog.AddCustom(new string('a', 65), @"C:\Games\x.exe", true).Error);
        Assert.Equal(AddGameError.NotAnExe, catalog.AddCustom("X", @"C:\Games\readme.txt", true).Error);
        Assert.Equal(AddGameError.AlreadyListed, catalog.AddCustom("My CS", @"D:\Steam\cs2.exe", true).Error);

        var (game, error) = catalog.AddCustom("Elden Ring", @"D:\Games\ELDEN RING\Game\eldenring.exe", antiCheat: true);
        Assert.Equal(AddGameError.None, error);
        Assert.NotNull(game);
        Assert.True(game.IsCustom);
        Assert.StartsWith("c-", game.Id);

        // Survives a restart
        var reloaded = LoadShipped(temp);
        var saved = Assert.Single(reloaded.All, g => g.IsCustom);
        Assert.Equal("Elden Ring", saved.Name);
        Assert.Equal(["eldenring.exe"], saved.Executables);
        Assert.Equal("Elden Ring", reloaded.Match("eldenring.exe", () => "")?.Name);

        Assert.True(reloaded.RemoveCustom(saved.Id));
        Assert.DoesNotContain(LoadShipped(temp).All, g => g.IsCustom);
    }

    [Theory]
    [InlineData(@"C:\Windows\explorer.exe", AddGameError.SystemProgram)]
    [InlineData("EXPLORER.EXE", AddGameError.SystemProgram)]
    [InlineData(@"C:\Program Files\Gamer Control Panel\GamerControlPanel.exe", AddGameError.SystemProgram)]
    [InlineData(@"C:\Program Files (x86)\Steam\steam.exe", AddGameError.Launcher)]
    [InlineData("steamwebhelper.exe", AddGameError.Launcher)]
    [InlineData(@"C:\Riot Games\Riot Client\RiotClientServices.exe", AddGameError.Launcher)]
    public void Windows_parts_and_launchers_cannot_be_added_as_games(string exe, AddGameError expected)
    {
        using var temp = new TempFolder();
        Assert.Equal(expected, LoadShipped(temp).AddCustom("Not a game", exe, antiCheat: true).Error);
    }

    [Fact]
    public void A_non_game_saved_by_an_older_version_is_removed_on_load()
    {
        using var temp = new TempFolder();
        File.WriteAllText(temp.File("custom-games.json"), """
            { "games": [
                { "id": "c-explorer", "name": "explorer", "executables": ["explorer.exe"] },
                { "id": "c-eldenrng", "name": "Elden Ring", "executables": ["eldenring.exe"] } ] }
            """);

        var catalog = LoadShipped(temp);

        Assert.Equal(["c-explorer"], catalog.RemovedNonGames);
        Assert.Null(catalog.Match("explorer.exe", () => ""));
        Assert.Equal("Elden Ring", catalog.Match("eldenring.exe", () => "")?.Name);
        Assert.Empty(LoadShipped(temp).RemovedNonGames); // the file was cleaned up
    }

    [Fact]
    public void Game_profiles_get_a_predictable_id_and_link_to_the_game()
    {
        var profile = ProfileRepository.CreateForGame("pubg", "PUBG: Battlegrounds", ["default"]);
        Assert.Equal("g-pubg", profile.Id);
        Assert.Equal("pubg", profile.GameId);
        Assert.Equal("PUBG: Battlegrounds", profile.Name);

        var second = ProfileRepository.CreateForGame("pubg", "PUBG", ["default", "g-pubg"]);
        Assert.NotEqual("g-pubg", second.Id);
        Assert.True(ProfileRepository.IsValidId(second.Id));
    }
}

public class GameWatcherTests
{
    private sealed class FakeDesktop : IDesktopInspector
    {
        public List<ProcessEntry> Processes { get; } = [];

        public Dictionary<IntPtr, (int Pid, string Title)> Windows { get; } = [];

        public int ProcessListReads { get; private set; }

        public IReadOnlyList<ProcessEntry> GetProcesses()
        {
            ProcessListReads++;
            return Processes.ToList();
        }

        public int GetWindowProcessId(IntPtr window) => Windows.TryGetValue(window, out var w) ? w.Pid : 0;

        public string GetWindowTitle(IntPtr window) => Windows.TryGetValue(window, out var w) ? w.Title : "";

        public bool IsWindowAlive(IntPtr window) => Windows.ContainsKey(window);

        public IntPtr FindMainWindow(int processId) => Windows.FirstOrDefault(w => w.Value.Pid == processId).Key;

        public void Launch(int pid, string exe, IntPtr window, string title = "")
        {
            Processes.Add(new ProcessEntry(pid, exe));
            Windows[window] = (pid, title);
        }

        public void Kill(int pid)
        {
            Processes.RemoveAll(p => p.ProcessId == pid);
            foreach (var key in Windows.Where(w => w.Value.Pid == pid).Select(w => w.Key).ToList())
            {
                Windows.Remove(key);
            }
        }
    }

    private static (GameWatcher Watcher, FakeDesktop Desktop, List<string> Events) Create(TempFolder temp)
    {
        var desktop = new FakeDesktop();
        var watcher = new GameWatcher(GameCatalogTests.LoadShipped(temp), desktop, TimeSpan.FromHours(1));
        var events = new List<string>();
        watcher.GameStarted += (_, s) => events.Add("start:" + s.Game.Id);
        watcher.GameStopped += (_, s) => events.Add("stop:" + s.Game.Id);
        return (watcher, desktop, events);
    }

    [Fact]
    public void Foreground_game_starts_a_session_and_exit_ends_it()
    {
        using var temp = new TempFolder();
        var (watcher, desktop, events) = Create(temp);
        using var _ = watcher;

        desktop.Launch(100, "explorer.exe", 1);
        watcher.OnForegroundChanged(1);
        Assert.Null(watcher.Current);

        desktop.Launch(200, "TslGame.exe", 2);
        watcher.OnForegroundChanged(2);
        Assert.Equal("pubg", watcher.Current?.Game.Id);

        // Alt-tab away: the game keeps running, the session stays.
        watcher.OnForegroundChanged(1);
        watcher.CheckSession();
        Assert.Equal("pubg", watcher.Current?.Game.Id);

        desktop.Kill(200);
        watcher.CheckSession();
        Assert.Null(watcher.Current);
        Assert.Equal(["start:pubg", "stop:pubg"], events);
    }

    [Fact]
    public void A_recreated_game_window_does_not_end_the_session()
    {
        using var temp = new TempFolder();
        var (watcher, desktop, events) = Create(temp);
        using var _ = watcher;

        desktop.Launch(300, "cs2.exe", 10);
        watcher.OnForegroundChanged(10);

        desktop.Windows.Remove(10);           // e.g. switching to fullscreen re-creates the window
        desktop.Windows[11] = (300, "Counter-Strike 2");
        watcher.CheckSession();

        Assert.Equal("cs2", watcher.Current?.Game.Id);
        Assert.Equal((IntPtr)11, watcher.Current?.Window);
        Assert.Equal(["start:cs2"], events);
    }

    [Fact]
    public void While_the_game_window_exists_the_check_does_not_read_the_process_list()
    {
        using var temp = new TempFolder();
        var (watcher, desktop, _) = Create(temp);
        using var __ = watcher;

        desktop.Launch(400, "dota2.exe", 20);
        watcher.OnForegroundChanged(20);
        var reads = desktop.ProcessListReads;

        for (var i = 0; i < 100; i++)
        {
            watcher.CheckSession();
        }

        Assert.Equal(reads, desktop.ProcessListReads);
    }

    [Fact]
    public void Java_is_only_minecraft_when_the_title_says_so()
    {
        using var temp = new TempFolder();
        var (watcher, desktop, _) = Create(temp);
        using var __ = watcher;

        desktop.Launch(500, "javaw.exe", 30, "Some IDE");
        watcher.OnForegroundChanged(30);
        Assert.Null(watcher.Current);

        desktop.Launch(501, "javaw.exe", 31, "Minecraft 1.21.4");
        watcher.OnForegroundChanged(31);
        Assert.Equal("minecraft", watcher.Current?.Game.Id);
    }

    [Fact]
    public void A_game_already_running_at_start_up_is_found()
    {
        using var temp = new TempFolder();
        var (watcher, desktop, events) = Create(temp);
        using var _ = watcher;

        desktop.Launch(1, "explorer.exe", 1);
        desktop.Launch(600, "RobloxPlayerBeta.exe", 40);
        watcher.ScanRunningGames();

        Assert.Equal(["start:roblox"], events);
    }

    [Fact]
    public void An_unknown_program_in_front_is_remembered_so_it_can_be_added()
    {
        using var temp = new TempFolder();
        var (watcher, desktop, _) = Create(temp);
        using var __ = watcher;

        desktop.Launch(800, "TslGame_Custom.exe", 60, "PUBG: BATTLEGROUNDS");
        watcher.OnForegroundChanged(60);

        Assert.Null(watcher.Current);
        Assert.Equal(new ForegroundApp("TslGame_Custom.exe", "PUBG: BATTLEGROUNDS"), watcher.LastUnknownForeground);

        desktop.Launch(801, "cs2.exe", 61);
        watcher.OnForegroundChanged(61); // a known game does not overwrite it
        Assert.Equal("TslGame_Custom.exe", watcher.LastUnknownForeground?.ExeName);
    }

    [Fact]
    public void The_desktop_is_never_offered_as_an_unrecognized_game()
    {
        using var temp = new TempFolder();
        var (watcher, desktop, _) = Create(temp);
        using var __ = watcher;

        desktop.Launch(900, "TslGame_Custom.exe", 70, "PUBG");
        watcher.OnForegroundChanged(70);
        desktop.Launch(901, "explorer.exe", 71, "");  // clicking the desktop or taskbar
        watcher.OnForegroundChanged(71);

        Assert.Equal("TslGame_Custom.exe", watcher.LastUnknownForeground?.ExeName);
    }

    [Fact]
    public void A_second_game_does_not_replace_the_running_one()
    {
        using var temp = new TempFolder();
        var (watcher, desktop, events) = Create(temp);
        using var _ = watcher;

        desktop.Launch(700, "cs2.exe", 50);
        desktop.Launch(701, "dota2.exe", 51);
        watcher.OnForegroundChanged(50);
        watcher.OnForegroundChanged(51);

        Assert.Equal("cs2", watcher.Current?.Game.Id);
        Assert.Equal(["start:cs2"], events);
    }
}
