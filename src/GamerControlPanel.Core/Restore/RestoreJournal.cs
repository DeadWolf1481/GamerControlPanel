using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.Core.Restore;

/// <summary>The original state of one thing the app is about to change.</summary>
public sealed class RestoreEntry
{
    /// <summary>Unique key of the changed thing, e.g. "power-plan" or "gamma:\\.\DISPLAY1".</summary>
    public required string Key { get; init; }

    /// <summary>Selects the <see cref="IRestoreHandler"/> that knows how to restore it.</summary>
    public required string Category { get; init; }

    /// <summary>Handler-specific JSON describing the original state.</summary>
    public required string Payload { get; init; }

    /// <summary>Human-readable description shown to the user.</summary>
    public string Description { get; init; } = "";

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.Now;
}

internal sealed class RestoreJournalDocument
{
    public int SchemaVersion { get; set; } = 1;

    public List<RestoreEntry> Entries { get; set; } = [];
}

/// <summary>
/// Persistent "undo log". Every system change is recorded here <b>before</b> it is made, so
/// it can be reverted when the game closes, when the user asks, or on the next start if the
/// app or the PC crashed in the meantime.
/// </summary>
public sealed class RestoreJournal
{
    private readonly string _path;
    private readonly object _gate = new();
    private readonly List<RestoreEntry> _entries;

    public RestoreJournal(string path)
    {
        _path = path;
        _entries = JsonFile.LoadOrCreate(path, () => new RestoreJournalDocument()).Entries ?? [];
    }

    public IReadOnlyList<RestoreEntry> Entries
    {
        get
        {
            lock (_gate)
            {
                return _entries.ToArray();
            }
        }
    }

    public bool HasPending
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count > 0;
            }
        }
    }

    /// <summary>
    /// Records the original state. If the key is already recorded the first value is kept,
    /// because it is the true original. Returns false in that case.
    /// Throws if the journal cannot be written: the caller must then NOT make the change.
    /// </summary>
    public bool Record(RestoreEntry entry)
    {
        lock (_gate)
        {
            if (_entries.Exists(e => e.Key == entry.Key))
            {
                return false;
            }

            _entries.Add(entry);
            try
            {
                Persist();
            }
            catch
            {
                _entries.Remove(entry);
                throw;
            }

            return true;
        }
    }

    /// <summary>Removes an entry after its change has been reverted.</summary>
    public void Complete(string key)
    {
        lock (_gate)
        {
            if (_entries.RemoveAll(e => e.Key == key) > 0)
            {
                Persist();
            }
        }
    }

    private void Persist() => JsonFile.Save(_path, new RestoreJournalDocument { Entries = _entries });
}
