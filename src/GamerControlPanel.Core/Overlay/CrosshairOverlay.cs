using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Rendering;

namespace GamerControlPanel.Core.Overlay;

/// <summary>
/// The crosshair window. Re-renders only when a visual setting changes; moving it (window
/// changed place) is a single SetWindowPos.
/// </summary>
public sealed class CrosshairOverlay : IDisposable
{
    private LayeredWindow? _window;
    private CrosshairBitmap? _bitmap;
    private string? _renderedKey;
    private (int X, int Y)? _position;

    public bool IsVisible => _window?.IsVisible == true;

    /// <summary>The window is there but see-through (the player is scoped in).</summary>
    public bool IsFaded { get; private set; }

    /// <summary>False if Windows refused the last content update.</summary>
    public bool LastUpdateSucceeded { get; private set; } = true;

    public LayeredWindow? Window => _window;

    /// <summary>
    /// Shows the crosshair with its aiming pixel at (centerX, centerY) plus the offsets.
    /// <paramref name="faded"/> keeps the window in place but see-through: scoping in and out
    /// happens many times a minute, so no window is opened or closed over the game for it.
    /// </summary>
    public void Show(CrosshairSettings settings, int centerX, int centerY, bool faded = false)
    {
        _window ??= new LayeredWindow("Gamer Control Panel crosshair");

        var key = string.Join('|', settings.Shape, settings.Color, settings.Size, settings.Thickness, settings.Gap, settings.Opacity, settings.Outline);
        var contentChanged = key != _renderedKey;
        if (contentChanged)
        {
            _bitmap = CrosshairRenderer.Render(settings);
            _renderedKey = key;
        }

        var bitmap = _bitmap!;
        var position = (X: centerX + settings.OffsetX - bitmap.CenterX, Y: centerY + settings.OffsetY - bitmap.CenterY);
        if (contentChanged)
        {
            LastUpdateSucceeded = _window.SetContent(position.X, position.Y, bitmap.Width, bitmap.Height, bitmap.Pixels);
        }
        else if (_position != position)
        {
            _window.Move(position.X, position.Y);
        }

        _position = position;
        if (_window.SetAlpha(faded ? (byte)0 : (byte)255))
        {
            IsFaded = faded;
        }
        else if (faded)
        {
            _window.Hide(); // see-through was refused: hiding does the same job
            return;
        }

        if (!_window.IsVisible)
        {
            _window.Show();
        }
    }

    public void Hide() => _window?.Hide();

    public void BringToTop()
    {
        if (_window?.IsVisible == true)
        {
            _window.BringToTop();
        }
    }

    public void Dispose()
    {
        _window?.Dispose();
        _window = null;
    }
}
