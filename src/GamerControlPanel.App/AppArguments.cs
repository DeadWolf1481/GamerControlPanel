using System.Reflection;

namespace GamerControlPanel.App;

/// <summary>
/// Command line:
///   --tray               start hidden in the tray (used by "Start with Windows")
///   --exit               ask the running copy to quit cleanly, wait for it, then exit
///                        (used by the installer and uninstaller)
///   --data-dir &lt;path&gt;    keep data in another folder (portable use, testing)
///   --smoke-test &lt;dir&gt;   open every page, save screenshots to &lt;dir&gt;, exit 0 on success
/// </summary>
internal sealed record AppArguments(bool StartInTray, bool Exit, string? DataDirectory, string? SmokeTestDirectory)
{
    public static AppArguments Parse(IReadOnlyList<string> args)
    {
        var tray = false;
        var exit = false;
        string? dataDir = null;
        string? smokeDir = null;

        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--tray":
                    tray = true;
                    break;
                case "--exit":
                    exit = true;
                    break;
                case "--data-dir" when i + 1 < args.Count:
                    dataDir = args[++i];
                    break;
                case "--smoke-test" when i + 1 < args.Count:
                    smokeDir = args[++i];
                    break;
            }
        }

        return new AppArguments(tray, exit, dataDir, smokeDir);
    }
}

internal static class AppVersion
{
    public static string Display { get; } = Read();

    private static string Read()
    {
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        return v is null ? "0.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
    }
}
