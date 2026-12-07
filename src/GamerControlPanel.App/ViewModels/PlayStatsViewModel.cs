using System.Globalization;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerControlPanel.App.Services;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Stats;

namespace GamerControlPanel.App.ViewModels;

public sealed record TopGameItem(string Name, string TimeText, string SessionsText);

/// <summary>Formats play-history values for the screen.</summary>
internal static class StatsText
{
    private static CultureInfo Culture => Localizer.Instance.Culture;

    public static string Duration(TimeSpan value)
    {
        if (value.TotalMinutes < 1)
        {
            return Localizer.Format("Stats.Seconds", Math.Max(0, (int)value.TotalSeconds));
        }

        return value.TotalHours < 1
            ? Localizer.Format("Stats.Minutes", (int)value.TotalMinutes)
            : Localizer.Format("Stats.HoursMinutes", (int)value.TotalHours, value.Minutes);
    }

    public static string Temperature(float? value) => value is { } v ? v.ToString("0", Culture) + " °C" : "—";

    public static string Fps(double? value) => value is { } v ? v.ToString("0", Culture) : "—";

    public static string When(DateTimeOffset value)
    {
        var local = value.ToLocalTime();
        var time = local.ToString("HH:mm", Culture);
        var today = DateTime.Today;
        if (local.Date == today)
        {
            return Localizer.Format("Stats.TodayAt", time);
        }

        return local.Date == today.AddDays(-1)
            ? Localizer.Format("Stats.YesterdayAt", time)
            : local.ToString("d MMM HH:mm", Culture);
    }

    public static string AppLoad(SessionRecord record)
    {
        if (record.AppCpuPercent is null && record.AppMemoryBytes is null)
        {
            return "—";
        }

        var cpu = record.AppCpuPercent is { } c ? Localizer.Format("Format.Percent", c.ToString(c < 0.1 ? "0.00" : "0.0", Culture)) : "—";
        var ram = record.AppMemoryBytes is { } m ? Localizer.Format("Format.Megabytes", (m / 1048576.0).ToString("0", Culture)) : "—";
        return $"{cpu} · {ram}";
    }
}

/// <summary>
/// The play-history card on the dashboard: last session, play time today and this week, most
/// played games, and the game running now. Nothing is measured here; while the window is open
/// and a game runs, the live line follows the readings the overlay already takes.
/// </summary>
public sealed partial class PlayStatsViewModel : ObservableObject
{
    private readonly SessionStatsCoordinator _stats;
    private readonly IDialogService _dialogs;
    private readonly DispatcherTimer _liveTimer;
    private bool _shown;

    [ObservableProperty] private bool _hasHistory;
    [ObservableProperty] private string _lastTitle = "";
    [ObservableProperty] private string _lastOpen = "—";
    [ObservableProperty] private string _lastInFront = "—";
    [ObservableProperty] private string _lastGpuTemp = "—";
    [ObservableProperty] private string _lastCpuTemp = "—";
    [ObservableProperty] private string _lastFps = "—";
    [ObservableProperty] private string _lastFpsHint = "";
    [ObservableProperty] private string _lastAppLoad = "—";
    [ObservableProperty] private string _todayText = "—";
    [ObservableProperty] private string _weekText = "—";
    [ObservableProperty] private IReadOnlyList<TopGameItem> _topGames = [];
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private string _liveText = "";

    internal PlayStatsViewModel(SessionStatsCoordinator stats, IDialogService dialogs)
    {
        _stats = stats;
        _dialogs = dialogs;
        _stats.Store.Changed += (_, _) => Dispatch(Refresh);
        _stats.LiveChanged += (_, _) =>
        {
            if (_shown)
            {
                UpdateLive();
            }
        };

        // Time keeps running between readings (they come every few seconds at most).
        _liveTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(15) };
        _liveTimer.Tick += (_, _) => UpdateLive();
        Localizer.Instance.LanguageChanged += (_, _) =>
        {
            if (_shown)
            {
                Refresh();
            }
        };
    }

    /// <summary>The window opened: show current values; they follow changes until it closes.</summary>
    public void OnShown()
    {
        _shown = true;
        Refresh();
        _liveTimer.Start();
    }

    public void OnHidden()
    {
        _shown = false;
        _liveTimer.Stop();
    }

    public void Refresh()
    {
        var store = _stats.Store;
        var last = store.Last;
        HasHistory = last is not null;
        if (last is not null)
        {
            LastTitle = $"{last.GameName} · {StatsText.When(last.Start)}";
            LastOpen = StatsText.Duration(last.Open);
            LastInFront = StatsText.Duration(last.Foreground);
            LastGpuTemp = StatsText.Temperature(last.MaxGpuTemperature);
            LastCpuTemp = StatsText.Temperature(last.MaxCpuTemperature);
            LastFps = last.AverageFps is null ? "—" : Localizer.Format("Stats.FpsValue", StatsText.Fps(last.AverageFps), StatsText.Fps(last.LowFps));
            LastFpsHint = last.AverageFps is null ? Localizer.Get("Stats.FpsMissing") : "";
            LastAppLoad = StatsText.AppLoad(last);
        }

        var now = DateTimeOffset.Now;
        var live = _stats.Current;
        var liveToday = live is null ? TimeSpan.Zero : now - (live.Start > now.Date ? live.Start : new DateTimeOffset(now.Date));
        var liveWeek = live is null ? TimeSpan.Zero : now - live.Start;
        TodayText = StatsText.Duration(store.PlayedSince(new DateTimeOffset(now.Date)) + liveToday);
        WeekText = StatsText.Duration(store.PlayedSince(new DateTimeOffset(now.Date.AddDays(-6))) + liveWeek);
        TopGames = store.TopGames(3)
            .Select(t => new TopGameItem(t.Total.GameName, StatsText.Duration(TimeSpan.FromSeconds(t.Total.Seconds)),
                Localizer.Format("Stats.Sessions", t.Total.Sessions)))
            .ToArray();
        UpdateLive();
    }

    private void UpdateLive()
    {
        var live = _stats.Current;
        IsPlaying = live is not null;
        if (live is null)
        {
            LiveText = "";
            return;
        }

        var now = DateTimeOffset.Now;
        LiveText = Localizer.Format("Stats.Live", live.GameName, StatsText.Duration(now - live.Start),
            StatsText.Duration(live.ForegroundSoFar(now)), StatsText.Temperature(live.MaxGpuTemperature));
    }

    [RelayCommand]
    private void Clear()
    {
        if (!_dialogs.Confirm(Localizer.Get("Stats.ClearTitle"), Localizer.Get("Stats.ClearMessage"), Localizer.Get("Stats.Clear"), destructive: true))
        {
            return;
        }

        _stats.Store.Clear();
    }

    private static void Dispatch(Action action)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.BeginInvoke(action);
        }
    }
}
