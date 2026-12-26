using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Takes away the full stop at the end of each subtitle, as many subtitle styles do: the subtitle going away already
/// says the sentence ended. A full stop in the middle of a subtitle stays, also at the end of its first line: without
/// it two sentences would read as one ("È del sud / Non hai notato l'accento?"). Question and exclamation marks stay,
/// and so do the dots that leave a line hanging ("..." and "…").
/// </summary>
public static class FinalPeriod
{
    /// <summary>The subtitles without the final full stops.</summary>
    /// <param name="cues">The subtitles.</param>
    /// <returns>New subtitles; the ones given are not changed.</returns>
    public static List<Cue> Drop(IEnumerable<Cue> cues) => cues.Select(c =>
    {
        var lines = c.Lines.Select((l, i) => i == c.Lines.Count - 1 ? Line(l) : l).ToList();
        return new Cue { Start = c.Start, End = c.End, Lines = lines, Moments = Moments.Carry(c.Lines, c.Moments, lines), Asks = Doubts.Carry(c.Asks, lines) };
    }).ToList();

    /// <summary>One line without its final full stop.</summary>
    /// <param name="line">The line.</param>
    /// <returns>The line.</returns>
    public static string Line(string line)
    {
        var end = line.Length;
        while (end > 0 && (line[end - 1] is '"' or '»' or '”' or '’' or ')' or ' '))
        {
            end--;
        }

        if (end == 0 || line[end - 1] != '.' || (end >= 2 && line[end - 2] == '.'))
        {
            return line;
        }

        return (line[..(end - 1)] + line[end..]).TrimEnd();
    }
}
