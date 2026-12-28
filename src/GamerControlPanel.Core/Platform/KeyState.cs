using System.Runtime.InteropServices;
using GamerControlPanel.Core.Models;

namespace GamerControlPanel.Core.Platform;

/// <summary>
/// Asks Windows whether one key or mouse button is down right now. This only looks: there is no
/// hook in the input path (so no added mouse or keyboard delay), nothing is recorded, and no
/// input is ever sent or blocked. Windows answers "up" while a program running as administrator
/// is in front, unless this app runs as administrator too.
/// </summary>
public static class KeyState
{
    private const int SM_SWAPBUTTON = 23;
    private const uint MAPVK_VK_TO_CHAR = 2;

    public static bool IsDown(int virtualKey)
    {
        // GetAsyncKeyState reads the physical buttons; the user picks (and means) the logical ones.
        if (virtualKey is ScopeKey.LeftButton or ScopeKey.RightButton && GetSystemMetrics(SM_SWAPBUTTON) != 0)
        {
            virtualKey = virtualKey == ScopeKey.LeftButton ? ScopeKey.RightButton : ScopeKey.LeftButton;
        }

        return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
    }

    /// <summary>The character a key types on the current keyboard layout, or '\0'.</summary>
    public static char LayoutCharacter(int virtualKey) =>
        (char)(MapVirtualKey((uint)virtualKey, MAPVK_VK_TO_CHAR) & 0xFFFF); // the top bit only marks dead keys

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll", EntryPoint = "MapVirtualKeyW")]
    private static extern uint MapVirtualKey(uint code, uint mapType);
}
