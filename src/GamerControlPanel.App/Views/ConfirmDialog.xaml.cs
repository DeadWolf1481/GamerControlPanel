using System.Windows;
using System.Windows.Threading;
using GamerControlPanel.App.Interop;
using GamerControlPanel.Core.Localization;

namespace GamerControlPanel.App.Views;

public partial class ConfirmDialog : Window
{
    public ConfirmDialog(string title, string message, string confirmText, bool destructive, bool showCancel)
    {
        InitializeComponent();
        Title = title;
        MessageText.Text = message;
        ConfirmButton.Content = confirmText;
        ConfirmButton.Style = (Style)FindResource(destructive ? "DangerButton" : "AccentButton");
        CancelButton.Content = Localizer.Get("Dialog.Cancel");
        CancelButton.Visibility = showCancel ? Visibility.Visible : Visibility.Collapsed;
        if (Owner is null)
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkMode.ApplyToWindow(this, AppHost.CaptionColor);
    }

    public void SetCancelText(string text) => CancelButton.Content = text;

    /// <summary>Counts down in the message; at zero the dialog closes as "cancel".</summary>
    public void StartCountdown(int seconds, Func<int, string> message)
    {
        var left = seconds;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) =>
        {
            left--;
            if (left <= 0)
            {
                timer.Stop();
                if (IsVisible)
                {
                    DialogResult = false;
                }

                return;
            }

            MessageText.Text = message(left);
        };
        Loaded += (_, _) => timer.Start();
        Closed += (_, _) => timer.Stop();
    }

    private void OnConfirm(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
