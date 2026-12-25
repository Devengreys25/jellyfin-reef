using System;
using System.Collections.Generic;
using System.Globalization;

namespace Jellyfin.Plugin.HealthCheck.Scanning;

/// <summary>One code for each language, however a file writes it: "it", "ita" and "it-IT" are the same, and so are "fre" and "fra".</summary>
public static class LanguageCodes
{
    // The older three-letter codes many files use, next to the ones .NET knows.
    private static readonly Dictionary<string, string> Older = new(StringComparer.OrdinalIgnoreCase)
    {
        ["fre"] = "fr", ["ger"] = "de", ["dut"] = "nl", ["gre"] = "el", ["chi"] = "zh", ["cze"] = "cs", ["rum"] = "ro", ["slo"] = "sk", ["per"] = "fa", ["alb"] = "sq",
        ["arm"] = "hy", ["baq"] = "eu", ["bur"] = "my", ["geo"] = "ka", ["ice"] = "is", ["mac"] = "mk", ["mao"] = "mi", ["may"] = "ms", ["tib"] = "bo", ["wel"] = "cy",
        ["scc"] = "sr", ["scr"] = "hr", ["pob"] = "pt", ["mol"] = "ro", ["nob"] = "no", ["nno"] = "no", ["nor"] = "no", ["nb"] = "no", ["nn"] = "no",
    };

    private static readonly Dictionary<string, string> Known = Build();

    /// <summary>The language of a code.</summary>
    /// <param name="code">As written in the file or in the settings.</param>
    /// <returns>Two letters when the language has them, otherwise the code in small letters; empty for no language.</returns>
    public static string Normalize(string? code)
    {
        var c = (code ?? string.Empty).Trim().ToLowerInvariant();

        // For a subtitle beside the film Jellyfin writes Greek by name: "Greek, Modern (1453-)".
        if (c.StartsWith("greek", StringComparison.Ordinal))
        {
            return "el";
        }

        var cut = c.IndexOfAny(['-', '_']);
        if (cut > 0)
        {
            c = c[..cut];
        }

        return Older.TryGetValue(c, out var older) ? older : Known.TryGetValue(c, out var two) ? two : c is "und" or "unk" or "zxx" or "mis" or "mul" ? string.Empty : c;
    }

    private static Dictionary<string, string> Build()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in CultureInfo.GetCultures(CultureTypes.NeutralCultures))
        {
            if (c.TwoLetterISOLanguageName.Length == 2 && c.ThreeLetterISOLanguageName.Length == 3)
            {
                map.TryAdd(c.ThreeLetterISOLanguageName, c.TwoLetterISOLanguageName);
            }
        }

        // Where .NET has no list of cultures (some small Docker images), the languages people are most likely to have.
        foreach (var (three, two) in new[] { ("ita", "it"), ("eng", "en"), ("fra", "fr"), ("deu", "de"), ("spa", "es"), ("por", "pt"), ("jpn", "ja"), ("kor", "ko"), ("rus", "ru"), ("zho", "zh"), ("nld", "nl"), ("pol", "pl"), ("swe", "sv"), ("dan", "da"), ("fin", "fi"), ("tur", "tr"), ("ara", "ar"), ("hin", "hi"), ("ell", "el"), ("ces", "cs"), ("hun", "hu"), ("ron", "ro"), ("ukr", "uk") })
        {
            map.TryAdd(three, two);
        }

        return map;
    }
}
