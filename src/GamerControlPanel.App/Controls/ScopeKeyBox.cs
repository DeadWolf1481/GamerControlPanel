using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Platform;

namespace GamerControlPanel.App.Controls;

/// <summary>
/// Click, then press the key or mouse button that opens the scope. Escape (or clicking another
/// window) keeps the old one.
/// </summary>
public sealed class ScopeKeyBox : TextBox
{
    public static readonly DependencyProperty VirtualKeyProperty = DependencyProperty.Register(
        nameof(VirtualKey), typeof(int), typeof(ScopeKeyBox),
        new FrameworkPropertyMetadata(ScopeKey.Default, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((ScopeKeyBox)d).ShowKey()));

    private bool _listening;

    public ScopeKeyBox()
    {
        // Implicit styles only match the exact type: use the app's TextBox style.
        SetResourceReference(StyleProperty, typeof(TextBox));
        IsReadOnly = true;
        IsReadOnlyCaretVisible = false;
        IsUndoEnabled = false;
        ContextMenu = null;
        Cursor = Cursors.Hand;
        Loaded += (_, _) =>
        {
            Localizer.Instance.LanguageChanged += OnLanguageChanged;
            ShowKey();
        };
        Unloaded += (_, _) => Localizer.Instance.LanguageChanged -= OnLanguageChanged;
    }

    public int VirtualKey
    {
        get => (int)GetValue(VirtualKeyProperty);
        set => SetValue(VirtualKeyProperty, value);
    }

    public static string NameOf(int virtualKey) => virtualKey switch
    {
        ScopeKey.LeftButton => Localizer.Get("ScopeKey.MouseLeft"),
        ScopeKey.RightButton => Localizer.Get("ScopeKey.MouseRight"),
        ScopeKey.MiddleButton => Localizer.Get("ScopeKey.MouseMiddle"),
        ScopeKey.SideButton1 => Localizer.Get("ScopeKey.MouseSide1"),
        ScopeKey.SideButton2 => Localizer.Get("ScopeKey.MouseSide2"),
        _ => ScopeKey.KeyName(virtualKey, KeyState.LayoutCharacter),
    };

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (_listening)
        {
            Choose(e.ChangedButton switch
            {
                MouseButton.Left => ScopeKey.LeftButton,
                MouseButton.Right => ScopeKey.RightButton,
                MouseButton.Middle => ScopeKey.MiddleButton,
                MouseButton.XButton1 => ScopeKey.SideButton1,
                _ => ScopeKey.SideButton2,
            });
        }
        else if (e.ChangedButton == MouseButton.Left)
        {
            Listen();
        }
    }

    protected override void OnPreviewMouseUp(MouseButtonEventArgs e) => e.Handled = true;

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (!_listening)
        {
            // Keyboard users open it with Enter or Space; Tab and the rest work as usual.
            if (key is Key.Enter or Key.Space)
            {
                e.Handled = true;
                Listen();
            }

            return;
        }

        e.Handled = true;
        if (key == Key.Escape)
        {
            StopListening();
            return;
        }

        Choose(ScopeKey.Simplify(KeyInterop.VirtualKeyFromKey(key)));
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        StopListening();
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        StopListening();
    }

    private void Listen()
    {
        Focus();
        _listening = true;
        Text = Localizer.Get("Crosshair.ScopeKeyPress");
        CaptureMouse(); // the button may be pressed anywhere in the window
    }

    private void Choose(int virtualKey)
    {
        if (ScopeKey.IsValid(virtualKey))
        {
            VirtualKey = virtualKey;
            StopListening();
        }
    }

    private void StopListening()
    {
        if (_listening)
        {
            _listening = false;
            ReleaseMouseCapture();
            ShowKey();
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => ShowKey();

    private void ShowKey()
    {
        if (!_listening)
        {
            Text = NameOf(VirtualKey);
        }
    }
}
