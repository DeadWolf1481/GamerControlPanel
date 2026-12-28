using CommunityToolkit.Mvvm.ComponentModel;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Models;

namespace GamerControlPanel.App.Localization;

/// <summary>
/// A choice in a ComboBox whose text follows the current language.
/// Instances are long-lived (static lists or app-lifetime view models), so the
/// subscription to the localizer never leaks.
/// </summary>
public class OptionItem : ObservableObject
{
    private readonly Func<string> _display;

    public OptionItem(Func<string> display)
    {
        _display = display;
        Localizer.Instance.LanguageChanged += (_, _) => OnPropertyChanged(nameof(Display));
    }

    public string Display => _display();

    /// <summary>The text depends on something besides the language (e.g. a detected value).</summary>
    public void RefreshDisplay() => OnPropertyChanged(nameof(Display));

    public override string ToString() => Display;
}

public sealed class OptionItem<T> : OptionItem
{
    public OptionItem(T value, Func<string> display)
        : base(display)
    {
        Value = value;
    }

    public T Value { get; }
}

/// <summary>Localized choices for enum settings. Keys: "&lt;Prefix&gt;.&lt;EnumName&gt;".</summary>
public static class Options
{
    public static IReadOnlyList<OptionItem<ColorFilterMode>> ColorFilters { get; } = ForEnum<ColorFilterMode>("ColorFilter");

    public static IReadOnlyList<OptionItem<CrosshairShape>> CrosshairShapes { get; } = ForEnum<CrosshairShape>("CrosshairShape");

    public static IReadOnlyList<OptionItem<ScopeMode>> ScopeModes { get; } = ForEnum<ScopeMode>("ScopeMode");

    public static IReadOnlyList<OptionItem<OverlayPosition>> OverlayPositions { get; } = ForEnum<OverlayPosition>("OverlayPosition");

    public static IReadOnlyList<OptionItem<GraphicsPreset>> GraphicsPresets { get; } = ForEnum<GraphicsPreset>("GraphicsPreset");

    public static IReadOnlyList<OptionItem<GamePriorityLevel>> GamePriorities { get; } = ForEnum<GamePriorityLevel>("GamePriority");

    /// <summary>A resolution with another shape than the screen: stretched or with black bars.</summary>
    public static IReadOnlyList<OptionItem<Core.Display.ModeScaling>> ResolutionScalings { get; } = ForEnum<Core.Display.ModeScaling>("Resolution.Scaling");

    /// <summary>"Does this game have anti-cheat?" Unknown counts as yes (the safe side).</summary>
    public static IReadOnlyList<OptionItem<bool>> AntiCheatChoices { get; } =
    [
        new(true, () => Localizer.Get("Games.AntiCheatYes")),
        new(false, () => Localizer.Get("Games.AntiCheatNo")),
    ];

    /// <summary>What Best Mode does with a background app.</summary>
    public static IReadOnlyList<OptionItem<BackgroundAppAction>> AppActions { get; } = ForEnum<BackgroundAppAction>("AppAction");

    public static IReadOnlyList<OptionItem<GpuVendorPreference>> GpuVendors { get; } = ForEnum<GpuVendorPreference>("GpuVendor");

    /// <summary>How often the overlay reads the sensors (1 or 2 seconds).</summary>
    public static IReadOnlyList<OptionItem<int>> SensorIntervals { get; } =
    [
        new(1, () => Localizer.Format("Settings.IntervalSeconds", 1)),
        new(2, () => Localizer.Format("Settings.IntervalSeconds", 2)),
    ];

    private static OptionItem<T>[] ForEnum<T>(string prefix)
        where T : struct, Enum =>
        Enum.GetValues<T>().Select(v => new OptionItem<T>(v, () => Localizer.Get($"{prefix}.{v}"))).ToArray();
}
