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
        "amara org",
    ];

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
        foreach (var u in units)
        {
            var key = Key(string.Join(' ', u.Select(x => x.Text)));
            if (key.Length == 0)
            {
                continue;
            }

            if (Known.Any(k => key.Contains(k, StringComparison.Ordinal)))
            {
                continue;
            }

            repeats = key == previous ? repeats + 1 : 0;
            previous = key;
            if (repeats >= 2)
            {
                continue; // the same line a third time in a row: a loop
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
