using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Which language a line of text is written in, from its alphabet and its commonest little words. Rough on purpose:
/// it only has to tell that a stretch of an English film came out in French, not to read the French.
/// </summary>
public static class TextLanguage
{
    private static readonly Dictionary<string, HashSet<string>> Common = new()
    {
        ["en"] = Set("the and you to of is it that what i a in we this not for have are your my me do can be with was he she they don't i'm it's"),
        ["it"] = Set("il che non di la è e un una per sono ho mi ti ma cosa lo gli le si del della questo come io tu hai sei anche ci perché"),
        ["fr"] = Set("le la les et est je tu il que pas ne de des un une vous nous ce c'est pour sur qui mes votre dans au du j'ai qu'il elle"),
        ["de"] = Set("der die das und ist ich du nicht ein eine zu es wir sie mit auf den dem was ja nein aber mein dein haben sind wie"),
        ["es"] = Set("el la los las y que de es no un una por para con se lo yo tú qué pero está eres soy mi su muy cómo"),
        ["pt"] = Set("o os as e que de é não um uma para com se eu você meu mas está isso do da em vamos sim"),
        ["nl"] = Set("de het een en is ik je niet dat van wat we zijn hij ze met maar op voor er dit heb jij"),
        ["sv"] = Set("och är jag du det att en ett inte som på med vi han hon vad har för den var"),
        ["da"] = Set("og er jeg du det at en et ikke som på med vi han hun hvad har for den var"),
        ["no"] = Set("og er jeg du det at en et ikke som på med vi han hun hva har for den var"),
        ["pl"] = Set("i w nie to jest się na że z co jak ja ty do tak ale mnie mi czy jestem"),
        ["ro"] = Set("și este nu în de la o un că eu tu ce pe cu mai sunt ești"),
        ["cs"] = Set("a je to se na že v ne co jsem ty já jak ale tak mi by"),
        ["hu"] = Set("a az és hogy nem egy van ez is mi de meg csak már én te"),
        ["fi"] = Set("ja on ei se että mitä minä sinä hän me oli kun mutta tämä olen"),
        ["tr"] = Set("ve bir bu ne de da için ben sen değil mi var yok çok ama"),
    };

    /// <summary>Gets whether the language has a list of common words (so its text can be recognised).</summary>
    /// <param name="code">ISO 639-1 code.</param>
    /// <returns>True if known.</returns>
    public static bool Knows(string code) => Common.ContainsKey(code);

    /// <summary>The language a text is written in.</summary>
    /// <param name="text">The text (a sentence or more).</param>
    /// <param name="expected">The language it should be in: it wins any tie.</param>
    /// <returns>The code, or empty when the text is too short or unclear.</returns>
    public static string Detect(string text, string expected)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        // Another alphabet says it at once.
        var script = Script(text);
        if (script.Length > 0)
        {
            return script;
        }

        var words = text.ToLowerInvariant()
            .Split([' ', ',', '.', '!', '?', ';', ':', '"', '«', '»', '(', ')', '…', '¿', '¡', '“', '”', '-'], StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.Trim('\'', '’'))
            .Where(w => w.Length > 0)
            .ToList();
        if (words.Count < 3)
        {
            return string.Empty;
        }

        var scores = Common.ToDictionary(k => k.Key, k => words.Count(w => k.Value.Contains(w) || (w.Contains('\'') && k.Value.Contains(w[..(w.IndexOf('\'') + 1)]))));
        var best = scores.OrderByDescending(x => x.Value).ThenBy(x => x.Key == expected ? 0 : 1).First();
        if (best.Value < 2 || best.Value < words.Count * 0.2)
        {
            return string.Empty;
        }

        // The expected language keeps the line unless another is clearly ahead.
        if (best.Key != expected && scores.TryGetValue(expected, out var mine) && mine * 3 >= best.Value * 2)
        {
            return expected;
        }

        return best.Key;
    }

    private static string Script(string text)
    {
        int letters = 0, cyr = 0, greek = 0, arabic = 0, hebrew = 0, han = 0, kana = 0, hangul = 0, deva = 0, thai = 0;
        foreach (var ch in text)
        {
            if (!char.IsLetter(ch))
            {
                continue;
            }

            letters++;
            var c = (int)ch;
            if (c is >= 0x0400 and <= 0x04FF)
            {
                cyr++;
            }
            else if (c is >= 0x0370 and <= 0x03FF)
            {
                greek++;
            }
            else if (c is >= 0x0600 and <= 0x06FF)
            {
                arabic++;
            }
            else if (c is >= 0x0590 and <= 0x05FF)
            {
                hebrew++;
            }
            else if (c is >= 0x3040 and <= 0x30FF)
            {
                kana++;
            }
            else if (c is >= 0x4E00 and <= 0x9FFF)
            {
                han++;
            }
            else if (c is >= 0xAC00 and <= 0xD7AF)
            {
                hangul++;
            }
            else if (c is >= 0x0900 and <= 0x097F)
            {
                deva++;
            }
            else if (c is >= 0x0E00 and <= 0x0E7F)
            {
                thai++;
            }
        }

        if (letters == 0)
        {
            return string.Empty;
        }

        bool Most(int n) => n * 2 > letters;
        if (Most(kana) || (Most(kana + han) && kana > 0))
        {
            return "ja";
        }

        return Most(cyr) ? (text.IndexOfAny(['і', 'ї', 'є', 'ґ']) >= 0 ? "uk" : text.IndexOf('ъ', StringComparison.Ordinal) >= 0 && text.IndexOf('ы', StringComparison.Ordinal) < 0 ? "bg" : "ru")
            : Most(greek) ? "el"
            : Most(arabic) ? "ar"
            : Most(hebrew) ? "he"
            : Most(han) ? "zh"
            : Most(hangul) ? "ko"
            : Most(deva) ? "hi"
            : Most(thai) ? "th"
            : string.Empty;
    }

    private static HashSet<string> Set(string words) => new(words.Split(' ', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
}

/// <summary>The words shown where a stretch is in another language: "[in French]", "[in un'altra lingua]".</summary>
public static class ForeignLabels
{
    private static readonly Dictionary<string, (string En, string It)> Others = new()
    {
        ["ar"] = ("Arabic", "arabo"), ["zh"] = ("Chinese", "cinese"), ["ja"] = ("Japanese", "giapponese"), ["ko"] = ("Korean", "coreano"),
        ["hi"] = ("Hindi", "hindi"), ["fa"] = ("Persian", "persiano"), ["he"] = ("Hebrew", "ebraico"), ["th"] = ("Thai", "thailandese"),
        ["vi"] = ("Vietnamese", "vietnamita"), ["id"] = ("Indonesian", "indonesiano"), ["la"] = ("Latin", "latino"), ["sw"] = ("Swahili", "swahili"),
        ["ur"] = ("Urdu", "urdu"), ["bn"] = ("Bengali", "bengalese"), ["ta"] = ("Tamil", "tamil"), ["ms"] = ("Malay", "malese"),
        ["tl"] = ("Tagalog", "tagalog"), ["yi"] = ("Yiddish", "yiddish"), ["af"] = ("Afrikaans", "afrikaans"), ["hy"] = ("Armenian", "armeno"),
        ["ka"] = ("Georgian", "georgiano"), ["pa"] = ("Punjabi", "punjabi"), ["ne"] = ("Nepali", "nepalese"), ["mn"] = ("Mongolian", "mongolo"),
    };

    private static readonly Dictionary<string, string> Unknown = new()
    {
        ["en"] = "[in another language]",
        ["it"] = "[in un'altra lingua]",
        ["fr"] = "[dans une autre langue]",
        ["de"] = "[in einer anderen Sprache]",
        ["es"] = "[en otro idioma]",
        ["pt"] = "[noutra língua]",
        ["nl"] = "[in een andere taal]",
    };

    /// <summary>The label for a stretch in another language.</summary>
    /// <param name="subtitleLanguage">The language of the subtitles it goes in.</param>
    /// <param name="spoken">The language spoken in the stretch, or empty when unknown.</param>
    /// <returns>The label, in brackets.</returns>
    public static string Text(string subtitleLanguage, string spoken)
    {
        var name = Name(spoken);
        if (name is not null && subtitleLanguage is "it" or "en")
        {
            return subtitleLanguage == "it" ? "[in " + name.Value.It + "]" : "[in " + name.Value.En + "]";
        }

        // Other subtitle languages: the generic words (a translator turns an English label into the rest).
        return Unknown.TryGetValue(subtitleLanguage, out var u) ? u : name is not null ? "[in " + name.Value.En + "]" : Unknown["en"];
    }

    private static (string En, string It)? Name(string code)
    {
        if (string.IsNullOrEmpty(code))
        {
            return null;
        }

        if (Languages.Find(code) is { } l)
        {
            return (l.NameEn, l.NameIt.ToLower(CultureInfo.GetCultureInfo("it")));
        }

        return Others.TryGetValue(code, out var o) ? o : null;
    }

    /// <summary>
    /// Puts the labels among the subtitles: each one for a few seconds at the start of its stretch, never over
    /// another subtitle, in time order.
    /// </summary>
    /// <param name="cues">The subtitles.</param>
    /// <param name="stretches">Start, end and label of each stretch.</param>
    /// <param name="rules">The rules (gap and shortest time).</param>
    /// <returns>The subtitles with the labels.</returns>
    public static List<Cue> Insert(List<Cue> cues, IEnumerable<(double Start, double End, string Label)> stretches, SubtitleRules rules)
    {
        var all = cues.Select(c => new Cue { Start = c.Start, End = c.End, Lines = c.Lines.ToList() }).ToList();
        foreach (var (start, end, label) in stretches.OrderBy(s => s.Start))
        {
            var tag = new Cue { Start = start, End = Math.Max(start + rules.MinDuration + 0.7, Math.Min(end, start + 3.5)), Lines = [label] };
            var next = all.Where(c => c.Start >= start).OrderBy(c => c.Start).FirstOrDefault();
            if (next is not null && tag.End > next.Start - rules.MinGap)
            {
                tag.End = next.Start - rules.MinGap;
            }

            var before = all.Where(c => c.Start < start).OrderByDescending(c => c.Start).FirstOrDefault();
            if (before is not null && before.End > tag.Start - rules.MinGap)
            {
                before.End = Math.Max(before.Start + rules.MinDuration, tag.Start - rules.MinGap);
                tag.Start = Math.Max(tag.Start, before.End + rules.MinGap);
            }

            if (tag.End - tag.Start >= rules.MinDuration)
            {
                all.Add(tag);
            }
        }

        return all.OrderBy(c => c.Start).ToList();
    }
}
