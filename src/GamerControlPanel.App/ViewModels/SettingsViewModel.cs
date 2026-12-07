using System.ComponentModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerControlPanel.App.Localization;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Platform;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.App.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private readonly AppPaths _paths;

    public SettingsViewModel(SettingsService settings, AppPaths paths, DisplayStateViewModel displayState, CrosshairStateViewModel crosshairState)
    {
        _settings = settings;
        _paths = paths;
        DisplayState = displayState;
        CrosshairState = crosshairState;

        var languages = new List<OptionItem<string>> { new("", () => Localizer.Get("Settings.LanguageAuto")) };
        languages.AddRange(Localizer.Instance.Available.Select(l => new OptionItem<string>(l.Code, () => l.Name)));
        Languages = languages;

        Settings.PropertyChanged += OnSettingsChanged;
    }

    public AppSettings Settings => _settings.Current;

    /// <summary>Shows whether the display shortcut could be registered.</summary>
    public DisplayStateViewModel DisplayState { get; }

    /// <summary>Shows whether the crosshair shortcut could be registered.</summary>
    public CrosshairStateViewModel CrosshairState { get; }

    public IReadOnlyList<OptionItem<string>> Languages { get; }

    public string SelectedLanguage
    {
        get => Settings.Language;
        set
        {
            value ??= "";
            if (value == Settings.Language)
            {
                return;
            }

            Settings.Language = value;
            Localizer.Instance.SetLanguage(value);
            OnPropertyChanged();
        }
    }

    public bool StartWithWindows
    {
        get => Settings.StartWithWindows;
        set
        {
            if (value != Settings.StartWithWindows && StartupRegistration.TrySet(value))
            {
                Settings.StartWithWindows = value;
            }

            OnPropertyChanged();
        }
    }

    public string DataFolder => _paths.Root;

    public string Version => AppVersion.Display;

    public bool IsElevated => Elevation.IsElevated;

    [RelayCommand]
    private void OpenDataFolder()
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { DataFolder }, UseShellExecute = false });
        }
        catch (Exception ex)
        {
            Log.Warn("Could not open the data folder.", ex);
        }
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e) => _settings.TrySave();
}
