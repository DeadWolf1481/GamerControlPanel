using System.Globalization;

namespace GamerControlPanel.Core.Models;

[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 0x1,     // same values as RegisterHotKey's MOD_* flags
    Control = 0x2,
    Shift = 0x4,
    Windows = 0x8,
}

/// <summary>
/// A global shortcut such as "Ctrl+Alt+F9", stored as text in settings. Registered with
/// RegisterHotKey (no keyboard hook). At least one modifier is required, so the shortcut never
/// takes a plain key away from a game.
/// </summary>
public readonly record struct Hotkey(HotkeyModifiers Modifiers, int VirtualKey)
{
    private static readonly Dictionary<int, string> NamedKeys = new()
    {
        [0x13] = "Pause", [0x21] = "PageUp", [0x22] = "PageDown", [0x23] = "End", [0x24] = "Home",
        [0x2D] = "Insert", [0x2E] = "Delete", [0x91] = "ScrollLock",
    };

    public bool IsValid => Modifiers != HotkeyModifiers.None && KeyName(VirtualKey) is not null;

    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var modifiers = HotkeyModifiers.None;
        int? key = null;
        foreach (var raw in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (raw.ToUpperInvariant())
            {
                case "CTRL" or "CONTROL": modifiers |= HotkeyModifiers.Control; break;
                case "ALT": modifiers |= HotkeyModifiers.Alt; break;
                case "SHIFT": modifiers |= HotkeyModifiers.Shift; break;
                case "WIN" or "WINDOWS": modifiers |= HotkeyModifiers.Windows; break;
                default:
                    if (key is not null)
                    {
                        return false;
                    }

                    key = KeyFromName(raw);
                    if (key is null)
                    {
                        return false;
                    }

                    break;
            }
        }

        hotkey = new Hotkey(modifiers, key ?? 0);
        return hotkey.IsValid;
    }

    /// <summary>Name of a supported key, or null (letters, digits, F1-F24, numpad digits, a few named keys).</summary>
    public static string? KeyName(int vk) => vk switch
    {
        >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        >= 0x30 and <= 0x39 => ((char)vk).ToString(),
        >= 0x70 and <= 0x87 => "F" + (vk - 0x6F).ToString(CultureInfo.InvariantCulture),
        >= 0x60 and <= 0x69 => "NumPad" + (vk - 0x60).ToString(CultureInfo.InvariantCulture),
        _ => NamedKeys.GetValueOrDefault(vk),
    };

    public override string ToString()
    {
        var parts = new List<string>(4);
        if (Modifiers.HasFlag(HotkeyModifiers.Control))
        {
            parts.Add("Ctrl");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Alt))
        {
            parts.Add("Alt");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Shift))
        {
            parts.Add("Shift");
        }

        if (Modifiers.HasFlag(HotkeyModifiers.Windows))
        {
            parts.Add("Win");
        }

        parts.Add(KeyName(VirtualKey) ?? "?");
        return string.Join("+", parts);
    }

    private static int? KeyFromName(string name)
    {
        var upper = name.ToUpperInvariant();
        if (upper.Length == 1 && upper[0] is >= 'A' and <= 'Z' or >= '0' and <= '9')
        {
            return upper[0];
        }

        if (upper.Length is 2 or 3 && upper[0] == 'F' && int.TryParse(upper[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var f) && f is >= 1 and <= 24)
        {
            return 0x6F + f;
        }

        if (upper.StartsWith("NUMPAD", StringComparison.Ordinal) && upper.Length == 7 && upper[6] is >= '0' and <= '9')
        {
            return 0x60 + (upper[6] - '0');
        }

        foreach (var (vk, keyName) in NamedKeys)
        {
            if (string.Equals(keyName, name, StringComparison.OrdinalIgnoreCase))
            {
                return vk;
            }
        }

        return null;
    }
}
