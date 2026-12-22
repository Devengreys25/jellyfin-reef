using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>Makes subtitles that came with a title ready to translate: no tags, no styling, no empty lines or credits.</summary>
public static partial class SubtitleCleaner
{
    /// <summary>Cleans subtitles read from a file.</summary>
    /// <param name="cues">The subtitles.</param>
    /// <returns>Subtitles with plain text, in time order.</returns>
    public static List<Cue> Clean(IEnumerable<Cue> cues)
    {
        var result = new List<Cue>();
        foreach (var c in cues.OrderBy(c => c.Start))
        {
            var lines = c.Lines
                .SelectMany(l => l.Split("\\N", StringSplitOptions.None))
                .Select(l => Spaces().Replace(Braces().Replace(Tags().Replace(l, string.Empty), string.Empty), " ").Trim())
                .Where(l => l.Length > 0)
                .ToList();
            if (lines.Count == 0 || c.End <= c.Start)
            {
                continue;
            }

            var text = string.Join(" ", lines);
            if (Hallucinations.IsCredit(text))
            {
                continue;
            }

            result.Add(new Cue { Start = c.Start, End = c.End, Lines = lines });
        }

        return result;
    }

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex Braces();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
