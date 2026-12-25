using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Fixes names the speech engine misspelled, using the glossary of the film or series:
/// "Gran D'Inverno" becomes "Grande Inverno", "Dennerys" becomes "Daenerys".
/// </summary>
public static partial class GlossaryFixer
{
    /// <summary>Replaces near misses of glossary terms.</summary>
    /// <param name="words">The words.</param>
    /// <param name="terms">The glossary terms (names, places, invented words).</param>
    /// <param name="fixes">How many words were fixed.</param>
    /// <returns>The fixed words.</returns>
    /// <param name="vocabulary">Optional words of the language and names of the title. A capitalised word
    /// that is no word of the language ("Cianni", "Guadib") is most likely a misheard name, so it may be a little
    /// further from the term; a real word ("Gianni") is left alone unless it is very close.</param>
    /// <param name="log">Optional log of each change.</param>
    public static List<Word> Fix(IReadOnlyList<Word> words, IEnumerable<string> terms, out int fixes, Vocabulary? vocabulary = null, Action<string>? log = null)
    {
        fixes = 0;
        var list = terms
            .Select(t => t.Trim())
            .Where(t => t.Length >= 4)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(t => (Term: t, Key: Hallucinations.Key(t), Parts: Parts(t), Most: Parts(t.Replace('\'', ' ').Replace('’', ' '))))
            .Where(t => t.Key.Length >= 4 && t.Parts <= 3)
            .ToList();
        var outWords = new List<Word>();
        var i = 0;
        while (i < words.Count)
        {
            var done = false;
            foreach (var n in new[] { 4, 3, 2, 1 })
            {
                if (i + n > words.Count)
                {
                    continue;
                }

                var span = words.Skip(i).Take(n).ToList();
                var found = Match(span, list, vocabulary);

                // The name after an article written with an apostrophe: "dell'Issan al-Ghaib" is "del Lisan al-Gaib", and
                // never loses its "del".
                var joined = string.Empty;
                if (Elided().Match(span[0].Text) is { Success: true } cut
                    && Match([span[0] with { Text = cut.Groups["rest"].Value }, .. span.Skip(1)], list, vocabulary) is { } without && without.Score >= (found?.Score ?? 0) - 0.1)
                {
                    found = without;
                    joined = char.ToLowerInvariant(without.Term[0]) == 'l' ? cut.Groups["article"].Value.TrimEnd('l') + (cut.Groups["article"].Value.Length > 1 ? "l " : string.Empty)
                        : cut.Groups["article"].Value + "'";
                }

                if (found is not { } best || (best.Score < 0.8 && Gibberish(words, i, n, vocabulary)))
                {
                    continue;
                }

                var tail = TrailingPunctuation(span[^1].Text);
                var lead = LeadingPunctuation(span[0].Text);
                if (joined.EndsWith(' '))
                {
                    var middle = span[0].Start + ((span[0].End - span[0].Start) * 0.3);
                    outWords.Add(new Word(span[0].Start, middle, lead + joined.Trim(), span[0].P));
                    outWords.Add(new Word(middle, span[^1].End, best.Term + tail, span.Average(w => w.P)));
                }
                else
                {
                    outWords.Add(new Word(span[0].Start, span[^1].End, lead + joined + best.Term + tail, span.Average(w => w.P)));
                }

                log?.Invoke($"{string.Join(' ', span.Select(x => x.Text))} -> {lead + joined + best.Term + tail} ({best.Score:0.00})");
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

    // Among words that don't exist a rough likeness to a name says nothing ("Ma Zib, i Sadak, Zih, Shavikuzu" has no
    // Shaddam in it): three others or more in the same sentence, and nearly half of it.
    private static bool Gibberish(IReadOnlyList<Word> words, int first, int count, Vocabulary? vocabulary)
    {
        if (vocabulary is null)
        {
            return false;
        }

        static bool Ends(string text) => text.TrimEnd('"', '»', '”', ')').LastOrDefault() is '.' or '!' or '?' or '…';
        var from = first;
        while (from > 0 && first - from < 12 && !Ends(words[from - 1].Text))
        {
            from--;
        }

        var to = first + count - 1;
        while (to + 1 < words.Count && to - first < 12 && !Ends(words[to].Text))
        {
            to++;
        }

        var others = Enumerable.Range(from, to - from + 1).Where(k => k < first || k >= first + count).Select(k => words[k].Text).Where(t => t.Any(char.IsLetter)).ToList();
        var unknown = others.Count(t => vocabulary.Strange(t) >= 1);
        return unknown >= 3 && unknown >= others.Count * 0.4;
    }

    // An article or a preposition with an apostrophe, and the word after it.
    [System.Text.RegularExpressions.GeneratedRegex(@"^(?<article>[Dd]ell|[Aa]ll|[Nn]ell|[Ss]ull|[Dd]all|[Ll])['’](?<rest>\p{L}{3,}.*)$")]
    private static partial System.Text.RegularExpressions.Regex Elided();

    // The name a few words are a misspelling of, if there is one.
    private static (string Term, double Score)? Match(List<Word> span, List<(string Term, string Key, int Parts, int Most)> list, Vocabulary? vocabulary)
    {
        var n = span.Count;
        var raw = string.Join(' ', span.Select(x => x.Text));
        var key = Hallucinations.Key(raw);
        if (key.Length < 4)
        {
            return null;
        }

        // Never across the end of a sentence or a pause in it: "fate qui. Un" is not a name. Only a comma
        // Whisper put inside a name ("Feyd, Routa") is allowed, when both halves look like names.
        if (span.Take(n - 1).Any(x => x.Text.TrimEnd('"', '»', '”', ')').LastOrDefault() is '.' or '!' or '?' or '…' or ';' or ':'))
        {
            return null;
        }

        // A comma in the middle of a name written right ("Siamo bene, Gesserit"): it goes, when the last word belongs
        // to no other sentence than that name.
        var comma = span.Take(n - 1).Any(x => x.Text.EndsWith(','));
        if (comma && vocabulary is not null && vocabulary.Unlisted(span[^1].Text) && char.IsUpper(span[^1].Text.FirstOrDefault(char.IsLetter))
            && list.FirstOrDefault(t => t.Key == key) is { Term: not null } exact)
        {
            return (exact.Term, 1);
        }

        if (comma && (vocabulary is null || span.Any(x => !char.IsUpper(x.Text.FirstOrDefault(char.IsLetter)) || vocabulary.Ordinary(x.Text))))
        {
            return null;
        }

        // At the start of a word, also after an article ("l'Issan", "al-Kaib").
        var capital = span.Any(x => x.Text.Select((c, k) => char.IsUpper(c) && (k == 0 || !char.IsLetter(x.Text[k - 1]))).Any(y => y));
        var capitalLast = char.IsUpper(span[^1].Text.FirstOrDefault(char.IsLetter));
        var heardParts = Parts(raw);
        var upper = char.IsUpper(span[0].Text.TrimStart('"', '«', '“', '(', '¿', '¡').FirstOrDefault());
        var pieces = n == 4 && !comma && vocabulary is not null && span.Any(x => vocabulary.Unlisted(x.Text));
        var glued = span[^1].Text.Count(char.IsLetter) <= 2 && !capitalLast;
        var whole = key.Replace(" ", string.Empty, StringComparison.Ordinal);
        var near = list
            // As many words as the term, or one fewer when two were heard as one ("benegesserit"): an extra
            // word around a name ("i Fremen", "Harkonnen è") is never part of it.
            // Unless a long name was cut in more pieces, some that are no word at all ("lì sana al gaib").
            // Or the last letter of the name was heard as a word ("Feyd-Rauth a").
            .Where(t => (heardParts <= t.Most && heardParts >= t.Parts - 1) || (n > 1 && glued && t.Key.Replace(" ", string.Empty, StringComparison.Ordinal) == whole) || (pieces && t.Parts >= 3 && heardParts == t.Most + 1 && Score(t.Key, key, false) >= 0.92))
            .Where(t => Math.Abs(t.Key.Replace(" ", string.Empty, StringComparison.Ordinal).Length - key.Replace(" ", string.Empty, StringComparison.Ordinal).Length) <= Math.Max(3, t.Key.Length / 3))
            .Select(t => (t.Term, t.Key, Score: Score(t.Key, key, upper)))
            .OrderByDescending(t => t.Score)
            .Take(6)
            .ToList();
        var best = near.FirstOrDefault();
        if (best.Term is null || best.Key == key)
        {
            // Right, but for the capital ("un fremen"), when it is no word of the language.
            return best.Term is not null && n == 1 && !capital && char.IsUpper(best.Term[0]) && vocabulary?.Unlisted(span[0].Text) == true ? (best.Term, 1) : null;
        }

        // A capitalised word may be a name; an ordinary word must be almost identical to change, with a
        // capital too when it is alone: "Barone" is a word of the language, not a misheard "Baron".
        var ordinary = vocabulary is not null && n == 1 && vocabulary.Strange(span[0].Text) == 0;

        // A word of every day with no capital is that word, whoever is in the film: "sale e pepe" with a Peppe in it, "mora,
        // rossa, bionda" with a Rosa.
        if (ordinary && !capital)
        {
            return null;
        }
        var needed = comma ? 0.88 : !capital || ordinary ? 0.92 : vocabulary is not null && span.All(x => vocabulary.Strange(x.Text) > 0) ? 0.7 : 0.8;
        // A name of four or five letters has little to hold on to: the same consonants at least ("Pepo" is "Peppe", "Usur" is "Usul", "Rola" is not "Rosa").
        if (best.Score < needed || (best.Score < 0.8 && (!Plausible(best.Key, key) || (n == 1 && best.Key.Length <= 5 && Consonants(best.Key).Replace('l', 'r') != Consonants(key).Replace('l', 'r')))))
        {
            return null;
        }

        // Nearly as close to another name: which of the two was said can't be told ("Arrakin": Arrakis or
        // Arrakeen?), so it stays as heard.
        if (best.Score < 0.95 && near.Skip(1).Any(t => t.Score >= best.Score - 0.1 && t.Score >= needed && !t.Key.Contains(best.Key, StringComparison.Ordinal) && !best.Key.Contains(t.Key, StringComparison.Ordinal)))
        {
            return null;
        }

        // A word too many ("Muadib è", "e Muad'Dib"): the name is closer without it, and the word stays.
        if (n > 1 && new[] { (Left: span.Take(n - 1), Out: span[^1]), (Left: span.Skip(1), Out: span[0]) }.Where(x => x.Out.Text.Any(char.IsLetter)).Select(x => x.Left).Any(part => Score(best.Key, Hallucinations.Key(string.Join(' ', part.Select(x => x.Text))), upper) >= best.Score))
        {
            return null;
        }

        // The name at its end (or start) is right by itself, and the word before it is not the rest of a longer one:
        // "gli Atreides" is not "Alia Atreides", nor "di Leto Atreides" "Duca Leto Atreides".
        if (n > 1)
        {
            foreach (var (left, extra, first) in new[] { (span.Skip(1), span[0], true), (span.Take(n - 1), span[^1], false) })
            {
                var rest = Hallucinations.Key(string.Join(' ', left.Select(x => x.Text)));
                var other = rest.Length >= 4 && best.Key.Length > rest.Length + 1 && (first ? best.Key.EndsWith(" " + rest, StringComparison.Ordinal) : best.Key.StartsWith(rest + " ", StringComparison.Ordinal))
                    ? (first ? best.Key[..^(rest.Length + 1)] : best.Key[(rest.Length + 1)..]) : string.Empty;
                if (other.Length > 0 && Score(other, Hallucinations.Key(extra.Text), false) < 0.6)
                {
                    return null;
                }
            }
        }

        return (best.Term, best.Score);
    }

    /// <summary>
    /// One spelling for each name no list knows: "Nabarone", written so most of the times, also where Whisper once
    /// wrote "Naparone" or "Navarone". Only names said twice or more, and twice as often as the other spelling. And a
    /// name of the film said many times, where its last letter was once lost ("Chan").
    /// </summary>
    /// <param name="words">The words.</param>
    /// <param name="vocabulary">The words of the language and the names already right.</param>
    /// <param name="fixes">How many words were changed.</param>
    /// <param name="log">Optional log of each change.</param>
    /// <returns>The words.</returns>
    public static List<Word> Unify(IReadOnlyList<Word> words, Vocabulary vocabulary, out int fixes, Action<string>? log = null)
    {
        fixes = 0;
        static string Core(string text) => text.Trim('.', ',', '!', '?', ';', ':', '"', '«', '»', '…', '“', '”', '(', ')', '\'', '’');
        bool Unknown(string core) => core.Length >= 5 && char.IsUpper(core[0]) && !core.Contains(' ') && vocabulary.Strange(core) >= 1;
        var spellings = words.Select(w => Core(w.Text)).Where(Unknown)
            .GroupBy(Hallucinations.Key).Where(g => g.Key.Length >= 5)
            .Select(g => (g.Key, Count: g.Count(), Text: g.GroupBy(t => t).OrderByDescending(t => t.Count()).First().Key))
            .ToList();
        var change = new Dictionary<string, string>(StringComparer.Ordinal);
        var twins = new HashSet<string>(StringComparer.Ordinal);
        foreach (var s in spellings)
        {
            var best = spellings.Where(o => o.Key != s.Key && o.Count >= Math.Max(2, s.Count * 2))
                .Select(o => (o.Text, o.Count, Score: Score(o.Key, s.Key, true)))
                .Where(o => o.Score >= 0.8)
                .OrderByDescending(o => o.Score).ThenByDescending(o => o.Count)
                .FirstOrDefault();
            if (best.Text is not null)
            {
                change[s.Key] = best.Text;
                log?.Invoke($"{s.Text} -> {best.Text} (written so {best.Count} times)");
            }
        }

        // A name nobody in the film has, a sound away from one said all the time ("Beppe" where everybody says "Peppe").
        var often = words.Select(w => Core(w.Text)).Where(t => t.Length >= 4 && char.IsUpper(t[0]) && t.All(char.IsLetter)).GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
        foreach (var (name, count) in often.Where(o => !vocabulary.IsName(o.Key) && !vocabulary.Everyday([o.Key])))
        {
            var twin = often.Where(o => o.Value >= 8 && o.Value >= count * 4 && vocabulary.IsName(o.Key) && Voiced(o.Key, name)).Select(o => o.Key).FirstOrDefault();
            if (twin is not null && change.TryAdd(Hallucinations.Key(name), twin))
            {
                twins.Add(name);
                log?.Invoke($"{name} -> {twin} (said {often[twin]} times)");
            }
        }

        static bool Ends(string text) => text.TrimEnd('"', '»', '”', ')').LastOrDefault() is '.' or '!' or '?' or '…';
        var names = words.Select(w => Core(w.Text)).Where(t => t.Length >= 5 && char.IsUpper(t[0]) && t.All(char.IsLetter) && vocabulary.IsName(t))
            .GroupBy(t => t).Where(g => g.Count() >= 8).Select(g => g.Key).ToList();
        var result = new List<Word>();
        for (var i = 0; i < words.Count; i++)
        {
            var w = words[i];
            var core = Core(w.Text);
            if (core.Length >= 4 && char.IsUpper(core[0]) && i > 0 && !Ends(words[i - 1].Text) && !vocabulary.IsName(core)
                && names.FirstOrDefault(t => t.Length == core.Length + 1 && t.StartsWith(core, StringComparison.Ordinal)) is { } cut)
            {
                result.Add(w with { Text = w.Text.Replace(core, cut, StringComparison.Ordinal) });
                log?.Invoke($"{core} -> {cut} (said {words.Count(x => Core(x.Text) == cut)} times)");
                fixes++;
                continue;
            }

            if (change.Count > 0 && (Unknown(core) || twins.Contains(core)) && change.TryGetValue(Hallucinations.Key(core), out var right))
            {
                result.Add(w with { Text = w.Text.Replace(core, right, StringComparison.Ordinal) });
                fixes++;
            }
            else
            {
                result.Add(w);
            }
        }

        return result;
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
            else if (ca.Length == 3 && ca == cb)
            {
                score = Math.Max(score, Math.Min(0.9, Similarity(Sound(a), Sound(b)) + 0.1)); // "Moadeep" and "Muad'Dib"
            }
        }

        return score;
    }

    // Not that close: it must at least start with the same sound ("Quesad" and "Kwisatz", not "Jacker" and "Maker"),
    // or differ in one sound only ("Guadib" and "Muad'Dib"), and share a good part of the letters.
    private static bool Plausible(string term, string heard)
    {
        var a = Sound(term.Replace(" ", string.Empty, StringComparison.Ordinal));
        var b = Sound(heard.Replace(" ", string.Empty, StringComparison.Ordinal));
        if (a.Length == 0 || b.Length == 0 || Math.Max(Similarity(term, heard), Similarity(a, b) - 0.1) < 0.45)
        {
            return false;
        }

        static char First(char c) => "aeiou".Contains(c, StringComparison.Ordinal) ? 'a' : c is 'g' or 'k' or 'q' or 'j' ? 'c' : c is 'b' ? 'p' : c is 'd' ? 't' : c is 'v' ? 'f' : c is 'z' ? 's' : c;
        return First(a[0]) == First(b[0]) || (Math.Min(a.Length, b.Length) >= 5 && Similarity(a, b) >= 0.83);
    }

    /// <summary>Whether two words differ only in sounds easily taken for one another, the voice aside: "Beppe" and "Peppe",
    /// "dentarle" and "tentarle".</summary>
    /// <param name="a">One.</param>
    /// <param name="b">The other.</param>
    /// <returns>True if so.</returns>
    public static bool Voiced(string a, string b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }

        var apart = 0;
        for (var i = 0; i < a.Length; i++)
        {
            var x = char.ToLowerInvariant(a[i]);
            var y = char.ToLowerInvariant(b[i]);
            if (x != y)
            {
                apart++;
                if (Twin(x) != y)
                {
                    return false;
                }
            }
        }

        return apart == 1;
    }

    /// <summary>The consonant said with the same mouth, with or without voice.</summary>
    /// <param name="c">A small letter.</param>
    /// <returns>Its twin, or the letter itself.</returns>
    public static char Twin(char c) => "dtbpgcvfzs".IndexOf(c, StringComparison.Ordinal) is var i and >= 0 ? "tdpbcgfvsz"[i] : c;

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
    /// double letters, silent h, ae/oe, ee/i, oo/u, ts and tch/ch, y/i, k/c, ph/f, w/v.
    /// </summary>
    /// <param name="key">A key from <see cref="Hallucinations.Key"/>.</param>
    /// <returns>The sound form.</returns>
    public static string Sound(string key)
    {
        var s = key.Replace("ph", "f", StringComparison.Ordinal).Replace("ae", "e", StringComparison.Ordinal).Replace("oe", "e", StringComparison.Ordinal)
            .Replace("ee", "i", StringComparison.Ordinal).Replace("oo", "u", StringComparison.Ordinal).Replace("tch", "ch", StringComparison.Ordinal).Replace("ts", "ch", StringComparison.Ordinal)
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
