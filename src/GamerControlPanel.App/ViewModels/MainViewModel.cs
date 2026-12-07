using CommunityToolkit.Mvvm.ComponentModel;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Platform;

namespace GamerControlPanel.App.ViewModels;

public sealed class DashboardViewModel : ObservableObject
{
    public DashboardViewModel(SessionViewModel session, AppLoadViewModel load, GameModeViewModel gameMode)
    {
        Session = session;
        Load = load;
        GameMode = gameMode;
    }

    /// <summary>Best Mode status and its one-click button.</summary>
    public GameModeViewModel GameMode { get; }

    public SessionViewModel Session { get; }

    public AppLoadViewModel Load { get; }

    public bool IsElevated => Elevation.IsElevated;
}

public sealed partial class MainViewModel : ObservableObject
{
    [ObservableProperty] private NavItem _selectedNav;

    public MainViewModel(
        DashboardViewModel dashboard,
        ProfilesViewModel profiles,
        GamesViewModel games,
        GameModeViewModel gameMode,
        SettingsViewModel settings,
        AppLoadViewModel load)
    {
        Profiles = profiles;
        Load = load;
        NavItems =
        [
            new NavItem("Nav.Dashboard", "", dashboard),
            new NavItem("Nav.Profiles", "", profiles),
            new NavItem("Nav.Games", "", games),
            new NavItem("Nav.GameMode", "", gameMode),
            new NavItem("Nav.Graphics", "", new PlaceholderViewModel("Nav.Graphics", 7)),
            new NavItem("Nav.PerfTest", "", new PlaceholderViewModel("Nav.PerfTest", 8)),
            new NavItem("Nav.Settings", "", settings),
        ];
        _selectedNav = NavItems[0];
        games.OpenProfileRequested = ShowProfile;
        profiles.OpenGamesRequested = () => SelectedNav = NavItems.First(n => n.Page == games);
        profiles.OpenSettingsRequested = () => SelectedNav = NavItems.First(n => n.Page == settings);
        profiles.OpenGameModeRequested = () => SelectedNav = NavItems.First(n => n.Page == gameMode);
    }

    public IReadOnlyList<NavItem> NavItems { get; }

    public ProfilesViewModel Profiles { get; }

    public AppLoadViewModel Load { get; }

    public string VersionText => "v" + AppVersion.Display;

    /// <summary>The Game Mode page lists the running apps when it is opened (not in the background).</summary>
    partial void OnSelectedNavChanged(NavItem value)
    {
        if (value.Page is GameModeViewModel gameMode)
        {
            gameMode.RefreshAppsCommand.Execute(null);
        }
    }

    public void OnWindowOpened()
    {
        Load.Start();
        if (SelectedNav.Page is GameModeViewModel gameMode)
        {
            gameMode.RefreshAppsCommand.Execute(null);
        }
    }

    public void OnWindowClosed() => Load.Stop();

    /// <summary>Opens the Profiles page with <paramref name="profile"/> selected.</summary>
    public void ShowProfile(GameProfile profile)
    {
        Profiles.Selected = profile;
        SelectedNav = NavItems.First(n => n.Page == Profiles);
    }
}
