namespace GamerControlPanel.Core.Detection;

public enum NonGameKind
{
    None,

    /// <summary>Part of Windows (desktop, taskbar, Start menu, ...) or this app.</summary>
    System,

    /// <summary>A store/launcher that stays open all day; the game is a separate exe.</summary>
    Launcher,
}

/// <summary>
/// Programs that must never be treated as a game. Adding one by mistake (for example the
/// desktop itself, explorer.exe) would apply a game profile all the time.
/// </summary>
public static class NonGamePrograms
{
    private static readonly HashSet<string> SystemPrograms = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer.exe",              // desktop, taskbar, File Explorer
        "GamerControlPanel.exe",     // this app
        "dwm.exe", "csrss.exe", "winlogon.exe", "logonui.exe", "lockapp.exe", "consent.exe",
        "svchost.exe", "sihost.exe", "ctfmon.exe", "runtimebroker.exe", "dllhost.exe", "rundll32.exe",
        "shellexperiencehost.exe", "startmenuexperiencehost.exe", "shellhost.exe",
        "searchhost.exe", "searchapp.exe", "searchui.exe",
        "applicationframehost.exe", "textinputhost.exe", "systemsettings.exe", "taskmgr.exe",
        "widgets.exe", "widgetboard.exe", "smartscreen.exe", "pickerhost.exe", "mmc.exe",
        "gamebar.exe", "gamebarftserver.exe", "nvidia overlay.exe",
    };

    private static readonly HashSet<string> Launchers = new(StringComparer.OrdinalIgnoreCase)
    {
        "steam.exe", "steamwebhelper.exe",
        "epicgameslauncher.exe", "epicwebhelper.exe",
        "riotclientservices.exe", "riotclientux.exe", "riot client.exe",
        "battle.net.exe", "eadesktop.exe", "origin.exe", "upc.exe", "ubisoftconnect.exe",
        "galaxyclient.exe", "xboxpcapp.exe", "gamelaunchhelper.exe",
    };

    public static NonGameKind Classify(string exeName) =>
        SystemPrograms.Contains(exeName) ? NonGameKind.System
        : Launchers.Contains(exeName) ? NonGameKind.Launcher
        : NonGameKind.None;
}
