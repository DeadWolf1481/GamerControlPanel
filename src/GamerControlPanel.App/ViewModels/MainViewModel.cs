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
        GraphicsViewModel graphics,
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
            new NavItem("Nav.Graphics", "", graphics),
            new NavItem("Nav.PerfTest", "", new PlaceholderViewModel("Nav.PerfTest", 8)),
            new NavItem("Nav.Settings", "", settings),
        ];
        _selectedNav = NavItems[0];
        games.OpenProfileRequested = ShowProfile;
        profiles.OpenGamesRequested = () => SelectedNav = NavItems.First(n => n.Page == games);
        profiles.OpenSettingsRequested = () => SelectedNav = NavItems.First(n => n.Page == settings);
        profiles.OpenGameModeRequested = () => SelectedNav = NavItems.First(n => n.Page == gameMode);
        profiles.OpenGraphicsRequested = gameId =>
        {
            SelectedNav = NavItems.First(n => n.Page == graphics);
            graphics.SelectGame(gameId);
        };
    }

    public IReadOnlyList<NavItem> NavItems { get; }

    public ProfilesViewModel Profiles { get; }

    public AppLoadViewModel Load { get; }

    public string VersionText => "v" + AppVersion.Display;

    /// <summary>
    /// Pages that read something (Game Mode: running apps; Graphics: the hardware) do it when
    /// they are opened, never in the background.
    /// </summary>
    partial void OnSelectedNavChanged(NavItem value)
    {
        if (value.Page is GameModeViewModel gameMode)
        {
            gameMode.RefreshAppsCommand.Execute(null);
        }
        else if (value.Page is GraphicsViewModel graphics)
        {
            graphics.OnShown();
        }
    }

    public void OnWindowOpened()
    {
        Load.Start();
        if (SelectedNav.Page is GameModeViewModel gameMode)
        {
            gameMode.RefreshAppsCommand.Execute(null);
        }
        else if (SelectedNav.Page is GraphicsViewModel graphics)
        {
            graphics.OnShown();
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
