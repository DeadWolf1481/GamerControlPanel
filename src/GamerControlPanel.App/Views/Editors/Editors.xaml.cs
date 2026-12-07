using System.Windows;
using System.Windows.Controls;
using GamerControlPanel.Core.Models;

namespace GamerControlPanel.App.Views.Editors;

public partial class DisplayEditor : UserControl
{
    public DisplayEditor() => InitializeComponent();
}

public partial class CrosshairEditor : UserControl
{
    public CrosshairEditor() => InitializeComponent();

    /// <summary>Common high-visibility crosshair colors.</summary>
    public static IReadOnlyList<string> PresetColors { get; } =
        ["#00FF66", "#FF3B3B", "#00E5FF", "#FFE600", "#FF00FF", "#FFFFFF"];

    private void OnPresetColorClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string color } && DataContext is CrosshairSettings settings)
        {
            settings.Color = color;
        }
    }
}

public partial class OverlayEditor : UserControl
{
    public OverlayEditor() => InitializeComponent();
}

public partial class BoostEditor : UserControl
{
    public BoostEditor() => InitializeComponent();
}

public partial class GraphicsEditor : UserControl
{
    public GraphicsEditor() => InitializeComponent();
}
