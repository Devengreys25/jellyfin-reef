using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Scribe.Engines;
using Jellyfin.Plugin.Scribe.Text;

/// <summary>A whole film the way Scribe's pipeline hears it, without Jellyfin: used by the tests and the benchmark.</summary>
public static class Film
{
    /// <summary>Gets where there were voices at the last first listen.</summary>
    public static List<Stretch>? Voices { get; private set; }

    /// <summary>The first listen: voices, windows, words with their times in the film.</summary>
    public static async Task<Transcript> ListenAsync(WhisperCppEngine engine, string audio, string? language, string prompt, string work, bool toEnglish = false)
    {
        var voices = await FilmVoices.FindAsync(engine, audio, work, null, CancellationToken.None) ?? throw new InvalidOperationException("no voice detection");
        Voices = voices.Stretches;
        var windows = VoiceWindows.Windows(voices.Stretches);
        Console.WriteLine($"  {Path.GetFileName(audio)}: {voices.Stretches.Count} stretches, {voices.Stretches.Sum(s => s.Length):0} s, {windows.Count} windows, language {voices.Language(null)} ({string.Join(", ", voices.Languages.Select(l => $"{l.Code} {l.P:0.00}"))})");
        return windows.Count == 0 ? new Transcript(string.Empty, new List<Word>()) : await FilmVoices.ListenAsync(engine, audio, windows, Path.Combine(work, "run"), voices.Language(language), prompt, toEnglish, null, CancellationToken.None);
    }

    /// <summary>film &lt;folder&gt; &lt;audio.wav&gt; &lt;language&gt; &lt;names&gt; &lt;out.json&gt; [speed] [translate] [words=&lt;list&gt;].</summary>
    public static async Task<int> RunAsync(string[] a)
    {
        var dir = Path.GetFullPath(a[1]);
        var audio = Path.GetFullPath(a[2]);
        var language = a[3];
        var large = Path.Combine(dir, "large.bin");
        var speed = a.Length > 6 ? a[6] : "balanced";
        var written = a.Contains("translate") ? "en" : language;
        var toEnglish = a.Contains("translate");
        var binary = Path.Combine(dir, OperatingSystem.IsWindows() ? "whisper-cli.exe" : "whisper-cli");
        var engine = new WhisperCppEngine(binary, Path.Combine(dir, "turbo.bin"), Path.Combine(dir, "vad.bin"), Environment.ProcessorCount, speed, "cpu", null, speed == "accurate" && File.Exists(large) ? large : null);
        var work = Path.Combine(Path.GetTempPath(), "film-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(work);
        var watch = Stopwatch.StartNew();
        void Step(string what)
        {
            Console.WriteLine($"  {watch.Elapsed.TotalSeconds,5:0} s  {what}");
        }

        var heard = await ListenAsync(engine, audio, language, a[4], work, toEnglish);
        var words = Segmenter.Clean(heard.Words);
        Step($"heard {words.Count} words");
        var terms = a[4].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var list = a.FirstOrDefault(x => x.StartsWith("words=", StringComparison.Ordinal));
        var known = list is null ? null : SpellFix.Load(list[6..]);
        var vocabulary = known is null ? null : new Vocabulary(known, terms);
        var steps = new Dictionary<string, List<Word>> { ["listen"] = words };
        var (filled, found) = await GapFill.RunAsync(engine, audio, words, language, toEnglish, work, CancellationToken.None, m => Console.WriteLine("    gap " + m), vocabulary, voices: Voices);
        words = filled;
        steps["gaps"] = words;
        Step($"silences heard again: {found} lines");
        words = WordPlacement.Fix(words, WavAudio.Energy(audio, WavAudio.Read(audio)), out var moved);
        Step($"words put back: {moved}");
        words = GlossaryFixer.Fix(words, terms, out _, vocabulary);
        var check = await LanguageCheck.RunAsync(engine, audio, words, language, written, true, work, CancellationToken.None, m => Console.WriteLine("    check " + m), vocabulary);
        Step($"heard again {check.Recovered}, other languages: " + string.Join(", ", check.Foreign.Select(f => $"{f.Start:0.0}-{f.End:0.0} '{f.Language}'")));
        words = GlossaryFixer.Fix(Hallucinations.Remove(check.Words), terms, out _, vocabulary, m => Console.WriteLine("    name " + m));
        if (known is not null)
        {
            words = SpellFix.Fix(GlossaryFixer.Unify(words, vocabulary!, out _), known, terms, out _, m => Console.WriteLine("    word " + m));
        }

        words = Accents.Fix(words, written, out _);
        steps["final"] = words;
        var cues = ForeignLabels.Insert(Segmenter.Build(words, new SubtitleRules(), written), check.Foreign.Select(f => (f.Start, f.End, ForeignLabels.Text(written, f.Language))), new SubtitleRules());
        await File.WriteAllTextAsync(a[5], JsonSerializer.Serialize(new
        {
            seconds = watch.Elapsed.TotalSeconds,
            steps = steps.ToDictionary(s => s.Key, s => s.Value.Select(w => new object[] { w.Start, w.End, w.Text, w.P }).ToList()),
            srt = SubtitleWriter.Srt(cues),
        }));
        Directory.Delete(work, true);
        return 0;
    }
}
