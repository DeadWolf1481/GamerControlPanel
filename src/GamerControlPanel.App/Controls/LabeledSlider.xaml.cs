using System.Windows;
using System.Windows.Controls;
using GamerControlPanel.Core.Localization;

namespace GamerControlPanel.App.Controls;

public enum SliderUnit
{
    None,
    Percent,
    Pixels,
}

/// <summary>Label + slider + formatted value, used by every settings editor.</summary>
public partial class LabeledSlider : UserControl
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(LabeledSlider), new PropertyMetadata(""));

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(LabeledSlider),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnFormatChanged));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(LabeledSlider), new PropertyMetadata(0d));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(LabeledSlider), new PropertyMetadata(100d));

    public static readonly DependencyProperty StepProperty =
        DependencyProperty.Register(nameof(Step), typeof(double), typeof(LabeledSlider), new PropertyMetadata(1d));

    public static readonly DependencyProperty DecimalsProperty =
        DependencyProperty.Register(nameof(Decimals), typeof(int), typeof(LabeledSlider), new PropertyMetadata(0, OnFormatChanged));

    public static readonly DependencyProperty UnitProperty =
        DependencyProperty.Register(nameof(Unit), typeof(SliderUnit), typeof(LabeledSlider), new PropertyMetadata(SliderUnit.None, OnFormatChanged));

    private static readonly DependencyPropertyKey DisplayTextKey =
        DependencyProperty.RegisterReadOnly(nameof(DisplayText), typeof(string), typeof(LabeledSlider), new PropertyMetadata(""));

    public static readonly DependencyProperty DisplayTextProperty = DisplayTextKey.DependencyProperty;

    public LabeledSlider()
    {
        InitializeComponent();
        UpdateDisplayText();

        // Subscribe only while visible, so closed pages are not kept alive by the localizer.
        Loaded += (_, _) =>
        {
            Localizer.Instance.LanguageChanged -= OnLanguageChanged;
            Localizer.Instance.LanguageChanged += OnLanguageChanged;
            UpdateDisplayText();
        };
        Unloaded += (_, _) => Localizer.Instance.LanguageChanged -= OnLanguageChanged;
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public double Step
    {
        get => (double)GetValue(StepProperty);
        set => SetValue(StepProperty, value);
    }

    public int Decimals
    {
        get => (int)GetValue(DecimalsProperty);
        set => SetValue(DecimalsProperty, value);
    }

    public SliderUnit Unit
    {
        get => (SliderUnit)GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    public string DisplayText => (string)GetValue(DisplayTextProperty);

    private static void OnFormatChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((LabeledSlider)d).UpdateDisplayText();

    private void OnLanguageChanged(object? sender, EventArgs e) => UpdateDisplayText();

    private void UpdateDisplayText()
    {
        var number = Value.ToString("F" + Math.Clamp(Decimals, 0, 4), Localizer.Instance.Culture);
        var text = Unit switch
        {
            SliderUnit.Percent => Localizer.Format("Format.Percent", number),
            SliderUnit.Pixels => Localizer.Format("Format.Pixels", number),
            _ => number,
        };
        SetValue(DisplayTextKey, text);
    }
}
