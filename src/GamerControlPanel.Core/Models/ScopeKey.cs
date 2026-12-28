using System.Globalization;

namespace GamerControlPanel.Core.Models;

/// <summary>How the game's scope is opened: the crosshair is hidden for as long.</summary>
public enum ScopeMode
{
    /// <summary>The scope is open while the key is held down.</summary>
    Hold,

    /// <summary>One press opens the scope, the next one closes it.</summary>
    Toggle,
}

/// <summary>
/// The key or mouse button that opens the scope, stored as a Windows virtual-key code. A plain
/// key is fine here (unlike <see cref="Hotkey"/>): it is only looked at, never taken from the game.
/// </summary>
public static class ScopeKey
{
    public const int LeftButton = 0x01, RightButton = 0x02, MiddleButton = 0x04, SideButton1 = 0x05, SideButton2 = 0x06;
    public const int Shift = 0x10, Control = 0x11, Alt = 0x12;
    public const int Default = RightButton;

    private const int Cancel = 0x03, Escape = 0x1B, LeftWindows = 0x5B, RightWindows = 0x5C;

    private static readonly Dictionary<int, string> NamedKeys = new()
    {
        [0x08] = "Backspace", [0x09] = "Tab", [0x0D] = "Enter", [Shift] = "Shift", [Control] = "Ctrl", [Alt] = "Alt",
        [0x14] = "Caps Lock", [0x20] = "Space", [0x25] = "←", [0x26] = "↑", [0x27] = "→", [0x28] = "↓",
        [0x6A] = "NumPad *", [0x6B] = "NumPad +", [0x6D] = "NumPad -", [0x6E] = "NumPad .", [0x6F] = "NumPad /",
        [0x90] = "Num Lock",
    };

    public static bool IsMouse(int virtualKey) =>
        virtualKey is LeftButton or RightButton or MiddleButton or SideButton1 or SideButton2;

    /// <summary>Escape cancels choosing a key, and the Windows key opens Start: neither can open a scope.</summary>
    public static bool IsValid(int virtualKey) =>
        IsMouse(virtualKey) || (virtualKey is >= 0x08 and <= 0xFE and not (Cancel or Escape or LeftWindows or RightWindows));

    /// <summary>The left and right Shift, Ctrl and Alt count as the same key.</summary>
    public static int Simplify(int virtualKey) => virtualKey switch
    {
        0xA0 or 0xA1 => Shift,
        0xA2 or 0xA3 => Control,
        0xA4 or 0xA5 => Alt,
        _ => virtualKey,
    };

    /// <summary>
    /// Name of a keyboard key. <paramref name="layoutCharacter"/> gives the character of keys that
    /// depend on the keyboard layout (Ş, Ğ, comma...), or '\0'.
    /// </summary>
    public static string KeyName(int virtualKey, Func<int, char>? layoutCharacter = null)
    {
        if ((Hotkey.KeyName(virtualKey) ?? NamedKeys.GetValueOrDefault(virtualKey)) is { } name)
        {
            return name;
        }

        var character = layoutCharacter?.Invoke(virtualKey) ?? '\0';
        return character > ' '
            ? character.ToString().ToUpper(CultureInfo.CurrentCulture)
            : "0x" + virtualKey.ToString("X2", CultureInfo.InvariantCulture);
    }
}
