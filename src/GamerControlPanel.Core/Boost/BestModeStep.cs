namespace GamerControlPanel.Core.Boost;

public enum BestModeItem
{
    /// <summary>Best Mode as a whole (an unexpected error).</summary>
    General,
    CloseApps,
    LowerApps,
    PowerMode,
    GameMode,
    GamePriority,
    PurgeStandby,
    CleanTemp,
    Restore,
    ReopenApps,
}

public enum BestModeResult
{
    Applied,
    AlreadyOn,
    NothingToDo,
    NeedsAdmin,
    /// <summary>Not done on purpose (e.g. the game has anti-cheat).</summary>
    NotAllowed,
    NotAvailable,
    Failed,
}

/// <summary>
/// One line of the Best Mode report. <see cref="Note"/> is a localization key with extra
/// information; <see cref="Names"/>, <see cref="Count"/> and <see cref="Bytes"/> carry data.
/// </summary>
public sealed record BestModeStep(BestModeItem Item, BestModeResult Result)
{
    public IReadOnlyList<string> Names { get; init; } = [];

    public int Count { get; init; }

    public long Bytes { get; init; }

    public string? Note { get; init; }
}

/// <summary>The game Best Mode was turned on for (null when the user turned it on by hand).</summary>
public sealed record BestModeGame(
    int ProcessId,
    string ExeName,
    string Name,
    bool AntiCheat,
    bool RaisePriority,
    Models.GamePriorityLevel Priority);

/// <summary>A copy of the options taken when Best Mode starts (the UI may change them meanwhile).</summary>
public sealed record BestModePlan(
    bool PowerMode,
    bool GameMode,
    bool LowerApps,
    bool CloseApps,
    bool ReopenClosedApps,
    bool CleanTemp,
    bool PurgeStandby,
    IReadOnlyList<string> LowerExes,
    IReadOnlyList<string> CloseExes)
{
    public static BestModePlan From(Models.BestModeOptions options) => new(
        options.PowerMode,
        options.GameMode,
        options.LowerApps,
        options.CloseApps,
        options.ReopenClosedApps,
        options.CleanTemp,
        options.PurgeStandby,
        options.ExesWith(Models.BackgroundAppAction.Lower),
        options.ExesWith(Models.BackgroundAppAction.Close));
}
