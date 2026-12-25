using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// The same word with a capital here and without one there: Whisper decides anew every half minute ("campi di Spezia",
/// "la produzione di spezia"). In a film it is one or the other.
/// </summary>
public static class Casing
{
    // Without a capital at least this many times, it is no name.
    private const int OftenEnough = 3;

    /// <summary>Gives a word the same capital all through a film, away from the start of a sentence.</summary>
    /// <param name="words">The words.</param>
    /// <param name="lang">The language written. Not German, where a noun has a capital and the verb like it hasn't.</param>
    /// <param name="vocabulary">Words of the language and names of the film.</param>
    /// <param name="log">Optional log of each change.</param>
    /// <returns>The words.</returns>
    public static List<Word> Unify(IReadOnlyList<Word> words, string lang, Vocabulary vocabulary, Action<string>? log = null)
    {
        var list = words.ToList();
        if (lang is "de" or "lb")
        {
            return list;
        }

        // Each word away from the start of a sentence, and whether an article or a preposition comes before it.
        var places = new List<(int At, int From, string Core, bool Capital, bool After)>();
        for (var i = 1; i < list.Count; i++)
        {
            var text = list[i].Text;
            var from = text.LastIndexOfAny(['\'', '’'], Math.Max(0, text.Length - 2)) + 1;
            while (from < text.Length && !char.IsLetter(text[from]))
            {
                from++;
            }

            var core = new string(text.Skip(from).TakeWhile(char.IsLetter).ToArray());
            var before = list[i - 1].Text;
            if (core.Length < 3 || core.Skip(1).Any(char.IsUpper) || text[(from + core.Length)..].Any(char.IsLetter) || (from == 0 || !text[..from].Any(char.IsLetter)) && (SentenceMarks.Ends(before) || list[i].Start - list[i - 1].End > Segmenter.LongestStray))
            {
                continue;
            }

            places.Add((i, from, core.ToLowerInvariant(), char.IsUpper(core[0]), text[..from].Any(char.IsLetter) || (before.All(char.IsLetter) && Languages.IsWeakEnd(lang, before))));
        }

        foreach (var g in places.GroupBy(p => p.Core))
        {
            var upper = g.Where(p => p.Capital).ToList();
            var lower = g.Where(p => !p.Capital).ToList();
            if (upper.Count == 0 || lower.Count == 0)
            {
                continue;
            }

            if (vocabulary.IsName(g.Key))
            {
                // A name of the film that is no everyday word ("un fremen").
                if (!vocabulary.Common(g.Key) && upper.Count > lower.Count)
                {
                    Change(lower, true);
                }

                continue;
            }

            // Said the same way, after an article or a preposition, with a capital and without: a word like the others.
            var said = upper.Where(p => p.After).ToList();
            var small = lower.Count(p => p.After);
            if (said.Count > 0 && small >= OftenEnough && said.Count < small * 3 && vocabulary.Ordinary(g.Key))
            {
                Change(said, false);
            }
        }

        if (lang == "it")
        {
            // "Vado da chicca", "sono di chicca": a word few use, never with an article, only after "da" and "di": somebody's name.
            foreach (var g in places.GroupBy(p => p.Core).Where(g => g.Count() >= OftenEnough && g.All(p => !p.Capital && p.From == 0) && !vocabulary.IsName(g.Key) && !vocabulary.Everyday([g.Key])))
            {
                var before = g.Select(p => list[p.At - 1].Text.ToLowerInvariant()).ToList();
                if (g.Key.Length >= 4 && (g.Key[^1] is 'a' or 'o' or 'e') && before.All(b => b is "da" or "di" or "a" or "con") && before.Count(b => b == "da") >= 2)
                {
                    Change([.. g], true);
                }
            }
        }

        return list;

        void Change(List<(int At, int From, string Core, bool Capital, bool After)> where, bool capital)
        {
            foreach (var p in where)
            {
                var text = list[p.At].Text;
                var first = capital ? char.ToUpperInvariant(text[p.From]) : char.ToLowerInvariant(text[p.From]);
                list[p.At] = list[p.At] with { Text = text[..p.From] + first + text[(p.From + 1)..] };
            }

            var core = where[0].Core;
            log?.Invoke($"{(capital ? core : char.ToUpperInvariant(core[0]) + core[1..])} -> {(capital ? char.ToUpperInvariant(core[0]) + core[1..] : core)} ({where.Count} times)");
        }
    }
}
