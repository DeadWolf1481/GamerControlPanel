using System.Runtime.InteropServices;
using System.Text.Json;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Restore;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.Core.Boost;

/// <summary>The Windows power settings the power step needs. Faked in tests.</summary>
public interface IPowerApi
{
    Guid? GetActiveScheme();

    bool SetActiveScheme(Guid scheme);

    bool SchemeExists(Guid scheme);

    /// <summary>The Windows 11 "power mode" (Settings → Power). False if this Windows has no such setting.</summary>
    bool TryGetPowerMode(out Guid pluggedIn, out Guid onBattery);

    bool SetPowerMode(Guid pluggedIn, Guid onBattery);
}

/// <summary>
/// Best Mode power step. With the Balanced plan (the Windows default, often the only plan on
/// laptops) it sets the power mode to "Best performance", the same as Settings → System → Power.
/// With another plan it switches to "High performance" if that plan exists. Neither needs
/// administrator rights. The original setting is journaled first and put back afterwards,
/// unless the user changed it again in the meantime.
/// </summary>
public sealed class PowerModeService : IRestoreHandler
{
    public const string RestoreCategory = "boost-power";
    private const string Key = "boost-power";

    public static readonly Guid BalancedScheme = new("381b4222-f694-41f0-9685-ff5bb260df2e");
    public static readonly Guid HighPerformanceScheme = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    public static readonly Guid UltimatePerformanceScheme = new("e9a42b02-d5df-448d-aa00-03f14749eb61");
    public static readonly Guid BestPerformanceMode = new("ded574b5-45a0-4f42-8737-46345c09c238");

    private readonly RestoreJournal _journal;
    private readonly IPowerApi _api;

    public PowerModeService(RestoreJournal journal, IPowerApi? api = null)
    {
        _journal = journal;
        _api = api ?? new WindowsPowerApi();
    }

    public string Category => RestoreCategory;

    public BestModeStep Apply()
    {
        var active = _api.GetActiveScheme();
        if (active == HighPerformanceScheme || active == UltimatePerformanceScheme)
        {
            return new BestModeStep(BestModeItem.PowerMode, BestModeResult.AlreadyOn) { Note = "BestMode.Note.HighPerformancePlan" };
        }

        if (active == BalancedScheme && _api.TryGetPowerMode(out var ac, out var dc))
        {
            if (ac == BestPerformanceMode && dc == BestPerformanceMode)
            {
                return new BestModeStep(BestModeItem.PowerMode, BestModeResult.AlreadyOn) { Note = "BestMode.Note.BestPerformance" };
            }

            var entry = Entry(new PowerPayload { Kind = "mode", PluggedIn = ac, OnBattery = dc });
            if (!TryRecord(entry))
            {
                return Failed();
            }

            if (!_api.SetPowerMode(BestPerformanceMode, BestPerformanceMode))
            {
                Undo(entry);
                return Failed();
            }

            return new BestModeStep(BestModeItem.PowerMode, BestModeResult.Applied) { Note = "BestMode.Note.BestPerformance" };
        }

        if (active is { } current && _api.SchemeExists(HighPerformanceScheme))
        {
            var entry = Entry(new PowerPayload { Kind = "scheme", Scheme = current });
            if (!TryRecord(entry))
            {
                return Failed();
            }

            if (!_api.SetActiveScheme(HighPerformanceScheme))
            {
                Undo(entry);
                return Failed();
            }

            return new BestModeStep(BestModeItem.PowerMode, BestModeResult.Applied) { Note = "BestMode.Note.HighPerformancePlan" };
        }

        return new BestModeStep(BestModeItem.PowerMode, BestModeResult.NotAvailable);
    }

    /// <summary>Restore handler: puts back what <see cref="Apply"/> changed, if it is still as we left it.</summary>
    public void Restore(RestoreEntry entry)
    {
        var payload = JsonSerializer.Deserialize<PowerPayload>(entry.Payload, JsonFile.Options) ?? throw new InvalidDataException("Empty power payload.");
        if (payload.Kind == "mode")
        {
            if (!_api.TryGetPowerMode(out var ac, out var dc))
            {
                return;
            }

            // A value that is no longer "Best performance" was changed by the user: keep it.
            var newAc = ac == BestPerformanceMode ? payload.PluggedIn : ac;
            var newDc = dc == BestPerformanceMode ? payload.OnBattery : dc;
            if ((newAc != ac || newDc != dc) && !_api.SetPowerMode(newAc, newDc))
            {
                throw new IOException("Could not set the power mode back.");
            }
        }
        else if (payload.Kind == "scheme")
        {
            if (_api.GetActiveScheme() == HighPerformanceScheme && !_api.SetActiveScheme(payload.Scheme))
            {
                throw new IOException("Could not switch the power plan back.");
            }
        }
    }

    private static RestoreEntry Entry(PowerPayload payload) => new()
    {
        Key = Key,
        Category = RestoreCategory,
        Payload = JsonSerializer.Serialize(payload, JsonFile.Options),
        Description = "Power mode",
    };

    private bool TryRecord(RestoreEntry entry)
    {
        try
        {
            _journal.Record(entry); // false = already recorded by an earlier run: that is the true original
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Could not write the restore journal; the power mode is not changed.", ex);
            return false;
        }
    }

    private void Undo(RestoreEntry entry)
    {
        try
        {
            Restore(_journal.Entries.FirstOrDefault(e => e.Key == entry.Key) ?? entry);
        }
        catch (Exception ex)
        {
            Log.Warn("Could not undo a half-made power change.", ex);
        }

        _journal.Complete(entry.Key);
    }

    private static BestModeStep Failed() => new(BestModeItem.PowerMode, BestModeResult.Failed);

    private sealed class PowerPayload
    {
        public string Kind { get; set; } = "";

        public Guid PluggedIn { get; set; }

        public Guid OnBattery { get; set; }

        public Guid Scheme { get; set; }
    }
}

/// <summary>Power settings through powrprof.dll (no administrator rights needed).</summary>
public sealed class WindowsPowerApi : IPowerApi
{
    private const uint ACCESS_SCHEME = 16;

    public Guid? GetActiveScheme()
    {
        if (BoostNative.PowerGetActiveScheme(IntPtr.Zero, out var pointer) != 0 || pointer == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStructure<Guid>(pointer);
        }
        finally
        {
            BoostNative.LocalFree(pointer);
        }
    }

    public bool SetActiveScheme(Guid scheme) => BoostNative.PowerSetActiveScheme(IntPtr.Zero, ref scheme) == 0;

    public bool SchemeExists(Guid scheme)
    {
        for (uint index = 0; index < 64; index++)
        {
            var guid = Guid.Empty;
            var size = (uint)Marshal.SizeOf<Guid>();
            if (BoostNative.PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ACCESS_SCHEME, index, ref guid, ref size) != 0)
            {
                return false; // ERROR_NO_MORE_ITEMS
            }

            if (guid == scheme)
            {
                return true;
            }
        }

        return false;
    }

    public bool TryGetPowerMode(out Guid pluggedIn, out Guid onBattery)
    {
        pluggedIn = onBattery = Guid.Empty;
        try
        {
            return BoostNative.PowerGetUserConfiguredACPowerMode(out pluggedIn) == 0
                && BoostNative.PowerGetUserConfiguredDCPowerMode(out onBattery) == 0;
        }
        catch (EntryPointNotFoundException)
        {
            return false; // older Windows without the power mode functions
        }
    }

    public bool SetPowerMode(Guid pluggedIn, Guid onBattery)
    {
        try
        {
            return BoostNative.PowerSetUserConfiguredACPowerMode(ref pluggedIn) == 0
                & BoostNative.PowerSetUserConfiguredDCPowerMode(ref onBattery) == 0;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }
}
