using CommunityToolkit.Mvvm.ComponentModel;

namespace GamerControlPanel.Core.Models;

/// <summary>Application-wide settings (settings.json).</summary>
public partial class AppSettings : ObservableObject
{
    public int SchemaVersion { get; set; } = 1;

    /// <summary>UI language code ("tr", "en", ...). Empty: follow the Windows display language.</summary>
    [ObservableProperty] private string _language = "";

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

    public void Normalize() => Language ??= "";
}
