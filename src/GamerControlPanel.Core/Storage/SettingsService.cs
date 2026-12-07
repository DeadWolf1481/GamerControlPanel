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
