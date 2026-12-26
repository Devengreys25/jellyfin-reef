using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Fixes words Whisper got a letter wrong ("losingata", "vileno", "sfruttirli"): a word it wasn't sure of, that no
/// dialogue of that language uses, becomes the common word one letter away ("lusingata", "veleno", "sfruttarli").
/// The words come from a list of how often each word appears in film and TV subtitles (OpenSubtitles), so the
/// everyday language of dialogue is all there. Names and the glossary are never touched.
/// </summary>
public static partial class SpellFix
{
    [System.Text.RegularExpressions.GeneratedRegex("^(?<verb>.{2,}[aei]r)(me|te|se|ve|ce|mme|tte|cce|lle|je|jje)$")]
    private static partial System.Text.RegularExpressions.Regex Dialect();

    [System.Text.RegularExpressions.GeneratedRegex("^(?<verb>.{2,}[aei]r)(?<who>lo|la|li|le|mi|ti|si|vi|ci|ne|gli|melo|mela|meli|mele|telo|tela|teli|tele|selo|sela|celo|cela|velo|vela|glielo|gliela|glieli|gliele|gliene)$")]
    private static partial System.Text.RegularExpressions.Regex Clitic();

    /// <summary>A word seen fewer times than this in the list counts as unknown.</summary>
    public const int Known = 5;

    /// <summary>Whisper's confidence below which a word may be fixed.</summary>
    public const double UnsureBelow = 0.9;

    // Hardly heard, a word may be anything: two letters are too many to guess.
    private const double HeardFrom = 0.65;

    private const string Letters = "abcdefghijklmnopqrstuvwxyzàáâäãåèéêëìíîïòóôöõùúûüñçßæøœ";

    /// <summary>Reads a list of "word count" lines.</summary>
    /// <param name="path">The file.</param>
    /// <returns>How often each word appears.</returns>
    public static Dictionary<string, int> Load(string path)
    {
        var words = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var line in File.ReadLines(path, Encoding.UTF8))
        {
            var space = line.LastIndexOf(' ');
            if (space > 0 && int.TryParse(line.AsSpan(space + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= Known)
            {
                words[line[..space]] = n;
            }
        }

        return words;
    }

    /// <summary>Fixes the misspelt words.</summary>
    /// <param name="words">The words heard, with Whisper's confidence.</param>
    /// <param name="counts">How often each word appears in dialogue of that language.</param>
    /// <param name="keep">Names and terms never to change.</param>
    /// <param name="fixes">How many words were changed.</param>
    /// <param name="log">Optional log of each change.</param>
    /// <param name="phrases">Which words go together in the language, if there is a table.</param>
    /// <returns>The words.</returns>
    public static List<Word> Fix(IReadOnlyList<Word> words, IReadOnlyDictionary<string, int> counts, IEnumerable<string> keep, out int fixes, Action<string>? log = null, Phrases? phrases = null)
    {
        fixes = 0;
        var protectedWords = new HashSet<string>(keep.SelectMany(t => t.Split([' ', '-', '\''], StringSplitOptions.RemoveEmptyEntries)).Select(w => w.ToLowerInvariant()), StringComparer.Ordinal);
        var list = words.ToList();
        for (var i = 0; i < list.Count; i++)
        {
            var w = list[i];
            var sure = w.P >= UnsureBelow;
            if (sure && w.Text.Length < 10)
            {
                continue;
            }

            // The letters of the word, without punctuation around it; after an apostrophe only the part after it
            // ("dell'acqua": "acqua").
            var text = w.Text;
            var start = 0;
            while (start < text.Length && !char.IsLetter(text[start]))
            {
                start++;
            }

            var end = text.Length;
            while (end > start && !char.IsLetter(text[end - 1]))
            {
                end--;
            }

            if (end - start < 5)
            {
                continue;
            }

            var apostrophe = text.LastIndexOfAny(['\'', '’'], end - 1);
            if (apostrophe >= start && apostrophe < end - 1)
            {
                start = apostrophe + 1;
            }

            if (end - start < 5)
            {
                continue;
            }

            var core = text[start..end];
            if (!core.All(char.IsLetter))
            {
                continue;
            }

            if (w.P >= HeardFrom && core.All(char.IsLower) && !text[end..].StartsWith("...", StringComparison.Ordinal) && !text[end..].StartsWith('…') && !counts.ContainsKey(core) && !protectedWords.Contains(core) && Best(core, counts) is null && Long(core, counts) is { } longer)
            {
                list[i] = w with { Text = text[..start] + longer + text[end..] };
                log?.Invoke($"{core} -> {longer}");
                fixes++;
                continue;
            }

            if (sure)
            {
                continue;
            }

            // Words with a capital letter may be names, and a word cut short ("dispi...") isn't a misspelling. At the
            // start of a sentence of real words the capital says nothing: "Prevido le cose".
            var starts = char.IsUpper(core[0]) && !core.Skip(1).Any(char.IsUpper) && (i == 0 || EndsSentence(list[i - 1].Text))
                && !EndsSentence(text) && Rest(list, i).ToList() is { Count: >= 2 } rest && rest.All(r => counts.GetValueOrDefault(r) >= Everyday);

            // The right word with an accent it hasn't ("Mandà un messaggio").
            if ((starts || !core.Any(char.IsUpper)) && Unaccented(core.ToLowerInvariant(), counts) is { } plain)
            {
                var right = char.IsUpper(core[0]) ? char.ToUpperInvariant(plain[0]) + plain[1..] : plain;
                list[i] = w with { Text = text[..start] + right + text[end..] };
                log?.Invoke($"{core} -> {right}");
                fixes++;
                continue;
            }

            if ((core.Any(char.IsUpper) && !starts) || text[end..].StartsWith("...", StringComparison.Ordinal) || text[end..].StartsWith('…'))
            {
                continue;
            }

            var lower = core.ToLowerInvariant();
            if (counts.ContainsKey(lower) || protectedWords.Contains(lower))
            {
                continue;
            }

            // "Deluderve", "annattene": the dialect of the actor, not a slip.
            if (Dialect().Match(lower) is { Success: true } said && counts.GetValueOrDefault(said.Groups["verb"].Value + "e") >= Everyday / 10)
            {
                continue;
            }

            var best = Voiced(lower, counts) ?? Best(lower, counts);

            // "Dentarle" is a verb and who it is said to: a word of another kind ("dentale") is not what was said.
            if (best is not null && ((Clitic().Match(lower) is { Success: true } joined && !best.EndsWith("r" + joined.Groups["who"].Value, StringComparison.Ordinal))
                || (FilmWords.Pronouns().Match(lower) is { Success: true, Index: >= 3 } two && !best.EndsWith(two.Value, StringComparison.Ordinal))))
            {
                continue;
            }

            if (starts && best is not null && counts[best] < Everyday / 2.5)
            {
                continue;
            }

            if (best is null)
            {
                // Two words heard as one ("messiaverà"): split where both halves are common words.
                if (Split(lower, counts) is var (left, right))
                {
                    var middle = w.Start + ((w.End - w.Start) * left.Length / lower.Length);
                    left = starts ? char.ToUpperInvariant(left[0]) + left[1..] : left;
                    list[i] = w with { Text = text[..start] + left, End = middle };
                    list.Insert(i + 1, w with { Text = right + text[end..], Start = middle });
                    log?.Invoke($"{core} -> {left} {right}");
                    fixes++;
                    i++;
                }

                continue;
            }

            // Nor is a word nobody says beside the ones around it.
            if (phrases?.Never(i > 0 ? list[i - 1].Text : null, text[..start] + best + text[end..], i + 1 < list.Count ? list[i + 1].Text : null) == true)
            {
                continue;
            }

            var fixedCore = char.IsUpper(core[0]) ? char.ToUpperInvariant(best[0]) + best[1..] : best;
            list[i] = w with { Text = text[..start] + fixedCore + text[end..] };
            log?.Invoke($"{core} -> {fixedCore}");
            fixes++;
        }

        return list;
    }

    // Seen this many times, a word is one of those of every day.
    private const int Everyday = 500;

    // A word nobody writes that ends with an accent, without which it is a common one.
    private static string? Unaccented(string word, IReadOnlyDictionary<string, int> counts)
    {
        var last = word[^1].ToString().Normalize(NormalizationForm.FormD);
        var plain = word[..^1] + last[0];
        return last.Length > 1 && counts.GetValueOrDefault(plain) is >= Everyday and var n && counts.GetValueOrDefault(word) * 200 < n ? plain : null;
    }

    // The other words of the sentence a word starts, in small letters and without punctuation.
    private static IEnumerable<string> Rest(List<Word> list, int first)
    {
        for (var j = first + 1; j < list.Count; j++)
        {
            var bare = new string(list[j].Text.Replace('’', '\'').Where(c => char.IsLetter(c) || c == '\'').ToArray()).Trim('\'').ToLowerInvariant();
            if (bare.Length > 0)
            {
                yield return bare.IndexOf('\'', StringComparison.Ordinal) is var cut and > 0 ? bare[(cut + 1)..] : bare;
            }

            if (EndsSentence(list[j].Text))
            {
                yield break;
            }
        }
    }

    /// <summary>
    /// The common word one letter away, when there is a clear one: seen at least 50 times, and five times more often
    /// than any other word one letter away. A long word with only one near is that one, though a little rarer.
    /// </summary>
    /// <param name="word">The unknown word, in small letters.</param>
    /// <param name="counts">How often each word appears.</param>
    /// <returns>The fix, or null.</returns>
    public static string? Best(string word, IReadOnlyDictionary<string, int> counts)
    {
        var found = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var e in Edits(word))
        {
            // Never the first letter (a different word, not a slip) nor the last one (another ending of a word the
            // list just doesn't have: "reverende" next to "reverendo").
            if (counts.TryGetValue(e, out var n) && Inside(word, e))
            {
                found[e] = n;
            }
        }

        if (found.Count == 0)
        {
            return null;
        }

        var ranked = found.OrderByDescending(f => f.Value).ToList();
        if (ranked[0].Value < (ranked.Count == 1 && word.Length >= 7 ? 20 : 50) || (ranked.Count > 1 && ranked[0].Value < ranked[1].Value * 5))
        {
            return null;
        }

        // Nor when the slip may as well be in the first letter: "treda" is "preda" more than "trema".
        if (Letters.Any(c => c != word[0] && counts.GetValueOrDefault(c + word[1..]) * 5 > ranked[0].Value))
        {
            return null;
        }

        return ranked[0].Key;
    }

    /// <summary>
    /// Two words heard as one ("perchénon"): the split where both halves are very common words of dialogue, at least
    /// three letters each, and no other split comes close. Nothing is guessed: no letter is added or changed.
    /// </summary>
    /// <param name="word">The unknown word, in small letters.</param>
    /// <param name="counts">How often each word appears.</param>
    /// <returns>The two words, or null.</returns>
    public static (string Left, string Right)? Split(string word, IReadOnlyDictionary<string, int> counts)
    {
        const int Common = 2000;
        var found = new List<(string Left, string Right, int Score)>();
        for (var i = 3; i <= word.Length - 3; i++)
        {
            var a = word[..i];
            var b = word[i..];
            if (counts.TryGetValue(a, out var ca) && counts.TryGetValue(b, out var cb) && ca >= Common && cb >= Common)
            {
                found.Add((a, b, Math.Min(ca, cb)));
            }
        }

        if (found.Count != 1)
        {
            return null;
        }

        return (found[0].Left, found[0].Right);
    }

    /// <summary>
    /// The word that differs only in the voice of one consonant ("dentarle": "tentarle", "recinsione": "recinzione"), when
    /// there is just one: of all the letters, those are the ones ears mix up. A verb with its pronoun counts as known when
    /// the verb is ("tentare").
    /// </summary>
    /// <param name="word">The unknown word, in small letters.</param>
    /// <param name="counts">How often each word appears.</param>
    /// <returns>The word, or null.</returns>
    public static string? Voiced(string word, IReadOnlyDictionary<string, int> counts)
    {
        if (word.Length < 6)
        {
            return null;
        }

        var found = new List<string>();
        for (var i = 0; i < word.Length; i++)
        {
            if (GlossaryFixer.Twin(word[i]) is var twin && (twin == word[i] || (i > 0 && word[i - 1] == word[i]) || (i + 1 < word.Length && word[i + 1] == word[i])))
            {
                continue;
            }

            var other = word[..i] + twin + word[(i + 1)..];
            var times = counts.GetValueOrDefault(other);
            if (Clitic().Match(other) is { Success: true } verb)
            {
                times = Math.Max(times, counts.GetValueOrDefault(verb.Groups["verb"].Value + "e") / 4);
            }

            if (times >= 150)
            {
                found.Add(other);
            }
        }

        // Another real word one letter away, the first one too, and it can't be told ("regarsi": "recarsi" or "legarsi"?).
        return found.Count == 1 && !Edits(word).Any(e => e != found[0] && e.Length == word.Length && e[^1] == word[^1] && counts.GetValueOrDefault(e) is var n && n >= 50 && n * 5 > Math.Max(counts.GetValueOrDefault(found[0]), Clitic().Match(found[0]) is { Success: true } v ? counts.GetValueOrDefault(v.Groups["verb"].Value + "e") / 4 : 0)) ? found[0] : null;
    }

    /// <summary>
    /// A long word that doesn't exist, two letters from the only common one it can be ("dimensiato": "dimenticato"): the same
    /// start, the same ending. Of 1,500 rare words of film dialogue, 21 have such a neighbour, and 19 of them are that
    /// word misspelt.
    /// </summary>
    /// <param name="word">The unknown word, in small letters.</param>
    /// <param name="counts">How often each word appears.</param>
    /// <returns>The word, or null.</returns>
    public static string? Long(string word, IReadOnlyDictionary<string, int> counts)
    {
        const int Common = 2000;
        if (word.Length < 10)
        {
            return null;
        }

        var near = counts.Where(c => c.Value >= Common && Math.Abs(c.Key.Length - word.Length) <= 2 && c.Key.Length >= 8 && c.Key.StartsWith(word[..3], StringComparison.Ordinal) && c.Key.EndsWith(word[^2..], StringComparison.Ordinal)
            && GlossaryFixer.Similarity(c.Key, word) >= 1 - (2.01 / Math.Max(c.Key.Length, word.Length))).Select(c => c.Key).Take(2).ToList();
        return near.Count == 1 ? near[0] : null;
    }

    private static bool Inside(string a, string b)
    {
        var head = 0;
        while (head < a.Length && head < b.Length && a[head] == b[head])
        {
            head++;
        }

        var tail = 0;
        while (tail < a.Length - head && tail < b.Length - head && a[a.Length - 1 - tail] == b[b.Length - 1 - tail])
        {
            tail++;
        }

        return head > 0 && tail > 0;
    }

    /// <summary>Every way to write a word with one letter more, less, changed or swapped.</summary>
    /// <param name="word">The word, in small letters.</param>
    /// <returns>The ways, most of them no word at all.</returns>
    public static IEnumerable<string> Near(string word) => Edits(word);

    private static IEnumerable<string> Edits(string w)
    {
        for (var i = 0; i <= w.Length; i++)
        {
            var left = w[..i];
            var right = w[i..];
            if (right.Length > 0)
            {
                yield return left + right[1..];
            }

            if (right.Length > 1)
            {
                yield return left + right[1] + right[0] + right[2..];
            }

            foreach (var c in Letters)
            {
                if (right.Length > 0 && c != right[0])
                {
                    yield return left + c + right[1..];
                }

                yield return left + c + right;
            }
        }
    }

    private static bool EndsSentence(string text)
    {
        var t = text.TrimEnd('"', '»', '”', ')', '\'');
        return t.Length > 0 && (t[^1] is '.' or '!' or '?' or '…');
    }
}
