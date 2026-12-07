using GamerControlPanel.Core.Diagnostics;

namespace GamerControlPanel.Core.Restore;

/// <summary>Knows how to put one category of changes back to its original state.</summary>
public interface IRestoreHandler
{
    string Category { get; }

    void Restore(RestoreEntry entry);
}

public sealed record RestoreReport(int Restored, IReadOnlyList<string> Failed, IReadOnlyList<string> Unhandled)
{
    public bool AllRestored => Failed.Count == 0 && Unhandled.Count == 0;
}

/// <summary>Reverts journal entries newest-first, like an undo stack.</summary>
public sealed class RestoreCoordinator
{
    private readonly RestoreJournal _journal;
    private readonly Dictionary<string, IRestoreHandler> _handlers;

    public RestoreCoordinator(RestoreJournal journal, IEnumerable<IRestoreHandler> handlers)
    {
        _journal = journal;
        _handlers = handlers.ToDictionary(h => h.Category, StringComparer.Ordinal);
    }

    public RestoreJournal Journal => _journal;

    public RestoreReport RestoreAll(Func<RestoreEntry, bool>? filter = null)
    {
        var restored = 0;
        var failed = new List<string>();
        var unhandled = new List<string>();

        foreach (var entry in _journal.Entries.Reverse())
        {
            if (filter is not null && !filter(entry))
            {
                continue;
            }

            if (!_handlers.TryGetValue(entry.Category, out var handler))
            {
                unhandled.Add(entry.Key);
                continue;
            }

            try
            {
                handler.Restore(entry);
                _journal.Complete(entry.Key);
                restored++;
            }
            catch (Exception ex)
            {
                Log.Error($"Could not restore '{entry.Key}' ({entry.Category}).", ex);
                failed.Add(entry.Key);
            }
        }

        return new RestoreReport(restored, failed, unhandled);
    }
}
