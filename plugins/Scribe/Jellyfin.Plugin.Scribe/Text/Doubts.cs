using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>A choice between two hearings that was a close call, or words hardly heard.</summary>
/// <param name="Start">When, in seconds.</param>
/// <param name="End">Until when.</param>
/// <param name="Said">What was written.</param>
/// <param name="Other">What it could be: empty for nothing at all, null when nobody heard anything else.</param>
/// <param name="Close">How close the call was: 0 the closest.</param>
public sealed record Doubt(double Start, double End, string Said, string? Other, double Close);

/// <summary>A doubt in a subtitle, to ask whoever watches the film.</summary>
/// <param name="From">The words as they are in the subtitle, without the marks around them.</param>
/// <param name="To">What they could be: empty for nothing, null when it isn't known.</param>
/// <param name="Close">How close the call was: 0 the closest.</param>
public sealed record Ask(string From, string? To, double Close);

/// <summary>
/// The places worth a look by hand: where the two engines heard different things and the choice was a close one, and words
/// hardly heard. In a film read one by one the hundred closest calls held a third of all the wrong choices.
/// </summary>
public static class Doubts
{
    /// <summary>The most in a film: more would be a chore.</summary>
    public const int Most = 100;

    // A word heard with less than this may be another; a little one is wrong too often to ask.
    private const double Hardly = 0.45;
    private const int Letters = 5;

    private static readonly char[] Marks = ['.', ',', '!', '?', ';', ':', '"', '«', '»', '…', '“', '”', '(', ')', '-', '–', '¿', '¡'];

    /// <summary>Words hardly heard, and nobody heard anything else.</summary>
    /// <param name="words">The words written.</param>
    /// <returns>The doubts.</returns>
    public static List<Doubt> Unsure(IReadOnlyList<Word> words)
    {
        var found = new List<Doubt>();
        for (var i = 0; i < words.Count; i++)
        {
            var from = i;
            while (i < words.Count && !words[i].Both && words[i].P < Hardly && i - from < 4 && (i == from || words[i].Start - words[i - 1].End < 0.5))
            {
                i++;
            }

            var some = words.Skip(from).Take(i - from).ToList();
            if (some.Exists(w => w.Text.Count(char.IsLetter) >= Letters))
            {
                found.Add(new Doubt(some[0].Start, some[^1].End, string.Join(' ', some.Select(w => w.Text)), null, 0.1 + (some.Average(w => w.P) / 2)));
            }

            i = i > from ? i - 1 : i;
        }

        return found;
    }

    /// <summary>Puts the doubts in the subtitles they are about, the closest calls first; one whose words went into two subtitles, or
    /// were put right afterwards, is left out.</summary>
    /// <param name="cues">The subtitles.</param>
    /// <param name="doubts">The doubts.</param>
    /// <param name="most">The most to keep.</param>
    public static void Place(IReadOnlyList<Cue> cues, IEnumerable<Doubt> doubts, int most = Most)
    {
        var left = most;
        foreach (var d in doubts.OrderBy(d => d.Close))
        {
            if (left == 0)
            {
                break;
            }

            foreach (var cue in cues.Where(c => c.Start < d.End + 1.5 && c.End > d.Start - 1.5).OrderBy(c => Math.Abs(((c.Start + c.End) / 2) - ((d.Start + d.End) / 2))))
            {
                if (Find(LineEdits.Said(cue), d.Said) is not var (at, length))
                {
                    continue;
                }

                var from = LineEdits.Said(cue).Substring(at, length);
                var to = d.Other?.Trim(Marks).Trim();
                if (to is not null && Hallucinations.Key(to) == Hallucinations.Key(from))
                {
                    break;
                }

                // The capital the place wants, unless it is a name that has its own.
                if (to is { Length: > 0 } && Starts(LineEdits.Said(cue), at))
                {
                    to = char.ToUpperInvariant(to[0]) + to[1..];
                }

                if (cue.Asks?.Exists(a => a.From.Contains(from, StringComparison.Ordinal) || from.Contains(a.From, StringComparison.Ordinal)) == true)
                {
                    break;
                }

                (cue.Asks ??= []).Add(new Ask(from, to, Math.Round(d.Close, 2)));
                left--;
                break;
            }
        }
    }

    /// <summary>The doubts of a subtitle that are still there in its new text.</summary>
    /// <param name="asks">The doubts.</param>
    /// <param name="lines">The new lines.</param>
    /// <returns>Those left, or null.</returns>
    public static List<Ask>? Carry(List<Ask>? asks, IReadOnlyList<string> lines)
    {
        var text = string.Join('\n', lines);
        return asks?.Where(a => Find(text, a.From) is not null).ToList() is { Count: > 0 } left ? left : null;
    }

    /// <summary>Where some words are in a text, whole ones and in a row, whatever their capitals and marks.</summary>
    /// <param name="text">The text.</param>
    /// <param name="words">The words.</param>
    /// <returns>From which letter and how many, without the marks at the two ends; null when they aren't there.</returns>
    public static (int At, int Length)? Find(string text, string words)
    {
        var want = words.Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(Hallucinations.Key).Where(k => k.Length > 0).ToList();
        var tokens = new List<(int At, int Length, string Key)>();
        for (var i = 0; i < text.Length; i++)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                continue;
            }

            var from = i;
            while (i < text.Length && !char.IsWhiteSpace(text[i]))
            {
                i++;
            }

            var (a, b) = (from, i);
            while (a < b && Marks.Contains(text[a]))
            {
                a++;
            }

            while (b > a && Marks.Contains(text[b - 1]))
            {
                b--;
            }

            if (b > a)
            {
                tokens.Add((a, b - a, Hallucinations.Key(text[a..b])));
            }
        }

        for (var i = 0; want.Count > 0 && i + want.Count <= tokens.Count; i++)
        {
            if (tokens.Skip(i).Take(want.Count).Select(t => t.Key).SequenceEqual(want))
            {
                var last = tokens[i + want.Count - 1];
                return (tokens[i].At, last.At + last.Length - tokens[i].At);
            }
        }

        return null;
    }

    // Whether a sentence starts there.
    private static bool Starts(string text, int at)
    {
        var before = text[..at].TrimEnd(' ', '\n', '"', '«', '“', '(', '-', '–');
        return before.Length == 0 ? at < text.Length && char.IsUpper(text[at]) : before[^1] is '.' or '!' or '?' or '…';
    }
}
