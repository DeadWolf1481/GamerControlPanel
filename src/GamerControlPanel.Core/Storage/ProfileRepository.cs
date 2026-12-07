using System.Text.RegularExpressions;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Models;

namespace GamerControlPanel.Core.Storage;

/// <summary>
/// One JSON file per profile in profiles/. The file name is the profile id. Deleted profiles
/// are moved to backups/profiles instead of being destroyed.
/// </summary>
public sealed partial class ProfileRepository
{
    private readonly string _directory;
    private readonly string _backupDirectory;

    public ProfileRepository(AppPaths paths)
    {
        _directory = paths.ProfilesDirectory;
        _backupDirectory = Path.Combine(paths.BackupsDirectory, "profiles");
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9_-]{0,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeIdPattern();

    /// <summary>Ids become file names, so only a safe ASCII subset is allowed.</summary>
    public static bool IsValidId(string? id) => id is not null && SafeIdPattern().IsMatch(id);

    public static string NewId() => "p-" + Guid.NewGuid().ToString("N")[..12];

    public static GameProfile CreateNew(string name) => new() { Id = NewId(), Name = name };

    /// <summary>
    /// A fresh profile for a game (all features off until the user turns them on), with id
    /// "g-&lt;gameId&gt;" unless that id is already taken.
    /// </summary>
    public static GameProfile CreateForGame(string gameId, string gameName, IEnumerable<string> existingIds)
    {
        var id = "g-" + gameId;
        if (!IsValidId(id) || existingIds.Contains(id, StringComparer.Ordinal))
        {
            id = NewId();
        }

        var name = gameName.Length > GameProfile.MaxNameLength ? gameName[..GameProfile.MaxNameLength] : gameName;
        return new GameProfile { Id = id, Name = name, GameId = gameId };
    }

    public static GameProfile Duplicate(GameProfile source, string name)
    {
        var copy = JsonFile.Clone(source);
        copy.Id = NewId();
        copy.Name = name;
        copy.GameId = null;
        return copy;
    }

    /// <summary>
    /// Loads all profiles: the default profile first (created if missing), the rest by name.
    /// </summary>
    public List<GameProfile> LoadAll(string defaultProfileName)
    {
        Directory.CreateDirectory(_directory);
        var profiles = new List<GameProfile>();

        foreach (var file in Directory.EnumerateFiles(_directory, "*.json"))
        {
            var id = Path.GetFileNameWithoutExtension(file);
            if (!IsValidId(id))
            {
                Log.Warn($"Skipping profile file with an invalid name: {file}");
                continue;
            }

            if (!JsonFile.TryLoad<GameProfile>(file, out var profile))
            {
                continue;
            }

            profile.Id = id; // the file name is the source of truth
            profile.Normalize(id == GameProfile.DefaultId ? defaultProfileName : id);
            profiles.Add(profile);
        }

        var defaultProfile = profiles.Find(p => p.IsDefault);
        if (defaultProfile is null)
        {
            defaultProfile = new GameProfile { Id = GameProfile.DefaultId, Name = defaultProfileName };
            Save(defaultProfile);
        }
        else
        {
            profiles.Remove(defaultProfile);
        }

        profiles.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        profiles.Insert(0, defaultProfile);
        return profiles;
    }

    public void Save(GameProfile profile) => JsonFile.Save(PathFor(profile.Id), profile);

    public void Delete(string id)
    {
        if (id == GameProfile.DefaultId)
        {
            throw new InvalidOperationException("The default profile cannot be deleted.");
        }

        var path = PathFor(id);
        if (!File.Exists(path))
        {
            return;
        }

        Directory.CreateDirectory(_backupDirectory);
        File.Move(path, Path.Combine(_backupDirectory, $"{id}-{DateTime.Now:yyyyMMdd-HHmmss}.json"), overwrite: true);
    }

    private string PathFor(string id)
    {
        if (!IsValidId(id))
        {
            throw new ArgumentException($"Invalid profile id '{id}'.", nameof(id));
        }

        return Path.Combine(_directory, id + ".json");
    }
}
