using CommunityToolkit.Mvvm.ComponentModel;
using GamerControlPanel.Core.Localization;

namespace GamerControlPanel.App.ViewModels;

/// <summary>A sidebar entry. App-lifetime object, so the localizer subscription is safe.</summary>
public sealed class NavItem : ObservableObject
{
    public NavItem(string titleKey, string glyph, object page)
    {
        TitleKey = titleKey;
        Glyph = glyph;
        Page = page;
        Localizer.Instance.LanguageChanged += (_, _) => OnPropertyChanged(nameof(Title));
    }

    public string TitleKey { get; }

    /// <summary>Character from Segoe Fluent Icons / Segoe MDL2 Assets.</summary>
    public string Glyph { get; }

    public object Page { get; }

    public string Title => Localizer.Get(TitleKey);
}

/// <summary>Page for a feature that arrives in a later roadmap stage.</summary>
public sealed class PlaceholderViewModel : ObservableObject
{
    private readonly string _titleKey;
    private readonly int _stage;

    public PlaceholderViewModel(string titleKey, int stage)
    {
        _titleKey = titleKey;
        _stage = stage;
        Localizer.Instance.LanguageChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(Message));
        };
    }

    public string Title => Localizer.Get(_titleKey);

    public string Message => Localizer.Format("Placeholder.Message", _stage);
}
