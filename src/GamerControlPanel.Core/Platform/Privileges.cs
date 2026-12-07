using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using GamerControlPanel.Core.Diagnostics;

namespace GamerControlPanel.Core.Platform;

/// <summary>
/// The two ways to allow the FPS counter (Windows only lets administrators and members of
/// "Performance Log Users" read the frame events), plus running the app as administrator.
/// Every elevation goes through the normal Windows UAC prompt; nothing is done silently.
/// </summary>
public static class Privileges
{
    /// <summary>Well-known SID of the "Performance Log Users" group (name differs per language).</summary>
    public const string PerformanceLogUsersSid = "S-1-5-32-559";

    public const string ElevatedTaskName = "GamerControlPanel (administrator)";

    /// <summary>True when this process may start the FPS (ETW) session.</summary>
    public static bool CanReadFrameEvents => Elevation.IsElevated || IsInPerformanceLogUsersToken();

    public static string CurrentUserSid
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return identity.User?.Value ?? "";
        }
    }

    /// <summary>Group membership as seen by this process (changes only after signing in again).</summary>
    public static bool IsInPerformanceLogUsersToken()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return identity.Groups?.Any(g => g.Value == PerformanceLogUsersSid) == true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Adds <paramref name="userSid"/> to "Performance Log Users". Must run elevated.
    /// Returns 0 on success (also when already a member), otherwise a Windows error code.
    /// </summary>
    public static int AddToPerformanceLogUsers(string userSid)
    {
        var user = new SecurityIdentifier(userSid); // throws for malformed input
        var groupName = ((NTAccount)new SecurityIdentifier(PerformanceLogUsersSid).Translate(typeof(NTAccount))).Value;
        groupName = groupName[(groupName.IndexOf('\\') + 1)..]; // "BUILTIN\Performance Log Users" → name only

        var sidBytes = new byte[user.BinaryLength];
        user.GetBinaryForm(sidBytes, 0);
        var sidPointer = Marshal.AllocHGlobal(sidBytes.Length);
        try
        {
            Marshal.Copy(sidBytes, 0, sidPointer, sidBytes.Length);
            var member = new LOCALGROUP_MEMBERS_INFO_0 { lgrmi0_sid = sidPointer };
            var result = NetLocalGroupAddMembers(null, groupName, 0, ref member, 1);
            return result == ERROR_MEMBER_IN_ALIAS ? 0 : result;
        }
        finally
        {
            Marshal.FreeHGlobal(sidPointer);
        }
    }

    /// <summary>
    /// Starts this app elevated with <paramref name="arguments"/> (Windows shows the UAC prompt).
    /// Returns the process, or null if the user said no.
    /// </summary>
    public static Process? StartElevated(string arguments)
    {
        try
        {
            return Process.Start(new ProcessStartInfo(Environment.ProcessPath!, arguments) { UseShellExecute = true, Verb = "runas" });
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ERROR_CANCELLED)
        {
            return null;
        }
    }

    /// <summary>
    /// "Start with Windows" for the administrator mode: a Task Scheduler task with the highest
    /// privileges starts the app at sign-in without a UAC prompt. Must run elevated.
    /// </summary>
    public static bool SetElevatedLogonTask(bool enabled)
    {
        var arguments = enabled
            ? $"/Create /F /TN \"{ElevatedTaskName}\" /SC ONLOGON /RL HIGHEST /TR \"\\\"{Environment.ProcessPath}\\\" --tray\""
            : $"/Delete /F /TN \"{ElevatedTaskName}\"";
        try
        {
            using var process = Process.Start(new ProcessStartInfo("schtasks.exe", arguments) { CreateNoWindow = true, UseShellExecute = false });
            process!.WaitForExit(10_000);
            var ok = process.ExitCode == 0 || !enabled; // deleting a task that does not exist is fine
            if (!ok)
            {
                Log.Warn($"schtasks {(enabled ? "create" : "delete")} failed with exit code {process.ExitCode}.");
            }

            return ok;
        }
        catch (Exception ex)
        {
            Log.Warn("Could not change the scheduled task.", ex);
            return false;
        }
    }

    private const int ERROR_CANCELLED = 1223;
    private const int ERROR_MEMBER_IN_ALIAS = 1378;

    [StructLayout(LayoutKind.Sequential)]
    private struct LOCALGROUP_MEMBERS_INFO_0
    {
        public IntPtr lgrmi0_sid;
    }

    [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int NetLocalGroupAddMembers(string? serverName, string groupName, int level, ref LOCALGROUP_MEMBERS_INFO_0 buffer, int totalEntries);
}
