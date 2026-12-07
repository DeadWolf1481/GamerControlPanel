using GamerControlPanel.Core.Diagnostics;
using Microsoft.Win32;

namespace GamerControlPanel.Core.Platform;

/// <summary>
/// "Start with Windows" through the per-user Run key. No administrator rights needed.
/// The app starts hidden in the tray (--tray).
/// </summary>
public static class StartupRegistration
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "GamerControlPanel";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(ValueName) is string { Length: > 0 };
    }

    /// <summary>
    /// Sets how the app starts with Windows. Normally the Run key. In administrator mode an
    /// elevated copy replaces it with a Task Scheduler task (starts elevated without a UAC
    /// prompt); that task can only be created or removed while elevated, so a normal copy
    /// keeps the Run key and the next elevated start switches over (or cleans the task up).
    /// </summary>
    public static bool Apply(bool startWithWindows, bool asAdministrator)
    {
        if (!Elevation.IsElevated)
        {
            return TrySet(startWithWindows);
        }

        var useTask = startWithWindows && asAdministrator;
        var taskOk = Privileges.SetElevatedLogonTask(useTask);
        var runKeyOk = TrySet(startWithWindows && !(useTask && taskOk));
        return taskOk && runKeyOk;
    }

    public static bool TrySet(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            if (enabled)
            {
                var exe = Environment.ProcessPath ?? throw new InvalidOperationException("Executable path is unknown.");
                key.SetValue(ValueName, $"\"{exe}\" --tray", RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch (Exception ex)
        {
            Log.Error("Could not change the Windows startup entry.", ex);
            return false;
        }
    }
}
