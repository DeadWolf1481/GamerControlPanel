using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerControlPanel.App.Services;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Platform;
using GamerControlPanel.Core.Stats;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.App.ViewModels;

/// <summary>One measured part of the self-test.</summary>
public sealed record PerfPhaseItem(string Name, string CpuText, string RamText, LoadLevel Level, string VerdictText)
{
    public bool IsVeryLight => Level == LoadLevel.VeryLight;

    public bool IsLight => Level == LoadLevel.Light;

    public bool IsHigh => Level == LoadLevel.High;
}

/// <summary>A self-test step: what is shown while measuring, and for how long.</summary>
internal sealed record PerfPhase(string NameKey, Action? Show, Action? Hide, TimeSpan WarmUp);

/// <summary>
/// Performance Test page (stage 8): this app's own CPU and memory use, measured now in the same
/// situations as in a game (idle, crosshair, overlay with sensors), and as recorded during the
/// last game session. Nothing touches any game.
/// </summary>
public sealed partial class PerformanceTestViewModel : ObservableObject
{
    public static readonly TimeSpan MeasureTime = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Longest wait for the app to settle before a step is measured. Right after the app starts or a
    /// page opens, .NET still optimizes code in the background for a few seconds; that one-time work
    /// is not what runs next to a game, so it is not measured. A load that stays high is still measured.
    /// </summary>
    public static readonly TimeSpan SettleLimit = TimeSpan.FromSeconds(10);

    /// <summary>Processor time per second (ms) under which the app counts as settled, on any number of cores.</summary>
    public const double SettledMillisecondsPerSecond = 50;

    private readonly SessionStatsCoordinator _stats;
    private readonly IReadOnlyList<PerfPhase> _phases;
    private readonly Func<bool> _gameRunning;

    [ObservableProperty] private string _statusText = "";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResults))]
    private IReadOnlyList<PerfPhaseItem> _results = [];
    [ObservableProperty] private string _summaryText = "";
    [ObservableProperty] private bool _hasSummary;
    [ObservableProperty] private LoadLevel _summaryLevel;
    [ObservableProperty] private bool _hasLastSession;
    [ObservableProperty] private string _lastSessionTitle = "";
    [ObservableProperty] private string _lastSessionCpu = "—";
    [ObservableProperty] private string _lastSessionRam = "—";
    [ObservableProperty] private string _lastSessionVerdict = "";

    internal PerformanceTestViewModel(SessionStatsCoordinator stats, CrosshairCoordinator crosshair, PerformanceOverlayCoordinator overlay, SettingsService settings, Func<bool> gameRunning)
    {
        _stats = stats;
        _gameRunning = gameRunning;
        _stats.Store.Changed += (_, _) => RefreshLastSession();

        // With "hide when scoped" on: the most the crosshair ever does.
        var crosshairSettings = new CrosshairSettings { Enabled = true, HideWhenScoped = true };
        var overlaySettings = new OverlaySettings
        {
            Enabled = true,
            ShowCpuTemp = settings.Current.CpuTemperatureEnabled,
        };
        _phases =
        [
            new PerfPhase("PerfTest.PhaseIdle", null, null, TimeSpan.FromSeconds(1.5)),
            new PerfPhase("PerfTest.PhaseCrosshair", () => crosshair.ShowTest(crosshairSettings), crosshair.CancelTest, TimeSpan.FromSeconds(0.5)),

            // The sensors open in the background first (a one-time cost, not measured).
            new PerfPhase("PerfTest.PhaseOverlay", () =>
            {
                overlaySettings.ShowCpuTemp = settings.Current.CpuTemperatureEnabled;
                overlay.ShowTest(overlaySettings);
            }, overlay.CancelTest, TimeSpan.FromSeconds(2.5)),
        ];
    }

    public bool HasResults => Results.Count > 0;

    /// <summary>The page was opened.</summary>
    public void OnShown() => RefreshLastSession();

    /// <summary>Measures every phase; the test windows show in the middle of the screen.</summary>
    [RelayCommand]
    private async Task RunAsync()
    {
        if (_gameRunning())
        {
            StatusText = Localizer.Get("PerfTest.GameRunning");
            return;
        }

        Results = [];
        HasSummary = false;
        var results = new List<PerfPhaseItem>();
        try
        {
            for (var i = 0; i < _phases.Count; i++)
            {
                var phase = _phases[i];
                var name = Localizer.Get(phase.NameKey);
                StatusText = Localizer.Format("PerfTest.Measuring", name, i + 1, _phases.Count);
                phase.Show?.Invoke();
                await Task.Delay(phase.WarmUp);
                await SettleAsync(phase.Show);
                phase.Show?.Invoke();
                var (cpu, ram) = await MeasureAsync(MeasureTime, phase.Show);
                phase.Hide?.Invoke();

                var level = LoadVerdict.For(cpu, ram);
                results.Add(new PerfPhaseItem(name, CpuText(cpu), RamText(ram), level, Localizer.Get($"PerfTest.Level.{level}")));
                Results = results.ToArray();
                Log.Info($"Performance test: {phase.NameKey} CPU {cpu:0.###} % of all cores ({LoadVerdict.MillisecondsPerSecond(cpu, Environment.ProcessorCount):0.#} ms/s), RAM {ram / 1048576.0:0} MB → {level}.");
            }

            SummaryLevel = LoadVerdict.Worst(results.Select(r => r.Level));
            SummaryText = Localizer.Get($"PerfTest.Summary.{SummaryLevel}");
            HasSummary = true;
            StatusText = Localizer.Format("PerfTest.Done", DateTime.Now.ToString("t", Localizer.Instance.Culture));
        }
        finally
        {
            foreach (var phase in _phases)
            {
                phase.Hide?.Invoke();
            }
        }
    }

    /// <summary>
    /// This process's share of all processor cores and its highest private memory over
    /// <paramref name="duration"/>. <paramref name="keepShown"/> re-arms the 5-second test windows.
    /// </summary>
    private static async Task<(double CpuPercent, long PeakRamBytes)> MeasureAsync(TimeSpan duration, Action? keepShown)
    {
        var monitor = new AppLoadMonitor();
        var cpuStart = AppLoadMonitor.ProcessCpuTime();
        var clock = Stopwatch.StartNew();
        var peak = monitor.Sample().RamBytes;
        var rearmed = false;
        while (clock.Elapsed < duration)
        {
            await Task.Delay(500);
            peak = Math.Max(peak, monitor.Sample().RamBytes);
            if (!rearmed && clock.Elapsed > TimeSpan.FromSeconds(2))
            {
                rearmed = true;
                keepShown?.Invoke();
            }
        }

        var cpu = LoadVerdict.CpuPercent(AppLoadMonitor.ProcessCpuTime() - cpuStart, clock.Elapsed, Environment.ProcessorCount);
        return (cpu, peak);
    }

    /// <summary>
    /// Waits until one second passes with less than <see cref="SettledMillisecondsPerSecond"/> of
    /// processor time, or <see cref="SettleLimit"/>.
    /// </summary>
    private static async Task SettleAsync(Action? keepShown)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < SettleLimit)
        {
            var cpuStart = AppLoadMonitor.ProcessCpuTime();
            var second = Stopwatch.StartNew();
            await Task.Delay(1000);
            var settled = (AppLoadMonitor.ProcessCpuTime() - cpuStart).TotalMilliseconds / second.Elapsed.TotalSeconds <= SettledMillisecondsPerSecond;
            keepShown?.Invoke();
            if (settled)
            {
                return;
            }
        }
    }

    private void RefreshLastSession()
    {
        var last = _stats.Store.Sessions.LastOrDefault(s => s.AppCpuPercent is not null);
        HasLastSession = last is not null;
        if (last is null)
        {
            return;
        }

        LastSessionTitle = $"{last.GameName} · {StatsText.When(last.Start)} · {StatsText.Duration(last.Open)}";
        LastSessionCpu = CpuText(last.AppCpuPercent ?? 0);
        LastSessionRam = last.AppMemoryBytes is { } ram ? RamText(ram) : "—";
        var level = LoadVerdict.For(last.AppCpuPercent ?? 0, last.AppMemoryBytes ?? 0);
        LastSessionVerdict = Localizer.Get($"PerfTest.Level.{level}");
    }

    private static string CpuText(double percent)
    {
        var culture = Localizer.Instance.Culture;
        var ms = LoadVerdict.MillisecondsPerSecond(percent, Environment.ProcessorCount);
        return Localizer.Format("PerfTest.CpuValue",
            Localizer.Format("Format.Percent", percent.ToString(percent < 0.1 ? "0.00" : "0.0", culture)),
            ms.ToString(ms < 10 ? "0.0" : "0", culture));
    }

    private static string RamText(long bytes) =>
        Localizer.Format("Format.Megabytes", (bytes / 1048576.0).ToString("0", Localizer.Instance.Culture));
}
