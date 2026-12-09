using GamerControlPanel.Core.Launch;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.Core.Tests;

public class LaunchTests
{
    private static readonly GameDefinition Cs2 = new() { Id = "cs2", Name = "Counter-Strike 2", Executables = ["cs2.exe"] };
    private static readonly GameDefinition Fortnite = new() { Id = "fortnite", Name = "Fortnite", Executables = ["FortniteClient-Win64-Shipping.exe"] };
    private static readonly GameDefinition Valorant = new() { Id = "valorant", Name = "Valorant", Executables = ["VALORANT-Win64-Shipping.exe"] };
    private static readonly GameDefinition Minecraft = new() { Id = "minecraft", Name = "Minecraft", Executables = ["javaw.exe"], WindowTitleContains = "Minecraft" };

    [Fact]
    public void KeyValues_reads_blocks_pairs_escapes_and_comments()
    {
        var root = KeyValues.Parse("""
            // comment
            "libraryfolders"
            {
                "0"
                {
                    "path"    "C:\\Program Files (x86)\\Steam"
                    "apps" { "730" "123" }
                }
                "1"  "D:\\SteamLibrary"
            }
            """);

        var folders = root["LibraryFolders"]!; // keys are case-insensitive
        Assert.Equal(@"C:\Program Files (x86)\Steam", folders["0"]!.Get("path"));
        Assert.Equal("123", folders["0"]!["apps"]!.Get("730"));
        Assert.Equal(@"D:\SteamLibrary", folders.Get("1"));
        Assert.Throws<FormatException>(() => KeyValues.Parse("\"a\" { \"b\" \"c\""));
    }

    [Fact]
    public void Steam_lists_fully_installed_games_in_every_library()
    {
        using var temp = new TempFolder();
        var steam = Path.Combine(temp.Path, "Steam");
        var library2 = Path.Combine(temp.Path, "SteamLibrary");
        var library3 = Path.Combine(temp.Path, "OldLibrary");
        Write(Path.Combine(steam, "steamapps", "libraryfolders.vdf"), $$"""
            "libraryfolders"
            {
                "contentstatsid" "123"
                "0" { "path" "{{Escape(steam)}}" }
                "1" { "path" "{{Escape(library2)}}" }
                "2" "{{Escape(library3)}}"
            }
            """);
        Manifest(steam, "730", "Counter-Strike 2", "Counter-Strike Global Offensive", 4);
        Manifest(library2, "570", "Dota 2", "dota 2 beta", 4);
        Manifest(library2, "440", "Team Fortress 2", "Team Fortress 2", 1030); // installed + update running: still playable (bit 4)
        Manifest(library3, "1172470", "Apex Legends", "Apex Legends", 2); // only partly downloaded
        Manifest(steam, "228980", "Steamworks Common Redistributables", "Steamworks Shared", 4);
        File.WriteAllText(Path.Combine(steam, "steamapps", "appmanifest_999.acf.tmp"), "half written");
        Directory.CreateDirectory(Path.Combine(steam, "steamapps", "common", "Counter-Strike Global Offensive"));
        Directory.CreateDirectory(Path.Combine(library2, "steamapps", "common", "dota 2 beta"));
        Directory.CreateDirectory(Path.Combine(library2, "steamapps", "common", "Team Fortress 2"));
        Directory.CreateDirectory(Path.Combine(library3, "steamapps", "common", "Apex Legends"));
        Directory.CreateDirectory(Path.Combine(steam, "steamapps", "common", "Steamworks Shared"));

        var installs = new SteamLibrary(steam).ReadInstalls();

        Assert.Equal(["steam://rungameid/440", "steam://rungameid/570", "steam://rungameid/730"],
            installs.Select(i => i.Target.FileOrUri).Order());
        Assert.All(installs, i => Assert.Equal(LaunchSource.Steam, i.Target.Source));
        Assert.Contains(installs, i => i.Title == "Counter-Strike 2" && i.InstallPath.EndsWith("Counter-Strike Global Offensive"));
    }

    [Fact]
    public void Steam_that_is_not_installed_lists_nothing()
    {
        using var temp = new TempFolder();
        Assert.False(new SteamLibrary(null).IsPresent);
        Assert.Empty(new SteamLibrary(Path.Combine(temp.Path, "nope")).ReadInstalls());
    }

    [Fact]
    public void Epic_lists_games_but_not_add_ons_or_unfinished_installs()
    {
        using var temp = new TempFolder();
        var manifests = Path.Combine(temp.Path, "Manifests");
        var fortnite = Path.Combine(temp.Path, "Fortnite");
        Directory.CreateDirectory(fortnite);
        Write(Path.Combine(manifests, "A.item"), $$"""
            { "DisplayName": "Fortnite", "AppName": "Fortnite", "CatalogNamespace": "fn", "CatalogItemId": "4fe75bbc5a674f4f9b356b5c90567da5",
              "MainGameAppName": "Fortnite", "InstallLocation": "{{Escape(fortnite)}}", "bIsIncompleteInstall": false }
            """);
        Write(Path.Combine(manifests, "B.item"), $$"""
            { "DisplayName": "Some DLC", "AppName": "dlc1", "MainGameAppName": "Fortnite", "InstallLocation": "{{Escape(fortnite)}}" }
            """);
        Write(Path.Combine(manifests, "C.item"), $$"""
            { "DisplayName": "Skin pack", "AppName": "skins", "AppCategories": ["addons"], "InstallLocation": "{{Escape(fortnite)}}" }
            """);
        Write(Path.Combine(manifests, "E.item"), $$"""
            { "DisplayName": "Engine plugin", "AppName": "plug", "AppCategories": ["plugins", "plugins/engine"], "CompatibleApps": ["UE_5.4"], "InstallLocation": "{{Escape(fortnite)}}" }
            """);
        Write(Path.Combine(manifests, "F.item"), $$"""
            { "DisplayName": "Launchable add-on", "AppName": "mode", "AppCategories": ["addons", "addons/launchable"], "InstallLocation": "{{Escape(fortnite)}}" }
            """);
        Write(Path.Combine(manifests, "D.item"), "{ not json");

        var installs = new EpicLibrary(manifests).ReadInstalls();

        Assert.Equal(["Fortnite", "Launchable add-on"], installs.Select(i => i.Title).Order());
        var install = installs.Single(i => i.Title == "Fortnite");
        Assert.Equal("com.epicgames.launcher://apps/fn%3A4fe75bbc5a674f4f9b356b5c90567da5%3AFortnite?action=launch&silent=true", install.Target.FileOrUri);
        Assert.Equal("com.epicgames.launcher://apps/Sugar?action=launch&silent=true", EpicLibrary.LaunchUri(null, null, "Sugar"));
    }

    [Fact]
    public void Riot_starts_each_product_through_the_riot_client()
    {
        using var temp = new TempFolder();
        var data = Path.Combine(temp.Path, "Riot Games");
        var client = Path.Combine(temp.Path, "Riot Client", "RiotClientServices.exe");
        var valorant = Path.Combine(temp.Path, "VALORANT");
        Write(client, "");
        Directory.CreateDirectory(valorant);
        Write(Path.Combine(data, "RiotClientInstalls.json"), $$"""{ "rc_default": "{{client.Replace('\\', '/')}}" }""");
        Write(Path.Combine(data, "Metadata", "valorant.live", "valorant.live.product_settings.yaml"),
            $"product_install_full_path: \"{valorant.Replace('\\', '/')}\"\nproduct_install_root: \"C:/\"\n");
        Write(Path.Combine(data, "Metadata", "riot_client", "riot_client.product_settings.yaml"), "product_install_full_path: \"C:/x\"\n");
        Write(Path.Combine(data, "Metadata", "league_of_legends.live", "league_of_legends.live.product_settings.yaml"),
            "product_install_full_path: \"C:/does/not/exist\"\n");

        var install = Assert.Single(new RiotLibrary(data).ReadInstalls());

        Assert.Equal(Path.GetFullPath(client), install.Target.FileOrUri);
        Assert.Equal("--launch-product=valorant --launch-patchline=live", install.Target.Arguments);
        Assert.Equal(Path.GetFullPath(valorant), install.InstallPath);
        Assert.False(new RiotLibrary(Path.Combine(temp.Path, "none")).IsPresent);
    }

    [Fact]
    public void Ubisoft_games_come_from_the_install_list_and_start_with_their_id()
    {
        using var temp = new TempFolder();
        var siege = Path.Combine(temp.Path, "Tom Clancy's Rainbow Six Siege");
        Directory.CreateDirectory(siege);
        var library = new UbisoftLibrary(() =>
        [
            ("635", siege.Replace(Path.DirectorySeparatorChar, '/') + "/"),
            ("46", Path.Combine(temp.Path, "uninstalled")),
            ("abc", siege),
        ]);

        var install = Assert.Single(library.ReadInstalls());

        Assert.Equal("uplay://launch/635", install.Target.FileOrUri);
        Assert.Equal(LaunchSource.Ubisoft, install.Target.Source);
        Assert.Equal(Path.GetFullPath(siege + Path.DirectorySeparatorChar), install.InstallPath);
        Assert.False(new UbisoftLibrary(() => []).IsPresent);
    }

    [Fact]
    public void Installed_games_are_matched_by_their_exe_in_the_install_folder()
    {
        using var temp = new TempFolder();
        var csFolder = Path.Combine(temp.Path, "Counter-Strike Global Offensive");
        var fnFolder = Path.Combine(temp.Path, "Fortnite");
        var other = Path.Combine(temp.Path, "Other");
        Write(Path.Combine(csFolder, "game", "bin", "win64", "cs2.exe"), "");
        Write(Path.Combine(fnFolder, "FortniteGame", "Binaries", "Win64", "FortniteClient-Win64-Shipping.exe"), "");
        Write(Path.Combine(other, "runtime", "bin", "javaw.exe"), ""); // a Java game is not "Minecraft"
        var library = new FakeLibrary(LaunchSource.Steam,
        [
            new StoreInstall("Counter-Strike 2", csFolder, new LaunchTarget(LaunchSource.Steam, "steam://rungameid/730")),
            new StoreInstall("Other", other, new LaunchTarget(LaunchSource.Steam, "steam://rungameid/1")),
        ]);
        var epic = new FakeLibrary(LaunchSource.Epic,
        [
            new StoreInstall("Fortnite", fnFolder, new LaunchTarget(LaunchSource.Epic, "com.epicgames.launcher://apps/Fortnite?action=launch&silent=true")),
            new StoreInstall("CS again", csFolder, new LaunchTarget(LaunchSource.Epic, "com.epicgames.launcher://apps/x")),
        ]);

        var found = new InstalledGameFinder([library, epic]).Find([Cs2, Fortnite, Valorant, Minecraft]);

        Assert.Equal(2, found.Count);
        Assert.Equal("steam://rungameid/730", found["cs2"].FileOrUri); // the first store wins
        Assert.Equal(LaunchSource.Epic, found["fortnite"].Source);
        Assert.False(found.ContainsKey("minecraft"));
    }

    [Fact]
    public void Shortcuts_are_saved_and_only_shortcuts_or_programs_are_accepted()
    {
        using var temp = new TempFolder();
        var paths = new AppPaths(temp.Path);
        paths.EnsureCreated();
        var store = new LaunchShortcutStore(paths);

        Assert.True(store.Set("overwatch", Path.Combine(temp.Path, "Overwatch.lnk")));
        Assert.True(store.Set("r6siege", Path.Combine(temp.Path, "Siege.url")));
        Assert.False(store.Set("cod", Path.Combine(temp.Path, "notes.txt")));
        store.Remove("r6siege");

        var reloaded = new LaunchShortcutStore(paths);
        Assert.Equal(Path.Combine(temp.Path, "Overwatch.lnk"), reloaded.Get("OVERWATCH"));
        Assert.Null(reloaded.Get("r6siege"));
        Assert.Null(reloaded.Get("cod"));
    }

    private static void Manifest(string library, string appId, string name, string installDir, int stateFlags) =>
        Write(Path.Combine(library, "steamapps", $"appmanifest_{appId}.acf"), $$"""
            "AppState"
            {
                "appid"       "{{appId}}"
                "name"        "{{name}}"
                "StateFlags"  "{{stateFlags}}"
                "installdir"  "{{installDir}}"
            }
            """);

    private static string Escape(string path) => path.Replace("\\", "\\\\");

    private static void Write(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    private sealed class FakeLibrary(LaunchSource source, IReadOnlyList<StoreInstall> installs) : IStoreLibrary
    {
        public LaunchSource Source => source;

        public bool IsPresent => true;

        public IReadOnlyList<StoreInstall> ReadInstalls() => installs;
    }
}
