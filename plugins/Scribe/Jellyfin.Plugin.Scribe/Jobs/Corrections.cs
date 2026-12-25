using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Jellyfin.Plugin.Scribe.Engines;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Jobs;

/// <summary>The lines put right by hand, title by title and language by language: put back when the subtitles are made again.</summary>
public sealed class Corrections
{
    // Enough for every line of the longest film.
    private const int Most = 3000;

    private readonly EngineSetup _setup;
    private readonly object _lock = new();

    /// <summary>Initializes a new instance of the <see cref="Corrections"/> class.</summary>
    /// <param name="setup">Scribe's folders.</param>
    public Corrections(EngineSetup setup) => _setup = setup;

    /// <summary>The corrections of a title in a language.</summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="lang">Language.</param>
    /// <returns>The corrections, in the order they were made.</returns>
    public IReadOnlyList<LineEdit> Of(Guid item, string lang)
    {
        lock (_lock)
        {
            return Read(item).TryGetValue(lang, out var kept) ? kept : [];
        }
    }

    /// <summary>Keeps corrections.</summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="lang">Language.</param>
    /// <param name="edits">The new ones.</param>
    public void Add(Guid item, string lang, IEnumerable<LineEdit> edits)
    {
        lock (_lock)
        {
            var all = Read(item);
            if (!all.TryGetValue(lang, out var kept))
            {
                all[lang] = kept = [];
            }

            foreach (var e in edits)
            {
                LineEdits.Keep(kept, e);
            }

            if (kept.Count > Most)
            {
                kept.RemoveRange(0, kept.Count - Most);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(PathOf(item))!);
            Disk.Save(PathOf(item), JsonSerializer.Serialize(all));
        }
    }

    private string PathOf(Guid item) => Path.Combine(_setup.Root, "corrections", item.ToString("N") + ".json");

    private Dictionary<string, List<LineEdit>> Read(Guid item)
    {
        try
        {
            return File.Exists(PathOf(item)) ? JsonSerializer.Deserialize<Dictionary<string, List<LineEdit>>>(File.ReadAllText(PathOf(item))) ?? [] : [];
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
