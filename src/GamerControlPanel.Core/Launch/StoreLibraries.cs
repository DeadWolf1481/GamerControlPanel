using System.Text.Json;
using GamerControlPanel.Core.Diagnostics;
using Microsoft.Win32;

namespace GamerControlPanel.Core.Launch;

/// <summary>
/// Steam: libraryfolders.vdf lists the library folders, each has steamapps\appmanifest_&lt;id&gt;.acf
/// per installed game. Started with steam://rungameid/&lt;id&gt;, like Steam's own desktop shortcuts.
/// </summary>
public sealed class SteamLibrary : IStoreLibrary
{
    /// <summary>appmanifest StateFlags bit: fully installed.</summary>
    private const int StateFullyInstalled = 4;

    /// <summary>Not games: Steamworks Common Redistributables, Source SDK Base 2007, Steam Linux Runtime.</summary>
    private static readonly HashSet<string> NotGames = ["228980", "221410", "1070560"];

    private readonly string? _steamPath;

    public SteamLibrary(string? steamPath)
    {
        _steamPath = steamPath;
    }

    public LaunchSource Source => LaunchSource.Steam;

    public bool IsPresent => _steamPath is not null && Directory.Exists(Path.Combine(_steamPath, "steamapps"));

    /// <summary>Steam's folder from the registry (HKCU\Software\Valve\Steam, SteamPath), or null.</summary>
    public static string? FindSteamPath()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (key?.GetValue("SteamPath") is string path && path.Length > 0)
            {
                return Path.GetFullPath(path.Replace('/', Path.DirectorySeparatorChar));
            }

            using var machine = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam");
            return machine?.GetValue("InstallPath") is string installPath && installPath.Length > 0 ? Path.GetFullPath(installPath) : null;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    public IReadOnlyList<StoreInstall> ReadInstalls()
    {
        if (!IsPresent)
        {
            return [];
        }

        var installs = new List<StoreInstall>();
        var seen = new HashSet<string>();
        foreach (var library in LibraryFolders())
        {
            var steamApps = Path.Combine(library, "steamapps");
            if (!Directory.Exists(steamApps))
            {
                continue;
            }

            // Only *.acf: Steam leaves *.acf.tmp files while writing.
            foreach (var manifest in SafeFiles(steamApps, "appmanifest_*.acf").Where(f => f.EndsWith(".acf", StringComparison.OrdinalIgnoreCase)))
            {
                var install = ReadManifest(steamApps, manifest);
                if (install is not null && seen.Add(install.Target.FileOrUri))
                {
                    installs.Add(install);
                }
            }
        }

        return installs;
    }

    /// <summary>Steam's own folder and every library in libraryfolders.vdf (new and old format).</summary>
    internal IEnumerable<string> LibraryFolders()
    {
        var folders = new List<string> { _steamPath! };
        var file = Path.Combine(_steamPath!, "steamapps", "libraryfolders.vdf");
        if (!File.Exists(file))
        {
            file = Path.Combine(_steamPath!, "config", "libraryfolders.vdf"); // older Steam
        }
        try
        {
            if (File.Exists(file) && KeyValues.Parse(File.ReadAllText(file))["libraryfolders"] is { } root)
            {
                foreach (var (name, entry) in root.Children)
                {
                    if (!int.TryParse(name, out _))
                    {
                        continue; // "contentstatsid" and the like
                    }

                    // New format: "0" { "path" "D:\\SteamLibrary" ... }; old format: "1" "D:\\SteamLibrary".
                    var path = entry.Value ?? entry.Get("path");
                    if (!string.IsNullOrWhiteSpace(path))
                    {
                        folders.Add(path);
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
        {
            Log.Warn("Could not read Steam's library list.", ex);
        }

        return folders
            .Select(f => { try { return Path.GetFullPath(f); } catch (Exception) { return null; } })
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private static StoreInstall? ReadManifest(string steamApps, string file)
    {
        try
        {
            var state = KeyValues.Parse(File.ReadAllText(file))["AppState"];
            var appId = state?.Get("appid");
            var installDir = state?.Get("installdir");
            if (state is null || string.IsNullOrEmpty(appId) || !appId.All(char.IsAsciiDigit) || NotGames.Contains(appId)
                || string.IsNullOrWhiteSpace(installDir))
            {
                return null;
            }

            if (int.TryParse(state.Get("StateFlags"), out var flags) && (flags & StateFullyInstalled) == 0)
            {
                return null; // still downloading, or uninstalled
            }

            var folder = Path.Combine(steamApps, "common", installDir);
            if (!Directory.Exists(folder))
            {
                return null;
            }

            return new StoreInstall(state.Get("name") ?? installDir, folder, new LaunchTarget(LaunchSource.Steam, $"steam://rungameid/{appId}"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or ArgumentException)
        {
            Log.Warn($"Skipped a Steam manifest it could not read: {Path.GetFileName(file)}.", ex);
            return null;
        }
    }

    internal static IEnumerable<string> SafeFiles(string folder, string pattern)
    {
        try
        {
            return Directory.GetFiles(folder, pattern);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}

/// <summary>
/// Epic Games Launcher: one JSON *.item manifest per installed game in its Manifests folder.
/// Started with the launcher's com.epicgames.launcher:// link, like its desktop shortcuts.
/// </summary>
public sealed class EpicLibrary : IStoreLibrary
{
    private readonly string? _manifestsFolder;

    public EpicLibrary(string? manifestsFolder)
    {
        _manifestsFolder = manifestsFolder;
    }

    public LaunchSource Source => LaunchSource.Epic;

    public bool IsPresent => _manifestsFolder is not null && Directory.Exists(_manifestsFolder);

    /// <summary>The launcher's Manifests folder under ProgramData (the path Playnite and Legendary use).</summary>
    public static string FindManifestsFolder()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Epic", "EpicGamesLauncher", "Data", "Manifests");
    }

    public IReadOnlyList<StoreInstall> ReadInstalls()
    {
        if (!IsPresent)
        {
            return [];
        }

        var installs = new List<StoreInstall>();
        foreach (var file in SteamLibrary.SafeFiles(_manifestsFolder!, "*.item"))
        {
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(file));
                var root = document.RootElement;
                var appName = Text(root, "AppName");
                var location = Text(root, "InstallLocation");
                if (string.IsNullOrEmpty(appName) || string.IsNullOrEmpty(location) || !Directory.Exists(location))
                {
                    continue;
                }

                // Add-ons and engine plugins are not games (the filters Playnite and Legendary use).
                var main = Text(root, "MainGameAppName");
                if ((!string.IsNullOrEmpty(main) && !string.Equals(main, appName, StringComparison.OrdinalIgnoreCase)) || IsAddOnOrPlugin(root))
                {
                    continue;
                }

                installs.Add(new StoreInstall(Text(root, "DisplayName") ?? appName, location,
                    new LaunchTarget(LaunchSource.Epic, LaunchUri(Text(root, "CatalogNamespace"), Text(root, "CatalogItemId"), appName))));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
            {
                Log.Warn($"Skipped an Epic manifest it could not read: {Path.GetFileName(file)}.", ex);
            }
        }

        return installs;
    }

    private static bool IsAddOnOrPlugin(JsonElement root)
    {
        var categories = Strings(root, "AppCategories");
        if (categories.Contains("addons", StringComparer.OrdinalIgnoreCase) && !categories.Contains("addons/launchable", StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }

        return categories.Any(c => c.Equals("plugins", StringComparison.OrdinalIgnoreCase) || c.Equals("plugins/engine", StringComparison.OrdinalIgnoreCase))
            || Strings(root, "CompatibleApps").Any(a => a.StartsWith("UE_", StringComparison.OrdinalIgnoreCase))
            || (Text(root, "TechnicalType")?.Contains("plugins/engine", StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private static List<string> Strings(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToList()
            : [];

    public static string LaunchUri(string? catalogNamespace, string? catalogItemId, string appName)
    {
        var id = !string.IsNullOrEmpty(catalogNamespace) && !string.IsNullOrEmpty(catalogItemId)
            ? $"{Uri.EscapeDataString(catalogNamespace)}%3A{Uri.EscapeDataString(catalogItemId)}%3A{Uri.EscapeDataString(appName)}"
            : Uri.EscapeDataString(appName);
        return $"com.epicgames.launcher://apps/{id}?action=launch&silent=true";
    }

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}

/// <summary>
/// Riot Client (VALORANT, League of Legends): RiotClientInstalls.json names the client, and
/// Metadata\&lt;product&gt;.&lt;patchline&gt;\*.product_settings.yaml says where each game is.
/// Started like Riot's own desktop shortcuts: RiotClientServices.exe --launch-product=... --launch-patchline=...
/// </summary>
public sealed class RiotLibrary : IStoreLibrary
{
    private readonly string? _riotDataFolder;

    public RiotLibrary(string? riotDataFolder)
    {
        _riotDataFolder = riotDataFolder;
    }

    public LaunchSource Source => LaunchSource.Riot;

    public bool IsPresent => ClientPath() is not null;

    /// <summary>C:\ProgramData\Riot Games</summary>
    public static string DefaultDataFolder() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Riot Games");

    public IReadOnlyList<StoreInstall> ReadInstalls()
    {
        var client = ClientPath();
        var metadata = _riotDataFolder is null ? null : Path.Combine(_riotDataFolder, "Metadata");
        if (client is null || metadata is null || !Directory.Exists(metadata))
        {
            return [];
        }

        var installs = new List<StoreInstall>();
        string[] folders;
        try
        {
            folders = Directory.GetDirectories(metadata);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        foreach (var folder in folders)
        {
            // "valorant.live" → product "valorant", patchline "live". The client itself is skipped.
            var name = Path.GetFileName(folder);
            var dot = name.IndexOf('.');
            if (dot <= 0 || dot == name.Length - 1)
            {
                continue;
            }

            var product = name[..dot];
            var patchline = name[(dot + 1)..];
            if (product.Equals("riot_client", StringComparison.OrdinalIgnoreCase)
                || !product.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')
                || !patchline.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
            {
                continue;
            }

            var settings = Path.Combine(folder, $"{name}.product_settings.yaml");
            var installPath = InstallPathFrom(settings);
            if (installPath is null || !Directory.Exists(installPath))
            {
                continue;
            }

            installs.Add(new StoreInstall(product, installPath,
                new LaunchTarget(LaunchSource.Riot, client, $"--launch-product={product} --launch-patchline={patchline}")));
        }

        return installs;
    }

    /// <summary>RiotClientServices.exe from RiotClientInstalls.json, if it exists.</summary>
    internal string? ClientPath()
    {
        if (_riotDataFolder is null)
        {
            return null;
        }

        var file = Path.Combine(_riotDataFolder, "RiotClientInstalls.json");
        try
        {
            if (!File.Exists(file))
            {
                return null;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(file));
            foreach (var key in new[] { "rc_default", "rc_live" })
            {
                if (document.RootElement.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
                    && value.GetString() is { Length: > 0 } path)
                {
                    var full = Path.GetFullPath(path.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(full) && Path.GetFileName(full).Equals("RiotClientServices.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        return full;
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            Log.Warn("Could not read RiotClientInstalls.json.", ex);
        }

        return null;
    }

    /// <summary>The "product_install_full_path" line of a product_settings.yaml.</summary>
    internal static string? InstallPathFrom(string settingsFile)
    {
        try
        {
            if (!File.Exists(settingsFile))
            {
                return null;
            }

            foreach (var line in File.ReadLines(settingsFile))
            {
                var trimmed = line.Trim();
                const string Key = "product_install_full_path:";
                if (!trimmed.StartsWith(Key, StringComparison.Ordinal))
                {
                    continue;
                }

                var value = trimmed[Key.Length..].Trim().Trim('"', '\'');
                return value.Length == 0 ? null : Path.GetFullPath(value.Replace('/', Path.DirectorySeparatorChar));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Log.Warn($"Could not read {Path.GetFileName(settingsFile)}.", ex);
        }

        return null;
    }
}

/// <summary>
/// Ubisoft Connect: each installed game has a registry key
/// HKLM\SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs\&lt;id&gt; with its InstallDir.
/// Started with uplay://launch/&lt;id&gt;, the link Playnite uses.
/// </summary>
public sealed class UbisoftLibrary : IStoreLibrary
{
    private readonly Func<IReadOnlyList<(string Id, string InstallDir)>> _readInstalls;

    /// <param name="readInstalls">The (id, InstallDir) pairs; null reads them from the registry.</param>
    public UbisoftLibrary(Func<IReadOnlyList<(string Id, string InstallDir)>>? readInstalls = null)
    {
        _readInstalls = readInstalls ?? ReadRegistry;
    }

    public LaunchSource Source => LaunchSource.Ubisoft;

    public bool IsPresent => _readInstalls().Count > 0;

    public IReadOnlyList<StoreInstall> ReadInstalls()
    {
        var installs = new List<StoreInstall>();
        foreach (var (id, installDir) in _readInstalls())
        {
            if (!id.All(char.IsAsciiDigit) || id.Length == 0)
            {
                continue;
            }

            string folder;
            try
            {
                folder = Path.GetFullPath(installDir.Replace('/', Path.DirectorySeparatorChar));
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                continue;
            }

            if (Directory.Exists(folder))
            {
                installs.Add(new StoreInstall(Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar)), folder,
                    new LaunchTarget(LaunchSource.Ubisoft, $"uplay://launch/{id}")));
            }
        }

        return installs;
    }

    private static IReadOnlyList<(string Id, string InstallDir)> ReadRegistry()
    {
        var list = new List<(string, string)>();
        try
        {
            using var installs = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs");
            foreach (var id in installs?.GetSubKeyNames() ?? [])
            {
                using var game = installs!.OpenSubKey(id);
                if (game?.GetValue("InstallDir") is string dir && dir.Length > 0)
                {
                    list.Add((id, dir));
                }
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException)
        {
            Log.Warn("Could not read Ubisoft Connect's install list.", ex);
        }

        return list;
    }
}
