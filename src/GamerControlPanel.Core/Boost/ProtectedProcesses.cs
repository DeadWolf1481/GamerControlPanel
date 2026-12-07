using GamerControlPanel.Core.Detection;

namespace GamerControlPanel.Core.Boost;

/// <summary>
/// Programs Best Mode never touches, whatever the settings say: Windows itself, game launchers
/// (closing them can stop the running game), anti-cheat services (touching them can get a player
/// banned), security software and drivers' helper programs. They are not even offered in the list.
/// </summary>
public static class ProtectedProcesses
{
    private static readonly HashSet<string> AntiCheat = new(StringComparer.OrdinalIgnoreCase)
    {
        "vgc.exe", "vgtray.exe", "vgk.exe",                                   // Riot Vanguard
        "BEService.exe", "BEService_x64.exe", "BEDaisy.exe",                // BattlEye
        "EasyAntiCheat.exe", "EasyAntiCheat_EOS.exe", "EasyAntiCheat_Setup.exe", "EasyAntiCheat_EOS_Setup.exe",
        "EAAntiCheat.GameService.exe", "EAAntiCheat.GameServiceLauncher.exe", "EAAntiCheat.Installer.exe",
        "FACEIT.exe", "FaceitService.exe", "faceitclient.exe",
        "ESEAClient.exe", "ESEADriver2.exe",
        "PnkBstrA.exe", "PnkBstrB.exe",                                      // PunkBuster
        "GameMon.des", "GameMon64.des", "GameGuard.des", "npggNT.des",       // nProtect GameGuard
        "xcoronahost.xem", "xhunter1.sys",                                   // XIGNCODE
        "SGuard64.exe", "SGuardSvc64.exe", "ACE-Tray.exe", "AntiCheatExpert.exe", // Tencent ACE
        "BlackCipher64.aes", "BlackCipher.aes",                              // Nexon
        "mhyprot2.sys", "uncheater.exe", "zksvc.exe",
    };

    // Name fragments that mark anti-cheat helpers not in the list above.
    private static readonly string[] AntiCheatFragments =
        ["anticheat", "anti-cheat", "battleye", "beservice", "vanguard", "faceit", "eseaclient", "punkbuster", "pnkbstr", "gameguard", "xigncode", "nprotect"];

    private static readonly HashSet<string> Security = new(StringComparer.OrdinalIgnoreCase)
    {
        "MsMpEng.exe", "NisSrv.exe", "MpCmdRun.exe", "MpDefenderCoreService.exe", "SecurityHealthService.exe",
        "SecurityHealthSystray.exe", "SgrmBroker.exe",
        "avp.exe", "avpui.exe",                         // Kaspersky
        "AvastSvc.exe", "AvastUI.exe", "aswEngSrv.exe", "AVGSvc.exe", "AVGUI.exe",
        "bdagent.exe", "vsserv.exe", "bdservicehost.exe", "bdredline.exe", // Bitdefender
        "ekrn.exe", "egui.exe",                         // ESET
        "mbam.exe", "MBAMService.exe", "mbamtray.exe",  // Malwarebytes
        "NortonSecurity.exe", "NortonUI.exe", "ns.exe",
        "mcshield.exe", "McUICnt.exe", "mfemms.exe",    // McAfee
        "SophosUI.exe", "SophosHealth.exe",
        "WRSA.exe",                                     // Webroot
    };

    private static readonly HashSet<string> SystemExtra = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Registry", "Memory Compression", "Secure System", "Idle",
        "smss.exe", "services.exe", "lsass.exe", "lsaiso.exe", "wininit.exe", "fontdrvhost.exe", "audiodg.exe",
        "spoolsv.exe", "WmiPrvSE.exe", "conhost.exe", "OpenConsole.exe", "dashost.exe", "WUDFHost.exe",
        "msiexec.exe", "TrustedInstaller.exe", "TiWorker.exe", "wuauclt.exe", "UsoClient.exe", "MoUsoCoreWorker.exe",
        "SearchIndexer.exe", "SearchProtocolHost.exe", "SearchFilterHost.exe", "backgroundTaskHost.exe",
        "taskhostw.exe", "WerFault.exe", "WerFaultSecure.exe", "ShellExperienceHost.exe",
        "GameBarPresenceWriter.exe", "GameInputSvc.exe", "XboxGameBarWidgets.exe",
        "msedgewebview2.exe",                           // shared by many apps (launchers, widgets)
        // Graphics driver helpers (the game's frames go through them).
        "nvcontainer.exe", "NVDisplay.Container.exe", "nvsphelper64.exe", "NVIDIA Share.exe", "NVIDIA Web Helper.exe",
        "atiesrxx.exe", "atieclxx.exe", "amdfendrsr.exe", "AMDRSServ.exe", "RadeonSoftware.exe", "amdow.exe",
        "igfxEM.exe", "IntelGraphicsSoftware.exe",
        "steamservice.exe", "SteamService.exe",
    };

    private static readonly string OwnExe = Environment.ProcessPath is { } path ? Path.GetFileName(path) : "GamerControlPanel.exe";

    /// <summary>True for programs Best Mode must never lower, close or list.</summary>
    public static bool IsProtected(string exeName)
    {
        if (string.IsNullOrWhiteSpace(exeName))
        {
            return true;
        }

        return NonGamePrograms.Classify(exeName) != NonGameKind.None
            || SystemExtra.Contains(exeName)
            || Security.Contains(exeName)
            || IsAntiCheat(exeName)
            || string.Equals(exeName, OwnExe, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsAntiCheat(string exeName) =>
        AntiCheat.Contains(exeName)
        || AntiCheatFragments.Any(f => exeName.Contains(f, StringComparison.OrdinalIgnoreCase));
}
