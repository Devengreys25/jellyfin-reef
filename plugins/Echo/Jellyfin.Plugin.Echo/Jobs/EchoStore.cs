using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Jellyfin.Plugin.Echo.Engines;

namespace Jellyfin.Plugin.Echo.Jobs;

/// <summary>One finished job, for the history on the page.</summary>
public sealed class HistoryEntry
{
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

    /// <summary>Gets or sets where the text came from: "audio", or "subtitles" when existing ones were translated.</summary>
    public string Source { get; set; } = "audio";

    /// <summary>Gets or sets what listened: "cpu", "gpu:&lt;name&gt;" or "server".</summary>
    public string Device { get; set; } = string.Empty;

    /// <summary>Gets or sets how much of the audio had already been heard before an earlier stop (0 to 1).</summary>
    public double Resumed { get; set; }
}

/// <summary>Echo's memory: what was done and what failed.</summary>
public sealed class EchoStore
{
    private readonly string _path;
    private readonly object _lock = new();
    private State _state;

    /// <summary>Initializes a new instance of the <see cref="EchoStore"/> class.</summary>
    /// <param name="setup">Echo's folders.</param>
    public EchoStore(EngineSetup setup)
    {
        _path = Path.Combine(setup.Root, "state.json");
        try
        {
            _state = File.Exists(_path) ? JsonSerializer.Deserialize<State>(File.ReadAllText(_path)) ?? new State() : new State();
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            _state = new State();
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

    /// <summary>How many times automatic work failed on a title (so it isn't retried forever).</summary>
    /// <param name="itemId">The item id.</param>
    /// <returns>The count.</returns>
    public int Failures(string itemId)
    {
        lock (_lock)
        {
            return _state.Failures.GetValueOrDefault(itemId);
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

            if (e.Ok)
            {
                _state.Failures.Remove(e.ItemId);
            }
            else
            {
                _state.Failures[e.ItemId] = _state.Failures.GetValueOrDefault(e.ItemId) + 1;
            }

            Save();
        }
    }

    /// <summary>Forgets failures, so automatic work tries those titles again.</summary>
    public void ClearFailures()
    {
        lock (_lock)
        {
            _state.Failures.Clear();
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

        public Dictionary<string, int> Failures { get; set; } = new();
    }
}
