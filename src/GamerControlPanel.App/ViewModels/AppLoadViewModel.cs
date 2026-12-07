using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Platform;

namespace GamerControlPanel.App.ViewModels;

/// <summary>
/// The app's own CPU/RAM use. Sampled every 2 seconds, and only while the window is open:
/// in the tray nothing is polled.
/// </summary>
public sealed partial class AppLoadViewModel : ObservableObject
{
    private readonly AppLoadMonitor _monitor = new();
    private readonly DispatcherTimer _timer;

    [ObservableProperty] private string _cpuText = "–";
    [ObservableProperty] private string _ramText = "–";

    public AppLoadViewModel()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) => Update();
    }

    public void Start()
    {
        // The first sample is the CPU baseline; RAM can be shown right away.
        var sample = _monitor.Sample();
        RamText = FormatRam(sample);
        _timer.Start();
    }

    public void Stop() => _timer.Stop();

    private static string FormatRam(AppLoadSample sample) =>
        Localizer.Format("Format.Megabytes", (sample.RamBytes / 1048576.0).ToString("0", Localizer.Instance.Culture));

    private void Update()
    {
        var sample = _monitor.Sample();
        CpuText = Localizer.Format("Format.Percent", sample.CpuPercent.ToString("0.0", Localizer.Instance.Culture));
        RamText = FormatRam(sample);
    }
}
