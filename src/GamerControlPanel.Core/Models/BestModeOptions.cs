using CommunityToolkit.Mvvm.ComponentModel;
using GamerControlPanel.Core.Boost;

namespace GamerControlPanel.Core.Models;

/// <summary>What Best Mode does with one background app. The user picks it; the default is nothing.</summary>
public enum BackgroundAppAction
{
    None,
    Lower,
    Close,
}

public sealed class BackgroundAppRule
{
    /// <summary>File name of the program, e.g. "Discord.exe".</summary>
    public string ExeName { get; set; } = "";

    public BackgroundAppAction Action { get; set; }
}

/// <summary>
/// What "Best Mode" does (the same for every game). Every change is recorded in the restore
/// journal before it is made and reverted when Best Mode turns off. Options that cannot be
/// undone or need administrator rights are off by default.
/// </summary>
public partial class BestModeOptions : ObservableObject
{
    /// <summary>Windows power mode "Best performance" (or the High performance plan).</summary>
    [ObservableProperty] private bool _powerMode = true;

    /// <summary>Turn Windows Game Mode on if the user had turned it off.</summary>
    [ObservableProperty] private bool _gameMode = true;

    /// <summary>Lower the priority of the apps marked "Lower".</summary>
    [ObservableProperty] private bool _lowerApps = true;

    /// <summary>Close the apps marked "Close" (none are marked by default).</summary>
    [ObservableProperty] private bool _closeApps = true;

    /// <summary>Start the closed apps again when Best Mode turns off.</summary>
    [ObservableProperty] private bool _reopenClosedApps = true;

    /// <summary>Deleting temporary files cannot be undone, so it is off by default.</summary>
    [ObservableProperty] private bool _cleanTemp;

    /// <summary>Frees the standby memory list. Requires administrator rights.</summary>
    [ObservableProperty] private bool _purgeStandby;

    /// <summary>The user's choice per background app. Apps not listed are never touched.</summary>
    public List<BackgroundAppRule> Apps { get; set; } = [];

    public BackgroundAppAction GetAction(string exeName) =>
        Apps.FirstOrDefault(r => string.Equals(r.ExeName, exeName, StringComparison.OrdinalIgnoreCase))?.Action ?? BackgroundAppAction.None;

    /// <summary>Sets the action for an app; "None" removes it from the list. False for protected programs.</summary>
    public bool SetAction(string exeName, BackgroundAppAction action)
    {
        if (!IsValidExeName(exeName) || ProtectedProcesses.IsProtected(exeName))
        {
            return false;
        }

        Apps.RemoveAll(r => string.Equals(r.ExeName, exeName, StringComparison.OrdinalIgnoreCase));
        if (action != BackgroundAppAction.None)
        {
            Apps.Add(new BackgroundAppRule { ExeName = exeName, Action = action });
        }

        return true;
    }

    public IReadOnlyList<string> ExesWith(BackgroundAppAction action) =>
        Apps.Where(r => r.Action == action).Select(r => r.ExeName).ToArray();

    /// <summary>Drops broken, duplicate and protected entries (a hand-edited or older settings file).</summary>
    public void Normalize()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var clean = new List<BackgroundAppRule>();
        foreach (var rule in (Apps ?? []).AsEnumerable().Reverse()) // the last entry for an exe wins
        {
            if (rule is null
                || !IsValidExeName(rule.ExeName)
                || rule.Action == BackgroundAppAction.None
                || !Enum.IsDefined(rule.Action)
                || ProtectedProcesses.IsProtected(rule.ExeName)
                || !seen.Add(rule.ExeName))
            {
                continue;
            }

            clean.Add(rule);
        }

        clean.Reverse();
        Apps = clean;
    }

    private static bool IsValidExeName(string? name) =>
        !string.IsNullOrWhiteSpace(name)
        && name.Length <= 260
        && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
        && name.IndexOfAny(['\\', '/', ':']) < 0
        && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
}
