using System.Windows;
using GamerControlPanel.App.Views;

namespace GamerControlPanel.App.Services;

public interface IDialogService
{
    bool Confirm(string title, string message, string confirmText, bool destructive);

    void ShowError(string title, string message);

    /// <summary>
    /// Like Windows after a resolution change: confirm within <paramref name="seconds"/> or it counts
    /// as "no". Shown topmost in the middle of the screen (the main window may not fit any more).
    /// </summary>
    bool ConfirmWithCountdown(string title, Func<int, string> message, string confirmText, string cancelText, int seconds);
}

/// <summary>Dark-themed message boxes owned by the active window.</summary>
internal sealed class DialogService : IDialogService
{
    public bool Confirm(string title, string message, string confirmText, bool destructive)
    {
        var dialog = new ConfirmDialog(title, message, confirmText, destructive, showCancel: true) { Owner = FindOwner() };
        return dialog.ShowDialog() == true;
    }

    public void ShowError(string title, string message)
    {
        var dialog = new ConfirmDialog(title, message, "OK", destructive: false, showCancel: false) { Owner = FindOwner() };
        dialog.ShowDialog();
    }

    public bool ConfirmWithCountdown(string title, Func<int, string> message, string confirmText, string cancelText, int seconds)
    {
        var dialog = new ConfirmDialog(title, message(seconds), confirmText, destructive: false, showCancel: true)
        {
            Topmost = true,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
        };
        dialog.SetCancelText(cancelText);
        dialog.StartCountdown(seconds, message);
        return dialog.ShowDialog() == true;
    }

    private static Window? FindOwner()
    {
        var windows = Application.Current?.Windows.OfType<Window>().Where(w => w.IsVisible).ToList();
        return windows?.FirstOrDefault(w => w.IsActive) ?? windows?.FirstOrDefault();
    }
}
