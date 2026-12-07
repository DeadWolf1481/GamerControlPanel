using GamerControlPanel.Core.Restore;

namespace GamerControlPanel.Core.Tests;

public class RestoreJournalTests
{
    private static RestoreEntry Entry(string key, string payload = "{}", string category = "test") =>
        new() { Key = key, Category = category, Payload = payload };

    [Fact]
    public void Recorded_entries_survive_a_restart()
    {
        using var temp = new TempFolder();
        var path = temp.File("restore-journal.json");

        new RestoreJournal(path).Record(Entry("power-plan", "\"balanced\""));
        var reopened = new RestoreJournal(path);

        Assert.True(reopened.HasPending);
        Assert.Equal("\"balanced\"", Assert.Single(reopened.Entries).Payload);
    }

    [Fact]
    public void Recording_the_same_key_twice_keeps_the_true_original()
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("j.json"));

        Assert.True(journal.Record(Entry("gamma", "original")));
        Assert.False(journal.Record(Entry("gamma", "already-modified")));

        Assert.Equal("original", Assert.Single(journal.Entries).Payload);
    }

    [Fact]
    public void Complete_removes_the_entry_on_disk()
    {
        using var temp = new TempFolder();
        var path = temp.File("j.json");
        var journal = new RestoreJournal(path);
        journal.Record(Entry("a"));

        journal.Complete("a");

        Assert.False(new RestoreJournal(path).HasPending);
    }

    [Fact]
    public void RestoreAll_reverts_newest_first_and_clears_the_journal()
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("j.json"));
        journal.Record(Entry("first"));
        journal.Record(Entry("second"));
        journal.Record(Entry("third"));
        var handler = new RecordingHandler();

        var report = new RestoreCoordinator(journal, [handler]).RestoreAll();

        Assert.Equal(["third", "second", "first"], handler.Restored);
        Assert.Equal(3, report.Restored);
        Assert.True(report.AllRestored);
        Assert.False(journal.HasPending);
    }

    [Fact]
    public void Failed_or_unhandled_entries_stay_in_the_journal()
    {
        using var temp = new TempFolder();
        var journal = new RestoreJournal(temp.File("j.json"));
        journal.Record(Entry("ok"));
        journal.Record(Entry("boom"));
        journal.Record(Entry("orphan", category: "no-handler"));
        var handler = new RecordingHandler { FailOn = "boom" };

        var report = new RestoreCoordinator(journal, [handler]).RestoreAll();

        Assert.Equal(1, report.Restored);
        Assert.Equal(["boom"], report.Failed);
        Assert.Equal(["orphan"], report.Unhandled);
        Assert.Equal(["boom", "orphan"], journal.Entries.Select(e => e.Key).Order().ToArray());
    }

    private sealed class RecordingHandler : IRestoreHandler
    {
        public string Category => "test";

        public string? FailOn { get; init; }

        public List<string> Restored { get; } = [];

        public void Restore(RestoreEntry entry)
        {
            if (entry.Key == FailOn)
            {
                throw new InvalidOperationException("simulated failure");
            }

            Restored.Add(entry.Key);
        }
    }
}
