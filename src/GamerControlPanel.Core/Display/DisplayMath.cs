using GamerControlPanel.Core.Models;

namespace GamerControlPanel.Core.Display;

/// <summary>
/// Pure math for display adjustments (no Windows calls, fully unit-tested).
/// <para>Gamma ramp: 3 × 256 16-bit values (red, then green, then blue) that the GPU uses to map
/// every output level. Our curve is applied ON TOP of the display's original ramp, so a color
/// calibration (ICC profile) is preserved.</para>
/// <para>Color matrix: 5 × 5, row-vector form used by the Windows Magnification API
/// (output = input × M; M[i, j] = how much input channel i adds to output channel j).</para>
/// </summary>
public static class DisplayMath
{
    public const int RampSize = 256;

    // Rec. 709 luminance weights.
    private const double LumR = 0.2126, LumG = 0.7152, LumB = 0.0722;

    /// <summary>
    /// Color-vision-deficiency simulation matrices (column form, out = S × in), severity 1.0,
    /// from Machado, Oliveira and Fernandes (2009). Used to compute daltonization (correction).
    /// </summary>
    private static readonly double[,] ProtanopiaSim =
    {
        { 0.152286, 1.052583, -0.204868 },
        { 0.114503, 0.786281, 0.099216 },
        { -0.003882, -0.048116, 1.051998 },
    };

    private static readonly double[,] DeuteranopiaSim =
    {
        { 0.367322, 0.860646, -0.227968 },
        { 0.280085, 0.672501, 0.047413 },
        { -0.011820, 0.042940, 0.968881 },
    };

    private static readonly double[,] TritanopiaSim =
    {
        { 1.255528, -0.076749, -0.178779 },
        { -0.078411, 0.930809, 0.147602 },
        { 0.004733, 0.691367, 0.303900 },
    };

    /// <summary>Error-shift matrices of the classic daltonization method (Fidaner et al.).</summary>
    private static readonly double[,] RedGreenShift = { { 0, 0, 0 }, { 0.7, 1, 0 }, { 0.7, 0, 1 } };

    private static readonly double[,] BlueYellowShift = { { 1, 0, 0.7 }, { 0, 1, 0.7 }, { 0, 0, 0 } };

    /// <summary>True when brightness, contrast, gamma and night mode are all neutral.</summary>
    public static bool IsRampNeutral(DisplaySettings s) =>
        s.Brightness == 100 && s.Contrast == 100 && Math.Abs(s.Gamma - 1.0) < 0.001 && s.NightLight == 0;

    /// <summary>True when saturation or a color filter needs the full-screen color matrix.</summary>
    public static bool NeedsColorMatrix(DisplaySettings s) =>
        s.Saturation != 100 || s.ColorFilter != ColorFilterMode.None;

    /// <summary>
    /// Output level (0..1) per channel for input level <paramref name="x"/> (0..1).
    /// <paramref name="strength"/> blends from no change (0) to the full effect (1).
    /// </summary>
    public static (double R, double G, double B) Curve(DisplaySettings s, double x, double strength = 1)
    {
        // Gamma above 1 lifts the mid-tones (dark areas become easier to see).
        var v = Math.Pow(x, 1.0 / s.Gamma);

        // Contrast stretches or compresses around mid-grey.
        v = ((v - 0.5) * (s.Contrast / 100.0)) + 0.5;

        // Brightness above 100 % lifts the dark end without clipping the bright end;
        // below 100 % it scales everything down.
        var b = s.Brightness / 100.0;
        v = b >= 1 ? v + ((b - 1) * (1 - v)) : v * b;
        v = Math.Clamp(v, 0, 1);

        // Night mode: warmer by reducing green a little and blue more (approximation).
        var n = s.NightLight / 100.0;
        var r = v;
        var g = v * (1 - (0.22 * n));
        var bl = v * (1 - (0.55 * n));

        return (Lerp(x, r, strength), Lerp(x, g, strength), Lerp(x, bl, strength));
    }

    /// <summary>The ramp to send to the display: our curve composed with the original ramp.</summary>
    public static ushort[] BuildRamp(DisplaySettings s, ushort[] original, double strength = 1)
    {
        ValidateRamp(original);
        var ramp = new ushort[RampSize * 3];
        for (var i = 0; i < RampSize; i++)
        {
            var (r, g, b) = Curve(s, i / (double)(RampSize - 1), strength);
            ramp[i] = Sample(original, 0, r);
            ramp[RampSize + i] = Sample(original, 1, g);
            ramp[(2 * RampSize) + i] = Sample(original, 2, b);
        }

        return ramp;
    }

    /// <summary>The linear ramp (what an uncalibrated display uses).</summary>
    public static ushort[] IdentityRamp()
    {
        var ramp = new ushort[RampSize * 3];
        for (var i = 0; i < RampSize; i++)
        {
            ramp[i] = ramp[RampSize + i] = ramp[(2 * RampSize) + i] = (ushort)(i * 257);
        }

        return ramp;
    }

    /// <summary>5 × 5 row-major color matrix for saturation and the color filter.</summary>
    public static float[] ColorMatrix(DisplaySettings s)
    {
        var m = s.ColorFilter == ColorFilterMode.Grayscale ? Saturation(0) : Saturation(s.Saturation / 100.0);
        var correction = s.ColorFilter switch
        {
            ColorFilterMode.Protanopia => Daltonize(ProtanopiaSim, RedGreenShift),
            ColorFilterMode.Deuteranopia => Daltonize(DeuteranopiaSim, RedGreenShift),
            ColorFilterMode.Tritanopia => Daltonize(TritanopiaSim, BlueYellowShift),
            _ => null,
        };
        if (correction is not null)
        {
            m = Multiply(m, correction); // first saturation, then the correction
        }

        var result = new float[25];
        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 3; j++)
            {
                result[(i * 5) + j] = (float)Math.Clamp(m[i, j], -2, 2);
            }
        }

        result[18] = 1; // alpha
        result[24] = 1; // the "w" (translation) row
        return result;
    }

    public static float[] IdentityColorMatrix()
    {
        var m = new float[25];
        for (var i = 0; i < 5; i++)
        {
            m[(i * 5) + i] = 1;
        }

        return m;
    }

    /// <summary>Row-vector form: out_j = (1 - s) · luminance + s · in_j.</summary>
    internal static double[,] Saturation(double s)
    {
        double[] lum = [LumR, LumG, LumB];
        var m = new double[3, 3];
        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 3; j++)
            {
                m[i, j] = (lum[i] * (1 - s)) + (i == j ? s : 0);
            }
        }

        return m;
    }

    /// <summary>
    /// Correction that moves the colors a viewer cannot tell apart into channels they can see:
    /// C = I + Shift × (I − Simulation), converted to row-vector form (transposed).
    /// </summary>
    internal static double[,] Daltonize(double[,] simulation, double[,] shift)
    {
        var error = new double[3, 3];
        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 3; j++)
            {
                error[i, j] = (i == j ? 1 : 0) - simulation[i, j];
            }
        }

        var shifted = Multiply(shift, error);
        var rowForm = new double[3, 3];
        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 3; j++)
            {
                rowForm[j, i] = (i == j ? 1 : 0) + shifted[i, j];
            }
        }

        return rowForm;
    }

    internal static double[,] Multiply(double[,] a, double[,] b)
    {
        var m = new double[3, 3];
        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 3; j++)
            {
                for (var k = 0; k < 3; k++)
                {
                    m[i, j] += a[i, k] * b[k, j];
                }
            }
        }

        return m;
    }

    private static ushort Sample(ushort[] original, int channel, double v)
    {
        var position = v * (RampSize - 1);
        var i0 = (int)Math.Floor(position);
        var i1 = Math.Min(i0 + 1, RampSize - 1);
        var t = position - i0;
        double a = original[(channel * RampSize) + i0];
        double b = original[(channel * RampSize) + i1];
        return (ushort)Math.Round(a + ((b - a) * t));
    }

    private static double Lerp(double from, double to, double t) => from + ((to - from) * t);

    private static void ValidateRamp(ushort[] ramp)
    {
        if (ramp.Length != RampSize * 3)
        {
            throw new ArgumentException($"A gamma ramp has {RampSize * 3} values.", nameof(ramp));
        }
    }
}
