using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Subtitles in any language that came with the film say when somebody speaks. Only their times are used, never their
/// text: where they have a line and nothing was written, that moment is heard again first.
/// </summary>
public static class SubtitleGuide
{
    // A track of signs or of the parts in another language has a handful of lines.
    private const int Fewest = 20;
    private const int FewestWords = 30;

    // How far from a line a word may be: a dubbed film doesn't speak in the very same moment.
    private const double Near = 1;

    // The share of the words that must fall where there is a line; and how much better than with the lines moved.
    private const double FitFrom = 0.75;
    private const double BetterBy = 0.08;
    private const double Longest = 24;

    // "[music]", "(a door closes)", "♪ ... ♪": nobody speaks there.
    private static readonly Regex OnlySound = new(@"^\s*(?:[-–]?\s*(?:\[[^\]]*\]|\([^)]*\)|\*[^*]*\*|[♪♫#]+[^♪♫#]*[♪♫#]*)\s*)+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex Tags = new(@"<[^>]*>|\{[^}]*\}", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>The times of text subtitles.</summary>
    /// <param name="cues">The subtitles.</param>
    /// <returns>When there is a line.</returns>
    public static List<Stretch> FromCues(IEnumerable<Cue> cues) => Tidy(cues
        .Where(c => Tags.Replace(c.Text, string.Empty) is var text && text.Any(char.IsLetterOrDigit) && !OnlySound.IsMatch(text))
        .Select(c => new Stretch(c.Start, c.End)));

    /// <summary>The times of picture subtitles (Blu-ray), from a .sup file: when a picture comes and when it goes.</summary>
    /// <param name="sup">The file.</param>
    /// <returns>When there is a line.</returns>
    public static List<Stretch> FromSup(ReadOnlySpan<byte> sup)
    {
        var lines = new List<Stretch>();
        double? shown = null;
        var at = 0;

        // Each part: "PG", when to show it (90 kHz), when to read it, its kind, its length. Kind 0x16 says what is on
        // screen from that moment: its 11th byte is how many pictures, none when the screen is cleared.
        while (at + 13 <= sup.Length && sup[at] == 'P' && sup[at + 1] == 'G')
        {
            var time = (((uint)sup[at + 2] << 24) | ((uint)sup[at + 3] << 16) | ((uint)sup[at + 4] << 8) | sup[at + 5]) / 90000.0;
            var length = (sup[at + 11] << 8) | sup[at + 12];
            if (sup[at + 10] == 0x16 && length >= 11 && at + 13 + 11 <= sup.Length)
            {
                if (shown is { } start && time > start)
                {
                    lines.Add(new Stretch(start, time));
                }

                shown = sup[at + 13 + 10] > 0 ? time : null;
            }

            at += 13 + length;
        }

        if (shown is { } last)
        {
            lines.Add(new Stretch(last, last + 3));
        }

        return Tidy(lines);
    }

    /// <summary>Whether the lines are those of this film, in time with it: most of what was heard falls on them.</summary>
    /// <param name="lines">When there is a line.</param>
    /// <param name="words">What was heard.</param>
    /// <param name="share">The share of the words that fall on a line.</param>
    /// <returns>True when they can be trusted.</returns>
    public static bool Fits(IReadOnlyList<Stretch> lines, IReadOnlyList<Word> words, out double share)
    {
        var sure = words.Where(w => w.P >= 0.5).Select(w => (w.Start + w.End) / 2).ToList();
        share = 0;
        if (lines.Count < Fewest || sure.Count < FewestWords)
        {
            return false;
        }

        // Moved by half a minute or so the same lines fall on the words only by chance.
        double On(double moved) => sure.Count(m => Covers(lines, m - moved)) / (double)sure.Count;
        share = On(0);
        return share >= FitFrom && share >= new[] { -61.0, -47, -29, -13, 13, 29, 47, 61 }.Average(On) + BetterBy;
    }

    /// <summary>The lines where nothing was written.</summary>
    /// <param name="lines">When there is a line.</param>
    /// <param name="words">What was heard.</param>
    /// <returns>Stretches to hear again, lines close to each other together.</returns>
    public static List<Stretch> Missing(IReadOnlyList<Stretch> lines, IReadOnlyList<Word> words)
    {
        var sorted = words.OrderBy(w => w.Start).ToList();
        var missing = new List<Stretch>();
        foreach (var line in lines)
        {
            // The words may come a little early or late: a line with one of them near isn't missing.
            if (sorted.Any(w => w.End > line.Start - 0.4 && w.Start < line.End + 0.4))
            {
                continue;
            }

            var from = Math.Max(line.Start - 0.5, sorted.LastOrDefault(w => w.End <= line.Start)?.End + 0.1 ?? 0);
            var to = Math.Min(line.End + 0.5, sorted.FirstOrDefault(w => w.Start >= line.End)?.Start - 0.1 ?? double.MaxValue);
            if (missing.Count > 0 && from - missing[^1].End <= 1.5 && to - missing[^1].Start <= Longest && !sorted.Any(w => w.Start < from && w.End > missing[^1].End))
            {
                missing[^1] = new Stretch(missing[^1].Start, to);
            }
            else
            {
                missing.Add(new Stretch(from, to));
            }
        }

        return missing;
    }

    private static bool Covers(IReadOnlyList<Stretch> lines, double time)
    {
        // The last line that starts before the time.
        int low = 0, high = lines.Count - 1, found = -1;
        while (low <= high)
        {
            var mid = (low + high) / 2;
            if (lines[mid].Start - Near <= time)
            {
                found = mid;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return found >= 0 && time <= lines[found].End + Near;
    }

    // In time order, none over another, none absurdly long.
    private static List<Stretch> Tidy(IEnumerable<Stretch> lines)
    {
        var result = new List<Stretch>();
        foreach (var l in lines.Where(l => l.End - l.Start >= 0.3).OrderBy(l => l.Start))
        {
            var line = new Stretch(l.Start, Math.Min(l.End, l.Start + 10));
            if (result.Count > 0 && line.Start < result[^1].End)
            {
                line = new Stretch(result[^1].End, Math.Max(result[^1].End, line.End));
                if (line.End - line.Start < 0.3)
                {
                    continue;
                }
            }

            result.Add(line);
        }

        return result;
    }
}
