using System.ComponentModel;
using System.Runtime.InteropServices;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Platform;

namespace GamerControlPanel.Core.Boost;

/// <summary>The two Best Mode steps that cannot be undone (and need nothing to be undone).</summary>
public static class SystemCleanup
{
    public static readonly TimeSpan TempMinimumAge = TimeSpan.FromDays(1);
    private const int MaxFiles = 50_000;

    /// <summary>
    /// Deletes files older than <paramref name="minimumAge"/> in the user's own Temp folder.
    /// Files in use, read-only files and links are skipped. Runs with background disk priority.
    /// </summary>
    public static BestModeStep CleanTemp(string? directory = null, TimeSpan? minimumAge = null)
    {
        var root = directory ?? Path.GetTempPath();
        if (!IsSafeTempFolder(root))
        {
            Log.Warn($"Temp folder '{root}' does not look like a user Temp folder; not cleaned.");
            return new BestModeStep(BestModeItem.CleanTemp, BestModeResult.NotAvailable);
        }

        var cutoff = DateTime.UtcNow - (minimumAge ?? TempMinimumAge);
        var files = 0;
        long bytes = 0;
        var background = BoostNative.SetThreadPriority(BoostNative.GetCurrentThread(), BoostNative.THREAD_MODE_BACKGROUND_BEGIN);
        try
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System | FileAttributes.ReadOnly,
            };
            var seen = 0;
            foreach (var path in Directory.EnumerateFiles(root, "*", options))
            {
                if (++seen > MaxFiles)
                {
                    break;
                }

                try
                {
                    var info = new FileInfo(path);
                    if (info.LastWriteTimeUtc > cutoff || info.CreationTimeUtc > cutoff)
                    {
                        continue;
                    }

                    var length = info.Length;
                    info.Delete();
                    files++;
                    bytes += length;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // In use or protected: leave it.
                }
            }

            RemoveEmptyFolders(root, cutoff, options);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn("Temp cleaning stopped early.", ex);
        }
        finally
        {
            if (background)
            {
                BoostNative.SetThreadPriority(BoostNative.GetCurrentThread(), BoostNative.THREAD_MODE_BACKGROUND_END);
            }
        }

        Log.Info($"Temp cleaning: {files} file(s), {bytes / (1024 * 1024)} MB.");
        return files == 0
            ? new BestModeStep(BestModeItem.CleanTemp, BestModeResult.NothingToDo)
            : new BestModeStep(BestModeItem.CleanTemp, BestModeResult.Applied) { Count = files, Bytes = bytes };
    }

    /// <summary>
    /// Empties the standby list (file cache Windows keeps in RAM), like the "EmptyStandbyList"
    /// tools. Needs administrator rights; without them the step is skipped, never asked for here.
    /// </summary>
    public static BestModeStep PurgeStandbyList()
    {
        if (!Elevation.IsElevated)
        {
            return new BestModeStep(BestModeItem.PurgeStandby, BestModeResult.NeedsAdmin);
        }

        if (!EnablePrivilege("SeProfileSingleProcessPrivilege"))
        {
            return new BestModeStep(BestModeItem.PurgeStandby, BestModeResult.Failed);
        }

        var before = BoostNative.AvailablePhysicalMemory();
        var command = BoostNative.MemoryPurgeStandbyList;
        var status = BoostNative.NtSetSystemInformation(BoostNative.SystemMemoryListInformation, ref command, sizeof(int));
        if (status != 0)
        {
            Log.Warn($"Purging the standby list failed (NTSTATUS 0x{status:X8}).");
            return new BestModeStep(BestModeItem.PurgeStandby, BestModeResult.Failed);
        }

        var freed = Math.Max(0, BoostNative.AvailablePhysicalMemory() - before);
        Log.Info($"Standby list purged ({freed / (1024 * 1024)} MB more available).");
        return new BestModeStep(BestModeItem.PurgeStandby, BestModeResult.Applied) { Bytes = freed };
    }

    /// <summary>
    /// Guard against a misconfigured TEMP variable: only a folder named "Temp"/"Tmp" that is not a
    /// drive root and not the Windows folder itself is cleaned.
    /// </summary>
    internal static bool IsSafeTempFolder(string path)
    {
        try
        {
            var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            var name = Path.GetFileName(full);
            var windows = Path.TrimEndingDirectorySeparator(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            var profile = Path.TrimEndingDirectorySeparator(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            return Directory.Exists(full)
                && Path.GetPathRoot(full) is { } drive && !string.Equals(Path.TrimEndingDirectorySeparator(drive), full, StringComparison.OrdinalIgnoreCase)
                && (string.Equals(name, "Temp", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "Tmp", StringComparison.OrdinalIgnoreCase))
                && !string.Equals(full, windows, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(full, profile, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static void RemoveEmptyFolders(string root, DateTime cutoff, EnumerationOptions options)
    {
        // Deepest first, so a folder emptied by deleting its subfolders goes too.
        foreach (var folder in Directory.EnumerateDirectories(root, "*", options).OrderByDescending(f => f.Length).Take(MaxFiles))
        {
            try
            {
                if (Directory.GetLastWriteTimeUtc(folder) <= cutoff && !Directory.EnumerateFileSystemEntries(folder).Any())
                {
                    Directory.Delete(folder);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Leave it.
            }
        }
    }

    private static bool EnablePrivilege(string name)
    {
        if (!BoostNative.OpenProcessToken(BoostNative.GetCurrentProcess(), BoostNative.TOKEN_ADJUST_PRIVILEGES | BoostNative.TOKEN_QUERY, out var token))
        {
            return false;
        }

        using (token)
        {
            if (!BoostNative.LookupPrivilegeValue(null, name, out var luid))
            {
                return false;
            }

            var privileges = new BoostNative.TOKEN_PRIVILEGES { PrivilegeCount = 1, Luid = luid, Attributes = BoostNative.SE_PRIVILEGE_ENABLED };
            var ok = BoostNative.AdjustTokenPrivileges(token, false, ref privileges, Marshal.SizeOf<BoostNative.TOKEN_PRIVILEGES>(), IntPtr.Zero, IntPtr.Zero);
            var error = Marshal.GetLastPInvokeError();
            if (!ok || error != 0) // ERROR_NOT_ALL_ASSIGNED (1300) when the token lacks it
            {
                Log.Warn($"Could not enable {name}: {new Win32Exception(error).Message}");
                return false;
            }

            return true;
        }
    }
}
