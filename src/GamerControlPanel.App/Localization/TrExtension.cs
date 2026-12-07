using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;
using GamerControlPanel.Core.Localization;

namespace GamerControlPanel.App.Localization;

/// <summary>
/// XAML: <c>Text="{l:Tr Nav.Profiles}"</c>. Binds to the localizer, so the text updates
/// immediately when the language changes.
/// </summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TrExtension : MarkupExtension
{
    public TrExtension()
    {
    }

    public TrExtension(string key)
    {
        Key = key;
    }

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding(nameof(Localizer.Revision))
        {
            Source = Localizer.Instance,
            Mode = BindingMode.OneWay,
            Converter = TrConverter.Instance,
            ConverterParameter = Key,
        };
        return binding.ProvideValue(serviceProvider);
    }

    private sealed class TrConverter : IValueConverter
    {
        public static readonly TrConverter Instance = new();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            Localizer.Get(parameter as string ?? "");

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            Binding.DoNothing;
    }
}
