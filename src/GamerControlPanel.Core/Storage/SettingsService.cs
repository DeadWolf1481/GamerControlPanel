using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Models;

namespace GamerControlPanel.Core.Storage;

public sealed class SettingsService
{
    private readonly string _file;

    public SettingsService(AppPaths paths)
    {
        _file = paths.SettingsFile;
        Current = JsonFile.LoadOrCreate(_file, () => new AppSettings());
        Current.Normalize();
    }

    public AppSettings Current { get; }

    /// <summary>
    /// Reads only the "always run as administrator" choice, before the app starts up properly
    /// (no logging, no repair of a damaged file). False when unknown.
    /// </summary>
    public static bool PeekRunAsAdministrator(AppPaths paths)
    {
        try
        {
            if (!File.Exists(paths.SettingsFile))
            {
                return false;
            }

            using var stream = new FileStream(paths.SettingsFile, FileMode.Open, FileAccess.Read, FileShare.Read);
            return System.Text.Json.JsonSerializer.Deserialize<AppSettings>(stream, JsonFile.Options)?.RunAsAdministrator == true;
        }
        catch
        {
            return false;
        }
    }

    public bool TrySave()
    {
        try
        {
            JsonFile.Save(_file, Current);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Could not save settings.", ex);
            return false;
        }
    }
}
