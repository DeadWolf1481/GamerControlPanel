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
