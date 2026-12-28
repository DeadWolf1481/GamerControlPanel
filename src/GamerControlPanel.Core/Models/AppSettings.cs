using CommunityToolkit.Mvvm.ComponentModel;
using GamerControlPanel.Core.Localization;

namespace GamerControlPanel.Core.Models;

/// <summary>Application-wide settings (settings.json).</summary>
public partial class AppSettings : ObservableObject
{
    public int SchemaVersion { get; set; } = 1;

    /// <summary>
    /// UI language code ("tr", "en", ...). The first start is in English; the user changes it in
    /// Settings. Empty: follow the Windows display language (also what older versions saved, so an
    /// update never switches the language).
    /// </summary>
    [ObservableProperty] private string _language = Localizer.FallbackLanguage;

    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _startMinimized;

    /// <summary>Closing the window keeps the app running in the tray (overlays and hotkeys keep working).</summary>
    [ObservableProperty] private bool _closeToTray = true;

    [ObservableProperty] private bool _trayHintShown;

    /// <summary>Recognize running games and switch to their profile.</summary>
    [ObservableProperty] private bool _gameDetectionEnabled = true;

    /// <summary>Close the main window when a game starts, so nothing is drawn while playing.</summary>
    [ObservableProperty] private bool _closeWindowOnGameStart = true;

    /// <summary>Global shortcut that turns display adjustments off and on again. Empty: none.</summary>
    [ObservableProperty] private string _displayToggleHotkey = "Ctrl+Alt+F9";

    /// <summary>Global shortcut that hides and shows the crosshair. Empty: none.</summary>
    [ObservableProperty] private string _crosshairToggleHotkey = "Ctrl+Alt+F10";

    /// <summary>Global shortcut that hides and shows the performance overlay. Empty: none.</summary>
    [ObservableProperty] private string _overlayToggleHotkey = "Ctrl+Alt+F11";

    [ObservableProperty] private GpuVendorPreference _gpuVendor = GpuVendorPreference.Auto;

    /// <summary>PC level for graphics recommendations. Empty: detected from the hardware.</summary>
    [ObservableProperty] private HardwareTier? _graphicsTier;

    /// <summary>How often the overlay reads sensors while a game runs: 1 or 2 seconds.</summary>
    [ObservableProperty] private int _sensorIntervalSeconds = 1;

    /// <summary>CPU temperature needs the PawnIO driver and administrator rights; off by default.</summary>
    [ObservableProperty] private bool _cpuTemperatureEnabled;

    /// <summary>Read the graphics card temperature every few seconds while a game runs (for the play history).</summary>
    [ObservableProperty] private bool _recordSessionTemperature = true;

    /// <summary>Always run elevated (start with Windows through a Task Scheduler task).</summary>
    [ObservableProperty] private bool _runAsAdministrator;

    /// <summary>The user asked to be added to "Performance Log Users" (FPS without admin rights).</summary>
    [ObservableProperty] private bool _fpsPermissionRequested;

    /// <summary>Resolution page: a mode with another shape than the screen is stretched or gets black bars.</summary>
    [ObservableProperty] private Display.ModeScaling _resolutionScaling = Display.ModeScaling.Stretch;

    /// <summary>Resolution page: the desktop resolution comes back while the player is Alt+Tabbed out of the game.</summary>
    [ObservableProperty] private bool _resolutionDesktopOnAltTab;

    /// <summary>Sensitivity page: the game the player knows their sensitivity in.</summary>
    [ObservableProperty] private string _sensitivityFromGame = "cs2";

    [ObservableProperty] private double _sensitivityValue = 1.0;

    [ObservableProperty] private int _sensitivityDpi = 800;

    /// <summary>Sensitivity page: the game to convert to, and the mouse DPI there.</summary>
    [ObservableProperty] private string _sensitivityToGame = "valorant";

    [ObservableProperty] private int _sensitivityToDpi = 800;

    /// <summary>What Best Mode does (Game Mode page). Shared by every game.</summary>
    public BestModeOptions BestMode { get; set; } = new();

    public void Normalize()
    {
        Language ??= "";
        BestMode ??= new BestModeOptions();
        BestMode.Normalize();
        SensorIntervalSeconds = Math.Clamp(SensorIntervalSeconds, 1, 2);
        if (!Enum.IsDefined(GpuVendor))
        {
            GpuVendor = GpuVendorPreference.Auto;
        }

        if (!Enum.IsDefined(ResolutionScaling))
        {
            ResolutionScaling = Display.ModeScaling.Stretch;
        }

        SensitivityFromGame = string.IsNullOrWhiteSpace(SensitivityFromGame) ? "cs2" : SensitivityFromGame;
        SensitivityToGame = string.IsNullOrWhiteSpace(SensitivityToGame) ? "valorant" : SensitivityToGame;
        if (!double.IsFinite(SensitivityValue) || SensitivityValue <= 0 || SensitivityValue > 1000)
        {
            SensitivityValue = 1.0;
        }

        SensitivityDpi = SensitivityDpi is >= 50 and <= 64000 ? SensitivityDpi : 800;
        SensitivityToDpi = SensitivityToDpi is >= 50 and <= 64000 ? SensitivityToDpi : 800;

        if (GraphicsTier is { } tier && !Enum.IsDefined(tier))
        {
            GraphicsTier = null;
        }
    }
}
