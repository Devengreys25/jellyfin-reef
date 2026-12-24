using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.Scribe.Dossier;

/// <summary>Names of people, places and invented words, read from a text about a film or series.</summary>
public static class PlotNames
{
    private static readonly HashSet<string> CommonCapitalised = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "a", "an", "in", "on", "at", "it", "he", "she", "they", "we", "you", "i", "his", "her", "their", "after", "when", "while", "during", "season", "episode", "series", "film", "movie",
        "il", "lo", "la", "i", "gli", "le", "un", "una", "in", "nel", "nella", "dopo", "quando", "mentre", "durante", "stagione", "episodio", "serie", "lui", "lei", "loro",
        "le", "les", "der", "die", "das", "el", "los", "las", "de", "o", "os", "as", "het", "een",
        "january", "february", "march", "april", "may", "june", "july", "august", "september", "october", "november", "december",
        "gennaio", "febbraio", "marzo", "aprile", "maggio", "giugno", "luglio", "agosto", "settembre", "ottobre", "novembre", "dicembre",
        "monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday", "lunedì", "martedì", "mercoledì", "giovedì", "venerdì", "sabato", "domenica",
        "wikipedia", "netflix", "hbo", "amazon", "disney", "television", "televisione", "american", "british", "italian", "statunitense", "italiano", "americano",
    };

    // The parts of an article that tell the story and who is in it; the rest is about how the film was made and sold,
    // full of names nobody says in it.
    private static readonly string[] StorySections =
    [
        "trama", "personaggi", "plot", "synopsis", "characters", "cast and characters", "personaggi e interpreti", "personaggi principali", "intrigue", "resume", "personnages",
        "handlung", "figuren", "charaktere", "argumento", "sinopsis", "personajes", "enredo", "sinopse", "personagens", "verhaal", "personages", "fabula", "bohaterowie", "handling", "rollista", "juoni", "cselekmeny", "konu", "dej", "actiunea",
    ];

    private static readonly Regex Heading = new(@"^\s*(=+)\s*(.+?)\s*\1\s*$", RegexOptions.Compiled | RegexOptions.Multiline | RegexOptions.CultureInvariant);

    // An article or preposition glued to the name ("dell'Impero", "l'Imperatore", "d'Artagnan" keeps its own).
    private static readonly Regex Glued = new(@"^(?:l|dell|all|dall|nell|sull|un|qu)'(?=\p{Lu})", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // A small particle inside a name, with its own hyphen ("al-Gaib", "el-Amarna").
    private static readonly Regex Particle = new(@"^\p{Ll}{1,3}-\p{Lu}\p{Ll}", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>The names in an article about a title: those of its plot and characters, or, if it has no such part,
    /// those the whole article uses more than once.</summary>
    /// <param name="article">The article as plain text, with "== Heading ==" lines.</param>
    /// <returns>The names, most used first.</returns>
    public static List<string> FromArticle(string article)
    {
        var story = Story(article);
        return (story.Length >= 400 ? Find(story, 1) : Find(article, 2)).ToList();
    }

    /// <summary>The plot and characters parts of an article.</summary>
    /// <param name="article">The article as plain text.</param>
    /// <returns>Their text, or empty.</returns>
    public static string Story(string article)
    {
        var headings = Heading.Matches(article).ToList();
        var parts = new List<string>();
        for (var i = 0; i < headings.Count; i++)
        {
            if (!StorySections.Contains(Text.Hallucinations.Key(headings[i].Groups[2].Value)))
            {
                continue;
            }

            // Up to the next heading of the same level: smaller ones inside belong to it.
            var level = headings[i].Groups[1].Length;
            var next = headings.Skip(i + 1).FirstOrDefault(h => h.Groups[1].Length <= level);
            var from = headings[i].Index + headings[i].Length;
            parts.Add(article[from..(next?.Index ?? article.Length)]);
        }

        return Heading.Replace(string.Join("\n", parts), "\n");
    }

    /// <summary>Capitalised words that are not at the start of a sentence, and short runs of them ("Grande Inverno").</summary>
    /// <param name="text">The text.</param>
    /// <param name="minCount">How many times a name must appear.</param>
    /// <returns>The names, most used first.</returns>
    public static IEnumerable<string> Find(string text, int minCount)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var sentence in Regex.Split(text.Replace('’', '\''), @"(?<=[.!?…])\s+|\n+"))
        {
            // The mark after a word ends a name: "Paul, Chani" are two.
            var tokens = sentence.Split([' ', '\t', '\u00A0'], StringSplitOptions.RemoveEmptyEntries).ToList();
            var words = tokens.Select(w => Glued.Replace(w.Trim('"', '«', '»', '“', '”', '(', ')', '[', ']', ',', ';', ':', '.', '!', '?', '\'', '–', '—'), string.Empty)).ToList();
            bool Goes(int i) => !(tokens[i][^1] is ',' or ';' or ':' or '.' or ')' or '»' or '"' or '”');
            for (var i = 1; i < words.Count; i++)
            {
                if (!IsName(words[i]))
                {
                    continue;
                }

                var run = new List<string> { words[i] };
                while (i + 1 < words.Count && run.Count < 5 && Goes(i) && (IsName(words[i + 1]) || Particle.IsMatch(words[i + 1]) || (words[i + 1] is "di" or "de" or "of" or "von" or "van" or "del" or "da" or "della" && i + 2 < words.Count && IsName(words[i + 2]))))
                {
                    run.Add(words[++i]);
                }

                // "Casa di": the little word needs its name.
                while (run.Count > 1 && char.IsLower(run[^1][0]) && !Particle.IsMatch(run[^1]))
                {
                    run.RemoveAt(run.Count - 1);
                }

                // "Stilgar di Sietch Tabr": the parts around the little word, and each name by itself.
                var parts = new List<string>();
                var part = new List<string>();
                foreach (var w in run.Append("di"))
                {
                    if (char.IsLower(w[0]) && !Particle.IsMatch(w))
                    {
                        parts.Add(string.Join(' ', part));
                        part.Clear();
                    }
                    else
                    {
                        part.Add(w);
                    }
                }

                foreach (var name in parts.Append(run.Count <= 3 ? string.Join(' ', run) : string.Empty).Concat(run.Where(IsName)).Where(x => x.Length > 0).Distinct())
                {
                    counts[name] = counts.GetValueOrDefault(name) + 1;
                }
            }
        }

        return counts.Where(kv => kv.Value >= minCount).OrderByDescending(kv => kv.Value).ThenByDescending(kv => kv.Key.Length).Select(kv => kv.Key);
    }

    private static bool IsName(string w) => w.Length >= 3 && char.IsUpper(w[0]) && w.Skip(1).Any(char.IsLower) && !CommonCapitalised.Contains(w) && !w.All(ch => char.IsUpper(ch) || !char.IsLetter(ch));
}
