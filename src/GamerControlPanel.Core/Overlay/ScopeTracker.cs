using GamerControlPanel.Core.Models;

namespace GamerControlPanel.Core.Overlay;

/// <summary>
/// Works out whether the player is scoped in, from the scope key alone. The game is never asked,
/// so in <see cref="ScopeMode.Toggle"/> this is a count of presses: a scope the game closes by
/// itself (weapon switch, death) is not noticed until <see cref="Reset"/>.
/// </summary>
public sealed class ScopeTracker
{
    private ScopeMode _mode;
    private bool _wasDown;

    public bool IsScoped { get; private set; }

    /// <summary>Starts over, not scoped. A key that is already down does not count as a press.</summary>
    public void Reset(ScopeMode mode, bool isDown)
    {
        _mode = mode;
        _wasDown = isDown;
        IsScoped = mode == ScopeMode.Hold && isDown;
    }

    /// <summary>Feeds the key's current state; true if <see cref="IsScoped"/> changed.</summary>
    public bool Update(bool isDown)
    {
        var before = IsScoped;
        if (_mode == ScopeMode.Hold)
        {
            IsScoped = isDown;
        }
        else if (isDown && !_wasDown)
        {
            IsScoped = !IsScoped;
        }

        _wasDown = isDown;
        return IsScoped != before;
    }
}
