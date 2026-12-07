using System.Windows;
using GamerControlPanel.App.Views;

namespace GamerControlPanel.App.Services;

public interface IDialogService
{
    bool Confirm(string title, string message, string confirmText, bool destructive);

    void ShowError(string title, string message);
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

    private static Window? FindOwner()
    {
        var windows = Application.Current?.Windows.OfType<Window>().Where(w => w.IsVisible).ToList();
        return windows?.FirstOrDefault(w => w.IsActive) ?? windows?.FirstOrDefault();
    }
}
