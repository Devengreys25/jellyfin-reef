using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>Look of the subtitles in an ASS file (and in the web player).</summary>
public sealed class SubtitleStyle
{
    /// <summary>Gets or sets the font family.</summary>
    public string Font { get; set; } = "Arial";

    /// <summary>Gets or sets the size, in percent of the picture height (Netflix-like: about 4.5).</summary>
    public double SizePercent { get; set; } = 4.6;

    /// <summary>Gets or sets a value indicating whether the text is bold.</summary>
    public bool Bold { get; set; }

    /// <summary>Gets or sets the text colour (#RRGGBB).</summary>
    public string Color { get; set; } = "#FFFFFF";

    /// <summary>Gets or sets the outline colour (#RRGGBB).</summary>
    public string OutlineColor { get; set; } = "#000000";

    /// <summary>Gets or sets the outline width, in percent of the picture height.</summary>
    public double OutlinePercent { get; set; } = 0.18;

    /// <summary>Gets or sets the shadow, in percent of the picture height.</summary>
    public double ShadowPercent { get; set; } = 0.12;

    /// <summary>Gets or sets a value indicating whether the text sits on a box.</summary>
    public bool Box { get; set; }

    /// <summary>Gets or sets the box colour (#RRGGBB).</summary>
    public string BoxColor { get; set; } = "#000000";

    /// <summary>Gets or sets the box opacity, 0 to 100.</summary>
    public int BoxOpacity { get; set; } = 60;

    /// <summary>Gets or sets the distance from the bottom, in percent of the picture height.</summary>
    public double BottomPercent { get; set; } = 7;
}

/// <summary>How the word being said lights up.</summary>
/// <param name="Color">The colour (#RRGGBB): of the word, or of what is behind it.</param>
/// <param name="Box">Whether it is behind the word.</param>
/// <param name="Ink">The colour of the word over it (#RRGGBB).</param>
public sealed record WordLight(string Color, bool Box = false, string Ink = "#111111");

/// <summary>Writes subtitle files.</summary>
public static partial class SubtitleWriter
{
    /// <summary>SubRip (.srt): plays on every device.</summary>
    /// <param name="cues">The subtitles.</param>
    /// <returns>The file text.</returns>
    public static string Srt(IReadOnlyList<Cue> cues)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < cues.Count; i++)
        {
            sb.Append(i + 1).Append('\n');
            sb.Append(SrtTime(cues[i].Start)).Append(" --> ").Append(SrtTime(cues[i].End)).Append('\n');
            sb.Append(string.Join("\n", cues[i].Lines)).Append("\n\n");
        }

        return sb.ToString();
    }

    /// <summary>Advanced SubStation (.ass): carries the look with it, where the player supports it.</summary>
    /// <param name="cues">The subtitles.</param>
    /// <param name="style">The look.</param>
    /// <param name="title">Title of the file.</param>
    /// <param name="light">How the word being said lights up, or null when none does.</param>
    /// <returns>The file text.</returns>
    public static string Ass(IReadOnlyList<Cue> cues, SubtitleStyle style, string title, WordLight? light = null)
    {
        const int H = 1080;
        string Num(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        var size = Num(H * style.SizePercent / 100);
        var outline = Num(H * style.OutlinePercent / 100);
        var shadow = Num(H * style.ShadowPercent / 100);
        var margin = (int)Math.Round(H * style.BottomPercent / 100);
        var back = AssColor(style.Box ? style.BoxColor : style.OutlineColor, style.Box ? style.BoxOpacity : 50);
        var sb = new StringBuilder();
        sb.Append("[Script Info]\nTitle: ").Append(title.Replace('\n', ' ')).Append("\nScriptType: v4.00+\nWrapStyle: 2\nScaledBorderAndShadow: yes\nPlayResX: 1920\nPlayResY: 1080\n\n");
        sb.Append("[V4+ Styles]\nFormat: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding\n");
        void Style(string name, string color, string line, string behind, int border, string width, string soft) => sb.Append("Style: ").Append(name).Append(',').Append(style.Font).Append(',').Append(size).Append(',')
            .Append(AssColor(color, 100)).Append(",&H000000FF,").Append(line).Append(',').Append(behind).Append(',')
            .Append(style.Bold ? "-1" : "0").Append(",0,0,0,100,100,0,0,").Append(border).Append(',').Append(width).Append(',').Append(soft).Append(",2,120,120,").Append(margin).Append(",1\n");
        Style("Default", style.Color, style.Box ? back : AssColor(style.OutlineColor, 100), back, style.Box ? 3 : 1, style.Box ? Num(H * 0.006) : outline, style.Box ? "0" : shadow);
        if (light is { Box: true })
        {
            // The word being said, on its own box: as wide as its outline, and no layout changes around it.
            Style("Word", light.Ink, AssColor(light.Color, 100), AssColor(light.Color, 100), 3, Num(H * Math.Max(0.003, style.SizePercent / 100 * 0.06)), "0");
        }

        sb.Append('\n');
        sb.Append("[Events]\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text\n");
        foreach (var c in cues)
        {
            void Line(double from, double to, string text) => sb.Append("Dialogue: 0,").Append(AssTime(from)).Append(',').Append(AssTime(to)).Append(",Default,,0,0,0,,").Append(text).Append('\n');
            var lit = light is null ? null : Moments.Lit(c);
            if (lit is null)
            {
                Line(c.Start, c.End, AssText(c.Lines));
            }
            else if (!light!.Box)
            {
                Line(c.Start, c.End, Lit(c, lit, style.Color, light.Color));
            }
            else
            {
                Boxed(c, lit, Line);
            }
        }

        return sb.ToString();
    }

    // Each word in its own colour codes: the one of the look, the other while it is said. Times count from the start of the line.
    private static string Lit(Cue cue, List<Moment> lit, string color, string highlight)
    {
        var normal = AssColor(color, 100)[4..];
        var bright = AssColor(highlight, 100)[4..];
        var i = 0;
        return string.Join("\\N", cue.Lines.Select(line => string.Join(' ', Moments.Tokens([line]).Select(word =>
        {
            var m = lit[i++];
            var text = AssText([word]);
            if (m.End <= m.Start)
            {
                return "{\\1c&H" + normal + "&}" + text;
            }

            // Never 0 as the end of a change: players read it as "to the end of the line".
            var from = Math.Max(0, (int)Math.Round((m.Start - cue.Start) * 1000));
            var to = Math.Max(from + 2, (int)Math.Round((m.End - cue.Start) * 1000));
            return "{\\1c&H" + (from == 0 ? bright : normal) + "&"
                + (from == 0 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $"\\t({from},{from + 1},\\1c&H{bright}&)"))
                + string.Create(CultureInfo.InvariantCulture, $"\\t({to},{to + 1},\\1c&H{normal}&)") + "}" + text;
        }))));
    }

    // A box can't come and go inside a line: the subtitle is written again for each word, one right after the other, always
    // in the same place. Read back, or by a player that only takes the text, they are one subtitle.
    private static void Boxed(Cue cue, List<Moment> lit, Action<double, double, string> line)
    {
        static double Cut(double s) => Math.Floor(Math.Round(s * 1000) / 10) / 100;
        string With(int now)
        {
            var i = 0;
            return string.Join("\\N", cue.Lines.Select(l => string.Join(' ', Moments.Tokens([l]).Select(word => i++ == now ? "{\\rWord}" + AssText([word]) + "{\\r}" : AssText([word])))));
        }

        double at = Cut(cue.Start), end = Cut(cue.End);
        for (var k = 0; k < lit.Count; k++)
        {
            double from = Math.Max(at, Cut(lit[k].Start)), to = Math.Min(end, Cut(lit[k].End));
            if (to - from < 0.02)
            {
                continue;
            }

            if (from > at)
            {
                line(at, from, With(-1));
            }

            line(from, to, With(k));
            at = to;
        }

        if (end > at)
        {
            line(at, end, With(-1));
        }
    }

    /// <summary>Puts back together a subtitle written in pieces, one right after the other with the same words.</summary>
    /// <param name="cues">The subtitles, in time order.</param>
    /// <returns>The subtitles, each written once.</returns>
    public static List<Cue> Whole(IEnumerable<Cue> cues)
    {
        var result = new List<Cue>();
        foreach (var c in cues)
        {
            if (result.Count > 0 && result[^1] is var last && Math.Abs(c.Start - last.End) < 0.011 && last.Lines.SequenceEqual(c.Lines))
            {
                last.End = c.End;
                continue;
            }

            result.Add(c);
        }

        return result;
    }

    // Subtitles made by others carry codes in their text: italics ("<i>") stay italics, a line at the top ("{\an8}") stays
    // at the top, and the rest (colours, fonts) goes, since the look is the one chosen here. Never shown as text.
    private static string AssText(IEnumerable<string> lines)
    {
        var text = string.Join("\\N", lines);
        var place = Place().Match(text);
        text = Codes().Replace(text, string.Empty).Replace('{', '(').Replace('}', ')');
        text = Tags().Replace(text, m =>
        {
            var name = m.Groups["name"].Value.ToLowerInvariant();
            return name is "i" or "b" or "u" ? "{\\" + name + (m.Groups["end"].Length > 0 ? "0" : "1") + "}" : string.Empty;
        });
        return (place.Success ? "{\\an" + place.Groups[1].Value + "}" : string.Empty) + text;
    }

    [GeneratedRegex(@"\{[^}]*\\an([1-9])[^}]*\}")]
    private static partial Regex Place();

    [GeneratedRegex(@"\{\\[^}]*\}")]
    private static partial Regex Codes();

    [GeneratedRegex(@"<(?<end>/?)(?<name>[a-zA-Z][a-zA-Z0-9.]*)(?:\s[^<>]*)?/?>")]
    private static partial Regex Tags();

    /// <summary>Reads a SubRip file back (for translations of existing files).</summary>
    /// <param name="srt">The file text.</param>
    /// <returns>The subtitles.</returns>
    public static List<Cue> ReadSrt(string srt)
    {
        var cues = new List<Cue>();
        foreach (var block in srt.Replace("\r", string.Empty, StringComparison.Ordinal).Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var lines = block.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var t = Array.FindIndex(lines, l => l.Contains("-->", StringComparison.Ordinal));
            if (t < 0)
            {
                continue;
            }

            var parts = lines[t].Split("-->");
            if (parts.Length != 2 || !TryTime(parts[0], out var a) || !TryTime(parts[1], out var b))
            {
                continue;
            }

            cues.Add(new Cue { Start = a, End = b, Lines = new List<string>(lines[(t + 1)..]) });
        }

        return cues;
    }

    /// <summary>Reads back an .ass file written by Scribe: times and text, not the look.</summary>
    /// <param name="ass">The file text.</param>
    /// <returns>The subtitles.</returns>
    public static List<Cue> ReadAss(string ass)
    {
        var cues = new List<Cue>();
        foreach (var line in ass.Split('\n'))
        {
            var parts = line.TrimEnd('\r').Split(',', 10);
            if (parts.Length == 10 && parts[0].StartsWith("Dialogue:", StringComparison.Ordinal)
                && TimeSpan.TryParse(parts[1].Trim(), CultureInfo.InvariantCulture, out var a) && TimeSpan.TryParse(parts[2].Trim(), CultureInfo.InvariantCulture, out var b))
            {
                cues.Add(new Cue { Start = a.TotalSeconds, End = b.TotalSeconds, Lines = [.. Codes().Replace(parts[9], string.Empty).Split("\\N")] });
            }
        }

        return Whole(cues);
    }

    private static bool TryTime(string s, out double seconds)
    {
        seconds = 0;
        s = s.Trim().Split(' ')[0].Replace('.', ',');
        var p = s.Split([':', ','], StringSplitOptions.None);
        if (p.Length != 4 || !int.TryParse(p[0], out var h) || !int.TryParse(p[1], out var m) || !int.TryParse(p[2], out var sec) || !int.TryParse(p[3], out var ms))
        {
            return false;
        }

        seconds = (h * 3600) + (m * 60) + sec + (ms / 1000.0);
        return true;
    }

    private static string SrtTime(double s)
    {
        var t = TimeSpan.FromMilliseconds(Math.Round(Math.Max(0, s) * 1000));
        return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00},{3:000}", (int)t.TotalHours, t.Minutes, t.Seconds, t.Milliseconds);
    }

    private static string AssTime(double s)
    {
        var t = TimeSpan.FromMilliseconds(Math.Round(Math.Max(0, s) * 1000));
        return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}.{3:00}", (int)t.TotalHours, t.Minutes, t.Seconds, t.Milliseconds / 10);
    }

    // ASS colours are &HAABBGGRR, with alpha 00 = opaque.
    private static string AssColor(string hex, int opacityPercent)
    {
        hex = hex.TrimStart('#');
        if (hex.Length != 6)
        {
            hex = "FFFFFF";
        }

        var alpha = (int)Math.Round(255 * (1 - (Math.Clamp(opacityPercent, 0, 100) / 100.0)));
        return "&H" + alpha.ToString("X2", CultureInfo.InvariantCulture) + hex[4..6] + hex[2..4] + hex[0..2];
    }
}
