using GamerControlPanel.Core.Models;

namespace GamerControlPanel.Core.Rendering;

/// <summary>
/// A rendered crosshair: premultiplied 32-bit pixels (0xAARRGGBB, top row first), ready for a
/// layered window. (<see cref="CenterX"/>, <see cref="CenterY"/>) is the pixel that must sit on
/// the aiming point.
/// </summary>
public sealed record CrosshairBitmap(int Width, int Height, int CenterX, int CenterY, uint[] Pixels)
{
    public uint PixelAt(int x, int y) => Pixels[(y * Width) + x];
}

/// <summary>
/// Draws <see cref="CrosshairGeometry"/> shapes into a small pixel buffer with anti-aliased edges.
/// Pure C#, no graphics API: runs only when a crosshair setting changes, then the bitmap is reused.
/// </summary>
public static class CrosshairRenderer
{
    private const int Samples = 4; // 4 × 4 samples per pixel for round edges

    public static CrosshairBitmap Render(CrosshairSettings settings)
    {
        if (!ColorHex.TryParse(settings.Color, out var rgb))
        {
            ColorHex.TryParse(CrosshairSettings.DefaultColor, out rgb);
        }

        var shapes = CrosshairGeometry.Build(settings, 0, 0);

        // Bounds of everything, with a 1 px margin; always include the center pixel.
        double minX = 0, minY = 0, maxX = 1, maxY = 1;
        foreach (var s in shapes)
        {
            var grow = s.Kind == CrosshairPrimitiveKind.StrokeEllipse ? s.Stroke / 2 : 0;
            minX = Math.Min(minX, s.X - grow);
            minY = Math.Min(minY, s.Y - grow);
            maxX = Math.Max(maxX, s.X + s.Width + grow);
            maxY = Math.Max(maxY, s.Y + s.Height + grow);
        }

        var left = (int)Math.Floor(minX) - 1;
        var top = (int)Math.Floor(minY) - 1;
        var width = (int)Math.Ceiling(maxX) + 1 - left;
        var height = (int)Math.Ceiling(maxY) + 1 - top;

        // Premultiplied float channels.
        var a = new float[width * height];
        var r = new float[width * height];
        var g = new float[width * height];
        var b = new float[width * height];

        foreach (var shape in shapes)
        {
            var (sr, sg, sb) = shape.IsOutline ? (0f, 0f, 0f) : (rgb.R / 255f, rgb.G / 255f, rgb.B / 255f);
            var grow = shape.Kind == CrosshairPrimitiveKind.StrokeEllipse ? shape.Stroke / 2 : 0;
            var x0 = Math.Max(0, (int)Math.Floor(shape.X - grow) - left);
            var y0 = Math.Max(0, (int)Math.Floor(shape.Y - grow) - top);
            var x1 = Math.Min(width, (int)Math.Ceiling(shape.X + shape.Width + grow) - left);
            var y1 = Math.Min(height, (int)Math.Ceiling(shape.Y + shape.Height + grow) - top);

            for (var py = y0; py < y1; py++)
            {
                for (var px = x0; px < x1; px++)
                {
                    var coverage = (float)Coverage(shape, px + left, py + top);
                    if (coverage <= 0)
                    {
                        continue;
                    }

                    // "Source over" in premultiplied form.
                    var i = (py * width) + px;
                    var keep = 1 - coverage;
                    a[i] = coverage + (a[i] * keep);
                    r[i] = (sr * coverage) + (r[i] * keep);
                    g[i] = (sg * coverage) + (g[i] * keep);
                    b[i] = (sb * coverage) + (b[i] * keep);
                }
            }
        }

        // Opacity applies to the finished crosshair (like the settings preview).
        var opacity = Math.Clamp(settings.Opacity, CrosshairSettings.MinOpacity, CrosshairSettings.MaxOpacity) / 100f;
        var pixels = new uint[width * height];
        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i] = (ToByte(a[i] * opacity) << 24) | (ToByte(r[i] * opacity) << 16) | (ToByte(g[i] * opacity) << 8) | ToByte(b[i] * opacity);
        }

        return new CrosshairBitmap(width, height, -left, -top, pixels);
    }

    /// <summary>Fraction (0..1) of pixel (px, py) covered by the shape.</summary>
    private static double Coverage(CrosshairPrimitive s, int px, int py)
    {
        switch (s.Kind)
        {
            case CrosshairPrimitiveKind.FillRectangle:
            {
                // Exact overlap area of the pixel square and the rectangle.
                var ox = Math.Min(px + 1, s.X + s.Width) - Math.Max(px, s.X);
                var oy = Math.Min(py + 1, s.Y + s.Height) - Math.Max(py, s.Y);
                return ox > 0 && oy > 0 ? ox * oy : 0;
            }

            case CrosshairPrimitiveKind.FillEllipse:
            {
                double cx = s.X + (s.Width / 2), cy = s.Y + (s.Height / 2), rx = s.Width / 2, ry = s.Height / 2;
                return Supersample(px, py, (x, y) =>
                {
                    double dx = (x - cx) / rx, dy = (y - cy) / ry;
                    return (dx * dx) + (dy * dy) <= 1;
                });
            }

            default: // StrokeEllipse (a ring)
            {
                double cx = s.X + (s.Width / 2), cy = s.Y + (s.Height / 2), radius = s.Width / 2;
                double inner = radius - (s.Stroke / 2), outer = radius + (s.Stroke / 2);
                return Supersample(px, py, (x, y) =>
                {
                    var d = Math.Sqrt(((x - cx) * (x - cx)) + ((y - cy) * (y - cy)));
                    return d >= inner && d <= outer;
                });
            }
        }
    }

    private static double Supersample(int px, int py, Func<double, double, bool> inside)
    {
        var hits = 0;
        for (var sy = 0; sy < Samples; sy++)
        {
            for (var sx = 0; sx < Samples; sx++)
            {
                if (inside(px + ((sx + 0.5) / Samples), py + ((sy + 0.5) / Samples)))
                {
                    hits++;
                }
            }
        }

        return hits / (double)(Samples * Samples);
    }

    private static uint ToByte(float value) => (uint)Math.Clamp((int)MathF.Round(value * 255), 0, 255);
}
