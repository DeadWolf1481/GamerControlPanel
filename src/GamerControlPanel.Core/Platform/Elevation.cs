using System.Security.Principal;

namespace GamerControlPanel.Core.Platform;

/// <summary>
/// The app runs as a normal user. Features that need administrator rights say so in the UI and
/// ask for them only when the user turns them on.
/// </summary>
public static class Elevation
{
    public static bool IsElevated { get; } = Check();

    private static bool Check()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }
}
