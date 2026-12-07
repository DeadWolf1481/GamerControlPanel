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

    public void Normalize() => Language ??= "";
}
