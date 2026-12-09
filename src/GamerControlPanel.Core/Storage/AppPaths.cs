namespace GamerControlPanel.Core.Storage;

/// <summary>Locations of the user's data files. Everything lives under one folder.</summary>
public sealed class AppPaths
{
    public const string FolderName = "GamerControlPanel";

    public AppPaths(string root)
    {
        Root = Path.GetFullPath(root);
    }

    /// <summary>%APPDATA%\GamerControlPanel</summary>
    public static AppPaths ForCurrentUser() =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), FolderName));

    public string Root { get; }

    public string SettingsFile => Path.Combine(Root, "settings.json");

    public string ProfilesDirectory => Path.Combine(Root, "profiles");

    public string BackupsDirectory => Path.Combine(Root, "backups");

    public string LogsDirectory => Path.Combine(Root, "logs");

    /// <summary>Original values of every system change, written before the change is made.</summary>
    public string RestoreJournalFile => Path.Combine(Root, "restore-journal.json");

    /// <summary>Games the user added.</summary>
    public string CustomGamesFile => Path.Combine(Root, "custom-games.json");

    /// <summary>Play history: last sessions and time per game.</summary>
    public string PlayStatsFile => Path.Combine(Root, "play-stats.json");

    /// <summary>Shortcuts the player picked to start games no store lists.</summary>
    public string LaunchShortcutsFile => Path.Combine(Root, "launch-shortcuts.json");

    public void EnsureCreated()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(ProfilesDirectory);
        Directory.CreateDirectory(BackupsDirectory);
        Directory.CreateDirectory(LogsDirectory);
    }
}
