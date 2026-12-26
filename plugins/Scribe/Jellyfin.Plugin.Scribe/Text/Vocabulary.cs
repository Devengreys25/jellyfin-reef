using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// The words that belong in a film: those people use in dialogue (from the word list of the language) and the names
/// of this title. Tells a real sentence from the made-up words Whisper writes over a language it doesn't know
/// ("Ki rassi astilgoi zuluto"), which can hold a real little word by chance.
/// </summary>
public sealed partial class Vocabulary
{
    private readonly IReadOnlyDictionary<string, int> _known;
    private readonly HashSet<string> _names;
    private readonly Lazy<LetterPattern> _letters;

    // How many times a word must be in the list to count as ordinary, everyday, or frequent. The lists
    // are of very different sizes (Italian: 250 million words of subtitles, English: three times as many), so it is
    // a share of the whole list; the numbers in brackets are for Italian.
    private readonly double _ordinary; // (50)
    private readonly double _everyday; // (500)
    private readonly double _frequent; // (3000)

    /// <summary>Initializes a new instance of the <see cref="Vocabulary"/> class.</summary>
    /// <param name="known">The words of the language and how often subtitles use them.</param>
    /// <param name="names">Names of the title ("Bene Gesserit", "Muad'Dib").</param>
    public Vocabulary(IReadOnlyDictionary<string, int> known, IEnumerable<string>? names = null)
        : this(known, names, known.Values.Sum(n => (double)n), null)
    {
    }

    private Vocabulary(IReadOnlyDictionary<string, int> known, IEnumerable<string>? names, double total, Lazy<LetterPattern>? letters)
    {
        Total = total;
        _known = known;
        _ordinary = Math.Max(10, total * 2e-7);
        _everyday = Math.Max(10, total * 2e-6);
        _frequent = Math.Max(20, total * 1.2e-5);
        _letters = letters ?? new Lazy<LetterPattern>(() => new LetterPattern(known, _everyday, _ordinary));
        _names = new HashSet<string>((names ?? Array.Empty<string>()).SelectMany(Pieces), StringComparer.Ordinal);
    }

    private double Total { get; }

    /// <summary>The same words with more names.</summary>
    /// <param name="names">The names.</param>
    /// <returns>A new vocabulary.</returns>
    public Vocabulary With(IEnumerable<string> names) => new(_known, _names.Concat(names), Total, _letters);

    /// <summary>Whether a word is one of the names.</summary>
    /// <param name="word">The word, with or without punctuation.</param>
    /// <returns>True if so.</returns>
    public bool IsName(string word) => _names.Contains(Bare(word));

    /// <summary>How out of place a word is: 0 a word of the language or a name, 0.5 a rare one, 1 unknown.</summary>
    /// <param name="word">The word, with or without punctuation.</param>
    /// <returns>0, 0.5 or 1.</returns>
    public double Strange(string word)
    {
        // A name put right is one word with spaces inside ("Lisan al-Gaib").
        if (word.Trim().Contains(' ', StringComparison.Ordinal))
        {
            return Each([word]).Average(Strange);
        }

        var w = Bare(word);
        if (w.Length < 2 || _names.Contains(w))
        {
            return 0;
        }

        // "dell'acqua": the list has "dell'" and "acqua"; "Muad'Dib" as a whole is a name.
        var cut = w.IndexOf('\'');
        if (cut > 0 && cut < w.Length - 1)
        {
            if (_known.ContainsKey(w[..(cut + 1)]))
            {
                return Strange(w[(cut + 1)..]);
            }

            return Pieces(w).All(_names.Contains) ? 0 : 1;
        }

        // "ventidue-ventitré", "Feyd-Rautha": each half on its own.
        if (w.Contains('-'))
        {
            var parts = w.Split('-', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length == 0 ? 0 : parts.Average(Strange);
        }

        if (!_known.TryGetValue(w, out var n) || n < _ordinary)
        {
            // A verb with two pronouns at its end ("presentacela", "restituirglielo"): no list has them all.
            if (Pronouns().Match(w) is { Success: true, Index: >= 4 } two && _known.ContainsKey("glielo") && (Often(w[..two.Index]) || Often(w[..two.Index] + "e")))
            {
                return 0;
            }

            if (n == 0)
            {
                return 1;
            }
        }

        // Two or three letters match something by chance ("ki", "zim"): they must be really frequent to count.
        return n >= (w.Length <= 3 ? _frequent : _ordinary) ? 0 : 0.5;
    }

    private bool Often(string word) => _known.GetValueOrDefault(word) >= _ordinary;

    [System.Text.RegularExpressions.GeneratedRegex("(me|te|ce|ve|se|glie)(lo|la|li|le|ne)$")]
    private static partial System.Text.RegularExpressions.Regex Pronouns();

    /// <summary>Whether a sentence holds a word no dialogue of the language has, names of the film aside.</summary>
    /// <param name="words">The words.</param>
    /// <returns>True if so.</returns>
    public bool HasUnknown(IEnumerable<string> words) => Each(words).Any(w => w.Count(char.IsLetter) >= 4 && Strange(w) >= 1);

    /// <summary>Whether a sentence holds a word that means something: four letters or more, and one people use.</summary>
    /// <param name="words">The words.</param>
    /// <returns>True if so.</returns>
    public bool HasContent(IEnumerable<string> words) => Each(words).Any(w => Bare(w) is { Length: >= 4 } b && (_names.Contains(b) || Strange(b) == 0));

    private static readonly HashSet<string> LittleEnglish = new(StringComparer.Ordinal) { "the", "you", "your", "and", "of", "to", "my", "on", "it", "go", "is", "by", "up", "we", "yes", "yeah", "not", "for", "god", "baby", "what", "this", "that" };

    /// <summary>Whether a word is one of the little ones of English, in the subtitles of a language that hasn't it: there it is
    /// a hundred times rarer than in one that has ("on" in French, "is" in Dutch).</summary>
    /// <param name="word">The word, with or without punctuation.</param>
    /// <returns>True if so.</returns>
    public bool English(string word) => Bare(word) is var w && LittleEnglish.Contains(w) && !_names.Contains(w) && _known.GetValueOrDefault(w) < Total * 4e-4;

    /// <summary>Whether a single letter is a word of the language ("a", "e", "o" in Italian), and not a piece of one.</summary>
    /// <param name="word">The letter, with or without punctuation.</param>
    /// <returns>True if so.</returns>
    public bool Letter(string word) => _known.GetValueOrDefault(new string(word.Where(char.IsLetter).ToArray()).ToLowerInvariant()) >= Total * 4e-4;

    /// <summary>Whether a word is in no dialogue of the language, name of the film or not.</summary>
    /// <param name="word">The word, with or without punctuation.</param>
    /// <returns>True if so.</returns>
    public bool Unlisted(string word) => Bare(word) is { Length: >= 4 } w && _known.GetValueOrDefault(w) < _ordinary;

    /// <summary>How much of a sentence is out of place: 0 all real words or names, 1 none.</summary>
    /// <param name="words">The words.</param>
    /// <returns>0 to 1.</returns>
    public double Strangeness(IEnumerable<string> words)
    {
        var parts = Each(words).Where(w => w.Count(char.IsLetter) > 1).ToList();
        return parts.Count == 0 ? 0 : parts.Sum(Strange) / parts.Count;
    }

    /// <summary>
    /// How much of a sentence is made of words that can't belong to the language, the names of the film left aside: a
    /// name beside them ("Qasdaha Fedaykin") says nothing of the others. An unknown word that looks like one of the
    /// language ("decalitri") counts half, and at least one must look like none ("Qovedji").
    /// </summary>
    /// <param name="words">The words.</param>
    /// <returns>0 to 1.</returns>
    public double Alien(IEnumerable<string> words)
    {
        double sum = 0;
        var count = 0;
        var alien = false;
        foreach (var word in Each(words).Where(w => w.Count(char.IsLetter) > 1))
        {
            var bare = Bare(word);
            var cut = bare.LastIndexOf('\'');
            var core = cut > 0 && cut < bare.Length - 1 && !_names.Contains(bare) ? bare[(cut + 1)..] : bare;
            var parts = core.Split('-', StringSplitOptions.RemoveEmptyEntries);
            if (_names.Contains(core) || (parts.Length > 1 && parts.All(p => p.Length < 2 || _names.Contains(p))))
            {
                continue;
            }

            var strange = Strange(word);
            var none = strange >= 0.5 && parts.Any(p => p.Length >= 4 && !_known.ContainsKey(p) && !_letters.Value.Fits(p));
            alien |= none;
            sum += none ? 1 : Math.Min(strange, 0.5);
            count++;
        }

        return alien ? sum / count : 0;
    }

    /// <summary>Whether every word is one that dialogue uses all the time ("Fuoco!", "Va bene").</summary>
    /// <param name="words">The words.</param>
    /// <returns>True if so.</returns>
    public bool Everyday(IEnumerable<string> words) => Share(words, _everyday) >= 1;

    /// <summary>Whether a sentence is clearly in this language, whatever its little words look like: "Grazie a questa
    /// gente" shares "a" with half of Europe. At least seven words in ten are among the frequent ones of the language;
    /// words of another one are in its subtitles too, but a hundred times less.</summary>
    /// <param name="words">The words.</param>
    /// <returns>True if so.</returns>
    public bool Own(IEnumerable<string> words) => Share(words, _frequent) >= 0.7;

    /// <summary>Whether a sentence has none of the frequent words of the language: three words or more of a real one
    /// always hold one.</summary>
    /// <param name="words">The words.</param>
    /// <returns>True if so.</returns>
    public bool NoneOwn(IEnumerable<string> words) => Share(words, _frequent) <= 0;

    /// <summary>Whether a word no dialogue has differs from a real one only in its last letter, or in what is added to it: another
    /// ending of a word ("reverende", "sconfiggendolo"), not a slip.</summary>
    /// <param name="word">The word, with or without punctuation.</param>
    /// <returns>True if so.</returns>
    public bool Ending(string word)
    {
        var w = Bare(word);
        w = w[(w.LastIndexOf('\'') + 1)..];
        return w.Length >= 6 && (_known.GetValueOrDefault(w[..^1]) >= _ordinary || "aeiouàèéìòùsnrte".Any(c => _known.GetValueOrDefault(w[..^1] + c) >= _ordinary)
            || (w.Length >= 9 && _known.GetValueOrDefault(w[..^2]) >= _ordinary));
    }

    /// <summary>Whether a word is one dialogue uses all the time, also when it is part of a name ("Casa Atreides").</summary>
    /// <param name="word">The word, with or without punctuation.</param>
    /// <returns>True if so.</returns>
    public bool Common(string word) => _known.TryGetValue(Bare(word), out var n) && n >= _everyday;

    /// <summary>Whether a word is an ordinary one of the language, names left aside.</summary>
    /// <param name="word">The word, with or without punctuation.</param>
    /// <returns>True if so.</returns>
    public bool Ordinary(string word) => _known.TryGetValue(Bare(word), out var n) && n >= _ordinary;

    // How many of the words, out of all, are in the list at least that many times, or are names.
    private double Share(IEnumerable<string> words, double times)
    {
        var parts = Each(words).Select(Bare).Where(p => p.Length > 1).ToList();
        bool Often(string w) => _names.Contains(w) || (_known.TryGetValue(w, out var n) && n >= times);
        return parts.Count == 0 ? 0 : (double)parts.Count(p => Often(p) || (p.IndexOf('\'') is var i and > 0 && i < p.Length - 1 && Often(p[(i + 1)..]))) / parts.Count;
    }

    /// <summary>
    /// The names of a film as its own dialogue tells them: words with a capital in the middle of a sentence, unknown
    /// to the language, said at least twice among real words ("Ho visto Stilgar", "Stilgar non lo sa").
    /// </summary>
    /// <param name="sentences">The sentences.</param>
    /// <returns>The names, as written.</returns>
    public List<string> NamesIn(IEnumerable<IReadOnlyList<string>> sentences)
    {
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var sentence in sentences)
        {
            var strange = sentence.Select(Strange).ToList();
            if (sentence.Count(w => Bare(w).Length > 1) - strange.Sum() < Math.Max(3, sentence.Count * 0.6))
            {
                continue;
            }

            for (var i = 0; i < sentence.Count; i++)
            {
                var letters = sentence[i].Where(char.IsLetter).ToList();
                if (strange[i] > 0 && letters.Count >= 4 && char.IsUpper(letters[0]))
                {
                    var name = sentence[i].Trim('.', ',', '!', '?', ';', ':', '"', '«', '»', '…', '“', '”', '(', ')', '\'', '’');
                    seen[name] = seen.GetValueOrDefault(name) + 1;
                }
            }
        }

        return seen.Where(s => s.Value >= 2).Select(s => s.Key).ToList();
    }

    private static IEnumerable<string> Each(IEnumerable<string> words) => words.SelectMany(w => w.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static string Bare(string word) => new string(word.Replace('’', '\'').Where(ch => char.IsLetter(ch) || ch is '\'' or '-').ToArray()).Trim('\'', '-').ToLowerInvariant();

    private static IEnumerable<string> Pieces(string name)
    {
        var whole = Bare(name.Replace(' ', '-'));
        yield return whole;
        foreach (var p in whole.Split(['-', '\''], StringSplitOptions.RemoveEmptyEntries).Where(p => p.Length > 1))
        {
            yield return p;
        }
    }
}
