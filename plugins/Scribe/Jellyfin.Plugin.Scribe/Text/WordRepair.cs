using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>What is put right in the words heard: before the doubtful ones are heard again, and after.</summary>
public static class WordRepair
{
    // A sentence with fewer words says too little of its odd one.
    private const int LongEnough = 5;

    /// <summary>
    /// Before asking which lines are in doubt: missing full stops, words written seconds late, misheard names, and a
    /// letter wrong in a sentence otherwise made of real words. What is right by now is not taken for another language.
    /// </summary>
    /// <param name="words">The words heard.</param>
    /// <param name="energy">Loudness of the dialogue audio, one value every 0.1 s; empty when not known.</param>
    /// <param name="lang">The language written.</param>
    /// <param name="terms">Names of the film.</param>
    /// <param name="known">The words of the language, if there is a list.</param>
    /// <param name="moved">How many words were put back where they were said.</param>
    /// <param name="names">How many names were put right.</param>
    /// <param name="log">Optional log of each change.</param>
    /// <param name="phrases">Which words go together in the language, if there is a table.</param>
    /// <returns>The words.</returns>
    public static List<Word> Before(IReadOnlyList<Word> words, float[] energy, string lang, IReadOnlyCollection<string> terms, IReadOnlyDictionary<string, int>? known, out int moved, out int names, Action<string>? log = null, Phrases? phrases = null)
    {
        var vocabulary = known is null ? null : new Vocabulary(known, terms);
        var list = WordPlacement.Fix(SentenceMarks.Fix(words, lang, vocabulary), energy, out moved);
        list = GlossaryFixer.Fix(list, terms, out names, vocabulary, log);
        if (known is null || vocabulary is null || !TextLanguage.Knows(lang))
        {
            return list;
        }

        list = FilmWords.Fix(list, vocabulary, known, out var own, log, phrases);
        names += own;

        var result = new List<Word>();
        var cur = new List<Word>();
        void Close()
        {
            // Two words heard as one say enough by themselves ("Daremai ascolto ai Jin").
            var strange = cur.Where(w => vocabulary.Strange(w.Text) >= 1).ToList();
            bool Glued(string text) => SpellFix.Split(new string(text.Where(char.IsLetter).ToArray()).ToLowerInvariant(), known) is not null;
            result.AddRange(strange.Count == 1 && (cur.Count >= LongEnough || (cur.Count >= 3 && Glued(strange[0].Text))) ? SpellFix.Fix(cur, known, terms, out _, log, phrases) : cur);
            cur.Clear();
        }

        foreach (var w in list)
        {
            if (cur.Count > 0 && w.Start - cur[^1].End > 1)
            {
                Close();
            }

            cur.Add(w);
            if (SentenceMarks.Ends(w.Text))
            {
                Close();
            }
        }

        Close();
        return result;
    }

    /// <summary>At the end: what is invented goes, names, letters and accents are put right.</summary>
    /// <param name="words">The words.</param>
    /// <param name="lang">The language written.</param>
    /// <param name="terms">Names of the film.</param>
    /// <param name="known">The words of the language, if there is a list.</param>
    /// <param name="names">How many names were put right.</param>
    /// <param name="spelt">How many words were.</param>
    /// <param name="log">Optional log of each change.</param>
    /// <param name="phrases">Which words go together in the language, if there is a table.</param>
    /// <returns>The words.</returns>
    public static List<Word> After(IReadOnlyList<Word> words, string lang, IReadOnlyCollection<string> terms, IReadOnlyDictionary<string, int>? known, out int names, out int spelt, Action<string>? log = null, Phrases? phrases = null)
    {
        spelt = 0;
        var vocabulary = known is null ? null : new Vocabulary(known, terms);
        var list = GlossaryFixer.Fix(SentenceMarks.Fix(Hallucinations.Remove(words), lang, vocabulary), terms, out names, vocabulary, log);
        if (known is not null && vocabulary is not null)
        {
            list = GlossaryFixer.Unify(list, vocabulary, out var same, log);
            list = FilmWords.Fix(list, vocabulary, known, out var own, log, phrases);
            names += same + own;
            list = SpellFix.Fix(list, known, terms, out spelt, log, phrases);
            list = TextLanguage.Knows(lang) ? Casing.Unify(list, lang, vocabulary, log) : list;
        }

        list = Accents.Fix(list, lang, out var accents);
        log?.Invoke(accents + " accents put right");
        return list;
    }
}
