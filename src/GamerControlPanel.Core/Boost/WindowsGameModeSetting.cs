using System.Text.Json;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Restore;
using GamerControlPanel.Core.Storage;
using Microsoft.Win32;

namespace GamerControlPanel.Core.Boost;

/// <summary>Where the Windows Game Mode switch is stored. Faked in tests.</summary>
public interface IGameModeStore
{
    /// <summary>1 = on, 0 = off, null = never set (Windows treats that as on).</summary>
    int? Read();

    void Write(int value);
}

/// <summary>
/// Windows Game Mode (Settings → Gaming → Game Mode). It is on by default; Best Mode only
/// turns it on if the user had turned it off, and turns it off again afterwards.
/// </summary>
public sealed class WindowsGameModeSetting : IRestoreHandler
{
    public const string RestoreCategory = "boost-gamemode";
    private const string Key = "boost-gamemode";

    private readonly RestoreJournal _journal;
    private readonly IGameModeStore _store;

    public WindowsGameModeSetting(RestoreJournal journal, IGameModeStore? store = null)
    {
        _journal = journal;
        _store = store ?? new RegistryGameModeStore();
    }

    public string Category => RestoreCategory;

    public BestModeStep Apply()
    {
        int? current;
        try
        {
            current = _store.Read();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Log.Warn("Could not read the Game Mode setting.", ex);
            return new BestModeStep(BestModeItem.GameMode, BestModeResult.Failed);
        }

        if (current != 0)
        {
            return new BestModeStep(BestModeItem.GameMode, BestModeResult.AlreadyOn);
        }

        try
        {
            _journal.Record(new RestoreEntry
            {
                Key = Key,
                Category = RestoreCategory,
                Payload = JsonSerializer.Serialize(new GameModePayload { Original = 0 }, JsonFile.Options),
                Description = "Windows Game Mode",
            });
            _store.Write(1);
            return new BestModeStep(BestModeItem.GameMode, BestModeResult.Applied);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Log.Warn("Could not turn Game Mode on.", ex);
            _journal.Complete(Key);
            return new BestModeStep(BestModeItem.GameMode, BestModeResult.Failed);
        }
    }

    public void Restore(RestoreEntry entry)
    {
        var payload = JsonSerializer.Deserialize<GameModePayload>(entry.Payload, JsonFile.Options) ?? new GameModePayload();
        if (_store.Read() == 1) // still as Best Mode left it
        {
            _store.Write(payload.Original);
        }
    }

    private sealed class GameModePayload
    {
        public int Original { get; set; }
    }
}

public sealed class RegistryGameModeStore : IGameModeStore
{
    private const string KeyPath = @"Software\Microsoft\GameBar";
    private const string ValueName = "AutoGameModeEnabled";

    public int? Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
        return key?.GetValue(ValueName) is int value ? value : null;
    }

    public void Write(int value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath, writable: true);
        key.SetValue(ValueName, value, RegistryValueKind.DWord);
    }
}
