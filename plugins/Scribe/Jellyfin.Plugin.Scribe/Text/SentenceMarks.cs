using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Puts back the full stop Whisper sometimes leaves out between two sentences ("il deserto Quindi eccoti una tenda",
/// "la nostra famiglia E questo ti scuoterà"): the capital tells where the second one starts. Only before little words
/// that have no other reason for a capital, so names and titles never break a sentence.
/// </summary>
public static class SentenceMarks
{
    // Words that often start a sentence and are written with a small letter anywhere else. Not the polite ones ("Lei",
    // "Sie", "Usted"), nor English "I".
    private static readonly Dictionary<string, HashSet<string>> Openers = new()
    {
        ["it"] = Set("e ed ma però perché quindi allora poi se non ho ha hai è c'è c'era sono sei siamo siete come cosa cos'è chi dove quando che il lo la gli le un una uno questo questa questi queste quello quella nessuno tutti tutto io tu noi mi ti ci si no sì in per con da di a al nel ora adesso ecco eccoti forse beh"),
        ["en"] = Set("and but so then if not he she it we they you a an the this that these those what who where when why how no yes my your his her our there it's that's don't in on at for with now maybe well"),
        ["fr"] = Set("et mais donc alors puis si ne non il elle on nous vous ils elles tu je le la les un une ce cette ces c'est qui que quoi où quand comment pourquoi oui dans pour avec à maintenant peut-être eh"),
        ["de"] = Set("und aber also dann wenn nicht ich er es wir du der die das ein eine dieser diese dieses was wer wo wann warum wie nein ja mein meine in auf für mit jetzt vielleicht"),
        ["es"] = Set("y e pero entonces luego si no él ella nosotros ellos tú yo el la los las un una este esta esto estos ese esa qué quién dónde cuándo cómo sí mi tu en para con a ahora quizás es"),
        ["pt"] = Set("e mas então depois se não ele ela nós eles tu eu o a os as um uma este esta isto esse essa que quem onde quando como sim meu minha em para com agora talvez é"),
        ["nl"] = Set("en maar dus dan als niet hij zij ze het we wij ik jij je de een dit dat deze die wat wie waar wanneer waarom hoe nee ja mijn in op voor met nu misschien"),
    };

    /// <summary>The words, with the full stops put back.</summary>
    /// <param name="words">The words, in time order.</param>
    /// <param name="lang">Language code.</param>
    /// <param name="vocabulary">Optional words of the language and names of the film.</param>
    /// <returns>New words; the ones given are not changed.</returns>
    public static List<Word> Fix(IReadOnlyList<Word> words, string lang, Vocabulary? vocabulary = null)
    {
        var list = words.ToList();
        if (!Openers.TryGetValue(lang, out var openers))
        {
            return list;
        }

        for (var i = 1; i < list.Count; i++)
        {
            var before = list[i - 1].Text;
            var word = list[i].Text.TrimEnd(',');
            if (before.Length == 0 || !char.IsLetterOrDigit(before[^1]) || word.Length == 0 || !char.IsUpper(word[0]) || word.Skip(1).Any(char.IsUpper) || !openers.Contains(word.Replace('’', '\'')))
            {
                continue;
            }

            // Not inside a title or a name ("Il Signore Degli Anelli", "la Compagnia Del Mare"): a word with a capital
            // after it, or before an article or a preposition, unless the one before is no word at all.
            var small = !Languages.IsWeakEnd(lang, word) || !char.IsUpper(before.FirstOrDefault(char.IsLetter)) || (vocabulary is not null && !vocabulary.IsName(before) && vocabulary.Strange(before) >= 0.5);
            if (small && !(i + 1 < list.Count && char.IsUpper(list[i + 1].Text.FirstOrDefault(char.IsLetter)) && vocabulary?.IsName(list[i + 1].Text) != true))
            {
                list[i - 1] = list[i - 1] with { Text = before + "." };
            }
        }

        return list;
    }

    /// <summary>Whether a word ends its sentence.</summary>
    /// <param name="text">The word, with its punctuation.</param>
    /// <returns>True after a full stop, a question mark and the like.</returns>
    public static bool Ends(string text)
    {
        var t = text.TrimEnd('"', '»', '”', ')', '\'');
        return t.Length > 0 && t[^1] is '.' or '!' or '?' or '…' or '。';
    }

    /// <summary>
    /// The mark at the end of a line heard again: a line that takes the place of another ends as it did, and one before
    /// a new sentence ends, or the two would be read as one ("vecchio stampo Geniale").
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="was">The last word it takes the place of, if any.</param>
    /// <param name="next">The word that comes after it in the film, if any.</param>
    /// <returns>The line.</returns>
    public static List<Word> Close(List<Word> line, Word? was, Word? next)
    {
        if (line.Count == 0 || Ends(line[^1].Text))
        {
            return line;
        }

        var mark = was is not null && Ends(was.Text) ? was.Text.TrimEnd('"', '»', '”', ')', '\'')[^1].ToString()
            : next is null || char.IsUpper(next.Text.FirstOrDefault(char.IsLetter)) || next.Start - line[^1].End > 3 ? "." : string.Empty;
        return mark.Length == 0 ? line : [.. line.SkipLast(1), line[^1] with { Text = line[^1].Text.TrimEnd(',', ';', ':', '-') + mark }];
    }

    private static HashSet<string> Set(string words) => new(words.Split(' ', StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
}
