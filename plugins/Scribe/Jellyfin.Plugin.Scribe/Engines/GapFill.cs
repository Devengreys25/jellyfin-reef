using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Engines;

/// <summary>
/// Listens again where nothing was written but the dialogue audio is not quiet. The voice-activity filter that
/// spares Whisper the music can also skip a rasping or whispered voice over a loud crowd; these stretches are heard
/// again on their own, without the filter and with the most careful settings. What comes back is kept only if Whisper
/// was fairly sure of it and it is not one of the phrases it invents over music.
/// </summary>
public static class GapFill
{
    /// <summary>Shortest silence in the text worth a look, in seconds.</summary>
    public const double ShortestGap = 5;

    private const double Frame = 0.1;
    private const double Loud = 0.02;
    private const double LongestSlice = 28;
    // Where the first listen heard nothing, a line must be surer than usual to be written: a line missing is
    // better than a line invented. Very short lines ("Sì", "Ah!") are what is most often invented, so surer still.
    private const double SureFrom = 0.75;
    private const double ShortSureFrom = 0.85;
    private const int MostSlices = 120;

    private static readonly string[] SilencePhrases =
    [
        "grazie a tutti", "grazie per la visione", "grazie per l attenzione", "grazie per aver guardato",
        "thank you for watching", "thanks for watching", "thank you very much for watching",
        "merci d avoir regarde", "danke furs zuschauen", "gracias por ver",
    ];

    /// <summary>The stretches to hear again: long silences in the text with enough sound in the audio.</summary>
    /// <param name="words">The words heard.</param>
    /// <param name="energy">Loudness of the dialogue audio, one value per <paramref name="frameSeconds"/>.</param>
    /// <param name="frameSeconds">Frame length.</param>
    /// <returns>Start and end of each stretch, at most about 28 s each, the most promising first.</returns>
    public static List<(double Start, double End)> Gaps(IReadOnlyList<Word> words, float[] energy, double frameSeconds = Frame)
    {
        var sorted = words.OrderBy(w => w.Start).ToList();
        var found = new List<(double Start, double End, double Voiced)>();
        for (var i = 0; i + 1 < sorted.Count; i++)
        {
            var from = sorted[i].End + 0.2;
            var to = sorted[i + 1].Start - 0.2;
            if (to - from < ShortestGap)
            {
                continue;
            }

            // Cut long silences at their quietest moments, so no slice is longer than Whisper's window.
            var start = from;
            while (to - start > 0.5)
            {
                var end = to - start <= LongestSlice ? to : Quietest(energy, frameSeconds, start + LongestSlice * 0.6, start + LongestSlice);
                var voiced = Voiced(energy, frameSeconds, start, end);
                if (voiced >= 1.5 && voiced >= (end - start) * 0.25)
                {
                    found.Add((start, end, voiced));
                }

                start = end;
            }
        }

        return found.OrderByDescending(g => g.Voiced).Take(MostSlices).OrderBy(g => g.Start).Select(g => (g.Start, g.End)).ToList();
    }

    /// <summary>Hears the gaps again and adds what was said.</summary>
    /// <param name="engine">whisper.cpp.</param>
    /// <param name="audio">The film's audio (16 kHz mono WAV).</param>
    /// <param name="words">The words heard.</param>
    /// <param name="language">The film's language.</param>
    /// <param name="toEnglish">Translate into English while listening.</param>
    /// <param name="work">A folder for the short slices.</param>
    /// <param name="ct">Cancellation.</param>
    /// <param name="log">Optional log of each decision.</param>
    /// <returns>All the words, and how many lines were found.</returns>
    /// <param name="known">Optional words of the language: a line heard in a gap must be mostly real words.</param>
    /// <param name="terms">Optional names from the plot (Stilgar, Muad'Dib), counted as real words.</param>
    /// <param name="memory">Optional: records where lines were found; when it already holds an earlier listen of the
    /// same film (the English one after the film's language), only those stretches are heard again.</param>
    public static async Task<(List<Word> Words, int Found)> RunAsync(WhisperCppEngine engine, string audio, List<Word> words, string language, bool toEnglish, string work, CancellationToken ct, Action<string>? log = null, IReadOnlyDictionary<string, int>? known = null, IEnumerable<string>? terms = null, GapMemory? memory = null)
    {
        var wav = WavAudio.Read(audio);
        var energy = WavAudio.Energy(audio, wav, Frame);
        var names = Names(terms);
        var heardLines = new List<(int Gap, List<Word> Line)>();
        var gapIndex = 0;
        var slices = memory is { Done: true } ? memory.Hits.ToList() : Gaps(words, energy);
        foreach (var (from, to) in slices)
        {
            ct.ThrowIfCancellationRequested();
            var slice = Path.Combine(work, "silence-slice-" + Guid.NewGuid().ToString("N")[..8] + ".wav");
            WavAudio.WriteSlice(audio, wav, from, to, slice);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromMinutes(4));
            try
            {
                var heard = await engine.ListenFreshAsync(slice, language, toEnglish, limit.Token, vad: false).ConfigureAwait(false);
                var fresh = Hallucinations.Remove(Segmenter.Clean(heard.Words
                    .Select(w => w with { Start = w.Start + from, End = Math.Min(w.End + from, to) })
                    .Where(w => w.Start < to)
                    .ToList()));
                var kept = KeepLines(fresh, known, names);
                log?.Invoke($"{from:0.0}-{to:0.0}: " + (kept.Count > 0 ? string.Join(" | ", kept.Select(l => string.Join(' ', l.Select(w => w.Text)))) : "nothing sure (" + string.Join(' ', fresh.Select(w => w.Text)) + ")"));
                heardLines.AddRange(kept.Select(l => (gapIndex, l)));
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                log?.Invoke($"{from:0.0}-{to:0.0}: no answer in time");
            }
            finally
            {
                File.Delete(slice);
                gapIndex++;
            }
        }

        // The same line in three or more separate silences is what Whisper says over silence ("Grazie a tutti"),
        // not dialogue.
        var invented = heardLines.GroupBy(h => Hallucinations.Key(string.Join(' ', h.Line.Select(w => w.Text))))
            .Where(g => g.Select(h => h.Gap).Distinct().Count() >= 3)
            .Select(g => g.Key)
            .ToHashSet(StringComparer.Ordinal);
        var keptLines = heardLines.Where(h => !invented.Contains(Hallucinations.Key(string.Join(' ', h.Line.Select(w => w.Text))))).ToList();
        foreach (var key in invented)
        {
            log?.Invoke($"heard in many silences, left out: {key}");
        }

        var all = words.Concat(keptLines.SelectMany(h => h.Line)).OrderBy(w => w.Start).ToList();
        if (memory is { Done: false })
        {
            memory.Hits.AddRange(keptLines.Select(h => h.Gap).Distinct().Select(g => slices[g]));
            memory.Done = true;
        }

        return (all, keptLines.Count);
    }

    /// <summary>The sentences Whisper was fairly sure of, and that aren't credits or one word over and over.</summary>
    /// <param name="words">The words heard in a gap.</param>
    /// <returns>The words to keep.</returns>
    public static List<Word> Keep(IReadOnlyList<Word> words) => KeepLines(words, null, null).SelectMany(l => l).ToList();

    /// <summary>The lines heard in a gap that are worth keeping.</summary>
    /// <param name="words">The words heard in a gap.</param>
    /// <param name="known">Optional words of the language: then most words of a line must be in it.</param>
    /// <param name="names">Optional names counted as real words (lower case).</param>
    /// <returns>One list of words per line kept.</returns>
    public static List<List<Word>> KeepLines(IReadOnlyList<Word> words, IReadOnlyDictionary<string, int>? known, ISet<string>? names)
    {
        var keep = new List<List<Word>>();
        var cur = new List<Word>();
        void Close()
        {
            if (cur.Count == 0)
            {
                return;
            }

            // What Whisper says over silence, also when stuck on the end of a real line ("Lo schiavo non Grazie a tutti").
            foreach (var tail in SilencePhrases)
            {
                var n = tail.Split(' ').Length;
                if (cur.Count >= n && Hallucinations.Key(string.Join(' ', cur.Skip(cur.Count - n).Select(w => w.Text))) == tail)
                {
                    cur.RemoveRange(cur.Count - n, n);
                    break;
                }
            }

            if (cur.Count == 0)
            {
                return;
            }

            var text = string.Join(' ', cur.Select(w => w.Text));
            var distinct = cur.Select(w => Hallucinations.Key(w.Text)).Where(k => k.Length > 0).Distinct().Count();
            if (cur.Average(w => w.P) >= (cur.Count <= 2 ? ShortSureFrom : SureFrom) && !Hallucinations.IsCredit(text) && (cur.Count < 3 || distinct > 1) && RealEnough(cur, known, names))
            {
                keep.Add(cur);
            }

            cur = new List<Word>();
        }

        foreach (var w in words)
        {
            cur.Add(w);
            var t = w.Text.TrimEnd('"', '»', '”', ')');
            if (t.EndsWith('.') || t.EndsWith('!') || t.EndsWith('?') || t.EndsWith('…'))
            {
                Close();
            }
        }

        Close();
        return keep;
    }

    // An invented language heard in a gap ("Acapsa", "Osallaveji") is not the film's: most words must be real ones
    // of the language, or names from the plot.
    private static bool RealEnough(List<Word> line, IReadOnlyDictionary<string, int>? known, ISet<string>? names)
    {
        if (known is null)
        {
            return true;
        }

        var parts = line.Select(w => new string(w.Text.Where(ch => char.IsLetter(ch) || ch == '\'' || ch == '-').ToArray()).Trim('\'', '-').ToLowerInvariant()).Where(p => p.Length > 1).ToList();
        if (parts.Count == 0)
        {
            return false;
        }

        var real = parts.Count(p => known.ContainsKey(p) || (names?.Contains(p) ?? false) || (p.Contains('\'') && known.ContainsKey(p[(p.IndexOf('\'') + 1)..])));
        return real * 2 > parts.Count;
    }

    private static HashSet<string> Names(IEnumerable<string>? terms)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var t in terms ?? Array.Empty<string>())
        {
            foreach (var p in t.Split(' ', '-'))
            {
                var w = new string(p.Where(ch => char.IsLetter(ch) || ch == '\'').ToArray()).ToLowerInvariant();
                if (w.Length > 1)
                {
                    set.Add(w);
                }
            }
        }

        return set;
    }

    private static int Lines(List<Word> words) => Math.Max(1, words.Count(w => w.Text.TrimEnd('"', '»', '”', ')').EndsWith('.') || w.Text.EndsWith('!') || w.Text.EndsWith('?')));

    private static double Voiced(float[] energy, double frameSeconds, double from, double to)
    {
        var a = Math.Max(0, (int)(from / frameSeconds));
        var b = Math.Min(energy.Length, (int)(to / frameSeconds));
        var n = 0;
        for (var i = a; i < b; i++)
        {
            if (energy[i] > Loud)
            {
                n++;
            }
        }

        return n * frameSeconds;
    }

    private static double Quietest(float[] energy, double frameSeconds, double from, double to)
    {
        var a = Math.Max(0, (int)(from / frameSeconds));
        var b = Math.Min(energy.Length - 1, (int)(to / frameSeconds));
        if (b <= a)
        {
            return to;
        }

        var best = a;
        for (var i = a; i <= b; i++)
        {
            if (energy[i] < energy[best])
            {
                best = i;
            }
        }

        return best * frameSeconds;
    }
}

/// <summary>Where the first listen of a film found lines in its silences, so a second listen hears only those.</summary>
public sealed class GapMemory
{
    /// <summary>Gets the stretches where lines were found.</summary>
    public List<(double Start, double End)> Hits { get; } = new();

    /// <summary>Gets or sets a value indicating whether the first listen is done.</summary>
    public bool Done { get; set; }
}
