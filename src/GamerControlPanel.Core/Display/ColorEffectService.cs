using System.Runtime.InteropServices;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Restore;

namespace GamerControlPanel.Core.Display;

/// <summary>
/// Full-screen color matrix through the Windows Magnification API (the same mechanism as the
/// built-in Windows color filters). It is applied by the desktop compositor (DWM), outside any
/// game. Note: games in exclusive fullscreen bypass the compositor, so the filter does not show
/// there; borderless/windowed games are fine.
/// </summary>
public sealed class ColorEffectService : IRestoreHandler
{
    public const string RestoreCategory = "color-effect";
    private const string Key = "color-effect";

    private readonly RestoreJournal _journal;
    private bool _initialized;

    public ColorEffectService(RestoreJournal journal)
    {
        _journal = journal;
    }

    public string Category => RestoreCategory;

    public bool IsActive { get; private set; }

    public bool Apply(float[] matrix)
    {
        if (!EnsureInitialized())
        {
            return false;
        }

        try
        {
            // Normally Windows removes the effect when our process ends; the journal entry is a
            // safety net in case it does not.
            _journal.Record(new RestoreEntry { Key = Key, Category = RestoreCategory, Payload = "{}", Description = "Screen color filter" });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Could not write the restore journal; the color filter is not applied.", ex);
            return false;
        }

        var effect = new MAGCOLOREFFECT { transform = matrix };
        if (!MagSetFullscreenColorEffect(ref effect))
        {
            Log.Warn($"MagSetFullscreenColorEffect failed (error {Marshal.GetLastPInvokeError()}).");
            return false;
        }

        IsActive = true;
        return true;
    }

    /// <summary>Removes the effect and releases the Magnification API.</summary>
    public void Reset()
    {
        if (_initialized)
        {
            var identity = new MAGCOLOREFFECT { transform = DisplayMath.IdentityColorMatrix() };
            MagSetFullscreenColorEffect(ref identity);
            MagUninitialize();
            _initialized = false;
        }

        if (IsActive || _journal.Entries.Any(e => e.Key == Key))
        {
            _journal.Complete(Key);
        }

        IsActive = false;
    }

    /// <summary>Restore journal handler: clears a filter left over by a crashed session.</summary>
    public void Restore(RestoreEntry entry)
    {
        if (!MagInitialize())
        {
            throw new InvalidOperationException("MagInitialize failed.");
        }

        var identity = new MAGCOLOREFFECT { transform = DisplayMath.IdentityColorMatrix() };
        MagSetFullscreenColorEffect(ref identity);
        MagUninitialize();
    }

    private bool EnsureInitialized()
    {
        if (_initialized)
        {
            return true;
        }

        _initialized = MagInitialize();
        if (!_initialized)
        {
            Log.Warn($"MagInitialize failed (error {Marshal.GetLastPInvokeError()}).");
        }

        return _initialized;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MAGCOLOREFFECT
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 25)]
        public float[] transform;
    }

    [DllImport("Magnification.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool MagInitialize();

    [DllImport("Magnification.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool MagUninitialize();

    [DllImport("Magnification.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool MagSetFullscreenColorEffect(ref MAGCOLOREFFECT effect);
}
