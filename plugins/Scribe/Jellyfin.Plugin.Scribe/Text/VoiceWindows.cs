using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>A stretch of the film, in seconds.</summary>
/// <param name="Start">Start.</param>
/// <param name="End">End.</param>
public readonly record struct Stretch(double Start, double End)
{
    /// <summary>Gets the length, in seconds.</summary>
    public double Length => End - Start;
}

/// <summary>
/// What Whisper listens to in one go: up to half a minute of the film (its own window), whole stretches around the
/// voices with their pauses inside. Whisper's built-in voice filter trims each sentence to the bone (the first letters
/// are lost: "Stringi" becomes "Tringi") and glues scenes minutes apart, so a word near the edge can land in the
/// wrong scene. Here nothing is trimmed, short stretches share a window with a second of silence between them, and
/// every word goes back to the stretch it was said in, never across two.
/// </summary>
public static class VoiceWindows
{
    /// <summary>Longest stretch of the film heard in one go, in seconds (Whisper's window is 30).</summary>
    public const double Longest = 28;

    /// <summary>Silence put between two stretches that share a window, in seconds.</summary>
    public const double Between = 1;

    /// <summary>Film kept before the first and after the last voice of a stretch, in seconds.</summary>
    public const double Margin = 0.4;

    /// <summary>A silence longer than this ends a stretch, in seconds.</summary>
    public const double LongestPause = 4;

    private const double WindowSeconds = 28.5;
    private const double MidSentence = 1.5;

    /// <summary>Puts together voices found more than once or that touch.</summary>
    /// <param name="voices">The voices.</param>
    /// <returns>Voices in time order, none over another.</returns>
    public static List<Stretch> Merge(IEnumerable<Stretch> voices)
    {
        var merged = new List<Stretch>();
        foreach (var v in voices.Where(v => v.Length > 0).OrderBy(v => v.Start))
        {
            if (merged.Count > 0 && v.Start <= merged[^1].End + 0.05)
            {
                merged[^1] = merged[^1] with { End = Math.Max(merged[^1].End, v.End) };
            }
            else
            {
                merged.Add(v);
            }
        }

        return merged;
    }

    /// <summary>
    /// Whole stretches of the film around the voices, at most <see cref="Longest"/> seconds each. Where people talk
    /// longer than that, the cut goes in the longest pause of the last part, so no sentence is cut if it can be helped.
    /// </summary>
    /// <param name="voices">The voices, in time order.</param>
    /// <param name="duration">Length of the film, in seconds.</param>
    /// <returns>The stretches, with a little margin on each side.</returns>
    public static List<Stretch> Stretches(IReadOnlyList<Stretch> voices, double duration)
    {
        // A voice longer than a window (a long speech with no pause at all) is cut by time.
        var units = new List<Stretch>();
        foreach (var v in voices)
        {
            var from = v.Start;
            while (v.End - from > Longest)
            {
                units.Add(new Stretch(from, from + Longest));
                from += Longest;
            }

            units.Add(new Stretch(from, v.End));
        }

        var found = new List<Stretch>();
        var cur = new List<Stretch>();
        void Close(int count)
        {
            if (count > 0)
            {
                found.Add(new Stretch(cur[0].Start, cur[count - 1].End));
                cur.RemoveRange(0, count);
            }
        }

        foreach (var u in units)
        {
            if (cur.Count > 0 && u.Start - cur[^1].End > LongestPause)
            {
                Close(cur.Count);
            }

            while (cur.Count > 0 && u.End - cur[0].Start > Longest)
            {
                var cut = cur.Count;
                var pause = u.Start - cur[^1].End;
                for (var k = 1; k < cur.Count; k++)
                {
                    if (cur[k].Start - cur[0].Start >= Longest * 0.7 && cur[k].Start - cur[k - 1].End > pause)
                    {
                        pause = cur[k].Start - cur[k - 1].End;
                        cut = k;
                    }
                }

                Close(cut);
            }

            cur.Add(u);
        }

        Close(cur.Count);

        // The margin never reaches past the middle of the pause next to it: no word is heard twice.
        return found.Select((s, k) => new Stretch(
            Math.Max(k == 0 ? 0 : (found[k - 1].End + s.Start) / 2, s.Start - Margin),
            Math.Min(k == found.Count - 1 ? duration : (s.End + found[k + 1].Start) / 2, s.End + Margin))).ToList();
    }

    /// <summary>Groups stretches, in order, so each window is as full as it can be: a window costs the same half empty.</summary>
    /// <param name="stretches">The stretches.</param>
    /// <returns>The windows, each with its stretches.</returns>
    public static List<List<Stretch>> Windows(IReadOnlyList<Stretch> stretches)
    {
        var windows = new List<List<Stretch>>();
        double used = 0;
        foreach (var s in stretches)
        {
            if (windows.Count == 0 || used + Between + s.Length > WindowSeconds)
            {
                windows.Add(new List<Stretch>());
                used = -Between;
            }

            windows[^1].Add(s);
            used += Between + s.Length;
        }

        return windows;
    }

    /// <summary>Writes a window as a WAV file.</summary>
    /// <param name="source">The film's audio (16-bit PCM).</param>
    /// <param name="w">Its header.</param>
    /// <param name="window">The stretches.</param>
    /// <param name="target">The file.</param>
    public static void Write(string source, WavInfo w, IReadOnlyList<Stretch> window, string target)
        => WavAudio.WriteParts(source, w, window.Select(s => (s.Start, s.End)).ToList(), Between, target);

    /// <summary>
    /// Gives the words of a window their times in the film. Whisper's times can be off by a second right after a
    /// silence, enough to put the first word of a scene at the end of the one before: between two stretches the words
    /// are divided where their times say, but at the end of a sentence when there is one about there.
    /// </summary>
    /// <param name="words">The words, with times from the start of the window.</param>
    /// <param name="window">Its stretches.</param>
    /// <returns>The words, each inside the stretch it was said in.</returns>
    public static List<Word> Back(IReadOnlyList<Word> words, IReadOnlyList<Stretch> window)
    {
        var result = new List<Word>();
        var first = 0;
        double at = 0;
        for (var k = 0; k < window.Count; k++)
        {
            var to = at + window[k].Length;
            var next = k == window.Count - 1 ? words.Count : Divide(words, first, to, to + Between, to + Between + window[k + 1].Length);
            for (var i = first; i < next; i++)
            {
                var w = words[i];
                var start = Math.Clamp(w.Start, at, Math.Max(at, to - 0.05));
                var end = Math.Clamp(w.End, start + 0.05, Math.Max(start + 0.05, to));
                result.Add(w with { Start = window[k].Start + start - at, End = window[k].Start + end - at });
            }

            first = next;
            at = to + Between;
        }

        return result;
    }

    // The first word that belongs after the silence between `end` and `start`. Moving a word to the other side costs
    // the distance; dividing in the middle of a sentence costs MidSentence. A word said well inside its stretch is
    // farther than that from the other one (its margin and the silence), so it never moves.
    private static int Divide(IReadOnlyList<Word> words, int first, double end, double start, double horizon)
    {
        var last = first;
        while (last < words.Count && Middle(words[last]) < horizon)
        {
            last++;
        }

        // Cost of dividing before word j: words before it that were timed after the silence, and the other way round.
        var best = first;
        var least = double.MaxValue;
        double before = 0;
        double after = 0;
        for (var i = first; i < last; i++)
        {
            after += Math.Max(0, start - Middle(words[i]));
        }

        for (var j = first; j <= last; j++)
        {
            var cost = before + after + (j == first || j == words.Count || EndsSentence(words[j - 1].Text) ? 0 : MidSentence);
            if (cost < least)
            {
                least = cost;
                best = j;
            }

            if (j < last)
            {
                before += Math.Max(0, Middle(words[j]) - end);
                after -= Math.Max(0, start - Middle(words[j]));
            }
        }

        return best;
    }

    private static double Middle(Word w) => (w.Start + Math.Min(w.End, w.Start + 0.6)) / 2;

    private static bool EndsSentence(string text)
    {
        var t = text.TrimEnd('"', '»', '”', ')');
        return t.Length > 0 && t[^1] is '.' or '!' or '?' or '…' or '。' or '？' or '！';
    }
}
