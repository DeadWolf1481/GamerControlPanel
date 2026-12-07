using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GamerControlPanel.App.Overlay;

public readonly record struct OverlayLine(string Label, string Value, bool Highlight = false);

/// <summary>
/// Draws the overlay text into a small premultiplied bitmap (for a layered window). Runs only
/// when a shown value changes, at most once per sensor interval.
/// </summary>
internal static class PerformanceOverlayRenderer
{
    private static readonly Typeface Font = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Brush LabelBrush = Frozen(Color.FromRgb(0xB4, 0xBC, 0xC8));
    private static readonly Brush ValueBrush = Frozen(Colors.White);
    private static readonly Brush HighlightBrush = Frozen(Color.FromRgb(0x5C, 0xE0, 0x7A));
    private static readonly Brush ShadowBrush = Frozen(Color.FromArgb(0xC0, 0, 0, 0));

    /// <param name="scale">Display scaling × the profile's size setting (1.0 = 100 %).</param>
    /// <param name="backgroundOpacity">0-100.</param>
    public static (int Width, int Height, uint[] Pixels) Render(IReadOnlyList<OverlayLine> lines, double scale, int backgroundOpacity)
    {
        var fontSize = 13 * scale;
        var padding = Math.Round(8 * scale);
        var gap = Math.Round(10 * scale);
        var lineHeight = Math.Round(fontSize * 1.4);

        var labels = lines.Select(l => Text(l.Label, LabelBrush, fontSize)).ToList();
        var values = lines.Select(l => Text(l.Value, l.Highlight ? HighlightBrush : ValueBrush, fontSize)).ToList();
        var labelWidth = labels.Count == 0 ? 0 : labels.Max(t => t.WidthIncludingTrailingWhitespace);
        var valueWidth = values.Count == 0 ? 0 : values.Max(t => t.WidthIncludingTrailingWhitespace);

        var width = (int)Math.Ceiling((padding * 2) + labelWidth + gap + valueWidth);
        var height = (int)Math.Ceiling((padding * 2) + (lineHeight * lines.Count));

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            if (backgroundOpacity > 0)
            {
                var background = Frozen(Color.FromArgb((byte)Math.Round(Math.Clamp(backgroundOpacity, 0, 100) * 2.55), 0x10, 0x12, 0x16));
                dc.DrawRoundedRectangle(background, null, new Rect(0, 0, width, height), 6 * scale, 6 * scale);
            }

            for (var i = 0; i < lines.Count; i++)
            {
                var y = padding + (i * lineHeight) + ((lineHeight - labels[i].Height) / 2);
                DrawWithShadow(dc, labels[i], new Point(padding, y), lines[i].Label, LabelBrush, fontSize);
                DrawWithShadow(dc, values[i], new Point(padding + labelWidth + gap, y), lines[i].Value,
                    lines[i].Highlight ? HighlightBrush : ValueBrush, fontSize);
            }
        }

        var bitmap = new RenderTargetBitmap(Math.Max(1, width), Math.Max(1, height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var buffer = new int[bitmap.PixelWidth * bitmap.PixelHeight];
        bitmap.CopyPixels(buffer, bitmap.PixelWidth * 4, 0);
        return (bitmap.PixelWidth, bitmap.PixelHeight, MemoryMarshal.Cast<int, uint>(buffer).ToArray());
    }

    private static void DrawWithShadow(DrawingContext dc, FormattedText text, Point at, string content, Brush brush, double size)
    {
        // A soft shadow keeps the text readable even with a transparent background.
        dc.DrawText(Text(content, ShadowBrush, size), new Point(at.X + 1, at.Y + 1));
        dc.DrawText(text, at);
    }

    private static FormattedText Text(string text, Brush brush, double size) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Font, size, brush, null, TextFormattingMode.Display, 1.0);

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
