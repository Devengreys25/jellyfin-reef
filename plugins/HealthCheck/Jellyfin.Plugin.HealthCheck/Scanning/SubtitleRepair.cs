using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.HealthCheck.Scanning;

/// <summary>Repairs for text subtitle files: encoding, garbled accents, format and language guess.</summary>
public static class SubtitleRepair
{
    private static readonly Regex SrtTiming = new(@"^\s*\d{1,2}:\d{2}:\d{2},\d{1,3}\s*-->\s*\d{1,2}:\d{2}:\d{2},\d{1,3}", RegexOptions.Multiline | RegexOptions.Compiled);
    private static readonly Regex VttTiming = new(@"^\s*(\d{1,2}:)?\d{2}:\d{2}\.\d{3}\s*-->", RegexOptions.Multiline | RegexOptions.Compiled);
    private static readonly Regex Words = new(@"[\p{L}']+", RegexOptions.Compiled);
    private static readonly Regex Tags = new(@"<[^>]*>|\{[^}]*\}", RegexOptions.Compiled);

    private static readonly Dictionary<string, HashSet<string>> StopWords = new()
    {
        ["ita"] = Set("che è per sono ma cosa questo come gli ho hai ci del della sei perché anche qui bene grazie così io noi voi siamo vuoi dove quando niente molto adesso sì cosa sta sto fatto detto allora"),
        ["eng"] = Set("the you and to is it of that what we this my your don't have be not are was he for with know just i'm it's can there get here okay right they she will would"),
        ["spa"] = Set("qué es y el los por una está pero eso aquí esto como más yo estoy ahora vamos nada muy usted bueno puedo tengo hay cuando también"),
        ["fre"] = Set("je est pas le vous tu il et à ne les ce ça ai pour des moi qui nous mais dans du elle tout oui suis c'est j'ai bien veux rien avec"),
        ["ger"] = Set("ich nicht das ist du und sie der es ein zu wir was mir mich ja den auf mit sich dich hier wie eine haben bin aber nein gut jetzt kann"),
        ["por"] = Set("não você eu é uma isso com está mas os tem ele meu sim aqui ela estou vamos nós então muito obrigado já agora também foi sua seu"),
    };

    static SubtitleRepair()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    /// <summary>Text subtitle extensions this class can repair.</summary>
    public static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase) { ".srt", ".vtt", ".ass", ".ssa", ".sub", ".smi", ".txt" };

    /// <summary>Whether a ".sub" file is half of a DVD subtitle made of pictures (VobSub, with an .idx next to it) and not text.</summary>
    /// <param name="start">The first bytes of the file.</param>
    /// <returns>True for pictures.</returns>
    public static bool IsPictures(ReadOnlySpan<byte> start) => start.Length >= 4 && start[0] == 0 && start[1] == 0 && start[2] == 1 && start[3] == 0xBA;

    /// <summary>Whether a ".sub" file is half of a DVD subtitle made of pictures.</summary>
    /// <param name="path">The file.</param>
    /// <returns>True for pictures.</returns>
    public static bool IsPictures(string path)
    {
        Span<byte> start = stackalloc byte[4];
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return fs.ReadAtLeast(start, 4, false) == 4 && IsPictures(start);
    }

    /// <summary>Converts a non-UTF-8 subtitle to UTF-8, keeping a copy of the original.</summary>
    /// <param name="path">The subtitle.</param>
    /// <param name="encodingName">"auto" or an encoding name such as windows-1252.</param>
    /// <param name="language">The language of the subtitle, two letters, when known: it says which alphabet it was written in.</param>
    /// <returns>The encoding used, or null when nothing was done.</returns>
    public static string? ConvertToUtf8(string path, string encodingName, string? language = null)
    {
        var bytes = File.ReadAllBytes(path);
        if (IsUtf8(bytes))
        {
            return null;
        }

        var encoding = string.IsNullOrEmpty(encodingName) || encodingName == "auto" ? GuessEncoding(bytes, language) : Encoding.GetEncoding(encodingName);
        var text = encoding.GetString(bytes);
        Backup(path);
        File.WriteAllText(path, text, new UTF8Encoding(false));
        return encoding.WebName;
    }

    /// <summary>Repairs UTF-8 text that was read as Windows-1252 and saved again ("Ã¨" for "è").</summary>
    /// <param name="path">The subtitle (already UTF-8).</param>
    /// <returns>How many sequences were repaired.</returns>
    public static int RepairGarbled(string path)
    {
        var text = ReadText(path);
        var cp1252 = Encoding.GetEncoding(1252, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
        var strict = new UTF8Encoding(false, true);
        var sb = new StringBuilder(text.Length);
        var fixedCount = 0;
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            var lead = ByteOf(c, cp1252);
            var need = lead switch
            {
                >= 0xC2 and <= 0xDF => 1,
                >= 0xE0 and <= 0xEF => 2,
                >= 0xF0 and <= 0xF4 => 3,
                _ => 0
            };
            if (need > 0 && i + need < text.Length)
            {
                var bytes = new byte[need + 1];
                bytes[0] = (byte)lead;
                var ok = true;
                for (var k = 1; k <= need && ok; k++)
                {
                    var b = ByteOf(text[i + k], cp1252);
                    if (b < 0x80 || b > 0xBF)
                    {
                        ok = false;
                    }
                    else
                    {
                        bytes[k] = (byte)b;
                    }
                }

                if (ok)
                {
                    try
                    {
                        sb.Append(strict.GetString(bytes));
                        fixedCount++;
                        i += need + 1;
                        continue;
                    }
                    catch (DecoderFallbackException)
                    {
                    }
                }
            }

            sb.Append(c);
            i++;
        }

        if (fixedCount > 0)
        {
            Backup(path);
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        return fixedCount;
    }

    /// <summary>Makes a subtitle match its format: fixes the extension, a missing WEBVTT header or SRT times written with dots.</summary>
    /// <param name="path">The subtitle.</param>
    /// <param name="newPath">Its path afterwards (may be renamed).</param>
    /// <param name="language">Its language, two letters, when known.</param>
    /// <returns>A short description of what was done, or null when it couldn't tell how.</returns>
    public static string? FixFormat(string path, out string newPath, string? language = null)
    {
        newPath = path;
        var text = ReadText(path, language);
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var trimmed = text.TrimStart('\uFEFF', ' ', '\r', '\n', '\t');
        var isVtt = trimmed.StartsWith("WEBVTT", StringComparison.Ordinal);
        var isAss = text.Contains("[Script Info]", StringComparison.OrdinalIgnoreCase)
            || (text.Contains("[Events]", StringComparison.OrdinalIgnoreCase) && text.Contains("Dialogue:", StringComparison.OrdinalIgnoreCase));
        var hasSrtTimes = SrtTiming.IsMatch(text);
        var hasDotTimes = VttTiming.IsMatch(text);

        string? target = null;
        if (isVtt && ext != ".vtt")
        {
            target = ".vtt";
        }
        else if (isAss && ext != ".ass" && ext != ".ssa")
        {
            target = text.Contains("v4.00+", StringComparison.OrdinalIgnoreCase) || !text.Contains("ScriptType", StringComparison.OrdinalIgnoreCase) ? ".ass" : ".ssa";
        }
        else if (ext == ".vtt" && !isVtt && (hasSrtTimes || hasDotTimes))
        {
            // VTT without its header: add it, and VTT wants dots in the times.
            Backup(path);
            var body = Regex.Replace(text, @"(\d{2}:\d{2}:\d{2}),(\d{3})", "$1.$2");
            File.WriteAllText(path, "WEBVTT\n\n" + body.TrimStart('\uFEFF'), new UTF8Encoding(false));
            return "vtt_header";
        }
        else if (ext == ".srt" && !hasSrtTimes && hasDotTimes)
        {
            Backup(path);
            File.WriteAllText(path, Regex.Replace(text, @"(\d{2}:\d{2}:\d{2})\.(\d{3})", "$1,$2"), new UTF8Encoding(false));
            return "srt_times";
        }
        else if ((ext == ".ass" || ext == ".ssa" || ext == ".vtt") && !isAss && hasSrtTimes)
        {
            target = ".srt";
        }

        if (target is null)
        {
            return null;
        }

        var renamed = Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, Path.GetFileNameWithoutExtension(path) + target);
        if (File.Exists(renamed))
        {
            throw new IOException("exists:" + Path.GetFileName(renamed));
        }

        File.Move(path, renamed);
        newPath = renamed;
        return "renamed" + target;
    }

    /// <summary>Guesses the language of subtitle text from its most common words.</summary>
    /// <param name="text">The text.</param>
    /// <returns>An ISO 639-2 code, or null when unsure.</returns>
    public static string? GuessLanguage(string text)
    {
        var clean = Tags.Replace(text, " ");
        var scores = StopWords.Keys.ToDictionary(k => k, _ => 0);
        var total = 0;
        foreach (Match m in Words.Matches(clean))
        {
            var w = m.Value.ToLowerInvariant().Replace('\u2019', '\'');
            total++;
            foreach (var (lang, set) in StopWords)
            {
                if (set.Contains(w))
                {
                    scores[lang]++;
                }
            }

            if (total > 20000)
            {
                break;
            }
        }

        var ranked = scores.OrderByDescending(p => p.Value).ToList();
        var best = ranked[0];
        var second = ranked[1].Value;
        if (best.Value < 25 || best.Value < second * 2 || best.Value < total * 0.04)
        {
            return null;
        }

        return best.Key;
    }

    /// <summary>Reads a subtitle as text (UTF-8, UTF-16 or one of the older alphabets).</summary>
    /// <param name="path">The file.</param>
    /// <param name="language">Its language, two letters, when known.</param>
    /// <returns>The text.</returns>
    public static string ReadText(string path, string? language = null)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length >= 2 && ((bytes[0] == 0xFF && bytes[1] == 0xFE) || (bytes[0] == 0xFE && bytes[1] == 0xFF)))
        {
            return (bytes[0] == 0xFF ? Encoding.Unicode : Encoding.BigEndianUnicode).GetString(bytes, 2, bytes.Length - 2);
        }

        var start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
        return IsUtf8(bytes) ? Encoding.UTF8.GetString(bytes, start, bytes.Length - start) : GuessEncoding(bytes, language).GetString(bytes);
    }

    private static HashSet<string> Set(string words) => new(words.Split(' ', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);

    private static int ByteOf(char c, Encoding cp1252)
    {
        if (c < 0x80)
        {
            return c;
        }

        try
        {
            var b = cp1252.GetBytes(new[] { c });
            return b.Length == 1 ? b[0] : -1;
        }
        catch (EncoderFallbackException)
        {
            // 0x81, 0x8D, 0x8F, 0x90, 0x9D have no Windows-1252 character and come through as themselves.
            return c <= 0xFF ? c : -1;
        }
    }

    private static bool IsUtf8(byte[] bytes)
    {
        if (bytes.Length >= 2 && ((bytes[0] == 0xFF && bytes[1] == 0xFE) || (bytes[0] == 0xFE && bytes[1] == 0xFF)))
        {
            return true; // UTF-16 is fine too
        }

        try
        {
            _ = new UTF8Encoding(false, true).GetString(bytes);
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }

    // The alphabet Windows used for each language: old subtitles were nearly always written with it. For the languages
    // of Western Europe, and those not known, the letters themselves tell.
    private static int Page(string? language, byte[] bytes) => language switch
    {
        // Serbian is written both ways: in Cyrillic nearly every letter is beyond the plain ones.
        "sr" when bytes.Count(b => b >= 0xC0) < bytes.Count(b => b is >= (byte)'a' and <= (byte)'z') => 1250,
        "pl" or "cs" or "sk" or "sl" or "hr" or "bs" or "sq" or "ro" or "hu" => 1250,
        "sr" or "mk" or "bg" or "uk" or "ru" or "be" => 1251,
        "el" => 1253,
        "tr" or "az" => 1254,
        "he" or "yi" => 1255,
        "ar" or "fa" or "ur" => 1256,
        "et" or "lv" or "lt" => 1257,
        "vi" => 1258,
        "th" => 874,
        "ja" => 932,
        "zh" => 936,
        "ko" => 949,
        _ => 0,
    };

    // Western text has a high byte here and there between ASCII letters; Cyrillic and Greek are runs of high bytes.
    private static Encoding GuessEncoding(byte[] bytes, string? language)
    {
        if (Page(language, bytes) is > 0 and var page)
        {
            try
            {
                var strict = Encoding.GetEncoding(page, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
                _ = strict.GetString(bytes);
                return Encoding.GetEncoding(page);
            }
            catch (DecoderFallbackException)
            {
                // Not written with that one after all (a wrong label): go by the letters. Traditional Chinese has its own.
                if (page == 936)
                {
                    return Encoding.GetEncoding(950);
                }
            }
        }

        int high = 0, inRuns = 0, run = 0;
        foreach (var b in bytes)
        {
            if (b >= 0xC0)
            {
                high++;
                run++;
                if (run == 3)
                {
                    inRuns += 3;
                }
                else if (run > 3)
                {
                    inRuns++;
                }
            }
            else
            {
                run = 0;
            }
        }

        return high > 20 && inRuns > high * 0.5 ? Encoding.GetEncoding(1251) : Encoding.GetEncoding(1252);
    }

    private static void Backup(string path)
    {
        var backup = path + ".hc-backup";
        if (!File.Exists(backup))
        {
            File.Copy(path, backup);
        }
    }
}
