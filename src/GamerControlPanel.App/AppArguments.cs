using System.Reflection;
using System.Text;

namespace GamerControlPanel.App;

/// <summary>
/// Command line:
///   --tray               start hidden in the tray (used by "Start with Windows")
///   --exit               ask the running copy to quit cleanly, wait for it, then exit
///                        (used by the installer and uninstaller)
///   --data-dir &lt;path&gt;    keep data in another folder (portable use, testing)
///   --smoke-test &lt;dir&gt;   open every page, save screenshots to &lt;dir&gt;, exit 0 on success
///   --replace            wait for the running copy to exit, then take over (restart as administrator)
///   --grant-etw &lt;sid&gt;    (elevated helper) add the user to "Performance Log Users", then exit
/// </summary>
internal sealed record AppArguments(
    bool StartInTray,
    bool Exit,
    string? DataDirectory,
    string? SmokeTestDirectory,
    bool Replace = false,
    string? GrantEtwSid = null)
{
    public static AppArguments Parse(IReadOnlyList<string> args)
    {
        var tray = false;
        var exit = false;
        var replace = false;
        string? dataDir = null;
        string? smokeDir = null;
        string? grantSid = null;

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
                case "--replace":
                    replace = true;
                    break;
                case "--data-dir" when i + 1 < args.Count:
                    dataDir = args[++i];
                    break;
                case "--smoke-test" when i + 1 < args.Count:
                    smokeDir = args[++i];
                    break;
                case "--grant-etw" when i + 1 < args.Count:
                    grantSid = args[++i];
                    break;
            }
        }

        return new AppArguments(tray, exit, dataDir, smokeDir, replace, grantSid);
    }

    /// <summary>Arguments for a new copy of the app that should behave like this one.</summary>
    public string ToCommandLine(bool replace)
    {
        var builder = new StringBuilder();
        if (StartInTray)
        {
            builder.Append("--tray ");
        }

        if (replace)
        {
            builder.Append("--replace ");
        }

        if (DataDirectory is { } dir)
        {
            builder.Append("--data-dir \"").Append(dir.TrimEnd('\\')).Append("\" ");
        }

        return builder.ToString().TrimEnd();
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
