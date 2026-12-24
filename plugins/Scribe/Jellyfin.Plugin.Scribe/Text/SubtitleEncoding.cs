using System.Linq;
using System.Text;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Reads subtitle files made by others. Many older ones aren't UTF-8: read as if they were, every accent would be lost.
/// Their language says which of the old alphabets they use.
/// </summary>
public static class SubtitleEncoding
{
    static SubtitleEncoding() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>The text of a file.</summary>
    /// <param name="data">Its bytes.</param>
    /// <param name="language">The two-letter language it is in, or null.</param>
    /// <returns>The text.</returns>
    public static string Read(byte[] data, string? language)
    {
        if (data.Length >= 2 && ((data[0] == 0xFF && data[1] == 0xFE) || (data[0] == 0xFE && data[1] == 0xFF)))
        {
            return (data[0] == 0xFF ? Encoding.Unicode : Encoding.BigEndianUnicode).GetString(data, 2, data.Length - 2);
        }

        var start = data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF ? 3 : 0;
        try
        {
            return new UTF8Encoding(false, true).GetString(data, start, data.Length - start);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.GetEncoding(Page(language, data)).GetString(data);
        }
    }

    // The Windows alphabets, the ones old subtitles were nearly always written with.
    private static int Page(string? language, byte[] data) => language switch
    {
        // Serbian is written both ways: in Cyrillic nearly every letter is beyond the plain ones.
        "sr" when data.Count(b => b >= 0xC0) < data.Count(b => b is >= (byte)'a' and <= (byte)'z') => 1250,
        "pl" or "cs" or "sk" or "sl" or "hr" or "bs" or "sq" or "ro" or "hu" => 1250,
        "sr" or "mk" or "bg" or "uk" or "ru" or "be" => 1251,
        "el" => 1253,
        "et" or "lv" or "lt" => 1257,
        "mt" => 28593,
        "tr" => 1254,
        _ => 1252,
    };
}
