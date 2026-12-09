using CommunityToolkit.Mvvm.ComponentModel;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Platform;

namespace GamerControlPanel.App.ViewModels;

public sealed class DashboardViewModel : ObservableObject
{
    public DashboardViewModel(SessionViewModel session, AppLoadViewModel load, GameModeViewModel gameMode, PlayStatsViewModel playStats)
    {
        PlayStats = playStats;
        Session = session;
        Load = load;
        GameMode = gameMode;
    }

    /// <summary>Best Mode status and its one-click button.</summary>
    public GameModeViewModel GameMode { get; }

    public SessionViewModel Session { get; }

    /// <summary>Play history: last session, play time, most played games.</summary>
    public PlayStatsViewModel PlayStats { get; }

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
        ResolutionViewModel resolution,
        GraphicsViewModel graphics,
        SensitivityViewModel sensitivity,
        PerformanceTestViewModel perfTest,
        SettingsViewModel settings,
        AppLoadViewModel load)
    {
        Profiles = profiles;
        Load = load;
        Dashboard = dashboard;
        NavItems =
        [
            new NavItem("Nav.Dashboard", "", dashboard),
            new NavItem("Nav.Profiles", "", profiles),
            new NavItem("Nav.Games", "", games),
            new NavItem("Nav.GameMode", "", gameMode),
            new NavItem("Nav.Resolution", "", resolution),
            new NavItem("Nav.Graphics", "", graphics),
            new NavItem("Nav.Sensitivity", "", sensitivity),
            new NavItem("Nav.PerfTest","", perfTest),
            new NavItem("Nav.Settings", "", settings),
        ];
        _selectedNav = NavItems[0];
        games.OpenProfileRequested = ShowProfile;
        profiles.OpenGamesRequested = () => SelectedNav = NavItems.First(n => n.Page == games);
        profiles.OpenSettingsRequested = () => SelectedNav = NavItems.First(n => n.Page == settings);
        profiles.OpenGameModeRequested = () => SelectedNav = NavItems.First(n => n.Page == gameMode);
        profiles.OpenResolutionRequested = () => SelectedNav = NavItems.First(n => n.Page == resolution);
        profiles.OpenGraphicsRequested = gameId =>
        {
            SelectedNav = NavItems.First(n => n.Page == graphics);
            graphics.SelectGame(gameId);
        };
    }

    public IReadOnlyList<NavItem> NavItems { get; }

    public DashboardViewModel Dashboard { get; }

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
        else if (value.Page is ResolutionViewModel resolution)
        {
            resolution.OnShown();
        }
        else if (value.Page is GraphicsViewModel graphics)
        {
            graphics.OnShown();
        }
        else if (value.Page is PerformanceTestViewModel perfTest)
        {
            perfTest.OnShown();
        }
        else if (value.Page is GamesViewModel games)
        {
            games.OnShown();
        }
        else if (value.Page is ProfilesViewModel profiles)
        {
            profiles.OnShown();
        }
    }

    public void OnWindowOpened()
    {
        Load.Start();
        Dashboard.PlayStats.OnShown();
        if (SelectedNav.Page is GameModeViewModel gameMode)
        {
            gameMode.RefreshAppsCommand.Execute(null);
        }
        else if (SelectedNav.Page is ResolutionViewModel resolution)
        {
            resolution.OnShown();
        }
        else if (SelectedNav.Page is GraphicsViewModel graphics)
        {
            graphics.OnShown();
        }
        else if (SelectedNav.Page is PerformanceTestViewModel perfTest)
        {
            perfTest.OnShown();
        }
        else if (SelectedNav.Page is GamesViewModel games)
        {
            games.OnShown();
        }
        else if (SelectedNav.Page is ProfilesViewModel profiles)
        {
            profiles.OnShown();
        }
    }

    public void OnWindowClosed()
    {
        Load.Stop();
        Dashboard.PlayStats.OnHidden();
    }

    /// <summary>Opens the Profiles page with <paramref name="profile"/> selected.</summary>
    public void ShowProfile(GameProfile profile)
    {
        Profiles.Selected = profile;
        SelectedNav = NavItems.First(n => n.Page == Profiles);
    }
}
