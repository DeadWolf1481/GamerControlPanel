using CommunityToolkit.Mvvm.ComponentModel;
using GamerControlPanel.Core.Models;

namespace GamerControlPanel.App.ViewModels;

/// <summary>What is happening right now: the running game (if any) and the active profile.</summary>
public sealed partial class SessionViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInGame))]
    private GameDefinition? _currentGame;

    [ObservableProperty] private GameProfile _activeProfile;

    public SessionViewModel(GameProfile defaultProfile)
    {
        _activeProfile = defaultProfile;
    }

    public bool IsInGame => CurrentGame is not null;
}
