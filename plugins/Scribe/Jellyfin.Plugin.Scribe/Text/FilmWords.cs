using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// The film's own words: people say the same things more than once, and Whisper gets them right at least one of the times.
/// A word that doesn't exist, a sound away from one said elsewhere in the film, is that one: "il Cinevra" where another
/// line has "Ginevra", "spasciamo una famiglia" where they also say "sfasciamo". Nothing is guessed: the right word is
/// always one heard in this film, or another ending of it ("polpettine" with a "polpettone").
/// </summary>
public static partial class FilmWords
{
    // A verb with two pronouns at its end ("presentacela", "diccelo"): no list has them all, and each letter of theirs counts.
    [System.Text.RegularExpressions.GeneratedRegex("(me|te|ce|ve|se|glie)(lo|la|li|le|ne)$")]
    internal static partial System.Text.RegularExpressions.Regex Pronouns();

    // Letters two words must share at their start to be two endings of the same one.
    private const int Stem = 7;

    // A name said in so many ways is no slip of one said less.
    private const double SameName = 0.8;

    /// <summary>The words, those that don't exist put right where the film itself says how.</summary>
    /// <param name="words">The words.</param>
    /// <param name="vocabulary">Words of the language and names of the film.</param>
    /// <param name="counts">How often each word appears in dialogue of that language.</param>
    /// <param name="fixes">How many words were changed.</param>
    /// <param name="log">Optional log of each change.</param>
    /// <param name="phrases">Which words go together in the language, if there is a table.</param>
    /// <returns>New words; the ones given are not changed.</returns>
    public static List<Word> Fix(IReadOnlyList<Word> words, Vocabulary vocabulary, IReadOnlyDictionary<string, int> counts, out int fixes, Action<string>? log = null, Phrases? phrases = null)
    {
        fixes = 0;
        var cores = words.Select(w => Core(w.Text)).ToList();
        var inside = Enumerable.Range(0, words.Count).Select(i => i > 0 && !SentenceMarks.Ends(words[i - 1].Text)).ToList();
        var small = cores.Where(c => c.Length > 0 && char.IsLower(c[0])).ToHashSet(StringComparer.Ordinal);

        // Names nobody listed, but that exist: always with a capital, at least once in the middle of a sentence.
        var names = cores.Select((c, i) => (Text: c, Inside: inside[i])).Where(c => c.Text.Length >= 5 && Letters(c.Text) && char.IsUpper(c.Text[0]) && !small.Contains(c.Text.ToLowerInvariant()) && vocabulary.Ordinary(c.Text))
            .GroupBy(c => c.Text, StringComparer.Ordinal).Where(g => g.Any(c => c.Inside)).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        var said = small.Where(c => c.Length >= 5 && Letters(c) && counts.ContainsKey(c)).ToHashSet(StringComparer.Ordinal);
        var stems = said.Concat(names.Keys.Select(n => n.ToLowerInvariant())).Where(c => c.Length >= Stem).Select(c => c[..Stem]).ToHashSet(StringComparer.Ordinal);

        var change = new Dictionary<string, string?>(StringComparer.Ordinal);
        var result = words.ToList();
        for (var i = 0; i < result.Count; i++)
        {
            var core = cores[i];
            if (core.Length < 6 || !Letters(core) || core.Skip(1).Any(char.IsUpper) || counts.ContainsKey(core.ToLowerInvariant()) || vocabulary.Strange(core) < 1 || result[i].Text.EndsWith("...", StringComparison.Ordinal) || result[i].Text.EndsWith('…'))
            {
                continue;
            }

            var key = core;
            if (!change.TryGetValue(key, out var right))
            {
                right = char.IsUpper(core[0]) ? Name(core, names, cores.Count(c => c == core)) : Common(core, said, stems, counts);

                // One that nobody says beside that word is not what was said: "al cerceo" is not "al cerco".
                right = right is not null && char.IsLower(core[0]) && phrases?.Never(i > 0 ? result[i - 1].Text : null, result[i].Text.Replace(core, right, StringComparison.Ordinal), i + 1 < result.Count ? result[i + 1].Text : null) == true ? null : right;
                change[key] = right;
                if (right is not null)
                {
                    log?.Invoke($"{core} -> {right} (a word of this film)");
                }
            }

            if (right is not null)
            {
                result[i] = result[i] with { Text = result[i].Text.Replace(core, right, StringComparison.Ordinal) };
                fixes++;
            }
        }

        return result;
    }

    // The only name a sound away, said at least as many times.
    private static string? Name(string core, Dictionary<string, int> names, int times)
    {
        var near = names.Where(n => n.Value >= times && Same(n.Key, core)).Select(n => n.Key).Take(2).ToList();
        return near.Count == 1 ? near[0] : null;

        // The same consonants, one with or without voice at most, and about the same vowels ("Morizio" and "Maurizio").
        static bool Same(string a, string b) => GlossaryFixer.Voiced(a, b)
            || (a.Length >= 6 && Consonants(a) == Consonants(b) && GlossaryFixer.Score(Hallucinations.Key(a), Hallucinations.Key(b), true) >= SameName && char.ToLowerInvariant(a[^1]) == char.ToLowerInvariant(b[^1]));
    }

    // The only word of the film a letter away, the same ending.
    private static string? Common(string core, HashSet<string> said, HashSet<string> stems, IReadOnlyDictionary<string, int> counts)
    {
        var tail = Pronouns().Match(core);
        var near = SpellFix.Near(core).Where(e => e.Length >= 5 && (!tail.Success || e.EndsWith(tail.Value, StringComparison.Ordinal)) && e[^1] == core[^1] && !(e.Length != core.Length && e.EndsWith(core[^2..], StringComparison.Ordinal) && (core.EndsWith(e, StringComparison.Ordinal) || e.EndsWith(core, StringComparison.Ordinal)))
            && (said.Contains(e) || (e.Length > Stem && counts.GetValueOrDefault(e) >= 20 && stems.Contains(e[..Stem])))).Distinct(StringComparer.Ordinal).Take(2).ToList();
        return near.Count == 1 ? near[0] : null;
    }

    private static string Consonants(string word) => new(GlossaryFixer.Sound(Hallucinations.Key(word)).Where(c => !"aeiou".Contains(c, StringComparison.Ordinal)).ToArray());

    private static bool Letters(string text) => text.All(char.IsLetter);

    private static string Core(string text) => text.Trim('.', ',', '!', '?', ';', ':', '"', '«', '»', '…', '“', '”', '(', ')', '\'', '’', '-');
}
