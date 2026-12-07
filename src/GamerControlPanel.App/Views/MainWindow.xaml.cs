using System.Windows;
using GamerControlPanel.App.Interop;

namespace GamerControlPanel.App.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkMode.ApplyToWindow(this, AppHost.CaptionColor);
    }
}
