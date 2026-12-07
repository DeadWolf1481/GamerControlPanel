using System.Windows;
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

    private void OnConfirm(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
