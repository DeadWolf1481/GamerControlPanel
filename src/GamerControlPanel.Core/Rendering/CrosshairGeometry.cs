using GamerControlPanel.Core.Models;

namespace GamerControlPanel.Core.Rendering;

public enum CrosshairPrimitiveKind
{
    FillRectangle,
    FillEllipse,
    StrokeEllipse,
}

/// <summary>
/// One shape of a crosshair. X/Y/Width/Height is the bounding box in pixels; Stroke is used only
/// by <see cref="CrosshairPrimitiveKind.StrokeEllipse"/>.
/// </summary>
public readonly record struct CrosshairPrimitive(
    CrosshairPrimitiveKind Kind, double X, double Y, double Width, double Height, double Stroke, bool IsOutline);

/// <summary>
/// Turns crosshair settings into simple shapes. Shared by the settings preview and the overlay
/// window, so both always look the same. Rectangles are pixel-aligned to stay sharp.
/// </summary>
public static class CrosshairGeometry
{
    public const int OutlineWidth = 1;

    /// <summary>Builds the shapes centered on pixel (centerX, centerY). Outlines come first.</summary>
    public static IReadOnlyList<CrosshairPrimitive> Build(CrosshairSettings settings, int centerX, int centerY)
    {
        var shapes = new List<CrosshairPrimitive>(10);
        var t = Math.Clamp(settings.Thickness, CrosshairSettings.MinThickness, CrosshairSettings.MaxThickness);
        var size = Math.Clamp(settings.Size, CrosshairSettings.MinSize, CrosshairSettings.MaxSize);

        switch (settings.Shape)
        {
            case CrosshairShape.Dot:
            {
                double diameter = Math.Max(2, Math.Round(size / 4.0));
                shapes.Add(new(CrosshairPrimitiveKind.FillEllipse, centerX - diameter / 2, centerY - diameter / 2, diameter, diameter, 0, false));
                break;
            }

            case CrosshairShape.Circle:
            {
                double diameter = size;
                shapes.Add(new(CrosshairPrimitiveKind.StrokeEllipse, centerX - diameter / 2, centerY - diameter / 2, diameter, diameter, t, false));
                break;
            }

            default:
                AddCross(shapes, settings, centerX, centerY, size, t);
                break;
        }

        if (!settings.Outline)
        {
            return shapes;
        }

        var result = new List<CrosshairPrimitive>(shapes.Count * 2);
        foreach (var s in shapes)
        {
            result.Add(s.Kind == CrosshairPrimitiveKind.StrokeEllipse
                ? s with { Stroke = s.Stroke + 2 * OutlineWidth, IsOutline = true }
                : s with
                {
                    X = s.X - OutlineWidth,
                    Y = s.Y - OutlineWidth,
                    Width = s.Width + 2 * OutlineWidth,
                    Height = s.Height + 2 * OutlineWidth,
                    IsOutline = true,
                });
        }

        result.AddRange(shapes);
        return result;
    }

    private static void AddCross(List<CrosshairPrimitive> shapes, CrosshairSettings settings, int cx, int cy, int size, int t)
    {
        var half = Math.Max(1, size / 2);
        var gap = Math.Clamp(settings.Gap, 0, half - 1);
        var arm = half - gap;
        var tOffset = t / 2;  // the center line occupies [c - tOffset, c - tOffset + t)
        var odd = t % 2;      // odd thickness has a single center pixel: shift the far arms by one

        // left, right, top, bottom
        shapes.Add(new(CrosshairPrimitiveKind.FillRectangle, cx - gap - arm, cy - tOffset, arm, t, 0, false));
        shapes.Add(new(CrosshairPrimitiveKind.FillRectangle, cx + gap + odd, cy - tOffset, arm, t, 0, false));
        shapes.Add(new(CrosshairPrimitiveKind.FillRectangle, cx - tOffset, cy - gap - arm, t, arm, 0, false));
        shapes.Add(new(CrosshairPrimitiveKind.FillRectangle, cx - tOffset, cy + gap + odd, t, arm, 0, false));

        if (gap == 0)
        {
            // Without a gap the arms leave the center square empty: fill it.
            shapes.Add(new(CrosshairPrimitiveKind.FillRectangle, cx - tOffset, cy - tOffset, t, t, 0, false));
        }
    }
}
