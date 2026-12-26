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

    /// <summary>
    /// silences &lt;folder&gt; &lt;audio.wav&gt; &lt;language&gt; &lt;lines.json&gt; [words=&lt;list&gt;]: only the lines said aloud are given as heard;
    /// the whispered ones must come back when the silences are heard again. Of a stereo file the dialogue and the sides
    /// are taken with Scribe's own filters.
    /// </summary>
    public static async Task<int> SilencesAsync(string[] a)
    {
        var dir = Path.GetFullPath(a[1]);
        var audio = Path.GetFullPath(a[2]);
        var engine = new WhisperCppEngine(Path.Combine(dir, "whisper-cli"), Path.Combine(dir, "turbo.bin"), Path.Combine(dir, "vad.bin"), Environment.ProcessorCount, "balanced", "cpu");
        var work = Path.Combine(Path.GetTempPath(), "silences-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(work);
        string? sides = null;
        if (WavAudio.Read(audio).Channels == 2)
        {
            foreach (var (name, filter) in new[] { ("middle.wav", AudioFocus.Filter(2)!), ("beside.wav", AudioFocus.Sides(2)!) })
            {
                using var ffmpeg = Process.Start("ffmpeg", ["-y", "-loglevel", "error", "-i", audio, "-af", filter, "-ac", "1", "-ar", "16000", "-c:a", "pcm_s16le", Path.Combine(work, name)]);
                await ffmpeg.WaitForExitAsync();
                if (ffmpeg.ExitCode != 0)
                {
                    throw new InvalidOperationException("ffmpeg failed: " + filter);
                }
            }

            audio = Path.Combine(work, "middle.wav");
            sides = Path.Combine(work, "beside.wav");
        }

        var lines = JsonSerializer.Deserialize<List<Said>>(await File.ReadAllTextAsync(a[4]), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var list = a.FirstOrDefault(x => x.StartsWith("words=", StringComparison.Ordinal));
        var known = list is null ? null : SpellFix.Load(list[6..]);
        var words = new List<Word>();
        foreach (var l in lines.Where(l => l.Kind == "talk"))
        {
            var texts = l.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            words.AddRange(texts.Select((x, i) => new Word(l.Start + ((l.End - l.Start) * i / texts.Length), l.Start + ((l.End - l.Start) * (i + 1) / texts.Length), x, 0.95)));
        }

        // "ear=program,model": the second engine beside Whisper.
        var beside = a.FirstOrDefault(x => x.StartsWith("ear=", StringComparison.Ordinal))?[4..].Split(',');
        var ear = beside is null ? null : new ParakeetEngine(beside[0], beside[1], 0);
        var first = await ListenAsync(engine, audio, a[3], string.Empty, work);
        string Between(IEnumerable<Word> l) => string.Join(' ', l.Where(w => lines.Any(x => x.Kind == "whispered" && w.Start < x.End + 0.5 && w.End > x.Start - 0.5)).Select(w => w.Text));
        Console.WriteLine("the first listen, there: " + Between(first.Words));
        Console.WriteLine($"stretches found by loudness alone: {GapFill.Gaps(words, GapFill.Loudness(audio)).Count}, voices: {string.Join(", ", Voices!.Select(v => $"{v.Start:0.0}-{v.End:0.0}"))}");
        double windows = 0;
        var watch = Stopwatch.StartNew();
        var (filled, found) = await GapFill.RunAsync(engine, audio, words, a[3], false, work, CancellationToken.None, m => Console.WriteLine("    " + m), known is null ? null : new Vocabulary(known, []), work: (_, all) => windows = all, voices: Voices, sides: sides, ear: ear);
        Console.WriteLine($"  {windows:0.0} windows of Whisper, {watch.Elapsed.TotalSeconds:0} s");
        Directory.Delete(work, true);
        var got = filled.Except(words).ToList();
        double all = 0, right = 0;
        foreach (var l in lines.Where(l => l.Kind == "whispered"))
        {
            var want = l.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => new Word(0, 0, x)).ToList();
            var near = got.Where(w => w.Start < l.End + 1 && w.End > l.Start - 1).ToList();
            var share = GapFill.Agreement(want, near);
            all += want.Count;
            right += share * want.Count;
            Console.WriteLine($"{l.Start,6:0.0}  {share:0%}  \"{l.Text}\"  got \"{string.Join(' ', near.Select(w => w.Text))}\"");
        }

        var extra = got.Count - right;
        var ok = right / all >= 0.4 && extra <= Math.Max(4, got.Count * 0.4);
        Console.WriteLine($"{found} lines, {right / all:0%} of the whispered words, {extra:0} words that nobody says -> {(ok ? "SILENCES OK" : "SILENCES FAILED")}");
        return ok ? 0 : 1;
    }

    /// <summary>
    /// short &lt;folder&gt; &lt;audio.wav&gt; &lt;language&gt; &lt;lines.json&gt; &lt;how much is read: 1500, 768, +2 (the length and two seconds)...&gt;:
    /// every line cut out and heard on its own, as the doubtful ones are; how long it takes and what comes out.
    /// </summary>
    public static async Task<int> ShortAsync(string[] a)
    {
        var dir = Path.GetFullPath(a[1]);
        var audio = Path.GetFullPath(a[2]);
        var engine = new WhisperCppEngine(Path.Combine(dir, "whisper-cli"), Path.Combine(dir, "turbo.bin"), Path.Combine(dir, "vad.bin"), Environment.ProcessorCount, "balanced", "cpu");
        var how = double.Parse(a[5].TrimStart('+'), System.Globalization.CultureInfo.InvariantCulture);
        engine.Reads = a[5][0] == '+' ? (s, _) => (int)Math.Ceiling((s + how) * 50 / 64) * 64 : (_, _) => (int)how;
        var wav = WavAudio.Read(audio);
        var work = Path.Combine(Path.GetTempPath(), "short-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(work);
        var lines = JsonSerializer.Deserialize<List<Said>>(await File.ReadAllTextAsync(a[4]), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        lines = lines.GroupBy(l => l.Kind).SelectMany(g => g.Take(4)).OrderBy(l => l.Start).ToList();
        var files = lines.Select((_, i) => i + ".wav").ToList();
        for (var i = 0; i < lines.Count; i++)
        {
            WavAudio.WriteSlice(audio, wav, Math.Max(0, lines[i].Start - 0.3), Math.Min(wav.Seconds, lines[i].End + 0.3), Path.Combine(work, files[i]));
        }

        var clock = System.Diagnostics.Stopwatch.StartNew();
        var said = await engine.TranscribeManyAsync(work, files, a[3], string.Empty, false, true, null, CancellationToken.None);
        clock.Stop();
        Directory.Delete(work, true);
        double all = 0, right = 0, extra = 0, sure = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            var got = Hallucinations.Remove(Segmenter.Clean(said[i].Words));
            var want = lines[i].Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => new Word(0, 0, x)).ToList();
            var share = want.Count == 0 ? 0 : GapFill.Agreement(want, got);
            if (lines[i].Kind is not ("foreign" or "invented"))
            {
                all += want.Count;
                right += share * want.Count;
                extra += Math.Max(0, got.Count - want.Count);
                sure += got.Count == 0 ? 0 : got.Average(w => w.P) * want.Count;
            }

            Console.WriteLine($"{lines[i].Kind,-15} {lines[i].End - lines[i].Start,4:0.0} s {share,5:0%} [{(got.Count == 0 ? 0 : got.Average(w => w.P)):0.00}] {string.Join(' ', got.Select(w => w.Text))}");
        }

        Console.WriteLine($"SHORT {a[5]}: {clock.Elapsed.TotalSeconds / lines.Count:0.0} s a line, {right / all:0.0%} of the words, {extra:0} too many, sure {sure / all:0.00}");
        return 0;
    }

    private sealed record Said(double Start, double End, string Kind, string Text);

    /// <summary>film &lt;folder&gt; &lt;audio.wav&gt; &lt;language&gt; &lt;names&gt; &lt;out.json&gt; [speed] [translate] [words=&lt;list&gt;] [ear=&lt;program&gt;,&lt;model&gt;] [phrases=&lt;table&gt;]:
    /// with the second engine, as on a server with both.</summary>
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
        var beside = a.FirstOrDefault(x => x.StartsWith("ear=", StringComparison.Ordinal))?[4..].Split(',');
        var ear = beside is null || toEnglish ? null : new ParakeetEngine(beside[0], beside[1], 0);
        List<Word>? also = null;
        if (ear is not null)
        {
            var other = engine.WithThreads(engine.Threads);
            other.Instead = ear;
            also = (await ListenAsync(other, audio, language, string.Empty, work)).Words;
            Step($"heard {also.Count} words by the second engine");
            var table = a.FirstOrDefault(x => x.StartsWith("phrases=", StringComparison.Ordinal));
            var joined = TwoEars.Join(GlossaryFixer.Fix(words, terms, out _, vocabulary), GlossaryFixer.Fix(Segmenter.Clean(also), terms, out _, vocabulary), vocabulary, m => Console.WriteLine("    join " + m), table is null ? null : Phrases.Load(table[8..]));
            words = joined.Words;
            Step($"{joined.Same} words the same in both, {joined.Changed} places put right, {joined.Added} words only the second heard");
        }

        double windows = 0;
        var (filled, found) = await GapFill.RunAsync(engine, audio, words, language, toEnglish, work, CancellationToken.None, m => Console.WriteLine("    gap " + m), vocabulary, voices: Voices, work: (done, _) => windows = done, ear: ear);
        Step($"windows for the silences: {windows:0.0}");
        words = filled;
        steps["gaps"] = words;
        Step($"silences heard again: {found} lines");
        words = WordRepair.Before(words, WavAudio.Energy(audio, WavAudio.Read(audio)), written, terms, known, out var moved, out _, m => Console.WriteLine("    before " + m));
        Step($"words put back: {moved}");
        var check = await LanguageCheck.RunAsync(engine, audio, words, language, written, true, work, CancellationToken.None, m => Console.WriteLine("    check " + m), vocabulary, (done, _) => windows = done, also);
        Step($"windows for the doubtful lines: {windows:0.0}");
        Step($"heard again {check.Recovered}, other languages: " + string.Join(", ", check.Foreign.Select(f => $"{f.Start:0.0}-{f.End:0.0} '{f.Language}'")));
        words = WordRepair.After(check.Words, written, terms, known, out _, out _, m => Console.WriteLine("    after " + m));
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
