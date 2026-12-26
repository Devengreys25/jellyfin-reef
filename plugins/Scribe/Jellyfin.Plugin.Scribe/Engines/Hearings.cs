using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Engines;

/// <summary>
/// The same line heard more than once: each time Whisper may get another word wrong and the rest right. Taking one hearing
/// whole throws away what the others got right ("Figuredi, io non ho neanche il pin." and "Figurati io non ho neanche il"),
/// so they are laid side by side and compared word by word. No word is made up: each comes from one of the hearings.
/// </summary>
public static class Hearings
{
    // How alike two words must sound to be the same one heard twice, when the first is no word at all.
    private const double Alike = 0.6;

    // And when both other times agree on something else.
    private const double AlikeTwice = 0.7;

    /// <summary>Puts right, word by word, what the other times say better: a word that doesn't exist where another time there is
    /// one that does and sounds like it, and a word both other times say another way.</summary>
    /// <param name="line">The line as written.</param>
    /// <param name="one">Heard again.</param>
    /// <param name="two">Heard once more, if it was.</param>
    /// <param name="vocabulary">Words of the language and names.</param>
    /// <param name="changed">How many words changed.</param>
    /// <returns>The line; its times are those it had.</returns>
    public static List<Word> Vote(IReadOnlyList<Word> line, IReadOnlyList<Word>? one, IReadOnlyList<Word>? two, Vocabulary vocabulary, out int changed)
    {
        changed = 0;
        var a = Beside(line, one ?? []);
        var b = Beside(line, two ?? []);
        var result = line.ToList();
        for (var i = 0; i < line.Count; i++)
        {
            var had = Core(line[i].Text);
            var key = Hallucinations.Key(had);
            var x = a[i];
            var y = b[i];
            if (had.Length == 0 || (x is null && y is null))
            {
                continue;
            }

            string? KeyOf(Word? w) => w is null ? null : Hallucinations.Key(w.Text);
            if (KeyOf(x) == key && KeyOf(y) == key)
            {
                // Three times the same: that is what they say, common word or not.
                result[i] = line[i] with { P = Math.Max(line[i].P, SpellFix.UnsureBelow) };
                continue;
            }

            // Two engines wrote it, and it is a word: once more by one of them doesn't outvote both.
            var strange = had.Count(char.IsLetter) >= 4 ? vocabulary.Strange(had) : 0;
            if (line[i].Both && strange < 1)
            {
                continue;
            }

            Word? better = null;
            if (x is not null && y is not null && KeyOf(x) == KeyOf(y))
            {
                var now = vocabulary.Strange(Core(x.Text));
                better = Likeness(had, x.Text) >= AlikeTwice && had.Count(char.IsLetter) >= 4 && (now < 1 || (strange >= 1 && Likeness(had, x.Text) >= 0.8)) && now <= strange && !Tripled(x.Text) ? x : null;
            }

            if (better is null && strange >= 1 && !line[i].Both && !vocabulary.IsName(had))
            {
                better = new[] { x, y }.Where(w => w is not null && w.Text.Count(char.IsLetter) >= 3 && vocabulary.Strange(Core(w.Text)) <= 0 && Likeness(had, w.Text) >= Alike && Prefix(w.Text) == Prefix(had))
                    .OrderByDescending(w => w!.P + Likeness(had, w.Text)).FirstOrDefault();
            }

            if (better is not null && Core(better.Text) is { Length: > 0 } core && Hallucinations.Key(core) != key)
            {
                // The capital it had stays only where it starts a sentence, or if the other time has one too.
                var capital = char.IsUpper(had[0]) && (i == 0 || Ends(line[i - 1].Text));
                core = capital ? char.ToUpperInvariant(core[0]) + core[1..] : char.IsUpper(core[0]) && !char.IsUpper(had[0]) && !core.All(char.IsUpper) && !vocabulary.IsName(core) ? char.ToLowerInvariant(core[0]) + core[1..] : core;
                result[i] = line[i] with { Text = line[i].Text.Replace(had, core, StringComparison.Ordinal), P = Math.Max(line[i].P, better.P) };
                changed++;
            }
        }

        return result;
    }

    /// <summary>Whether a line heard again lost its end: it stops at an article or a conjunction, or before the last word
    /// that means something, where the one written goes on.</summary>
    /// <param name="line">The line as written.</param>
    /// <param name="again">Heard again.</param>
    /// <param name="lang">The language written.</param>
    /// <returns>True if so.</returns>
    public static bool Cut(IReadOnlyList<Word> line, IReadOnlyList<Word> again, string lang)
    {
        if (line.Count == 0 || again.Count == 0)
        {
            return false;
        }

        bool Hangs(string text) => Core(text) is var c && (Languages.IsWeakEnd(lang, c) || Languages.IsGoodStart(lang, c));
        return Hangs(again[^1].Text) && !Hangs(line[^1].Text);
    }

    // For each word of the line the one beside it in the other hearing, if there is one that sounds at all like it.
    private static Word?[] Beside(IReadOnlyList<Word> line, IReadOnlyList<Word> other)
    {
        const double Gap = 0.55;
        var n = line.Count;
        var m = other.Count;
        var beside = new Word?[n];
        if (m == 0)
        {
            return beside;
        }

        var cost = new double[n + 1, m + 1];
        for (var i = 1; i <= n; i++)
        {
            cost[i, 0] = i * Gap;
        }

        for (var j = 1; j <= m; j++)
        {
            cost[0, j] = j * Gap;
        }

        double Sub(int i, int j) => 1 - Likeness(line[i].Text, other[j].Text);
        for (var i = 1; i <= n; i++)
        {
            for (var j = 1; j <= m; j++)
            {
                cost[i, j] = Math.Min(cost[i - 1, j - 1] + Sub(i - 1, j - 1), Math.Min(cost[i - 1, j], cost[i, j - 1]) + Gap);
            }
        }

        for (int i = n, j = m; i > 0 && j > 0;)
        {
            if (Math.Abs(cost[i, j] - (cost[i - 1, j - 1] + Sub(i - 1, j - 1))) < 1e-9)
            {
                i--;
                j--;
                beside[i] = Sub(i, j) <= 0.5 ? other[j] : null;
            }
            else if (Math.Abs(cost[i, j] - (cost[i - 1, j] + Gap)) < 1e-9)
            {
                i--;
            }
            else
            {
                j--;
            }
        }

        return beside;
    }

    private static double Likeness(string a, string b)
    {
        var x = Hallucinations.Key(a);
        var y = Hallucinations.Key(b);
        return x == y ? 1 : Math.Max(GlossaryFixer.Similarity(x, y), GlossaryFixer.Similarity(GlossaryFixer.Sound(x), GlossaryFixer.Sound(y)) - 0.02);
    }

    // "t'" of "t'appidi": a word heard as one is not the same as a word after an article.
    private static string Prefix(string text) => Core(text) is var c && c.IndexOfAny(['\'', '’']) is var cut and > 0 && cut < c.Length - 1 ? c[..cut].ToLowerInvariant() : string.Empty;

    private static bool Tripled(string text) => Enumerable.Range(0, Math.Max(0, text.Length - 2)).Any(i => char.IsLetter(text[i]) && text[i] == text[i + 1] && text[i] == text[i + 2]);

    /// <summary>A word without the marks around it.</summary>
    /// <param name="text">The word.</param>
    /// <returns>Its letters.</returns>
    public static string Core(string text) => text.Trim('.', ',', '!', '?', ';', ':', '"', '«', '»', '…', '“', '”', '(', ')', ' ');

    private static bool Ends(string text) => text.TrimEnd('"', '»', '”', ')').LastOrDefault() is '.' or '!' or '?' or '…';
}
