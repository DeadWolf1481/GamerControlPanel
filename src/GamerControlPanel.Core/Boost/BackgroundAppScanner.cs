using System.Diagnostics;
using GamerControlPanel.Core.Detection;

namespace GamerControlPanel.Core.Boost;

/// <summary>A running app the user can choose an action for on the Game Mode page.</summary>
public sealed record BackgroundAppInfo(string ExeName, string DisplayName, int ProcessCount);

/// <summary>
/// Lists the user's running apps that Best Mode may lower or close: apps with a window on the
/// taskbar plus well-known tray apps (chat, music, cloud sync, browsers). Windows parts,
/// launchers, anti-cheat, security software and games are never listed.
/// </summary>
public static class BackgroundAppScanner
{
    /// <summary>Apps that usually run in the background without a window.</summary>
    private static readonly HashSet<string> KnownBackgroundApps = new(StringComparer.OrdinalIgnoreCase)
    {
        "Discord.exe", "DiscordPTB.exe", "DiscordCanary.exe", "Spotify.exe", "OneDrive.exe", "Teams.exe", "ms-teams.exe",
        "slack.exe", "Telegram.exe", "WhatsApp.exe", "Zoom.exe", "Skype.exe", "Dropbox.exe", "GoogleDriveFS.exe",
        "chrome.exe", "msedge.exe", "firefox.exe", "opera.exe", "brave.exe", "vivaldi.exe",
        "iCloudDrive.exe", "iCloudServices.exe", "Signal.exe", "Viber.exe", "TeamViewer.exe", "AnyDesk.exe",
        "qbittorrent.exe", "uTorrent.exe", "BitTorrent.exe", "Messenger.exe",
    };

    public static IReadOnlyList<BackgroundAppInfo> Scan(IReadOnlyList<ProcessEntry> processes, ISet<string> gameExes, int sessionId)
    {
        var windows = BoostNative.GetAppWindows();
        var groups = new Dictionary<string, (int Count, bool Listed, int FirstPid)>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in processes)
        {
            if (process.ProcessId <= 4 || gameExes.Contains(process.ExeName) || ProtectedProcesses.IsProtected(process.ExeName))
            {
                continue;
            }

            if (!BoostNative.IsInSession(process.ProcessId, sessionId))
            {
                continue;
            }

            var listed = windows.ContainsKey(process.ProcessId) || KnownBackgroundApps.Contains(process.ExeName);
            groups.TryGetValue(process.ExeName, out var group);
            groups[process.ExeName] = (group.Count + 1, group.Listed || listed, group.Count == 0 ? process.ProcessId : group.FirstPid);
        }

        return groups
            .Where(g => g.Value.Listed)
            .Select(g => new BackgroundAppInfo(g.Key, DisplayName(g.Key, g.Value.FirstPid), g.Value.Count))
            .OrderBy(a => a.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    /// <summary>The program's description from its file ("Discord"), else the file name.</summary>
    private static string DisplayName(string exeName, int processId)
    {
        try
        {
            if (BoostNative.GetImagePath(processId) is { } path)
            {
                var description = FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim();
                if (!string.IsNullOrEmpty(description) && description.Length <= 60)
                {
                    return description;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Fall back to the file name.
        }

        return Path.GetFileNameWithoutExtension(exeName);
    }
}
