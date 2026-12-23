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
    private const double SureFrom = 0.6;
    private const int MostSlices = 120;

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
    public static async Task<(List<Word> Words, int Found)> RunAsync(WhisperCppEngine engine, string audio, List<Word> words, string language, bool toEnglish, string work, CancellationToken ct, Action<string>? log = null)
    {
        var wav = WavAudio.Read(audio);
        var energy = WavAudio.Energy(audio, wav, Frame);
        var all = words.ToList();
        var found = 0;
        foreach (var (from, to) in Gaps(words, energy))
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
                var kept = Keep(fresh);
                log?.Invoke($"{from:0.0}-{to:0.0}: " + (kept.Count > 0 ? string.Join(' ', kept.Select(w => w.Text)) : "nothing sure (" + string.Join(' ', fresh.Select(w => w.Text)) + ")"));
                if (kept.Count > 0)
                {
                    all.AddRange(kept);
                    found += Lines(kept);
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                log?.Invoke($"{from:0.0}-{to:0.0}: no answer in time");
            }
            finally
            {
                File.Delete(slice);
            }
        }

        return (all.OrderBy(w => w.Start).ToList(), found);
    }

    /// <summary>The sentences Whisper was fairly sure of, and that aren't credits or one word over and over.</summary>
    /// <param name="words">The words heard in a gap.</param>
    /// <returns>The words to keep.</returns>
    public static List<Word> Keep(IReadOnlyList<Word> words)
    {
        var keep = new List<Word>();
        var cur = new List<Word>();
        void Close()
        {
            if (cur.Count == 0)
            {
                return;
            }

            var text = string.Join(' ', cur.Select(w => w.Text));
            var distinct = cur.Select(w => Hallucinations.Key(w.Text)).Where(k => k.Length > 0).Distinct().Count();
            if (cur.Average(w => w.P) >= SureFrom && !Hallucinations.IsCredit(text) && (cur.Count < 3 || distinct > 1))
            {
                keep.AddRange(cur);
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
