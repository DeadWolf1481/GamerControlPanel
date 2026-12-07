using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Platform;
using GamerControlPanel.Core.Sensors;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.App.ViewModels;

/// <summary>
/// What the overlay may read on this PC (FPS permission, CPU temperature driver, administrator
/// mode) and the actions that change it. Shown in Settings and on the Overlay tab.
/// </summary>
public sealed partial class SensorAccessViewModel : ObservableObject
{
    public const string PawnIoDownloadUrl = "https://github.com/namazso/PawnIO.Setup/releases";

    private readonly SettingsService _settings;

    [ObservableProperty] private bool _isBusy;

    public SensorAccessViewModel(SettingsService settings)
    {
        _settings = settings;
        Settings.PropertyChanged += (_, _) => Refresh();
        Localizer.Instance.LanguageChanged += (_, _) => Refresh();
    }

    /// <summary>Set by the app: restart elevated (the app exits when the new copy starts).</summary>
    public Func<bool>? RestartElevatedRequested { get; set; }

    public AppSettings Settings => _settings.Current;

    public bool IsElevated => Elevation.IsElevated;

    public bool FpsReady => Privileges.CanReadFrameEvents;

    public bool CanGrantFps => !FpsReady && !Settings.FpsPermissionRequested;

    public string FpsText =>
        FpsReady ? Localizer.Get(IsElevated ? "Access.FpsReadyAdmin" : "Access.FpsReady")
        : Settings.FpsPermissionRequested ? Localizer.Get("Access.FpsSignOut")
        : Localizer.Get("Access.FpsNeedsPermission");

    public bool PawnIoInstalled => HardwareSensors.IsPawnIoInstalled;

    public string CpuTempText =>
        !Settings.CpuTemperatureEnabled ? Localizer.Get("Access.CpuTempOff")
        : !PawnIoInstalled ? Localizer.Get("Access.CpuTempNoPawnIo")
        : !IsElevated ? Localizer.Get("Access.CpuTempNeedsAdmin")
        : Localizer.Get("Access.CpuTempReady");

    public bool CpuTempNeedsAttention => Settings.CpuTemperatureEnabled && (!PawnIoInstalled || !IsElevated);

    /// <summary>Administrator mode is chosen but this copy runs without it.</summary>
    public bool CanRestartElevated => Settings.RunAsAdministrator && !IsElevated;

    public void Refresh()
    {
        OnPropertyChanged(nameof(CanRestartElevated));
        OnPropertyChanged(nameof(FpsReady));
        OnPropertyChanged(nameof(CanGrantFps));
        OnPropertyChanged(nameof(FpsText));
        OnPropertyChanged(nameof(PawnIoInstalled));
        OnPropertyChanged(nameof(CpuTempText));
        OnPropertyChanged(nameof(CpuTempNeedsAttention));
    }

    /// <summary>
    /// Adds the current user to "Performance Log Users" through a one-time elevated helper
    /// (UAC prompt). Takes effect after signing out and in again.
    /// </summary>
    [RelayCommand]
    private async Task GrantFpsPermission()
    {
        IsBusy = true;
        try
        {
            using var helper = Privileges.StartElevated($"--grant-etw {Privileges.CurrentUserSid}");
            if (helper is null)
            {
                return; // the user said no to UAC
            }

            await Task.Run(() => helper.WaitForExit(30_000));
            if (helper.HasExited && helper.ExitCode == 0)
            {
                Settings.FpsPermissionRequested = true;
                _settings.TrySave();
            }
            else
            {
                Log.Warn($"Granting the FPS permission failed (exit code {(helper.HasExited ? helper.ExitCode : -1)}).");
            }
        }
        finally
        {
            IsBusy = false;
            Refresh();
        }
    }

    [RelayCommand]
    private void RestartAsAdministrator() => RestartElevatedRequested?.Invoke();

    [RelayCommand]
    private void OpenPawnIoPage()
    {
        try
        {
            Process.Start(new ProcessStartInfo(PawnIoDownloadUrl) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warn("Could not open the PawnIO page.", ex);
        }
    }
}
