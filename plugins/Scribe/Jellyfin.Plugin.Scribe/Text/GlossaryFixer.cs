using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Fixes names the speech engine misspelled, using the glossary of the film or series:
/// "Gran D'Inverno" becomes "Grande Inverno", "Dennerys" becomes "Daenerys".
/// </summary>
public static class GlossaryFixer
{
    /// <summary>Replaces near misses of glossary terms.</summary>
    /// <param name="words">The words.</param>
    /// <param name="terms">The glossary terms (names, places, invented words).</param>
    /// <param name="fixes">How many words were fixed.</param>
    /// <returns>The fixed words.</returns>
    /// <param name="known">Optional words of the language with how often subtitles use them. A capitalised word
    /// that is no word of the language ("Cianni", "Guadib") is most likely a misheard name, so it may be a little
    /// further from the term; a real word ("Gianni") is left alone unless it is very close.</param>
    public static List<Word> Fix(IReadOnlyList<Word> words, IEnumerable<string> terms, out int fixes, IReadOnlyDictionary<string, int>? known = null)
    {
        fixes = 0;
        var list = terms
            .Select(t => t.Trim())
            .Where(t => t.Length >= 4)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(t => (Term: t, Key: Hallucinations.Key(t), Parts: Parts(t)))
            .Where(t => t.Key.Length >= 4 && t.Parts <= 3)
            .ToList();
        var outWords = new List<Word>();
        var i = 0;
        while (i < words.Count)
        {
            var done = false;
            foreach (var n in new[] { 3, 2, 1 })
            {
                if (i + n > words.Count)
                {
                    continue;
                }

                var span = words.Skip(i).Take(n).ToList();
                var raw = string.Join(' ', span.Select(x => x.Text));
                var key = Hallucinations.Key(raw);
                if (key.Length < 4)
                {
                    continue;
                }

                // Never across the end of a sentence or a pause in it: "fate qui. Un" is not a name.
                if (span.Take(n - 1).Any(x => x.Text.TrimEnd('"', '»', '”', ')').LastOrDefault() is '.' or '!' or '?' or '…' or ',' or ';' or ':'))
                {
                    continue;
                }

                var capital = span.Any(x => x.Text.TrimStart('"', '«', '“', '(', '¿', '¡').FirstOrDefault() is var c && char.IsUpper(c));
                var heardParts = Parts(raw);
                var best = list
                    // As many words as the term, or one fewer when two were heard as one ("benegesserit"): an extra
                    // word around a name ("i Fremen", "Harkonnen è") is never part of it.
                    .Where(t => heardParts <= t.Parts && heardParts >= t.Parts - 1)
                    .Where(t => Math.Abs(t.Key.Replace(" ", string.Empty, StringComparison.Ordinal).Length - key.Replace(" ", string.Empty, StringComparison.Ordinal).Length) <= Math.Max(3, t.Key.Length / 3))
                    .Select(t => (t.Term, t.Key, Score: Score(t.Key, key, char.IsUpper(span[0].Text.TrimStart('"', '«', '“', '(', '¿', '¡').FirstOrDefault()))))
                    .OrderByDescending(t => t.Score)
                    .FirstOrDefault();
                if (best.Term is null || best.Key == key)
                {
                    continue;
                }

                // A capitalised word may be a name; an ordinary word must be almost identical to change.
                var needed = capital ? (known is not null && span.All(x => !Common(known, x.Text)) ? 0.7 : 0.8) : 0.92;
                if (best.Score < needed)
                {
                    continue;
                }

                var tail = TrailingPunctuation(span[^1].Text);
                var lead = LeadingPunctuation(span[0].Text);
                outWords.Add(new Word(span[0].Start, span[^1].End, lead + best.Term + tail, span.Average(w => w.P)));
                fixes++;
                i += n;
                done = true;
                break;
            }

            if (!done)
            {
                outWords.Add(words[i]);
                i++;
            }
        }

        return outWords;
    }

    /// <summary>
    /// How close a heard word is to a glossary term: as written, as it sounds, without the spaces and apostrophes
    /// ("Muadib" and "Muad'Dib"), and, for names, by their consonants alone, since the vowels are what a dub or an
    /// accent changes most ("Fade Rotha" and "Feyd-Rautha", "Femmering" and "Fenring").
    /// </summary>
    /// <param name="term">The term's key.</param>
    /// <param name="heard">The heard key.</param>
    /// <param name="capital">Whether the heard words start with a capital letter.</param>
    /// <returns>The score, 0 to 1.</returns>
    public static double Score(string term, string heard, bool capital)
    {
        var a = term.Replace(" ", string.Empty, StringComparison.Ordinal);
        var b = heard.Replace(" ", string.Empty, StringComparison.Ordinal);
        var score = Math.Max(Similarity(term, heard), Math.Max(Similarity(Sound(term), Sound(heard)) - 0.05, Similarity(Sound(a), Sound(b)) - 0.05));
        if (capital)
        {
            var ca = Consonants(a);
            var cb = Consonants(b);
            if (ca.Length >= 4 && cb.Length >= 4)
            {
                score = Math.Max(score, Similarity(ca, cb) - 0.1);
            }
        }

        return score;
    }

    private static bool Common(IReadOnlyDictionary<string, int> known, string word)
    {
        var w = new string(word.Where(ch => char.IsLetter(ch) || ch == '\'').ToArray()).Trim('\'').ToLowerInvariant();
        return w.Length > 0 && known.TryGetValue(w, out var n) && n >= 50;
    }

    private static int Parts(string text) => text.Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries).Length;

    private static string Consonants(string key)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var ch in Sound(key))
        {
            if ("aeiouyhw".Contains(ch, StringComparison.Ordinal) || !char.IsLetter(ch))
            {
                continue;
            }

            var c = ch is 'g' or 'k' or 'q' ? 'c' : ch is 'b' ? 'p' : ch is 'd' ? 't' : ch is 'v' ? 'f' : ch is 'z' ? 's' : ch;
            if (sb.Length == 0 || sb[^1] != c)
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    /// <summary>1 for identical strings, 0 for completely different ones (Levenshtein).</summary>
    /// <param name="a">First.</param>
    /// <param name="b">Second.</param>
    /// <returns>The similarity.</returns>
    public static double Similarity(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0)
        {
            return 0;
        }

        var d = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            d[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            var prev = d[0];
            d[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var tmp = d[j];
                d[j] = Math.Min(Math.Min(d[j] + 1, d[j - 1] + 1), prev + (a[i - 1] == b[j - 1] ? 0 : 1));
                prev = tmp;
            }
        }

        return 1.0 - ((double)d[b.Length] / Math.Max(a.Length, b.Length));
    }

    /// <summary>
    /// A rough "sounds like" form, so names written the way they sound still match:
    /// double letters, silent h, ae/oe, y/i, k/c, ph/f, w/v.
    /// </summary>
    /// <param name="key">A key from <see cref="Hallucinations.Key"/>.</param>
    /// <returns>The sound form.</returns>
    public static string Sound(string key)
    {
        var s = key.Replace("ph", "f", StringComparison.Ordinal).Replace("ae", "e", StringComparison.Ordinal).Replace("oe", "e", StringComparison.Ordinal)
            .Replace('y', 'i').Replace('k', 'c').Replace('w', 'v').Replace("h", string.Empty, StringComparison.Ordinal).Replace("'", string.Empty, StringComparison.Ordinal);
        var sb = new System.Text.StringBuilder();
        foreach (var ch in s)
        {
            if (sb.Length == 0 || sb[^1] != ch)
            {
                sb.Append(ch);
            }
        }

        return sb.ToString();
    }

    private static string TrailingPunctuation(string s)
    {
        var i = s.Length;
        while (i > 0 && (char.IsPunctuation(s[i - 1]) && s[i - 1] != '\''))
        {
            i--;
        }

        return s[i..];
    }

    private static string LeadingPunctuation(string s)
    {
        var i = 0;
        while (i < s.Length && s[i] is '"' or '«' or '“' or '(' or '¿' or '¡')
        {
            i++;
        }

        return s[..i];
    }
}
