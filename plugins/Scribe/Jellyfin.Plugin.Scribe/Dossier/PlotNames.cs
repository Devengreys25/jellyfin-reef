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

    // Words of the language an article writes with a capital ("eclissi di Luna"): no name to suggest to Whisper, which would
    // then write them where something else is said. A longer name with one inside ("Terra di Mezzo") stays.
    private static readonly HashSet<string> CommonNouns = new(StringComparer.OrdinalIgnoreCase)
    {
        "luna", "sole", "terra", "dio", "stato", "stati", "paese", "chiesa", "polizia", "natale", "capodanno", "pasqua", "ferragosto", "nord", "sud", "est", "ovest", "internet",
        "moon", "sun", "earth", "god", "state", "church", "police", "christmas", "easter", "halloween", "thanksgiving", "north", "south", "east", "west",
        "lune", "soleil", "terre", "dieu", "état", "église", "noël", "pâques", "mond", "sonne", "erde", "gott", "weihnachten", "ostern", "sol", "tierra", "dios", "navidad", "lua", "deus",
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

    // Who plays or dubs a character is never said in the film: "(Timothée Chalamet)", "doppiata da Domitilla D'Amico".
    private static readonly Regex Brackets = new(@"\([^()]{0,200}\)", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private const string Plays = @"(?:interpretat|doppiat|impersonat|voiced|played|portrayed|dubbed|interprété|joué|doublé|gespielt|verkörpert|synchronisiert|gesprochen|interpretad|doblad|dublad|gespeeld)\p{Ll}{0,2}\s+(?:da|dal|dalla|by|par|von|por|pelo|pela|door)";
    private static readonly Regex PlayedBy = new(@"\b" + Plays + @"\s+(?:\p{Lu}[\p{L}'’.\-]*[,;]?\s*(?:(?:e|and|et|und|y|en|da|by|di|de|van|von)\s+(?=\p{Lu}))?)+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // An entry of a list of characters starts with the name: "Gurney Halleck, interpretato da", "Paul Atreides (".
    private static readonly Regex Entry = new(@"^[\s•*\-–]*(?<name>\p{Lu}[\p{L}'’\-]{2,}(?:[ \u00A0]+(?:\p{Lu}[\p{L}'’\-]+|\p{Ll}{1,3}-\p{Lu}\p{L}+|di|de|von|van|of|del|della)){0,4})\s*(?:\(\p{Lu}|,?\s*(?:è\s+)?" + Plays + ")", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.Multiline);

    /// <summary>A short text that steers the speech engine towards the right spelling of names. There is room for about forty:
    /// a name already in a longer one ("Paul" after "Paul Atreides") leaves its place to another.</summary>
    /// <param name="title">The title.</param>
    /// <param name="names">The names, the most useful first.</param>
    /// <returns>The text.</returns>
    public static string Prompt(string title, IEnumerable<string> names)
    {
        const int Room = 600;
        var told = new List<string>();
        var room = Room - title.Length - 3;
        foreach (var name in names)
        {
            if (room < name.Length + 2 || told.Exists(t => (" " + t + " ").Contains(" " + name + " ", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            told.Add(name);
            room -= name.Length + 2;
            if (told.Count == 45)
            {
                break;
            }
        }

        return title + "." + (told.Count > 0 ? " " + string.Join(", ", told) + "." : string.Empty);
    }

    /// <summary>The names in an article about a title: those of its plot and characters, or, if it has no such part,
    /// those the whole article uses more than once.</summary>
    /// <param name="article">The article as plain text, with "== Heading ==" lines.</param>
    /// <param name="least">How many times the plot must use a name that isn't in a list of characters.</param>
    /// <returns>The names, most used first.</returns>
    public static List<string> FromArticle(string article, int least = 1)
    {
        var listed = Entry.Matches(Story(article)).Select(m => m.Groups["name"].Value.Replace('’', '\'')).Where(n => !CommonCapitalised.Contains(n));
        article = PlayedBy.Replace(Brackets.Replace(article, " "), " ");
        var story = Story(article);
        return listed.Concat(story.Length >= 400 ? Find(story, least) : Find(article, least + 1)).Distinct(StringComparer.Ordinal).ToList();
    }

    // What a cast list in English calls people: titles and jobs that a film in another language says in its own words.
    private static readonly HashSet<string> EnglishRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "young", "old", "older", "little", "big", "teen", "teenage", "adult", "elderly", "first", "second", "third", "head", "chief", "mr", "mr.", "mrs", "mrs.", "ms", "ms.", "miss", "dr", "dr.", "doctor", "sir", "madam", "madame", "lady", "lord",
        "king", "queen", "prince", "princess", "baron", "baroness", "duke", "duchess", "emperor", "empress", "count", "countess", "captain", "commander", "general", "colonel", "major", "sergeant", "lieutenant", "corporal", "private", "admiral",
        "officer", "agent", "detective", "inspector", "sheriff", "deputy", "president", "minister", "senator", "mayor", "judge", "lawyer", "attorney", "professor", "teacher", "student", "principal", "father", "mother", "brother", "sister", "uncle",
        "aunt", "grandma", "grandpa", "grandmother", "grandfather", "son", "daughter", "husband", "wife", "man", "woman", "boy", "girl", "kid", "child", "baby", "guard", "soldier", "warrior", "fighter", "leader", "keeper", "maker", "patrol", "nun",
        "monk", "priest", "reverend", "bishop", "nurse", "waiter", "waitress", "bartender", "driver", "pilot", "cop", "policeman", "policewoman", "reporter", "journalist", "anchor", "servant", "maid", "slave", "beast", "master", "watermaster",
        "clerk", "boss", "worker", "villager", "citizen", "customer", "neighbor", "neighbour", "friend", "stranger", "voice", "narrator", "assistant", "secretary", "manager", "scientist", "engineer", "technician", "prisoner", "thug", "thief", "the", "of", "and",
    };

    /// <summary>The names of a cast list as the film says them: in another language than English, without the English
    /// titles and jobs around them ("Young Fremen Patrol" is "Fremen", "Princess Irulan" is "Irulan"). Left in, they
    /// would be suggested to Whisper, which then writes them.</summary>
    /// <param name="roles">The names.</param>
    /// <param name="language">The language of the audio.</param>
    /// <returns>The names to listen for.</returns>
    public static IEnumerable<string> Spoken(IEnumerable<string> roles, string language)
    {
        foreach (var role in roles)
        {
            if (language == "en")
            {
                yield return role;
                continue;
            }

            var left = string.Join(' ', role.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => !EnglishRoles.Contains(w) && !w.All(c => char.IsDigit(c) || c == '#')));
            if (left.Any(char.IsUpper))
            {
                yield return left;
            }
        }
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

        return counts.Where(kv => kv.Value >= minCount && !CommonNouns.Contains(kv.Key)).OrderByDescending(kv => kv.Value).ThenByDescending(kv => kv.Key.Length).Select(kv => kv.Key);
    }

    private static bool IsName(string w) => w.Length >= 3 && char.IsUpper(w[0]) && w.Skip(1).Any(char.IsLower) && !CommonCapitalised.Contains(w) && !w.All(ch => char.IsUpper(ch) || !char.IsLetter(ch));
}
