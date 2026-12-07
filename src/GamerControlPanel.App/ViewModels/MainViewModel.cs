using CommunityToolkit.Mvvm.ComponentModel;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Platform;

namespace GamerControlPanel.App.ViewModels;

public sealed class DashboardViewModel : ObservableObject
{
    public DashboardViewModel(ProfilesViewModel profiles, AppLoadViewModel load)
    {
        Profiles = profiles;
        Load = load;
    }

    public ProfilesViewModel Profiles { get; }

    public AppLoadViewModel Load { get; }

    /// <summary>Until game detection exists (stage 2) the desktop profile is always active.</summary>
    public GameProfile ActiveProfile => Profiles.DefaultProfile;

    public bool IsElevated => Elevation.IsElevated;
}

public sealed partial class MainViewModel : ObservableObject
{
    [ObservableProperty] private NavItem _selectedNav;

    public MainViewModel(DashboardViewModel dashboard, ProfilesViewModel profiles, SettingsViewModel settings, AppLoadViewModel load)
    {
        Profiles = profiles;
        Load = load;
        NavItems =
        [
            new NavItem("Nav.Dashboard", "", dashboard),
            new NavItem("Nav.Profiles", "", profiles),
            new NavItem("Nav.Games", "", new PlaceholderViewModel("Nav.Games", 2)),
            new NavItem("Nav.GameMode", "", new PlaceholderViewModel("Nav.GameMode", 6)),
            new NavItem("Nav.Graphics", "", new PlaceholderViewModel("Nav.Graphics", 7)),
            new NavItem("Nav.PerfTest", "", new PlaceholderViewModel("Nav.PerfTest", 8)),
            new NavItem("Nav.Settings", "", settings),
        ];
        _selectedNav = NavItems[0];
    }

    public IReadOnlyList<NavItem> NavItems { get; }

    public ProfilesViewModel Profiles { get; }

    public AppLoadViewModel Load { get; }

    public string VersionText => "v" + AppVersion.Display;

    public void OnWindowOpened() => Load.Start();

    public void OnWindowClosed() => Load.Stop();
}
