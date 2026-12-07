using System.Text.Json;
using GamerControlPanel.Core.Detection;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Models;
using GamerControlPanel.Core.Restore;
using GamerControlPanel.Core.Storage;
using Microsoft.Win32.SafeHandles;

namespace GamerControlPanel.Core.Boost;

/// <summary>
/// Changes the CPU priority of processes and puts it back. Each process is identified by its id
/// AND start time, so a later process that happens to get the same id is never touched.
/// Only the user's own apps in the current session can be changed (no administrator rights).
/// </summary>
public sealed class ProcessPriorityService : IRestoreHandler
{
    public const string RestoreCategory = "boost-priority";

    private readonly RestoreJournal _journal;

    public ProcessPriorityService(RestoreJournal journal)
    {
        _journal = journal;
    }

    public string Category => RestoreCategory;

    private enum Outcome
    {
        Changed,
        Unchanged,
        Denied,
        Failed,
    }

    /// <summary>Lowers the chosen apps (normal or above-normal priority) to below normal.</summary>
    public BestModeStep LowerApps(IReadOnlyCollection<string> exeNames, IReadOnlyList<ProcessEntry> processes, int sessionId)
    {
        if (exeNames.Count == 0)
        {
            return new BestModeStep(BestModeItem.LowerApps, BestModeResult.NothingToDo) { Note = "BestMode.Note.NoAppsChosen" };
        }

        var wanted = new HashSet<string>(exeNames, StringComparer.OrdinalIgnoreCase);
        var changed = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var found = false;
        var denied = 0;
        foreach (var process in processes)
        {
            if (!wanted.Contains(process.ExeName) || ProtectedProcesses.IsProtected(process.ExeName) || !BoostNative.IsInSession(process.ProcessId, sessionId))
            {
                continue;
            }

            found = true;
            var outcome = Change(process.ProcessId, process.ExeName, BoostNative.BELOW_NORMAL_PRIORITY_CLASS,
                original => original is BoostNative.NORMAL_PRIORITY_CLASS or BoostNative.ABOVE_NORMAL_PRIORITY_CLASS);
            if (outcome == Outcome.Changed)
            {
                changed.Add(process.ExeName);
            }
            else if (outcome is Outcome.Denied or Outcome.Failed)
            {
                denied++;
            }
        }

        if (!found)
        {
            return new BestModeStep(BestModeItem.LowerApps, BestModeResult.NothingToDo) { Note = "BestMode.Note.NoneRunning" };
        }

        if (changed.Count == 0)
        {
            return denied > 0
                ? new BestModeStep(BestModeItem.LowerApps, BestModeResult.Failed) { Note = "BestMode.Note.SomeDenied" }
                : new BestModeStep(BestModeItem.LowerApps, BestModeResult.AlreadyOn);
        }

        return new BestModeStep(BestModeItem.LowerApps, BestModeResult.Applied)
        {
            Names = changed.ToArray(),
            Note = denied > 0 ? "BestMode.Note.SomeDenied" : null,
        };
    }

    /// <summary>
    /// Raises the game's priority. Refused for games with anti-cheat: their process is never opened.
    /// </summary>
    public BestModeStep RaiseGame(BestModeGame game)
    {
        if (game.AntiCheat || ProtectedProcesses.IsAntiCheat(game.ExeName))
        {
            return new BestModeStep(BestModeItem.GamePriority, BestModeResult.NotAllowed) { Note = "BestMode.Note.AntiCheat" };
        }

        var target = game.Priority == GamePriorityLevel.High ? BoostNative.HIGH_PRIORITY_CLASS : BoostNative.ABOVE_NORMAL_PRIORITY_CLASS;
        var note = "GamePriority." + game.Priority;
        return Change(game.ProcessId, game.ExeName, target, original => BoostNative.Rank(original) is >= 0 && BoostNative.Rank(original) < BoostNative.Rank(target)) switch
        {
            Outcome.Changed => new BestModeStep(BestModeItem.GamePriority, BestModeResult.Applied) { Note = note },
            Outcome.Unchanged => new BestModeStep(BestModeItem.GamePriority, BestModeResult.AlreadyOn) { Note = note },
            _ => new BestModeStep(BestModeItem.GamePriority, BestModeResult.Failed),
        };
    }

    public void Restore(RestoreEntry entry)
    {
        var payload = JsonSerializer.Deserialize<PriorityPayload>(entry.Payload, JsonFile.Options) ?? throw new InvalidDataException("Empty priority payload.");
        using var handle = BoostNative.OpenProcess(BoostNative.PROCESS_QUERY_LIMITED_INFORMATION | BoostNative.PROCESS_SET_INFORMATION, false, payload.ProcessId);
        if (handle.IsInvalid)
        {
            return; // the process has ended (or is no longer ours to change): nothing to put back
        }

        if (!BoostNative.GetProcessTimes(handle, out var created, out _, out _, out _) || created != payload.CreationTime)
        {
            return; // another process got the same id
        }

        // Only if it still has the priority we gave it: otherwise the app or the user changed it since.
        if (BoostNative.GetPriorityClass(handle) == payload.Applied && !BoostNative.SetPriorityClass(handle, payload.Original))
        {
            Log.Warn($"Could not put the priority of {payload.ExeName} ({payload.ProcessId}) back.");
        }
    }

    private Outcome Change(int processId, string exeName, uint newClass, Func<uint, bool> shouldChange)
    {
        using var handle = BoostNative.OpenProcess(BoostNative.PROCESS_QUERY_LIMITED_INFORMATION | BoostNative.PROCESS_SET_INFORMATION, false, processId);
        if (handle.IsInvalid)
        {
            return Outcome.Denied; // e.g. an app running as administrator while we are not
        }

        if (!BoostNative.GetProcessTimes(handle, out var created, out _, out _, out _))
        {
            return Outcome.Failed;
        }

        var original = BoostNative.GetPriorityClass(handle);
        if (original == 0)
        {
            return Outcome.Failed;
        }

        if (!shouldChange(original))
        {
            return Outcome.Unchanged;
        }

        var key = $"boost-priority:{processId}:{created}";
        try
        {
            _journal.Record(new RestoreEntry
            {
                Key = key,
                Category = RestoreCategory,
                Payload = JsonSerializer.Serialize(new PriorityPayload
                {
                    ProcessId = processId,
                    CreationTime = created,
                    ExeName = exeName,
                    Original = original,
                    Applied = newClass,
                }, JsonFile.Options),
                Description = $"Priority of {exeName}",
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Could not write the restore journal; priority not changed.", ex);
            return Outcome.Failed;
        }

        if (!BoostNative.SetPriorityClass(handle, newClass))
        {
            _journal.Complete(key);
            return Outcome.Failed;
        }

        return Outcome.Changed;
    }

    /// <summary>Opens a process for priority changes (used by tests to check the result).</summary>
    internal static SafeProcessHandle OpenForQuery(int processId) =>
        BoostNative.OpenProcess(BoostNative.PROCESS_QUERY_LIMITED_INFORMATION, false, processId);

    private sealed class PriorityPayload
    {
        public int ProcessId { get; set; }

        public long CreationTime { get; set; }

        public string ExeName { get; set; } = "";

        public uint Original { get; set; }

        public uint Applied { get; set; }
    }
}
