using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.Core.Stats;

/// <summary>
/// Play history (play-stats.json in the data folder): the last sessions plus running totals per
/// game. Written once when a game closes; never while playing.
/// </summary>
public sealed class PlayStatsStore
{
    public const int MaxSessions = 200;

    /// <summary>Sessions shorter than this (a game that crashed on start) are not kept.</summary>
    public static readonly TimeSpan MinimumSession = TimeSpan.FromSeconds(10);

    private readonly string _path;
    private readonly PlayStatsFile _file;
    private readonly object _gate = new();

    public PlayStatsStore(string path)
    {
        _path = path;
        _file = JsonFile.TryLoad<PlayStatsFile>(path, out var file) ? file : new PlayStatsFile();
        _file.Sessions ??= [];
        _file.Totals ??= [];
        _file.Sessions.RemoveAll(s => s is null || string.IsNullOrEmpty(s.GameId));
    }

    public event EventHandler? Changed;

    /// <summary>Oldest first.</summary>
    public IReadOnlyList<SessionRecord> Sessions
    {
        get
        {
            lock (_gate)
            {
                return _file.Sessions.ToArray();
            }
        }
    }

    public SessionRecord? Last => Sessions.LastOrDefault();

    public SessionRecord? LastFor(string gameId) => Sessions.LastOrDefault(s => s.GameId == gameId);

    /// <summary>Keeps a finished session. Returns false for sessions too short to count.</summary>
    public bool Add(SessionRecord record)
    {
        if (record.Open < MinimumSession || string.IsNullOrEmpty(record.GameId))
        {
            return false;
        }

        lock (_gate)
        {
            _file.Sessions.Add(record);
            if (_file.Sessions.Count > MaxSessions)
            {
                _file.Sessions.RemoveRange(0, _file.Sessions.Count - MaxSessions);
            }

            if (!_file.Totals.TryGetValue(record.GameId, out var total))
            {
                total = new GameTotal();
                _file.Totals[record.GameId] = total;
            }

            total.GameName = record.GameName;
            total.Seconds += record.OpenSeconds;
            total.Sessions++;
            total.LastPlayed = record.End;
            Save();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void Clear()
    {
        lock (_gate)
        {
            _file.Sessions.Clear();
            _file.Totals.Clear();
            Save();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Time the games were open since <paramref name="since"/> (sessions cut at that point).</summary>
    public TimeSpan PlayedSince(DateTimeOffset since)
    {
        var seconds = 0.0;
        foreach (var session in Sessions)
        {
            if (session.End <= since)
            {
                continue;
            }

            var start = session.Start < since ? since : session.Start;
            seconds += Math.Min(session.OpenSeconds, Math.Max(0, (session.End - start).TotalSeconds));
        }

        return TimeSpan.FromSeconds(seconds);
    }

    /// <summary>Most played games of all time.</summary>
    public IReadOnlyList<(string GameId, GameTotal Total)> TopGames(int count)
    {
        lock (_gate)
        {
            return _file.Totals
                .OrderByDescending(t => t.Value.Seconds)
                .Take(count)
                .Select(t => (t.Key, new GameTotal { GameName = t.Value.GameName, Seconds = t.Value.Seconds, Sessions = t.Value.Sessions, LastPlayed = t.Value.LastPlayed }))
                .ToArray();
        }
    }

    private void Save()
    {
        try
        {
            JsonFile.Save(_path, _file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Could not save {_path}.", ex);
        }
    }
}
