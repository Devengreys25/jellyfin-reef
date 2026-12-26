using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>A subtitle put right by hand.</summary>
public sealed class LineEdit
{
    /// <summary>Gets or sets when it starts, in seconds.</summary>
    public double Start { get; set; }

    /// <summary>Gets or sets what it said, lines divided by "\n".</summary>
    public string Was { get; set; } = string.Empty;

    /// <summary>Gets or sets what it says now; empty when it was taken out.</summary>
    public string Now { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether somebody listened to it and said it is right as it is.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Sure { get; set; }
}

/// <summary>A word or name heard wrong, and how it is written.</summary>
public sealed class WordFix
{
    /// <summary>Gets or sets what Scribe writes.</summary>
    public string From { get; set; } = string.Empty;

    /// <summary>Gets or sets what is right.</summary>
    public string To { get; set; } = string.Empty;
}

/// <summary>Corrections made by hand, and how they are put back when the subtitles are made again.</summary>
public static partial class LineEdits
{
    private const int MostCharacters = 250;
    private const int MostLines = 3;

    /// <summary>What a subtitle says, its lines divided by "\n".</summary>
    /// <param name="cue">The subtitle.</param>
    /// <returns>The text.</returns>
    public static string Said(Cue cue) => string.Join('\n', cue.Lines);

    /// <summary>What somebody typed, as lines of a subtitle: nothing that would break the file, cut by the rules unless they are already in more lines.</summary>
    /// <param name="text">The text.</param>
    /// <param name="rules">The rules.</param>
    /// <param name="lang">Its language.</param>
    /// <returns>The lines; none when the text is empty.</returns>
    public static List<string> Lines(string? text, SubtitleRules rules, string lang)
    {
        var clean = new string((text ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Select(ch => ch == '\r' ? '\n' : ch is not '\n' && char.IsControl(ch) ? ' ' : ch).ToArray()).Replace("-->", "\u2192", StringComparison.Ordinal);
        if (clean.Length > MostCharacters)
        {
            clean = clean[..MostCharacters];
        }

        var lines = clean.Split('\n').Select(l => Spaces().Replace(l, " ").Trim()).Where(l => l.Length > 0).ToList();
        if (lines.Count > MostLines)
        {
            lines = [.. lines.Take(MostLines - 1), string.Join(' ', lines.Skip(MostLines - 1))];
        }

        return lines.Count == 1 ? LineBreaker.Break(lines[0], rules.MaxCharsPerLine, rules.MaxLines, lang) ?? LineBreaker.ForceTwo(lines[0], rules.MaxCharsPerLine) : lines;
    }

    /// <summary>Adds a correction to those kept; one made on a line already corrected goes together with the first.</summary>
    /// <param name="kept">The corrections kept.</param>
    /// <param name="edit">The new one.</param>
    public static void Keep(List<LineEdit> kept, LineEdit edit)
    {
        if (kept.Find(k => Math.Abs(k.Start - edit.Start) < 0.05 && k.Now == edit.Was && k.Now.Length > 0) is { } before)
        {
            before.Now = edit.Now;
            if (before.Was == before.Now && !edit.Sure && !before.Sure)
            {
                kept.Remove(before);
            }

            return;
        }

        if (edit.Was != edit.Now || (edit.Sure && !kept.Exists(k => Math.Abs(k.Start - edit.Start) < 0.05 && k.Now == edit.Now)))
        {
            kept.Add(edit);
        }
    }

    /// <summary>
    /// Puts the corrections back in subtitles made again. A line is the same when it is at that moment and says nearly
    /// what was corrected; if this time it was heard right, or it is quite another line, it is left as it is.
    /// </summary>
    /// <param name="cues">The new subtitles.</param>
    /// <param name="edits">The corrections.</param>
    /// <param name="done">How many were put back.</param>
    /// <returns>The subtitles.</returns>
    public static List<Cue> Apply(IReadOnlyList<Cue> cues, IReadOnlyCollection<LineEdit> edits, out int done)
    {
        done = 0;
        var result = cues.ToList();
        var used = new HashSet<Cue>(ReferenceEqualityComparer.Instance);
        foreach (var e in edits)
        {
            var was = Plain(e.Was);
            var now = Plain(e.Now);
            var reach = was.Count(ch => ch == ' ') >= 2 ? 2 : 0.7;
            var at = result.Where(c => !used.Contains(c) && Math.Abs(c.Start - e.Start) <= reach)
                .Select(c => (Cue: c, Like: Like(Plain(Said(c)), was), Right: now.Length > 0 && Like(Plain(Said(c)), now) > Like(Plain(Said(c)), was)))
                .Where(x => x.Like >= 0.8 && !x.Right)
                .OrderByDescending(x => x.Like).ThenBy(x => Math.Abs(x.Cue.Start - e.Start)).Select(x => x.Cue).FirstOrDefault();
            if (at is null)
            {
                continue;
            }

            // Somebody has listened to this line already: nothing more to ask of it.
            var i = result.IndexOf(at);
            if (Said(at) == e.Now)
            {
                result[i] = new Cue { Start = at.Start, End = at.End, Lines = at.Lines, Moments = at.Moments };
                used.Add(result[i]);
                continue;
            }

            done++;
            if (e.Now.Length == 0)
            {
                result.RemoveAt(i);
                continue;
            }

            List<string> said = [.. e.Now.Split('\n')];
            result[i] = new Cue { Start = at.Start, End = at.End, Lines = said, Moments = Moments.Carry(at.Lines, at.Moments, said) };
            used.Add(result[i]);
        }

        return result;
    }

    /// <summary>Writes a word or name right wherever it is, whole words only and with the capitals as given.</summary>
    /// <param name="cues">The subtitles.</param>
    /// <param name="fixes">The words.</param>
    /// <param name="rules">The rules, for lines that become too long.</param>
    /// <param name="lang">The language.</param>
    /// <param name="done">How many were put right.</param>
    /// <returns>The subtitles.</returns>
    public static List<Cue> Fix(IReadOnlyList<Cue> cues, IReadOnlyCollection<WordFix> fixes, SubtitleRules rules, string lang, out int done)
    {
        var count = 0;
        var all = fixes.Where(f => Sound(f)).Select(f => (Find: Finder(f.From), f.To)).ToList();
        var result = all.Count == 0 ? cues.ToList() : cues.Select(c =>
        {
            var said = Said(c);
            var text = said;
            foreach (var (find, to) in all)
            {
                text = find.Replace(text, _ =>
                {
                    count++;
                    return to;
                });
            }

            if (text == said)
            {
                return c;
            }

            // Two people talking keep their lines; other lines are cut again only when one has become too long.
            var lines = text.Split('\n').ToList();
            var talk = lines.Count > 1 && lines.All(l => l.StartsWith('-') || l.StartsWith('\u2013'));
            lines = talk || lines.All(l => l.Length <= rules.MaxCharsPerLine) ? lines : Lines(string.Join(' ', lines), rules, lang);
            return new Cue { Start = c.Start, End = c.End, Lines = lines, Moments = Moments.Carry(c.Lines, c.Moments, lines), Asks = Doubts.Carry(c.Asks, lines) };
        }).ToList();
        done = count;
        return result;
    }

    /// <summary>How many times a word or name is in the subtitles, written exactly so.</summary>
    /// <param name="cues">The subtitles.</param>
    /// <param name="word">The word.</param>
    /// <returns>How many.</returns>
    public static int Count(IEnumerable<Cue> cues, string word) => word.Trim().Length == 0 ? 0 : cues.Sum(c => Finder(word).Count(Said(c)));

    /// <summary>Whether a word to put right everywhere makes sense: short, not empty, and not the same.</summary>
    /// <param name="fix">The word.</param>
    /// <returns>True when it does.</returns>
    public static bool Sound(WordFix? fix) => fix is not null && fix.From.Trim().Length is >= 2 and <= 60 && fix.To.Trim().Length is >= 1 and <= 60 && fix.From.Trim() != fix.To.Trim()
        && !fix.To.Contains('\n', StringComparison.Ordinal) && !fix.To.Contains("-->", StringComparison.Ordinal) && fix.From.Any(char.IsLetter);

    private static Regex Finder(string word) => new(@"(?<![\p{L}\p{N}])" + string.Join(@"\s+", word.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(Regex.Escape)) + @"(?![\p{L}\p{N}])", RegexOptions.CultureInvariant);

    private static double Like(string a, string b) => a == b ? 1 : GlossaryFixer.Similarity(a, b);

    // Letters and digits only: a comma more or a capital less is still the same line.
    private static string Plain(string text)
    {
        var sb = new StringBuilder();
        foreach (var ch in text)
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(char.ToLowerInvariant(ch));
            }
            else if (sb.Length > 0 && sb[^1] != ' ')
            {
                sb.Append(' ');
            }
        }

        return sb.ToString().Trim();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
