using System;
using System.Globalization;
using System.Linq;
using System.Text;
using Jellyfin.Plugin.Scribe.Configuration;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Jobs;

/// <summary>The ready-made looks, and the CSS for Jellyfin's web player.</summary>
public static class StylePresets
{
    /// <summary>The look in use.</summary>
    /// <param name="c">Settings.</param>
    /// <returns>The style.</returns>
    public static SubtitleStyle Resolve(PluginConfiguration c) => Get(c.StylePreset) ?? c.Style ?? new SubtitleStyle();

    /// <summary>A ready-made look.</summary>
    /// <param name="preset">netflix, cinema, large or contrast.</param>
    /// <returns>The style, or null for custom/off.</returns>
    public static SubtitleStyle? Get(string preset) => preset switch
    {
        // White, clean sans-serif, thin dark outline and soft shadow, no box, low on the picture.
        "netflix" => new SubtitleStyle { Font = "Helvetica Neue", SizePercent = 4.6, Bold = false, Color = "#FFFFFF", OutlineColor = "#000000", OutlinePercent = 0.16, ShadowPercent = 0.12, Box = false, BottomPercent = 7 },
        // A little larger, a stronger outline, as in cinemas.
        "cinema" => new SubtitleStyle { Font = "Arial", SizePercent = 5.2, Bold = true, Color = "#F5F5F5", OutlineColor = "#000000", OutlinePercent = 0.24, ShadowPercent = 0.1, Box = false, BottomPercent = 5.5 },
        // Big and on a box: easy to read from the sofa.
        "large" => new SubtitleStyle { Font = "Arial", SizePercent = 6.4, Bold = true, Color = "#FFFFFF", OutlineColor = "#000000", OutlinePercent = 0.1, ShadowPercent = 0, Box = true, BoxColor = "#000000", BoxOpacity = 65, BottomPercent = 6 },
        // Yellow on black: the most readable for low vision.
        "contrast" => new SubtitleStyle { Font = "Arial", SizePercent = 5.6, Bold = true, Color = "#FFE600", OutlineColor = "#000000", OutlinePercent = 0.1, ShadowPercent = 0, Box = true, BoxColor = "#000000", BoxOpacity = 90, BottomPercent = 6 },
        _ => null,
    };

    /// <summary>How the word being said lights up: in the colour chosen, or in one that can be told from what is around it.</summary>
    /// <param name="c">Settings.</param>
    /// <returns>The light, or null when no word lights up.</returns>
    public static WordLight? Highlight(PluginConfiguration c)
    {
        if (!c.HighlightWord)
        {
            return null;
        }

        var look = c.StylePreset == "off" ? new SubtitleStyle() : Resolve(c);
        var box = c.HighlightStyle == "box";
        var color = Apart(c.HighlightColor, box ? (look.Box ? look.BoxColor : null) : look.Color);
        return new WordLight(color, box, Ink(color));
    }

    /// <summary>A colour that stands out from another.</summary>
    /// <param name="wanted">The colour chosen.</param>
    /// <param name="from">The colour it must be told from, if any.</param>
    /// <returns>The colour (#RRGGBB).</returns>
    public static string Apart(string wanted, string? from)
    {
        bool Alike(string a) => Parts(a) is { } x && Parts(from) is { } y && x.Zip(y, (p, q) => Math.Abs(p - q)).Sum() < 120;
        var color = Parts(wanted) is null ? "#FFD23F" : "#" + wanted.TrimStart('#');
        return !Alike(color) ? color : !Alike("#FFFFFF") ? "#FFFFFF" : "#FFD23F";
    }

    /// <summary>Black or white, whichever reads better over a colour.</summary>
    /// <param name="color">The colour.</param>
    /// <returns>The colour of the text (#RRGGBB).</returns>
    public static string Ink(string color) => Parts(color) is { } c && ((299 * c[0]) + (587 * c[1]) + (114 * c[2])) / 1000 < 140 ? "#FFFFFF" : "#111111";

    private static int[]? Parts(string? hex)
    {
        hex = hex?.TrimStart('#');
        return hex?.Length == 6 && int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v) ? [v >> 16, (v >> 8) & 255, v & 255] : null;
    }

    /// <summary>CSS for Jellyfin's web player (browser, desktop apps, Jellyfin Media Player).</summary>
    /// <param name="c">Settings.</param>
    /// <returns>The CSS, or empty when the look is off.</returns>
    public static string Css(PluginConfiguration c)
    {
        if (!c.StyleWeb || c.StylePreset == "off")
        {
            return string.Empty;
        }

        var s = Resolve(c);
        string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        // Outline drawn with shadows in "em", so it grows with the text.
        var o = N(Math.Max(0.02, s.OutlinePercent / Math.Max(1, s.SizePercent) * 0.9));
        var sh = N(s.ShadowPercent / Math.Max(1, s.SizePercent) * 1.2);
        var oc = s.OutlineColor;
        var shadow = s.Box
            ? "none"
            : $"{o}em 0 0 {oc}, -{o}em 0 0 {oc}, 0 {o}em 0 {oc}, 0 -{o}em 0 {oc}, {o}em {o}em 0 {oc}, -{o}em -{o}em 0 {oc}, {o}em -{o}em 0 {oc}, -{o}em {o}em 0 {oc}, 0 {sh}em {N(double.Parse(sh, CultureInfo.InvariantCulture) * 1.5)}em rgba(0,0,0,.6)";
        var box = s.Box ? Rgba(s.BoxColor, s.BoxOpacity) : "transparent";
        var font = "\"" + s.Font.Replace("\"", string.Empty, StringComparison.Ordinal) + "\", \"Helvetica Neue\", Helvetica, Arial, \"Segoe UI\", sans-serif";
        var sb = new StringBuilder();
        sb.Append("/* Scribe: subtitle look */\n");
        foreach (var sel in new[] { ".videoSubtitlesInner", ".videoSecondarySubtitlesInner" })
        {
            sb.Append(sel).Append(" { font-family: ").Append(font).Append(" !important; font-size: ").Append(N(s.SizePercent)).Append("vh !important; font-weight: ").Append(s.Bold ? "700" : "500")
              .Append(" !important; color: ").Append(s.Color).Append(" !important; text-shadow: ").Append(shadow).Append(" !important; background: ").Append(box)
              .Append(" !important; line-height: 1.25 !important; padding: ").Append(s.Box ? ".1em .45em" : "0").Append(" !important; border-radius: ").Append(s.Box ? ".15em" : "0").Append(" !important; letter-spacing: .01em; }\n");
        }

        sb.Append(".videoSecondarySubtitlesInner { font-size: ").Append(N(s.SizePercent * 0.72)).Append("vh !important; opacity: .92; }\n");
        sb.Append(".videoSubtitles { bottom: ").Append(N(s.BottomPercent)).Append("vh !important; }\n");
        sb.Append(".htmlvideoplayer::cue { font-family: ").Append(font).Append(" !important; font-size: ").Append(N(s.SizePercent)).Append("vh !important; color: ").Append(s.Color)
          .Append(" !important; background: ").Append(box).Append(" !important; text-shadow: ").Append(shadow).Append(" !important; font-weight: ").Append(s.Bold ? "700" : "500").Append(" !important; }\n");
        return sb.ToString();
    }

    private static string Rgba(string hex, int opacity)
    {
        hex = hex.TrimStart('#');
        if (hex.Length != 6)
        {
            hex = "000000";
        }

        var r = Convert.ToInt32(hex[..2], 16);
        var g = Convert.ToInt32(hex[2..4], 16);
        var b = Convert.ToInt32(hex[4..6], 16);
        return "rgba(" + r + "," + g + "," + b + "," + (Math.Clamp(opacity, 0, 100) / 100.0).ToString("0.##", CultureInfo.InvariantCulture) + ")";
    }
}
