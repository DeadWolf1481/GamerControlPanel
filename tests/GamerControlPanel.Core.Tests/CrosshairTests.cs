using System.Runtime.InteropServices;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Overlay;
using GamerControlPanel.Core.Rendering;

namespace GamerControlPanel.Core.Tests;

public class CrosshairRendererTests
{
    private static uint Alpha(uint pixel) => pixel >> 24;

    private static (uint R, uint G, uint B) Rgb(uint pixel) => ((pixel >> 16) & 0xFF, (pixel >> 8) & 0xFF, pixel & 0xFF);

    [Fact]
    public void Center_pixel_is_solid_color_when_there_is_no_gap()
    {
        var bitmap = CrosshairRenderer.Render(new CrosshairSettings { Shape = CrosshairShape.Cross, Color = "#FF0000", Gap = 0, Thickness = 1, Outline = false });
        var center = bitmap.PixelAt(bitmap.CenterX, bitmap.CenterY);
        Assert.Equal(255u, Alpha(center));
        Assert.Equal((255u, 0u, 0u), Rgb(center));
    }

    [Fact]
    public void Center_is_transparent_with_a_gap_and_arms_are_drawn()
    {
        var bitmap = CrosshairRenderer.Render(new CrosshairSettings { Shape = CrosshairShape.Cross, Size = 20, Gap = 4, Thickness = 1, Outline = false });
        Assert.Equal(0u, Alpha(bitmap.PixelAt(bitmap.CenterX, bitmap.CenterY)));
        Assert.Equal(255u, Alpha(bitmap.PixelAt(bitmap.CenterX + 6, bitmap.CenterY))); // right arm
        Assert.Equal(255u, Alpha(bitmap.PixelAt(bitmap.CenterX, bitmap.CenterY - 6))); // top arm
    }

    [Fact]
    public void Outline_puts_a_black_border_around_the_arms()
    {
        var bitmap = CrosshairRenderer.Render(new CrosshairSettings { Shape = CrosshairShape.Cross, Size = 20, Gap = 4, Thickness = 2, Outline = true, Color = "#00FF00" });
        // The pixel right above the horizontal right arm (arm rows are CenterY-1 and CenterY).
        var above = bitmap.PixelAt(bitmap.CenterX + 7, bitmap.CenterY - 2);
        Assert.Equal(255u, Alpha(above));
        Assert.Equal((0u, 0u, 0u), Rgb(above));
    }

    [Fact]
    public void Opacity_scales_alpha_and_pixels_stay_premultiplied()
    {
        var bitmap = CrosshairRenderer.Render(new CrosshairSettings { Shape = CrosshairShape.Circle, Size = 40, Thickness = 3, Opacity = 50, Outline = true });
        Assert.InRange(bitmap.Pixels.Max(Alpha), 120u, 135u);
        Assert.All(bitmap.Pixels, p =>
        {
            var (r, g, b) = Rgb(p);
            Assert.True(r <= Alpha(p) && g <= Alpha(p) && b <= Alpha(p), "premultiplied channels cannot exceed alpha");
        });
    }

    [Fact]
    public void Circle_is_a_ring_with_an_empty_middle_and_soft_edges()
    {
        var bitmap = CrosshairRenderer.Render(new CrosshairSettings { Shape = CrosshairShape.Circle, Size = 40, Thickness = 2, Outline = false });
        Assert.Equal(0u, Alpha(bitmap.PixelAt(bitmap.CenterX, bitmap.CenterY)));
        Assert.Contains(bitmap.Pixels, p => Alpha(p) == 255);
        Assert.Contains(bitmap.Pixels, p => Alpha(p) is > 0 and < 255); // anti-aliased edge
    }

    [Theory]
    [InlineData(CrosshairShape.Cross, 100, 10, 30, true)]
    [InlineData(CrosshairShape.Circle, 100, 10, 0, true)]
    [InlineData(CrosshairShape.Dot, 2, 1, 0, false)]
    public void Bitmap_contains_the_whole_crosshair_with_a_transparent_margin(CrosshairShape shape, int size, int thickness, int gap, bool outline)
    {
        var bitmap = CrosshairRenderer.Render(new CrosshairSettings { Shape = shape, Size = size, Thickness = thickness, Gap = gap, Outline = outline });
        for (var x = 0; x < bitmap.Width; x++)
        {
            Assert.Equal(0u, Alpha(bitmap.PixelAt(x, 0)));
            Assert.Equal(0u, Alpha(bitmap.PixelAt(x, bitmap.Height - 1)));
        }

        for (var y = 0; y < bitmap.Height; y++)
        {
            Assert.Equal(0u, Alpha(bitmap.PixelAt(0, y)));
            Assert.Equal(0u, Alpha(bitmap.PixelAt(bitmap.Width - 1, y)));
        }

        Assert.Contains(bitmap.Pixels, p => Alpha(p) > 0);
    }
}

/// <summary>Shows a real crosshair window and reads the screen pixel. Opt-in (GCP_INTEGRATION=1).</summary>
public class CrosshairIntegrationTests
{
    [IntegrationFact]
    public void The_crosshair_window_really_shows_on_screen_and_is_click_through()
    {
        // The app is per-monitor DPI aware (physical pixels); the test host is not, so do the
        // same on this thread or Windows would scale coordinates for us.
        var previousAwareness = SetThreadDpiAwarenessContext(new IntPtr(-4)); // PER_MONITOR_AWARE_V2
        try
        {
            ShowAndReadBack();
        }
        finally
        {
            SetThreadDpiAwarenessContext(previousAwareness);
        }
    }

    private static void ShowAndReadBack()
    {
        var (cx, cy) = ScreenGeometry.MonitorCenter(IntPtr.Zero);
        using var overlay = new CrosshairOverlay();
        var settings = new CrosshairSettings { Enabled = true, Shape = CrosshairShape.Cross, Size = 30, Thickness = 6, Gap = 0, Outline = false, Color = "#FF00FF" };

        overlay.Show(settings, cx, cy);
        Thread.Sleep(250); // let the compositor present it

        Assert.True(overlay.LastUpdateSucceeded);
        Assert.True(overlay.IsVisible);
        var pixel = ReadScreenPixel(cx, cy);

        // Scoped in: the window stays but nothing of it can be seen; then it comes back as it was.
        overlay.Show(settings, cx, cy, faded: true);
        Thread.Sleep(150);
        Assert.True(overlay.IsVisible && overlay.IsFaded);
        var fadedPixel = ReadScreenPixel(cx, cy);
        overlay.Show(settings, cx, cy);
        Thread.Sleep(150);
        Assert.False(overlay.IsFaded);
        var restoredPixel = ReadScreenPixel(cx, cy);
        overlay.Hide();

        // COLORREF is 0x00BBGGRR: magenta has high red and blue, low green.
        var (r, g, b) = (pixel & 0xFF, (pixel >> 8) & 0xFF, (pixel >> 16) & 0xFF);
        Assert.True(r > 200 && g < 60 && b > 200, $"expected magenta at the screen center, got R{r} G{g} B{b}");
        Assert.NotEqual(pixel, fadedPixel);
        Assert.Equal(pixel, restoredPixel);

        var exStyle = GetWindowLong(overlay.Window!.Handle, -20); // GWL_EXSTYLE
        Assert.NotEqual(0, exStyle & 0x20);       // WS_EX_TRANSPARENT: clicks go through
        Assert.NotEqual(0, exStyle & 0x08000000); // WS_EX_NOACTIVATE: never takes focus
    }

    /// <summary>
    /// Reads one composed screen pixel. CAPTUREBLT is required: without it, screen reads leave
    /// out layered (overlay) windows.
    /// </summary>
    private static uint ReadScreenPixel(int x, int y)
    {
        const uint SRCCOPY = 0x00CC0020, CAPTUREBLT = 0x40000000;
        var screen = GetDC(IntPtr.Zero);
        var memory = CreateCompatibleDC(screen);
        var bitmap = CreateCompatibleBitmap(screen, 1, 1);
        var previous = SelectObject(memory, bitmap);
        try
        {
            BitBlt(memory, 0, 0, 1, 1, screen, x, y, SRCCOPY | CAPTUREBLT);
            return GetPixel(memory, 0, 0);
        }
        finally
        {
            SelectObject(memory, previous);
            DeleteObject(bitmap);
            DeleteDC(memory);
            ReleaseDC(IntPtr.Zero, screen);
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int width, int height);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(IntPtr dest, int x, int y, int width, int height, IntPtr source, int sx, int sy, uint rop);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);

    [DllImport("gdi32.dll")]
    private static extern uint GetPixel(IntPtr dc, int x, int y);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);
}
