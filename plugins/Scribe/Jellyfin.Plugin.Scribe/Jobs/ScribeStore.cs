using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Jellyfin.Plugin.Scribe.Engines;

namespace Jellyfin.Plugin.Scribe.Jobs;

/// <summary>One finished job, for the history on the page.</summary>
public sealed class HistoryEntry
{
    /// <summary>Gets or sets the entry's own id, to remove it from the history.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>Gets or sets a value indicating whether its message was closed on the title's page.</summary>
    public bool Hidden { get; set; }

    /// <summary>Gets or sets the item id.</summary>
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Gets or sets the title shown.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets when it finished (UTC).</summary>
    public DateTime At { get; set; }

    /// <summary>Gets or sets a value indicating whether it worked.</summary>
    public bool Ok { get; set; }

    /// <summary>Gets or sets the languages written.</summary>
    public List<string> Languages { get; set; } = new();

    /// <summary>Gets or sets a short message (error, or what was skipped).</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets how long it took, in seconds.</summary>
    public double Seconds { get; set; }

    /// <summary>Gets or sets the length of the audio, in seconds.</summary>
    public double AudioSeconds { get; set; }

    /// <summary>Gets or sets how many subtitles were written.</summary>
    public int Cues { get; set; }

    /// <summary>Gets or sets how many names were corrected with the glossary.</summary>
    public int NameFixes { get; set; }

    /// <summary>Gets or sets how many misspelt words were fixed with the word list.</summary>
    public int SpellFixes { get; set; }

    /// <summary>Gets or sets where the text came from: "audio", or "subtitles" when existing ones were translated.</summary>
    public string Source { get; set; } = "audio";

    /// <summary>Gets or sets what listened: "cpu", "gpu:&lt;name&gt;" or "server".</summary>
    public string Device { get; set; } = string.Empty;

    /// <summary>Gets or sets how much of the audio had already been heard before an earlier stop (0 to 1).</summary>
    public double Resumed { get; set; }

    /// <summary>Gets or sets who listened, when it wasn't Whisper alone: "both" or "parakeet".</summary>
    public string Ears { get; set; } = string.Empty;

    /// <summary>Gets or sets why the second engine wasn't used, when it was asked for.</summary>
    public string EarNote { get; set; } = string.Empty;

    /// <summary>Gets or sets how many places the second engine put right.</summary>
    public int EarFixes { get; set; }

    /// <summary>Gets or sets who asked for it.</summary>
    public string By { get; set; } = string.Empty;

    /// <summary>Gets or sets the parts skipped because Jellyfin knows them as intro or credits, in seconds.</summary>
    public double Skipped { get; set; }

    /// <summary>Gets or sets where the subtitles went: empty (next to the video) or "metadata" (Jellyfin's metadata folder).</summary>
    public string SavedIn { get; set; } = string.Empty;

    /// <summary>Gets or sets the Scribe version that did the job: tells at a glance whether an update was in use.</summary>
    public string Version { get; set; } = string.Empty;

    /// <summary>Gets the languages looked for online and not found (only when downloading alone was asked).</summary>
    public List<string> NotFound { get; init; } = new();

    /// <summary>Gets the copies put back in time with the film ("it: +2.5 s").</summary>
    public List<string> Synced { get; init; } = new();

    /// <summary>Gets the languages given a copy in the chosen look.</summary>
    public List<string> Styled { get; init; } = new();

    /// <summary>Gets the languages downloaded instead of made, with where from ("it: Open Subtitles (hash)").</summary>
    public List<string> Downloaded { get; init; } = new();

    /// <summary>Gets or sets how many lines were found by listening again to the silences.</summary>
    public int GapLines { get; set; }

    /// <summary>Gets or sets how many stretches in another language were marked.</summary>
    public int Foreign { get; set; }

    /// <summary>Gets or sets how many stretches written in the wrong language were heard again correctly.</summary>
    public int Recovered { get; set; }

    /// <summary>Gets or sets a value indicating whether the notes of the job are there to read.</summary>
    public bool Report { get; set; }

    /// <summary>Gets or sets the channels still to be told about it.</summary>
    public List<string> ToTell { get; set; } = new();
}

/// <summary>Scribe's memory: what was done, and the requests still waiting.</summary>
public sealed class ScribeStore
{
    // Notes are kept for the latest jobs only: a hundred kilobytes a film.
    private const int MostReports = 50;

    private readonly string _path;
    private readonly string _reports;
    private readonly object _lock = new();
    private State _state;

    /// <summary>Initializes a new instance of the <see cref="ScribeStore"/> class.</summary>
    /// <param name="setup">Scribe's folders.</param>
    public ScribeStore(EngineSetup setup)
    {
        _path = Path.Combine(setup.Root, "state.json");
        _reports = ReportFolder(setup);
        try
        {
            _state = File.Exists(_path) ? JsonSerializer.Deserialize<State>(File.ReadAllText(_path)) ?? new State() : new State();
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            _state = new State();
        }
    }

    /// <summary>The folder of the jobs' notes.</summary>
    /// <param name="setup">Scribe's folders.</param>
    /// <returns>The path.</returns>
    public static string ReportFolder(EngineSetup setup) => Path.Combine(setup.Root, "reports");

    /// <summary>The notes of a job.</summary>
    /// <param name="id">The entry's id.</param>
    /// <returns>The entry and the file, or null when there are none.</returns>
    public (HistoryEntry Entry, string Path)? Report(string id)
    {
        lock (_lock)
        {
            var entry = _state.History.FirstOrDefault(h => h.Id == id && h.Report);
            var path = entry is null ? null : Path.Combine(_reports, entry.Id + ".txt");
            return path is not null && File.Exists(path) ? (entry!, path) : null;
        }
    }

    // Notes whose job is no longer in the history go; those of older jobs too.
    private void TidyReports()
    {
        try
        {
            if (!Directory.Exists(_reports))
            {
                return;
            }

            foreach (var old in _state.History.Where(h => h.Report).Skip(MostReports))
            {
                old.Report = false;
            }

            var keep = _state.History.Where(h => h.Report).Select(h => h.Id + ".txt").ToHashSet(StringComparer.Ordinal);
            foreach (var file in Directory.EnumerateFiles(_reports, "*.txt").Where(f => !keep.Contains(Path.GetFileName(f))).ToList())
            {
                File.Delete(file);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Left for the next time.
        }
    }

    /// <summary>Gets the history, newest first.</summary>
    /// <returns>The entries.</returns>
    public List<HistoryEntry> History()
    {
        lock (_lock)
        {
            return _state.History.ToList();
        }
    }

    /// <summary>The requests saved before Jellyfin last stopped.</summary>
    /// <returns>The queue.</returns>
    public List<QueueEntry> SavedQueue()
    {
        lock (_lock)
        {
            return _state.Queue.ToList();
        }
    }

    /// <summary>Saves the requests, so they go on after a restart.</summary>
    /// <param name="queue">The queue.</param>
    public void SaveQueue(IEnumerable<QueueEntry> queue)
    {
        lock (_lock)
        {
            _state.Queue = queue.ToList();
            Save();
        }
    }

    /// <summary>Records a finished job.</summary>
    /// <param name="e">The entry.</param>
    public void Add(HistoryEntry e)
    {
        lock (_lock)
        {
            _state.History.Insert(0, e);
            if (_state.History.Count > 300)
            {
                _state.History.RemoveRange(300, _state.History.Count - 300);
            }

            TidyReports();
            Save();
        }
    }

    /// <summary>Notes that a channel was told about some jobs.</summary>
    /// <param name="ids">The jobs.</param>
    /// <param name="channel">The channel.</param>
    public void Told(IEnumerable<string> ids, string channel)
    {
        var done = ids.ToHashSet(StringComparer.Ordinal);
        lock (_lock)
        {
            foreach (var h in _state.History.Where(h => done.Contains(h.Id)))
            {
                h.ToTell = h.ToTell.Where(c => c != channel).ToList();
            }

            Save();
        }
    }

    /// <summary>Takes one entry out of the history.</summary>
    /// <param name="id">The entry's id.</param>
    public void RemoveHistory(string id)
    {
        lock (_lock)
        {
            if (_state.History.RemoveAll(h => h.Id == id) > 0)
            {
                TidyReports();
                Save();
            }
        }
    }

    /// <summary>Empties the history.</summary>
    public void ClearHistory()
    {
        lock (_lock)
        {
            _state.History.Clear();
            TidyReports();
            Save();
        }
    }

    /// <summary>Closes the message of the last job on a title's page (the entry stays in the history).</summary>
    /// <param name="itemIds">The title, or its episodes.</param>
    public void HideLast(ISet<Guid> itemIds)
    {
        lock (_lock)
        {
            var last = _state.History.FirstOrDefault(h => Guid.TryParse(h.ItemId, out var g) && itemIds.Contains(g));
            if (last is not null && !last.Hidden)
            {
                last.Hidden = true;
                Save();
            }
        }
    }

    /// <summary>How fast this server was in the last jobs of a kind.</summary>
    /// <param name="kind">The kind: engine, device, model.</param>
    /// <returns>The speed, or null for the first one.</returns>
    public Pace? PaceOf(string kind)
    {
        lock (_lock)
        {
            return _state.Paces.GetValueOrDefault(kind);
        }
    }

    /// <summary>Keeps how fast this server was in a job.</summary>
    /// <param name="kind">The kind: engine, device, model.</param>
    /// <param name="pace">The speed; null leaves what there was.</param>
    public void Learn(string kind, Pace? pace)
    {
        if (pace is null)
        {
            return;
        }

        lock (_lock)
        {
            if (_state.Paces.Count >= 30 && !_state.Paces.ContainsKey(kind))
            {
                _state.Paces.Clear();
            }

            _state.Paces[kind] = pace;
            Save();
        }
    }

    private void Save()
    {
        File.WriteAllText(_path + ".tmp", JsonSerializer.Serialize(_state));
        File.Move(_path + ".tmp", _path, true);
    }

    private sealed class State
    {
        public List<HistoryEntry> History { get; set; } = new();

        public List<QueueEntry> Queue { get; set; } = new();

        public Dictionary<string, Pace> Paces { get; set; } = new();
    }
}
