namespace GamerControlPanel.Core.Launch;

/// <summary>Where a game is started from.</summary>
public enum LaunchSource
{
    Steam,
    Epic,
    Riot,
    Ubisoft,

    /// <summary>A shortcut, .url or .exe the player picked for the game.</summary>
    Shortcut,

    /// <summary>A game the player added: the exe they picked.</summary>
    Executable,
}

/// <summary>
/// How a game is started: the same way the store's own "Play" button or desktop shortcut does it
/// (a store link such as steam://rungameid/730, or the store's client with its launch arguments).
/// The game's own files are never opened or changed.
/// </summary>
/// <param name="FileOrUri">A store link (opened by the store) or a file to open.</param>
/// <param name="Arguments">Arguments for <paramref name="FileOrUri"/> (Riot Client), else null.</param>
public sealed record LaunchTarget(LaunchSource Source, string FileOrUri, string? Arguments = null)
{
    public bool IsUri => FileOrUri.Contains("://", StringComparison.Ordinal);
}

/// <summary>A game a store's own files say is installed.</summary>
/// <param name="Title">The store's name for it.</param>
/// <param name="InstallPath">Its folder (only listed, to see which game it is).</param>
public sealed record StoreInstall(string Title, string InstallPath, LaunchTarget Target);

/// <summary>Reads one store's list of installed games from its own local files. Never writes.</summary>
public interface IStoreLibrary
{
    LaunchSource Source { get; }

    /// <summary>False when the store is not installed.</summary>
    bool IsPresent { get; }

    IReadOnlyList<StoreInstall> ReadInstalls();
}
