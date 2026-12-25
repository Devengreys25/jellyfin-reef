using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Repairs word times that can't be right. Whisper sometimes gives one word a span over the silence or music next to
/// it (with voice detection a word at the edge of a speech block can even reach the next block, minutes later): the
/// subtitle then stays on screen for minutes, and the words around it get split oddly.
/// </summary>
public static class WordTiming
{
    /// <summary>Longest time a single word can really take, in seconds.</summary>
    public const double LongestWord = 2.5;

    // Longest sentence looked for when taking out echoes, in words.
    private const int LongestEcho = 60;

    private static readonly char[] SentenceEnd = ['.', '!', '?', '…', '。'];

    /// <summary>How long a word normally takes to say.</summary>
    /// <param name="text">The word.</param>
    /// <returns>Seconds.</returns>
    public static double Usual(string text)
    {
        var letters = text.Count(char.IsLetterOrDigit);
        return Math.Clamp(0.25 + (0.075 * letters), 0.3, 1.5);
    }

    /// <summary>Gives every word that is too long a normal length, on the side where it is really said.</summary>
    /// <param name="words">The words, in order.</param>
    /// <returns>The words with sound times.</returns>
    public static List<Word> Fix(IReadOnlyList<Word> words)
    {
        var list = words.ToList();
        for (var i = 0; i < list.Count; i++)
        {
            var w = list[i];
            if (w.End - w.Start <= LongestWord)
            {
                continue;
            }

            // A word that opens a sentence (after a full stop, or with a capital letter) is said just before the
            // words that follow it; any other word just after the words before it.
            var usual = Usual(w.Text);
            var opensSentence = i == 0 || EndsSentence(list[i - 1].Text) || (char.IsUpper(FirstLetter(w.Text)) && w.Text != "I");
            var keepEnd = opensSentence && !EndsSentence(w.Text) && i + 1 < list.Count;
            list[i] = keepEnd ? w with { Start = w.End - usual } : w with { End = w.Start + usual };
        }

        // A moved start must not jump before the word in front.
        for (var i = 1; i < list.Count; i++)
        {
            if (list[i].Start < list[i - 1].Start)
            {
                list[i] = list[i] with { Start = list[i - 1].End, End = Math.Max(list[i].End, list[i - 1].End + 0.1) };
            }
        }

        return list;
    }

    /// <summary>
    /// Takes out a sentence written twice in a row where the second copy (or the first) has no time to be said: Whisper
    /// sometimes writes the last sentence of a window again, two dozen words in a second. A line really said twice
    /// takes its time twice and stays.
    /// </summary>
    /// <param name="words">The words, in order.</param>
    /// <returns>The words without the echoes.</returns>
    public static List<Word> RemoveEchoes(IReadOnlyList<Word> words)
    {
        var list = words.ToList();
        var keys = list.Select(w => Hallucinations.Key(w.Text)).ToList();
        for (var i = 0; i < list.Count; i++)
        {
            for (var n = Math.Min(LongestEcho, (list.Count - i) / 2); n >= 3; n--)
            {
                if (!Same(keys, i, i + n, n))
                {
                    continue;
                }

                var needed = list.GetRange(i, n).Sum(w => Usual(w.Text));
                var first = list[i + n - 1].End - list[i].Start;
                var second = list[i + (2 * n) - 1].End - list[i + n].Start;
                if (Math.Min(first, second) < needed / 3)
                {
                    var from = second <= first ? i + n : i;
                    list.RemoveRange(from, n);
                    keys.RemoveRange(from, n);
                }

                break;
            }
        }

        return list;
    }

    /// <summary>
    /// Takes out what a speech engine repeats in a loop ("no no no no no no…", a short phrase over and over): a word
    /// or a phrase of up to six words said four to seven times in a row is kept once, eight times or more not at all. Nor
    /// is a phrase of three words or more with no full stop between ("Grazie a tutti i miei figli, grazie a tutti i miei
    /// figli, …"): nobody says it four times without stopping. What little is left of its sentence goes with it.
    /// </summary>
    /// <param name="words">The words, in order.</param>
    /// <returns>The words without loops.</returns>
    public static List<Word> RemoveLoops(IReadOnlyList<Word> words)
    {
        var list = words.ToList();
        var keys = list.Select(w => Hallucinations.Key(w.Text)).ToList();
        var keep = new bool[list.Count];
        Array.Fill(keep, true);

        // Once out of the loop, what is left of the word gone round goes ("agli agli agli ag"), and when Whisper starts the
        // sentence again so does the first try ("Se chiama quella col cane allergico agli… Anche io, se chiama quella col cane").
        void Again(int from, int to)
        {
            var next = to;
            if (next < list.Count && keys[next].Length is > 0 and <= 3 && keys[next].Length < keys[to - 1].Length && keys[to - 1].StartsWith(keys[next], StringComparison.Ordinal))
            {
                keep[next] = false;
                next++;
            }

            var lead = from;
            while (lead > 0 && from - lead < 12 && !EndsSentence(list[lead - 1].Text) && list[lead].Start - list[lead - 1].End < 1.2 && keep[lead - 1])
            {
                lead--;
            }

            if (from - lead >= 4 && Enumerable.Range(next, Math.Max(0, Math.Min(8, list.Count - next - 4))).Any(k => Same(keys, lead, k, 4)))
            {
                for (var k = lead; k < next; k++)
                {
                    keep[k] = false;
                }
            }
        }

        var i = 0;
        while (i < list.Count)
        {
            var cut = false;
            for (var n = 1; n <= 6 && i + (n * 4) <= list.Count; n++)
            {
                var times = 1;
                while (i + ((times + 1) * n) <= list.Count && Same(keys, i, i + (times * n), n))
                {
                    times++;
                }

                if (times >= 4 && keys[i].Length > 0)
                {
                    // Eight times or more is never speech: nothing of it is kept.
                    var never = times >= 8 || (n >= 3 && !Enumerable.Range(1, times - 1).Any(c => EndsSentence(list[i + (c * n) - 1].Text)));
                    if (never)
                    {
                        var lead = i;
                        while (lead > 0 && i - lead < 3 && !EndsSentence(list[lead - 1].Text) && list[lead].Start - list[lead - 1].End < 1.2 && keep[lead - 1])
                        {
                            lead--;
                        }

                        for (var k = i - lead <= 2 ? lead : i; k < i; k++)
                        {
                            keep[k] = false;
                        }
                    }

                    for (var k = never ? i : i + n; k < i + (times * n); k++)
                    {
                        keep[k] = false;
                    }

                    // The last copy may carry the sentence's punctuation: keep it on the one left.
                    var last = list[i + (times * n) - 1].Text;
                    var lastKept = list[i + n - 1];
                    if (never)
                    {
                        i += times * n;
                        cut = true;
                        break;
                    }

                    var tail = new string(last.Reverse().TakeWhile(ch => !char.IsLetterOrDigit(ch)).Reverse().ToArray());
                    if (tail.Length > 0 && !lastKept.Text.EndsWith(tail, StringComparison.Ordinal))
                    {
                        list[i + n - 1] = lastKept with { Text = lastKept.Text.TrimEnd(',', ';', ':', ' ') + tail };
                    }

                    if (n == 1)
                    {
                        Again(i, i + times);
                    }

                    i += times * n;
                    cut = true;
                    break;
                }
            }

            if (!cut)
            {
                i++;
            }
        }

        return list.Where((_, k) => keep[k]).ToList();
    }

    private static bool Same(List<string> keys, int a, int b, int n)
    {
        for (var k = 0; k < n; k++)
        {
            if (keys[a + k] != keys[b + k] || keys[a + k].Length == 0)
            {
                return false;
            }
        }

        return true;
    }

    private static bool EndsSentence(string text)
    {
        var t = text.TrimEnd('"', '»', '”', ')', '\'');
        return t.Length > 0 && (t.IndexOfAny(SentenceEnd) == t.Length - 1 || t.EndsWith("...", StringComparison.Ordinal));
    }

    private static char FirstLetter(string text) => text.FirstOrDefault(char.IsLetter);
}
