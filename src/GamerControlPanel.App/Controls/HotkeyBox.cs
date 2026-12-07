using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GamerControlPanel.Core.Models;

namespace GamerControlPanel.App.Controls;

/// <summary>
/// Click and press a shortcut (for example Ctrl+Alt+F9). Backspace or Delete clears it,
/// Escape cancels. At least one modifier key is required.
/// </summary>
public sealed class HotkeyBox : TextBox
{
    public static readonly DependencyProperty HotkeyProperty = DependencyProperty.Register(
        nameof(Hotkey), typeof(string), typeof(HotkeyBox),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((HotkeyBox)d).ShowHotkey()));

    public HotkeyBox()
    {
        // Implicit styles only match the exact type: use the app's TextBox style.
        SetResourceReference(StyleProperty, typeof(TextBox));
        IsReadOnly = true;
        IsReadOnlyCaretVisible = false;
        IsUndoEnabled = false;
        ContextMenu = null;
        Cursor = Cursors.Hand;
        Loaded += (_, _) => ShowHotkey();
        LostKeyboardFocus += (_, _) => ShowHotkey();
    }

    public string Hotkey
    {
        get => (string)GetValue(HotkeyProperty);
        set => SetValue(HotkeyProperty, value);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        switch (key)
        {
            case Key.Escape:
                ShowHotkey();
                Keyboard.ClearFocus();
                return;
            case Key.Back or Key.Delete when Keyboard.Modifiers == ModifierKeys.None:
                Hotkey = "";
                return;
            case Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin:
                Text = Describe(Keyboard.Modifiers) + "…"; // show the modifiers while the user holds them
                return;
        }

        var hotkey = new Hotkey(ToModifiers(Keyboard.Modifiers), KeyInterop.VirtualKeyFromKey(key));
        if (hotkey.IsValid)
        {
            Hotkey = hotkey.ToString();
            Keyboard.ClearFocus();
        }
    }

    private static HotkeyModifiers ToModifiers(ModifierKeys keys)
    {
        var result = HotkeyModifiers.None;
        if (keys.HasFlag(ModifierKeys.Control))
        {
            result |= HotkeyModifiers.Control;
        }

        if (keys.HasFlag(ModifierKeys.Alt))
        {
            result |= HotkeyModifiers.Alt;
        }

        if (keys.HasFlag(ModifierKeys.Shift))
        {
            result |= HotkeyModifiers.Shift;
        }

        if (keys.HasFlag(ModifierKeys.Windows))
        {
            result |= HotkeyModifiers.Windows;
        }

        return result;
    }

    private static string Describe(ModifierKeys keys) =>
        new Hotkey(ToModifiers(keys), 0).ToString().TrimEnd('?', '+');

    private void ShowHotkey() => Text = string.IsNullOrEmpty(Hotkey) ? "—" : Hotkey;
}
