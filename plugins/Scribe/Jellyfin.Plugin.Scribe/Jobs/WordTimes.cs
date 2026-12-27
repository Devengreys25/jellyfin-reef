using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Jobs;

/// <summary>
/// When each word of the subtitles Scribe made is said, kept in the plugin's own folder: a subtitle file has no place for
/// it. Used by the browser to light up the word being said, and by .ass files when a line is put right by hand.
/// </summary>
public sealed class WordTimes
{
    private readonly string _folder;
    private readonly ConcurrentDictionary<string, (DateTime Written, bool Known)> _seen = new();

    /// <summary>Initializes a new instance of the <see cref="WordTimes"/> class.</summary>
    /// <param name="folder">Where they are kept.</param>
    public WordTimes(string folder) => _folder = folder;

    /// <summary>Keeps the times of a title's subtitles; without times, forgets what was kept.</summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="lang">Language of the subtitles.</param>
    /// <param name="cues">The subtitles as written in the file.</param>
    public void Save(Guid item, string lang, IReadOnlyList<Cue> cues)
    {
        if (!cues.Any(c => c.Moments is { Count: > 0 } || c.Asks is { Count: > 0 }))
        {
            Forget(item, lang);
            return;
        }

        Directory.CreateDirectory(_folder);
        var kept = cues.Select(c => new Line { S = Round(c.Start), E = Round(c.End), T = string.Join('\n', c.Lines), W = c.Moments?.SelectMany(m => new[] { Round(m.Start), Round(m.End) }).ToArray() ?? [], Q = c.Asks?.Select(a => new Asked { F = a.From, T = a.To, C = a.Close }).ToArray() });
        Disk.Save(PathOf(item, lang), JsonSerializer.Serialize(kept));
    }

    /// <summary>The subtitles of a title with their times, as last written.</summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="lang">Language.</param>
    /// <returns>The subtitles; empty when nothing was kept.</returns>
    public List<Cue> Load(Guid item, string lang)
    {
        try
        {
            var path = PathOf(item, lang);
            return !File.Exists(path) ? [] : (JsonSerializer.Deserialize<List<Line>>(File.ReadAllText(path)) ?? []).Select(l => new Cue
            {
                Start = l.S,
                End = l.E,
                Lines = [.. l.T.Split('\n')],
                Moments = l.W.Length < 2 ? null : l.W.Chunk(2).Where(p => p.Length == 2).Select(p => new Moment(p[0], p[1])).ToList(),
                Asks = l.Q is { Length: > 0 } ? l.Q.Select(q => new Ask(q.F, q.T, q.C)).ToList() : null,
            }).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return [];
        }
    }

    /// <summary>Gives subtitles read back from a file the times kept for them: same moment, same words.</summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="lang">Language.</param>
    /// <param name="cues">The subtitles.</param>
    public void Fill(Guid item, string lang, IReadOnlyList<Cue> cues)
    {
        var kept = Load(item, lang).GroupBy(c => c.Text).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var c in cues)
        {
            var one = kept.TryGetValue(c.Text, out var same) ? same.Where(k => Math.Abs(k.Start - c.Start) < 0.1).MinBy(k => Math.Abs(k.Start - c.Start)) : null;
            (c.Moments, c.Asks) = (one?.Moments, one?.Asks);
        }
    }

    /// <summary>Whether the times of a title's subtitles are known: then each word can light up. Asked every few seconds by the
    /// window of a title, so a file is read again only when it has changed.</summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="lang">Language.</param>
    /// <returns>True if so.</returns>
    public bool Known(Guid item, string lang)
    {
        var path = PathOf(item, lang);
        var written = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
        if (written == DateTime.MinValue)
        {
            return false;
        }

        if (!_seen.TryGetValue(path, out var seen) || seen.Written != written)
        {
            seen = (written, Load(item, lang).Exists(c => c.Moments is { Count: > 0 }));
            _seen[path] = seen;
        }

        return seen.Known;
    }

    /// <summary>Forgets the times of a title's subtitles.</summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="lang">Language.</param>
    public void Forget(Guid item, string lang)
    {
        try
        {
            File.Delete(PathOf(item, lang));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Left behind, it matches no subtitle: nothing lights up.
        }
    }

    private static double Round(double v) => Math.Round(v, 2);

    private string PathOf(Guid item, string lang) => Path.Combine(_folder, item.ToString("N", CultureInfo.InvariantCulture) + "." + string.Concat(lang.Where(char.IsLetterOrDigit)) + ".json");

    // Short names: there are thousands of them in a film.
    private sealed class Line
    {
        public double S { get; set; }

        public double E { get; set; }

        public string T { get; set; } = string.Empty;

        public double[] W { get; set; } = [];

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Asked[]? Q { get; set; }
    }

    private sealed class Asked
    {
        public string F { get; set; } = string.Empty;

        public string? T { get; set; }

        public double C { get; set; }
    }
}
