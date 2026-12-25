using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Removes what speech engines invent on silence or music: credits of subtitle groups, "thanks for watching",
/// the same line repeated over and over.
/// </summary>
public static class Hallucinations
{
    // A line with this much silence on both sides is on its own, in seconds.
    private const double Alone = 5;

    private static readonly string[] Known =
    [
        "sottotitoli creati dalla comunita amara org", "sottotitoli a cura di", "sottotitoli e revisione a cura di", "grazie per la visione", "iscriviti al canale",
        "subtitles by the amara org community", "thanks for watching", "thank you for watching", "please subscribe", "like and subscribe",
        "sous titres realises para la communaute d amara org", "sous titres realises par la communaute d amara org", "merci d avoir regarde",
        "untertitel im auftrag des zdf", "untertitel der amara org community", "untertitelung des zdf", "vielen dank furs zuschauen",
        "subtitulos realizados por la comunidad de amara org", "gracias por ver", "suscribete",
        "legendas pela comunidade amara org", "obrigado por assistir",
        "ondertiteling door de amara org gemeenschap", "bedankt voor het kijken",
        "napisy stworzone przez spolecznosc amara org", "dziekuje za uwage",
        "amara org", "mesmerism info",
    ];

    /// <summary>What Whisper says over silence and music, though people say it too.</summary>
    public static readonly string[] SilencePhrases =
    [
        "grazie a tutti", "grazie per la visione", "grazie per l attenzione", "grazie per aver guardato", "i nostri amici", "il nostro corso",
        "thank you for watching", "thanks for watching", "thank you very much for watching", "thank you very much",
        "merci d avoir regarde", "merci a tous", "danke furs zuschauen", "vielen dank", "gracias por ver", "gracias a todos",
    ];

    // The same, in more than one form: "È un po' di più", "Siamo un po' di più", over any noise.
    private static readonly System.Text.RegularExpressions.Regex OverNoise = new(@"^(\w+ ){0,3}un po di (piu|me)$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>Whether a line is one of those Whisper says over silence, music or a language it doesn't know.</summary>
    /// <param name="key">The line's key.</param>
    /// <returns>True if so.</returns>
    public static bool IsNoise(string key) => SilencePhrases.Contains(key) || OverNoise.IsMatch(key);

    // Talk to an audience ("our viewers", "subscribe"): over music it comes from the videos Whisper learnt from.
    private static readonly string[] Audience =
    [
        "spettatori", "corso gratuito", "iscrivetevi", "iscriviti", "prossimo video", "viewers", "subscribe", "next video", "spectateurs", "abonnez vous", "prochaine video",
        "zuschauer", "abonniert", "nachsten video", "espectadores", "suscribete", "suscribanse", "proximo video", "inscreva se", "kijkers", "widzowie", "widzom",
    ];

    /// <summary>Whether a line heard where the text had a silence speaks to an audience.</summary>
    /// <param name="text">The line.</param>
    /// <returns>True if so.</returns>
    public static bool ToAudience(string text)
    {
        var key = Key(text);
        return Audience.Any(a => key.Contains(a, StringComparison.Ordinal));
    }

    private static readonly System.Text.RegularExpressions.Regex WebAddress = new(@"(www\.|https?://|\b[a-z0-9-]+\.(com|info|org|net|tv)\b)", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static readonly string[] Credits =
    [
        "amara org", "opensubtitles", "addic7ed", "subscene", "podnapisi", "subsfactory", "italiansubs", "itasa", "subspedia",
        "sync and corrections", "synced and corrected", "subtitles by", "subtitled by", "captioning by", "captioned by",
        "advertise your product or brand here", "support us and become vip member",
        "sottotitoli a cura di", "sottotitoli creati da", "traduzione e revisione", "revisione a cura di", "traduzione a cura di",
        "sous titres par", "sous titres realises", "untertitel von", "untertitel im auftrag", "subtitulos por", "subtitulado por", "legendas por",
    ];

    /// <summary>Whether a subtitle line is a credit of a subtitle group or site rather than dialogue.</summary>
    /// <param name="text">The line.</param>
    /// <returns>True for credits.</returns>
    public static bool IsCredit(string text)
    {
        // A web address is never dialogue: Whisper writes them over silence and music ("www.….info").
        if (WebAddress.IsMatch(text))
        {
            return true;
        }

        var key = Key(text);
        return key.Length > 0 && Credits.Any(k => key.Contains(k, StringComparison.Ordinal));
    }

    /// <summary>Removes invented phrases and loops.</summary>
    /// <param name="words">The words.</param>
    /// <returns>The words that are really spoken.</returns>
    public static List<Word> Remove(IReadOnlyList<Word> words)
    {
        var units = Units(WordTiming.RemoveLoops(words));
        var keep = new List<Word>();
        string? previous = null;
        var repeats = 0;
        double end = 0;
        for (var i = 0; i < units.Count; i++)
        {
            var u = units[i];
            var key = Key(string.Join(' ', u.Select(x => x.Text)));
            if (key.Length == 0)
            {
                continue;
            }

            // "Thanks everyone", not heard for sure, with nobody speaking for a while on one side and a pause on the
            // other: Whisper filling a silence.
            var before = i == 0 ? double.MaxValue : u[0].Start - units[i - 1][^1].End;
            var after = i == units.Count - 1 ? double.MaxValue : units[i + 1][0].Start - u[^1].End;
            if (IsNoise(key) && u.Average(w => w.P) < 0.9 && Math.Max(before, after) > Alone && Math.Min(before, after) > 3)
            {
                continue;
            }

            if (Known.Any(k => key.Contains(k, StringComparison.Ordinal)))
            {
                continue;
            }

            // A row of dots ("Grazie a tutti....", "Black.........") is Whisper trailing off over nothing.
            var dots = u.Max(w => Dots(w.Text));
            if (dots >= 4 && (u.Count <= 2 || SilencePhrases.Contains(key)))
            {
                continue;
            }

            if (dots >= 4)
            {
                u = u.Select(w => Dots(w.Text) >= 4 ? w with { Text = ManyDots.Replace(w.Text, "...") } : w).ToList();
            }

            // A little word or two by themselves, not sure, that neither end the sentence before nor start the next
            // one ("ma", "a te"): what is left of something else.
            if (u.Count <= 2 && u.Average(w => w.P) < 0.7 && Lower(u[0]) && !Ends(u[^1])
                && (i == 0 || (u[0].Start - units[i - 1][^1].End > 1.5 && (Ends(units[i - 1][^1]) || u[0].Start - units[i - 1][^1].End > Segmenter.LongestStray)))
                && (i == units.Count - 1 || (units[i + 1][0].Start - u[^1].End > 1.5 && (!Lower(units[i + 1][0]) || units[i + 1][0].Start - u[^1].End > Segmenter.LongestStray))))
            {
                continue;
            }

            // The same line a third time in a row is a loop; a short one heard clearly ("Go! Go! Go!") from the fourth.
            // Said again after a while, it is said again.
            repeats = key == previous && u[0].Start - end < 20 ? repeats + 1 : 0;
            previous = key;
            end = u[^1].End;
            if (repeats >= (u.Count <= 2 && u.Average(w => w.P) >= 0.8 ? 3 : 2))
            {
                continue;
            }

            // A laugh is no line, nor is a word Whisper itself doesn't believe in, what is left of a loop.
            if (Laugh.IsMatch(key) || (u.Count <= 2 && u.Average(w => w.P) < 0.15))
            {
                continue;
            }

            // A word stretched over many seconds is a sign of invented text on music or silence.
            var span = u[^1].End - u[0].Start;
            if (u.Count <= 2 && span > 8)
            {
                continue;
            }

            keep.AddRange(u);
        }

        return keep;
    }

    private static readonly System.Text.RegularExpressions.Regex Laugh = new(@"^(ha|hah|haha)( (ha|ah|hah|haha))*$|^ah( (ha|ah)){2,}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static readonly System.Text.RegularExpressions.Regex ManyDots = new(@"\.{4,}|…[.…]+", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static int Dots(string text) => ManyDots.Matches(text).Select(m => m.Length + (m.Value[0] == '…' ? 2 : 0)).DefaultIfEmpty(0).Max();

    private static bool Lower(Word w) => w.Text.FirstOrDefault(char.IsLetter) is var c && char.IsLower(c);

    private static bool Ends(Word w) => w.Text.TrimEnd('"', '»', '”') is var t && (t.EndsWith('.') || t.EndsWith('!') || t.EndsWith('?') || t.EndsWith('…'));

    private static List<List<Word>> Units(IReadOnlyList<Word> words)
    {
        var units = new List<List<Word>>();
        var cur = new List<Word>();
        foreach (var w in words)
        {
            if (cur.Count > 0 && w.Start - cur[^1].End > 1.2)
            {
                units.Add(cur);
                cur = new List<Word>();
            }

            cur.Add(w);
            var t = w.Text.TrimEnd('"', '»', '”');
            if (t.EndsWith('.') || t.EndsWith('!') || t.EndsWith('?') || t.EndsWith('…'))
            {
                units.Add(cur);
                cur = new List<Word>();
            }
        }

        if (cur.Count > 0)
        {
            units.Add(cur);
        }

        return units;
    }

    /// <summary>Lower case, no accents, letters and digits only.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The key.</returns>
    public static string Key(string text)
    {
        var sb = new StringBuilder();
        foreach (var ch in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            sb.Append(char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : ' ');
        }

        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
