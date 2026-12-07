using GamerControlPanel.Core.Models;

namespace GamerControlPanel.Core.Display;

public enum DisplayState
{
    /// <summary>Nothing is changed on screen.</summary>
    Off,
    Applied,
    /// <summary>Applied, but Windows only accepted a weaker gamma curve.</summary>
    Limited,
    /// <summary>The gamma ramp could not be changed (for example HDR is on).</summary>
    GammaFailed,
    /// <summary>The color filter / saturation could not be applied.</summary>
    ColorFailed,
}

public readonly record struct DisplayResult(DisplayState State, double GammaStrength);

/// <summary>Applies one profile's display settings: gamma ramp + color matrix.</summary>
public sealed class DisplayController
{
    private readonly GammaRampService _gamma;
    private readonly ColorEffectService _color;

    public DisplayController(GammaRampService gamma, ColorEffectService color)
    {
        _gamma = gamma;
        _color = color;
    }

    public bool IsActive => _gamma.IsActive || _color.IsActive;

    /// <summary>Applies <paramref name="settings"/>; null or disabled settings turn everything off.</summary>
    public DisplayResult Apply(DisplaySettings? settings)
    {
        if (settings is null || !settings.Enabled)
        {
            Reset();
            return new DisplayResult(DisplayState.Off, 0);
        }

        var state = DisplayState.Applied;
        var strength = 1.0;

        if (DisplayMath.IsRampNeutral(settings))
        {
            _gamma.RestoreAll();
        }
        else
        {
            var gamma = _gamma.Apply(settings);
            strength = gamma.Strength;
            if (!gamma.Success)
            {
                state = DisplayState.GammaFailed;
            }
            else if (gamma.Strength < 0.999)
            {
                state = DisplayState.Limited;
            }
        }

        if (DisplayMath.NeedsColorMatrix(settings))
        {
            if (!_color.Apply(DisplayMath.ColorMatrix(settings)) && state == DisplayState.Applied)
            {
                state = DisplayState.ColorFailed;
            }
        }
        else
        {
            _color.Reset();
        }

        if (!IsActive && state == DisplayState.Applied)
        {
            state = DisplayState.Off; // enabled, but every value is neutral
        }

        return new DisplayResult(state, strength);
    }

    public void Reset()
    {
        _gamma.RestoreAll();
        _color.Reset();
    }

    /// <summary>Re-applies the gamma ramp if a game or driver replaced it.</summary>
    public void Reassert() => _gamma.Reassert();
}
