using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Rendering;

namespace GamerControlPanel.App.Controls;

/// <summary>
/// Live crosshair preview. Uses the same <see cref="CrosshairGeometry"/> as the in-game overlay,
/// and redraws only when a crosshair setting changes.
/// </summary>
public sealed class CrosshairPreview : FrameworkElement
{
    public static readonly DependencyProperty SettingsProperty = DependencyProperty.Register(
        nameof(Settings), typeof(CrosshairSettings), typeof(CrosshairPreview),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnSettingsChanged));

    private CrosshairSettings? _subscribed;

    public CrosshairPreview()
    {
        // Subscribe only while on screen: profile objects live for the whole app session.
        Loaded += (_, _) => Subscribe(Settings);
        Unloaded += (_, _) => Subscribe(null);
    }

    public CrosshairSettings? Settings
    {
        get => (CrosshairSettings?)GetValue(SettingsProperty);
        set => SetValue(SettingsProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var settings = Settings;
        if (settings is null || !ColorHex.TryParse(settings.Color, out var rgb))
        {
            return;
        }

        var fill = new SolidColorBrush(Color.FromRgb(rgb.R, rgb.G, rgb.B));
        fill.Freeze();

        // Sizes are physical pixels, like the in-game overlay: undo the Windows display scaling
        // (at 125 % a 20 px crosshair would otherwise look 25 % bigger here than in the game).
        var dpi = VisualTreeHelper.GetDpi(this);
        var widthPx = ActualWidth * dpi.DpiScaleX;
        var heightPx = ActualHeight * dpi.DpiScaleY;
        var centerX = (int)Math.Round(widthPx / 2) + settings.OffsetX;
        var centerY = (int)Math.Round(heightPx / 2) + settings.OffsetY;

        dc.PushTransform(new ScaleTransform(1 / dpi.DpiScaleX, 1 / dpi.DpiScaleY));
        dc.PushOpacity(settings.Opacity / 100.0);
        foreach (var shape in CrosshairGeometry.Build(settings, centerX, centerY))
        {
            var brush = shape.IsOutline ? Brushes.Black : fill;
            var rect = new Rect(shape.X, shape.Y, shape.Width, shape.Height);
            switch (shape.Kind)
            {
                case CrosshairPrimitiveKind.FillRectangle:
                    dc.DrawRectangle(brush, null, rect);
                    break;
                case CrosshairPrimitiveKind.FillEllipse:
                    dc.DrawEllipse(brush, null, CenterOf(rect), rect.Width / 2, rect.Height / 2);
                    break;
                case CrosshairPrimitiveKind.StrokeEllipse:
                    var pen = new Pen(brush, shape.Stroke);
                    pen.Freeze();
                    dc.DrawEllipse(null, pen, CenterOf(rect), rect.Width / 2, rect.Height / 2);
                    break;
            }
        }

        dc.Pop(); // opacity
        dc.Pop(); // scale
    }

    private static Point CenterOf(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    private static void OnSettingsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var preview = (CrosshairPreview)d;
        if (preview.IsLoaded)
        {
            preview.Subscribe(e.NewValue as CrosshairSettings);
        }
    }

    private void Subscribe(CrosshairSettings? settings)
    {
        if (_subscribed is not null)
        {
            _subscribed.PropertyChanged -= OnSettingPropertyChanged;
        }

        _subscribed = settings;
        if (settings is not null)
        {
            settings.PropertyChanged += OnSettingPropertyChanged;
        }

        InvalidateVisual();
    }

    private void OnSettingPropertyChanged(object? sender, PropertyChangedEventArgs e) => InvalidateVisual();
}
