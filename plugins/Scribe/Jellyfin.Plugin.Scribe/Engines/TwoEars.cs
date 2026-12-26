using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Engines;

/// <summary>
/// One film heard by two engines. A word both write is right 99 times in 100; where they differ, what Whisper wrote is wrong
/// half of the times. So the two are laid side by side, and where they differ the surer one is taken, words that don't
/// exist counting against it. No word is made up: each was heard by one of the two.
/// </summary>
public static class TwoEars
{
    // Measured on 48 half minutes of Italian, with turbo and with large-v3 (71 and 81 words wrong alone, 59 and 49 together).
    private const double Margin = 0.1;
    private const double NoWord = 0.3;

    // Something only the second engine heard must be clear.
    private const double Alone = 0.7;

    // Whisper can write the first words of a line seconds before they are said. Farther than this it is another word, in
    // seconds; and each second apart counts a little against it.
    private const double Far = 12;
    private const double Second = 0.03;

    // Silence in both that starts a new piece to compare, in seconds; less where people never stop talking.
    private const double Silence = 6;
    private const long Most = 9_000_000;

    private const double Gap = 0.55;

    /// <summary>What came out of the comparison.</summary>
    /// <param name="Words">The words, in time order.</param>
    /// <param name="Same">Words both wrote.</param>
    /// <param name="Changed">Places where the second engine was right.</param>
    /// <param name="Added">Words only the second engine heard, kept.</param>
    public sealed record Joined(List<Word> Words, int Same, int Changed, int Added);

    /// <summary>Puts the two together.</summary>
    /// <param name="first">What the first engine heard, in time order.</param>
    /// <param name="second">What the second one heard.</param>
    /// <param name="vocabulary">Words of the language and names, if there is a list.</param>
    /// <param name="log">Optional log of each place where they differ.</param>
    /// <returns>The words.</returns>
    public static Joined Join(IReadOnlyList<Word> first, IReadOnlyList<Word> second, Vocabulary? vocabulary, Action<string>? log = null)
    {
        var words = new List<Word>();
        var same = 0;
        var changed = 0;
        var added = 0;
        foreach (var (a, b) in Pieces(first, second))
        {
            foreach (var (from, to, at, till) in Differences(a, b))
            {
                if (from < 0)
                {
                    // Both: the first one's writing, the surer of the two, and the second one's time, which it takes from the sound.
                    var (x, y) = (a[to], b[till]);
                    words.Add(Timed(x, y) with { P = Math.Max(Math.Max(x.P, y.P), SpellFix.UnsureBelow) });
                    same++;
                    continue;
                }

                var had = a.GetRange(from, to - from);
                var other = b.GetRange(at, till - at);
                var takes = Takes(had, other, vocabulary);
                log?.Invoke($"{Clock((had.Count > 0 ? had[0] : other[0]).Start)} {Show(had)} | {Show(other)} -> {(takes ? "the second" : "the first")}");
                if (!takes)
                {
                    words.AddRange(had);
                    continue;
                }

                changed += had.Count > 0 ? 1 : 0;
                added += had.Count == 0 ? other.Count : 0;
                words.AddRange(Dressed(other, had, words.LastOrDefault(), to < a.Count ? a[to] : null, vocabulary));
            }
        }

        // Taken from one or the other, two words can overlap by a hair.
        for (var i = 1; i < words.Count; i++)
        {
            if (words[i].Start < words[i - 1].Start)
            {
                words[i] = words[i] with { Start = words[i - 1].Start + 0.01, End = Math.Max(words[i].End, words[i - 1].Start + 0.05) };
            }
        }

        return new Joined(words, same, changed, added);
    }

    // Whether what the second engine heard takes the place of the first one's words.
    private static bool Takes(List<Word> had, List<Word> other, Vocabulary? vocabulary)
    {
        double Strange(List<Word> l) => vocabulary is null ? 0 : l.Average(w => vocabulary.Strange(w.Text));
        double Sure(List<Word> l) => l.Average(w => w.P);
        if (other.Count == 0)
        {
            return false;
        }

        if (had.Count == 0)
        {
            return Sure(other) >= Alone && Strange(other) < 0.3 && !(vocabulary is not null && other.All(w => vocabulary.English(w.Text)));
        }

        // The same thing written another way ("5 euro" and "cinque euro", "Sudafrica" and "Sud Africa"): the first one's.
        static string Letters(List<Word> l) => string.Concat(l.Select(w => Hallucinations.Key(w.Text))).Replace(" ", string.Empty, StringComparison.Ordinal);
        if (Letters(had) == Letters(other) || (had.Exists(w => w.Text.Any(char.IsDigit)) && !other.Exists(w => w.Text.Any(char.IsDigit))))
        {
            return false;
        }

        return Sure(other) - (NoWord * Strange(other)) > Sure(had) - (NoWord * Strange(had)) + Margin;
    }

    // The words of the second engine with the marks and capitals of the sentence they go into.
    private static List<Word> Dressed(List<Word> other, List<Word> had, Word? before, Word? next, Vocabulary? vocabulary)
    {
        var list = other.ToList();
        var starts = before is null || SentenceMarks.Ends(before.Text);
        var at = list[0].Text.IndexOf(list[0].Text.FirstOrDefault(char.IsLetter));
        if (at >= 0 && list[0].Text.Any(char.IsLetter))
        {
            var text = list[0].Text;
            var name = vocabulary?.IsName(text) == true || (had.Count > 0 && !starts && char.IsUpper(had[0].Text.FirstOrDefault(char.IsLetter)));
            if (starts || !(name || text.Skip(at + 1).Any(char.IsUpper)))
            {
                var c = starts ? char.ToUpperInvariant(text[at]) : char.ToLowerInvariant(text[at]);
                list[0] = list[0] with { Text = text[..at] + c + text[(at + 1)..] };
            }
        }

        // The sentence ends where it did: with the mark the first engine had there, and with none when it goes on.
        var last = list[^1].Text;
        var bare = last.TrimEnd('.', ',', '!', '?', ';', ':', '…');
        var mark = had.Count > 0 ? had[^1].Text[had[^1].Text.TrimEnd('.', ',', '!', '?', ';', ':', '…').Length..] : last[bare.Length..];
        if (mark.Length == 0 && next is not null && char.IsLower(next.Text.FirstOrDefault(char.IsLetter)))
        {
            list[^1] = list[^1] with { Text = bare };
        }
        else if (mark.Length > 0 && bare.Length > 0)
        {
            list[^1] = list[^1] with { Text = bare + mark };
        }

        return list;
    }

    // Whisper gives its words times by guess, the second engine by the sound: where both have the word, the second's.
    private static Word Timed(Word x, Word y) => x with { Start = y.Start, End = Math.Max(y.End, y.Start + 0.08) };

    // The film in pieces short enough to compare word by word: from a silence in both to the next.
    private static IEnumerable<(List<Word> A, List<Word> B)> Pieces(IReadOnlyList<Word> first, IReadOnlyList<Word> second, double silence = Silence)
    {
        int i = 0, j = 0;
        while (i < first.Count || j < second.Count)
        {
            var a = new List<Word>();
            var b = new List<Word>();
            var end = double.NegativeInfinity;
            while (i < first.Count || j < second.Count)
            {
                var takesFirst = j >= second.Count || (i < first.Count && first[i].Start <= second[j].Start);
                var w = takesFirst ? first[i] : second[j];
                if (a.Count + b.Count > 0 && w.Start - end >= silence)
                {
                    break;
                }

                (takesFirst ? a : b).Add(w);
                end = Math.Max(end, w.End);
                i += takesFirst ? 1 : 0;
                j += takesFirst ? 0 : 1;
            }

            if ((long)a.Count * b.Count <= Most || silence < 0.1)
            {
                yield return (a, b);
                continue;
            }

            foreach (var piece in Pieces(a, b, silence / 2))
            {
                yield return piece;
            }
        }
    }

    // The words side by side: (-1, i, _, j) for a word both have, or the stretch of each where they differ.
    private static IEnumerable<(int From, int To, int At, int Till)> Differences(List<Word> a, List<Word> b)
    {
        var x = a.Select(w => Hallucinations.Key(w.Text)).ToList();
        var y = b.Select(w => Hallucinations.Key(w.Text)).ToList();
        int n = a.Count, m = b.Count;
        var cost = new float[n + 1, m + 1];
        for (var i = 1; i <= n; i++)
        {
            cost[i, 0] = (float)(i * Gap);
        }

        for (var j = 1; j <= m; j++)
        {
            cost[0, j] = (float)(j * Gap);
        }

        float Sub(int i, int j) => Math.Abs(a[i].Start - b[j].Start) is var apart && apart > Far ? 9 : (float)((x[i] == y[j] ? 0 : 1 - (0.5 * GlossaryFixer.Similarity(x[i], y[j]))) + (apart * Second));
        for (var i = 1; i <= n; i++)
        {
            for (var j = 1; j <= m; j++)
            {
                cost[i, j] = Math.Min(cost[i - 1, j - 1] + Sub(i - 1, j - 1), Math.Min(cost[i - 1, j], cost[i, j - 1]) + (float)Gap);
            }
        }

        // From the end back to the start, then turned round.
        var steps = new List<(int I, int J, bool Same)>();
        for (int i = n, j = m; i > 0 || j > 0;)
        {
            if (i > 0 && j > 0 && Math.Abs(cost[i, j] - (cost[i - 1, j - 1] + Sub(i - 1, j - 1))) < 1e-4)
            {
                i--;
                j--;
                steps.Add((i, j, x[i] == y[j]));
            }
            else if (i > 0 && Math.Abs(cost[i, j] - (cost[i - 1, j] + (float)Gap)) < 1e-4)
            {
                i--;
                steps.Add((i, -1, false));
            }
            else
            {
                j--;
                steps.Add((-1, j, false));
            }
        }

        steps.Reverse();
        int from = 0, at = 0, to = 0, till = 0;
        foreach (var (i, j, equal) in steps)
        {
            if (!equal)
            {
                to = i >= 0 ? i + 1 : to;
                till = j >= 0 ? j + 1 : till;
                continue;
            }

            if (to > from || till > at)
            {
                yield return (from, to, at, till);
            }

            yield return (-1, i, 0, j);
            (from, to, at, till) = (i + 1, i + 1, j + 1, j + 1);
        }

        if (to > from || till > at)
        {
            yield return (from, to, at, till);
        }
    }

    private static string Show(List<Word> l) => l.Count == 0 ? "(nothing)" : string.Join(' ', l.Select(w => w.Text)) + " [" + l.Average(w => w.P).ToString("0.00", CultureInfo.InvariantCulture) + "]";

    private static string Clock(double s) => TimeSpan.FromSeconds(Math.Max(0, s)).ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture);
}
