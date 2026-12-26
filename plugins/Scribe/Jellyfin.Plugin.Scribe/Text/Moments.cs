using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>When a word of a subtitle is said.</summary>
/// <param name="Start">Start, in seconds.</param>
/// <param name="End">End, in seconds.</param>
public readonly record struct Moment(double Start, double End);

/// <summary>
/// When each word on screen is said, for the word that lights up. The times come from the engine; they follow the words
/// when a line is cut in two, joined to another or put right by hand. Words are what is between two spaces.
/// </summary>
public static class Moments
{
    // A word stays lit through the short silence after it, instead of the line going dark between one word and the next.
    private const double Hold = 0.35;

    // Less than this for a word is no time at all.
    private const double Least = 0.08;

    /// <summary>The words of a text, as they are lit: what is between spaces.</summary>
    /// <param name="lines">The lines.</param>
    /// <returns>The words.</returns>
    public static List<string> Tokens(IEnumerable<string> lines) => lines.SelectMany(l => l.Split([' ', '\n', '\r', '\t', '\u00A0'], StringSplitOptions.RemoveEmptyEntries)).ToList();

    /// <summary>The time of each word of a subtitle, from the words heard.</summary>
    /// <param name="heard">The words heard, in order.</param>
    /// <param name="lines">The lines they became.</param>
    /// <returns>A moment for each word on screen.</returns>
    public static List<Moment> Of(IReadOnlyList<Word> heard, IReadOnlyList<string> lines)
    {
        var tokens = Tokens(lines);
        if (tokens.Count == 0 || heard.Count == 0)
        {
            return [];
        }

        // Letter by letter: spaces and signs may have changed on the way, letters haven't.
        var letters = new List<Moment>();
        foreach (var w in heard)
        {
            var n = Letters(w.Text);
            for (var k = 0; k < n; k++)
            {
                letters.Add(new Moment(w.Start + ((w.End - w.Start) * k / n), w.Start + ((w.End - w.Start) * (k + 1) / n)));
            }
        }

        if (letters.Count != tokens.Sum(Letters))
        {
            return Spread(tokens, heard[0].Start, heard[^1].End);
        }

        var result = new List<Moment>();
        var at = 0;
        foreach (var t in tokens)
        {
            var n = Letters(t);
            if (n == 0)
            {
                var here = at < letters.Count ? letters[at].Start : letters.Count > 0 ? letters[^1].End : heard[^1].End;
                result.Add(new Moment(here, here));
                continue;
            }

            result.Add(new Moment(letters[at].Start, letters[at + n - 1].End));
            at += n;
        }

        return result;
    }

    /// <summary>The times for a text put right: the words that stay keep theirs, the ones in between share what is left.</summary>
    /// <param name="was">The lines before.</param>
    /// <param name="moments">Their times.</param>
    /// <param name="now">The lines now.</param>
    /// <returns>A moment for each word now on screen, or null when there were none.</returns>
    public static List<Moment>? Carry(IReadOnlyList<string> was, List<Moment>? moments, IReadOnlyList<string> now)
    {
        var a = Tokens(was);
        var b = Tokens(now);
        if (moments is null || moments.Count == 0 || moments.Count != a.Count)
        {
            return null;
        }

        bool Same(int i, int j) => string.Equals(Bare(a[i]), Bare(b[j]), StringComparison.OrdinalIgnoreCase);
        var head = 0;
        while (head < a.Count && head < b.Count && Same(head, head))
        {
            head++;
        }

        var tail = 0;
        while (tail < a.Count - head && tail < b.Count - head && Same(a.Count - 1 - tail, b.Count - 1 - tail))
        {
            tail++;
        }

        // Words added where there is no time left share that of the word before them, or after.
        if (b.Count - tail - head > a.Count - tail - head && Room(moments, head, tail) < Least * (b.Count - tail - head))
        {
            if (head > 0)
            {
                head--;
            }
            else if (tail > 0)
            {
                tail--;
            }
        }

        var result = moments.Take(head).ToList();
        var oldMiddle = moments.GetRange(head, a.Count - head - tail);
        var newMiddle = b.GetRange(head, b.Count - head - tail);
        if (oldMiddle.Count == newMiddle.Count)
        {
            result.AddRange(oldMiddle);
        }
        else if (newMiddle.Count > 0)
        {
            var (from, to) = Between(moments, head, tail);
            result.AddRange(Spread(newMiddle, from, Math.Max(from, to)));
        }

        result.AddRange(moments.Skip(a.Count - tail));
        return result;
    }

    /// <summary>When each word is lit: one at a time, each until the next when the silence between them is short.</summary>
    /// <param name="cue">The subtitle.</param>
    /// <returns>The times, inside those of the subtitle, or null when they aren't known.</returns>
    public static List<Moment>? Lit(Cue cue)
    {
        if (cue.Moments is not { Count: > 0 } all || all.Count != Tokens(cue.Lines).Count)
        {
            return null;
        }

        var result = new List<Moment>();
        for (var i = 0; i < all.Count; i++)
        {
            var next = double.MaxValue;
            for (var j = i + 1; j < all.Count; j++)
            {
                if (all[j].End > all[j].Start)
                {
                    next = all[j].Start;
                    break;
                }
            }

            // A dash, or dots alone: never lit.
            if (all[i].End <= all[i].Start)
            {
                var here = Math.Clamp(all[i].Start, cue.Start, cue.End);
                result.Add(new Moment(here, here));
                continue;
            }

            var start = Math.Clamp(all[i].Start, cue.Start, cue.End);
            var end = Math.Clamp(Math.Min(next, all[i].End + Hold), start, cue.End);
            result.Add(new Moment(start, end));
        }

        return result;
    }

    // The time between the words kept at the start and those kept at the end.
    private static (double From, double To) Between(List<Moment> moments, int head, int tail)
        => moments.Count - head - tail > 0 ? (moments[head].Start, moments[^(tail + 1)].End)
            : (head > 0 ? moments[head - 1].End : moments[0].Start, tail > 0 ? moments[^tail].Start : moments[^1].End);

    private static double Room(List<Moment> moments, int head, int tail) => Between(moments, head, tail) is var (from, to) ? to - from : 0;

    private static int Letters(string text) => text.Count(char.IsLetterOrDigit);

    private static string Bare(string text) => new(text.Where(char.IsLetterOrDigit).ToArray());

    private static List<Moment> Spread(IReadOnlyList<string> tokens, double from, double to)
    {
        double all = Math.Max(1, tokens.Sum(Letters)), done = 0;
        return tokens.Select(t =>
        {
            var start = from + ((to - from) * done / all);
            done += Letters(t);
            return new Moment(start, from + ((to - from) * done / all));
        }).ToList();
    }
}
