using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>Puts the text of a subtitle on one or two lines, breaking where a reader expects it.</summary>
public static partial class LineBreaker
{
    private static readonly char[] Punct = ['.', ',', ';', ':', '!', '?', '…'];

    /// <summary>Breaks a text into lines of at most <paramref name="max"/> characters.</summary>
    /// <param name="text">The text.</param>
    /// <param name="max">Most characters on a line.</param>
    /// <param name="lines">Most lines.</param>
    /// <param name="lang">Language code, for the words lines shouldn't end with.</param>
    /// <returns>The lines, or null if it doesn't fit.</returns>
    public static List<string>? Break(string text, int max, int lines, string lang) => BreakScored(text, max, lines, lang).Lines;

    /// <summary>Like <see cref="Break"/>, with how good the break is (lower is better).</summary>
    /// <param name="text">The text.</param>
    /// <param name="max">Most characters on a line.</param>
    /// <param name="lines">Most lines.</param>
    /// <param name="lang">Language code.</param>
    /// <returns>The lines (null if it doesn't fit) and the penalty.</returns>
    public static (List<string>? Lines, double Score) BreakScored(string text, int max, int lines, string lang)
    {
        text = Normalize(text);
        if (text.Length <= max)
        {
            return ([text], 0);
        }

        if (lines < 2)
        {
            return (null, double.MaxValue);
        }

        var words = text.Split(' ');
        List<string>? best = null;
        var bestScore = double.MaxValue;
        for (var i = 1; i < words.Length; i++)
        {
            var top = string.Join(' ', words, 0, i);
            var bottom = string.Join(' ', words, i, words.Length - i);
            if (top.Length > max || bottom.Length > max)
            {
                continue;
            }

            // Balanced lines, a little longer at the bottom; break after punctuation or before a conjunction;
            // never leave an article or a preposition at the end of the top line.
            var score = Math.Abs(bottom.Length - top.Length) + (top.Length > bottom.Length ? 4 : 0);
            if (top.IndexOfAny(Punct, top.Length - 1) >= 0)
            {
                score -= 25;
            }

            if (Languages.IsGoodStart(lang, words[i]))
            {
                score -= 10;
            }

            if (Languages.IsWeakEnd(lang, words[i - 1]) || Languages.IsGoodStart(lang, words[i - 1]))
            {
                score += 40;
            }
            else if (Languages.Helps(lang, words[i - 1]))
            {
                // "Rabban Harkonnen | ha massacrato", not "ha | massacrato".
                score += 12;
            }

            // Don't split a name ("Grande | Inverno", "Jon | Snow").
            if (IsCapital(words[i]) && IsCapital(words[i - 1]) && !EndsSentence(words[i - 1]))
            {
                score += 35;
            }

            if (score < bestScore)
            {
                bestScore = score;
                best = [top, bottom];
            }
        }

        return (best, bestScore);
    }

    /// <summary>Gets a value indicating whether a word starts with a capital letter.</summary>
    /// <param name="w">The word.</param>
    /// <returns>True for capitalised words.</returns>
    public static bool IsCapital(string w)
    {
        var t = w.TrimStart('"', '«', '“', '(', '¿', '¡');
        return t.Length > 0 && char.IsUpper(t[0]);
    }

    /// <summary>Gets a value indicating whether a word ends a sentence.</summary>
    /// <param name="w">The word.</param>
    /// <returns>True after . ! ?.</returns>
    public static bool EndsSentence(string w) => w.TrimEnd('"', '»', '”', ')').EndsWith('.') || w.EndsWith('!') || w.EndsWith('?');

    /// <summary>Gets a value indicating whether a text fits in one subtitle.</summary>
    /// <param name="text">The text.</param>
    /// <param name="rules">The rules.</param>
    /// <param name="lang">Language code.</param>
    /// <returns>True if it fits.</returns>
    public static bool Fits(string text, SubtitleRules rules, string lang) => Break(text, rules.MaxCharsPerLine, rules.MaxLines, lang) is not null;

    [System.Text.RegularExpressions.GeneratedRegex(@"\.{3} ?\.{3,}")]
    private static partial System.Text.RegularExpressions.Regex TwiceTrailing();

    /// <summary>Single spaces, no space before punctuation.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The clean text.</returns>
    public static string Normalize(string text)
    {
        var parts = text.Split([' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries);
        var s = string.Join(' ', parts);
        foreach (var p in new[] { " ,", " .", " ;", " :", " !", " ?", " …" })
        {
            // French puts a space before ; : ! ? and that is kept by the speech engine; elsewhere it is a mistake.
            if (p is " ;" or " :" or " !" or " ?")
            {
                continue;
            }

            s = s.Replace(p, p.Trim(), StringComparison.Ordinal);
        }

        // A sentence trailing off and the next one starting with dots ("passo... ...o vecchio"): one set is enough.
        if (s.Contains("....", StringComparison.Ordinal) || s.Contains("... ...", StringComparison.Ordinal))
        {
            s = TwiceTrailing().Replace(s, "... ");
        }

        return s.Trim();
    }

    /// <summary>Hard split when no nice break exists (very long words).</summary>
    /// <param name="text">The text.</param>
    /// <param name="max">Most characters on a line.</param>
    /// <returns>Two lines.</returns>
    public static List<string> ForceTwo(string text, int max)
    {
        var words = Normalize(text).Split(' ');
        var top = new List<string>();
        var len = 0;
        foreach (var w in words)
        {
            if (len + w.Length + (top.Count > 0 ? 1 : 0) > max && top.Count > 0)
            {
                break;
            }

            top.Add(w);
            len += w.Length + (top.Count > 1 ? 1 : 0);
        }

        var bottom = words.Skip(top.Count).ToList();
        return bottom.Count == 0 ? [string.Join(' ', top)] : [string.Join(' ', top), string.Join(' ', bottom)];
    }
}
