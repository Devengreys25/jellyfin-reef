using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Engines;

/// <summary>The language heard in a part of the film.</summary>
/// <param name="Code">ISO 639-1 code.</param>
/// <param name="P">How sure Whisper is, 0 to 1.</param>
public sealed record HeardLanguage(string Code, double P);

/// <summary>Where there are voices in a film, and which language its parts are in.</summary>
/// <param name="Stretches">Stretches of the film to listen to.</param>
/// <param name="Languages">For each part, the language heard.</param>
public sealed record FilmVoices(List<Stretch> Stretches, List<HeardLanguage> Languages)
{
    // Parts of twenty minutes: little memory even for a long film, and several opinions on its language.
    private const double PartSeconds = 1200;

    /// <summary>Finds the voices of a whole film, in one run of whisper.cpp.</summary>
    /// <param name="engine">whisper.cpp.</param>
    /// <param name="audio">The film's audio (16 kHz mono WAV).</param>
    /// <param name="work">A folder for the parts.</param>
    /// <param name="saved">Where to keep the answer, to go on later without asking again; null for nowhere.</param>
    /// <param name="ct">Cancellation.</param>
    /// <param name="progress">How much is done, 0 to 1.</param>
    /// <returns>The voices; null when this whisper.cpp can't find them.</returns>
    public static async Task<FilmVoices?> FindAsync(WhisperCppEngine engine, string audio, string work, string? saved, CancellationToken ct, IProgress<double>? progress = null)
    {
        if (saved is not null && File.Exists(saved) && JsonSerializer.Deserialize<FilmVoices>(await File.ReadAllTextAsync(saved, ct).ConfigureAwait(false)) is { } known)
        {
            return known;
        }

        var wav = WavAudio.Read(audio);
        var parts = WavAudio.Plan(WavAudio.Energy(audio, wav), 0.1, wav.Seconds, PartSeconds);
        var folder = Path.Combine(work, "voices");
        Directory.CreateDirectory(folder);
        try
        {
            var files = parts.Select((_, i) => Name(i)).ToList();
            for (var i = 0; i < parts.Count; i++)
            {
                WavAudio.WriteSlice(audio, wav, parts[i].Start, parts[i].End, Path.Combine(folder, files[i]));
            }

            var found = await engine.VoicesAsync(folder, files, ct, progress).ConfigureAwait(false);
            if (found is null)
            {
                return null;
            }

            var all = VoiceWindows.Merge(found.SelectMany((f, i) => f.Voices.Select(v => new Stretch(v.Start + parts[i].Start, v.End + parts[i].Start))));
            var voices = new FilmVoices(VoiceWindows.Stretches(all, wav.Seconds), found.Where(f => f.Code.Length > 0).Select(f => new HeardLanguage(f.Code, f.P)).ToList());
            if (saved is not null)
            {
                await File.WriteAllTextAsync(saved, JsonSerializer.Serialize(voices), ct).ConfigureAwait(false);
            }

            return voices;
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>
    /// The film's language: the one most parts are in, when the file doesn't say. When it does but nearly every part
    /// is clearly in another one (a track with the wrong label), the one heard: asked to write English speech "in
    /// Italian", Whisper invents a translation.
    /// </summary>
    /// <param name="told">The language the file says, or null.</param>
    /// <returns>The language, or null if neither can tell.</returns>
    public string? Language(string? told)
    {
        // Only languages Scribe can write in: over music Whisper may answer Latin or Welsh.
        var best = Languages.Where(l => Text.Languages.Find(l.Code) is not null).GroupBy(l => l.Code).Select(g => (Code: g.Key, Sum: g.Sum(l => l.P), Sure: g.Count(l => l.P >= 0.7))).OrderByDescending(g => g.Sum).FirstOrDefault();
        if (string.IsNullOrEmpty(told))
        {
            return best.Code;
        }

        return best.Code is not null && best.Sure >= 3 && best.Sure >= Languages.Count * 0.75 ? best.Code : told;
    }

    /// <summary>Listens to some windows in one run and gives every word its time in the film.</summary>
    /// <param name="engine">whisper.cpp.</param>
    /// <param name="audio">The film's audio (16 kHz mono WAV).</param>
    /// <param name="windows">The windows.</param>
    /// <param name="folder">A folder for them, deleted at the end.</param>
    /// <param name="language">The language to write, or null to let Whisper tell.</param>
    /// <param name="prompt">Names and context that help spelling.</param>
    /// <param name="toEnglish">Translate into English.</param>
    /// <param name="progress">How much is done, 0 to 1.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The language heard and the words.</returns>
    public static async Task<Transcript> ListenAsync(WhisperCppEngine engine, string audio, IReadOnlyList<List<Stretch>> windows, string folder, string? language, string prompt, bool toEnglish, IProgress<double>? progress, CancellationToken ct)
    {
        var wav = WavAudio.Read(audio);
        Directory.CreateDirectory(folder);
        try
        {
            var files = windows.Select((_, i) => Name(i)).ToList();
            for (var k = 0; k < windows.Count; k++)
            {
                VoiceWindows.Write(audio, wav, windows[k], Path.Combine(folder, files[k]));
            }

            var said = await engine.TranscribeManyAsync(folder, files, language, prompt, toEnglish, false, progress, ct).ConfigureAwait(false);
            var heard = said.GroupBy(t => t.Language).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault(l => l.Length > 0) ?? string.Empty;
            var words = said.Select((t, k) => VoiceWindows.Back(t.Words, windows[k])).ToList();
            if (engine.Instead is null)
            {
                await PunctuateAsync(engine, folder, files, windows, words, language ?? heard, prompt, toEnglish, ct).ConfigureAwait(false);
            }

            return new Transcript(heard, words.SelectMany(w => w).ToList());
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>Whether a window was written as one stream of words: pauses, but nothing to mark them.</summary>
    /// <param name="words">The words of a window, with their times in the film.</param>
    /// <returns>True if so.</returns>
    public static bool Unpunctuated(IReadOnlyList<Word> words)
    {
        var pauses = 0;
        var bare = 0;
        for (var i = 0; i < words.Count; i++)
        {
            if (i + 1 < words.Count && words[i + 1].Start - words[i].End < 0.6)
            {
                continue;
            }

            pauses++;
            bare += words[i].Text.Length > 0 && char.IsLetterOrDigit(words[i].Text[^1]) ? 1 : 0;
        }

        return bare >= 3 ? bare * 2 > pauses : words.Count >= 25 && !words.Any(w => Stop(w.Text));
    }

    // Now and then Whisper writes a window with no punctuation, and the subtitles run into each other. Such a window
    // is heard once more after some of the film's own punctuated words, which set the style.
    private static async Task PunctuateAsync(WhisperCppEngine engine, string folder, List<string> files, IReadOnlyList<List<Stretch>> windows, List<List<Word>> words, string language, string prompt, bool toEnglish, CancellationToken ct)
    {
        foreach (var i in Enumerable.Range(0, words.Count).Where(i => Unpunctuated(words[i])).ToList())
        {
            var style = words.Where((w, k) => k != i && !Unpunctuated(w)).OrderByDescending(w => w.Count(x => Stop(x.Text))).FirstOrDefault();
            if (style is null || style.Count(w => Stop(w.Text)) < 3)
            {
                continue;
            }

            // Whole sentences only: from the first full stop on.
            var example = string.Join(' ', style.TakeLast(45).SkipWhile(w => !Stop(w.Text)).Skip(1).Select(w => w.Text));
            var again = (await engine.TranscribeManyAsync(folder, [files[i]], language, (prompt + " " + example).Trim(), toEnglish, true, null, ct).ConfigureAwait(false))[0];
            var better = VoiceWindows.Back(again.Words, windows[i]);
            if (better.Count >= words[i].Count * 0.7 && !Unpunctuated(better) && better.Average(w => w.P) >= words[i].Average(w => w.P) - 0.1)
            {
                words[i] = better;
            }
        }
    }

    private static bool Stop(string text) => text.TrimEnd('"', '»', '”', ')') is { Length: > 0 } t && t[^1] is '.' or '!' or '?' or '…' or '。';

    private static string Name(int i) => i.ToString(CultureInfo.InvariantCulture) + ".wav";
}
