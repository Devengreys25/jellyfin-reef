using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Engines;

/// <summary>whisper.cpp on this server: downloaded by Scribe, or installed by you.</summary>
public sealed class WhisperCppEngine : ISpeechEngine
{
    /// <summary>How voice-like a moment must be to be listened to, 0 to 1 (whisper.cpp's own default is 0.5).</summary>
    public const string VoiceThreshold = "0.15";

    // Files in one run: enough that loading the model weighs nothing, few enough for the length Windows allows a command.
    private const int MostFiles = 200;

    // "main: processing 'check-3.wav' (...)" comes before what is said of each file.
    private const string Processing = ": processing '";

    private static readonly System.Text.RegularExpressions.Regex VoiceLine = new(@"VAD segment \d+: start = ([0-9.]+), end = ([0-9.]+)", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private readonly string _binary;
    private readonly string _model;
    private readonly string? _vadModel;
    private readonly int _threads;
    private readonly int _beam;
    private readonly bool _gpu;
    private readonly string _speed;
    private readonly string? _translateModel;
    private readonly string? _accurateModel;

    /// <summary>Initializes a new instance of the <see cref="WhisperCppEngine"/> class.</summary>
    /// <param name="binary">Path of whisper-cli.</param>
    /// <param name="model">Path of the model.</param>
    /// <param name="vadModel">Path of the voice detection model, if present.</param>
    /// <param name="threads">Threads (0: half of the processors).</param>
    /// <param name="speed">fast, balanced or accurate.</param>
    /// <param name="device">"cpu", or "gpu:&lt;name&gt;" when this binary runs on a graphics card.</param>
    /// <param name="translateModel">A model that can translate into English (turbo can't), if downloaded.</param>
    /// <param name="accurateModel">large-v3, if downloaded: used for the whole film at the accurate speed, and for second listens.</param>
    public WhisperCppEngine(string binary, string model, string? vadModel, int threads, string speed, string device, string? translateModel = null, string? accurateModel = null)
    {
        _binary = binary;
        _model = model;
        _vadModel = vadModel;
        _threads = ThreadsFor(threads);
        _speed = speed ?? "balanced";
        _beam = Beam(speed);
        _translateModel = translateModel;
        _accurateModel = accurateModel;
        Device = device;
        _gpu = device.StartsWith("gpu", StringComparison.Ordinal);
    }

    /// <summary>How long whisper.cpp says it took to read half a minute, from its log.</summary>
    /// <param name="log">What it wrote at the end.</param>
    /// <returns>Seconds, or null when it doesn't say.</returns>
    public static double? Encoding(string log)
        => Regex.Match(log, @"encode time =\s*([\d.]+) ms /\s*(\d+) runs") is { Success: true } m && double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ms) && int.TryParse(m.Groups[2].Value, out var runs) && runs > 0 && ms > 0
            ? ms / 1000 / runs : null;

    /// <summary>Whether the processor is clearly faster than the graphics card: a little isn't enough, the card leaves it free for the rest.</summary>
    /// <param name="processor">Seconds it takes.</param>
    /// <param name="card">Seconds the card takes.</param>
    /// <returns>True to use the processor.</returns>
    public static bool ProcessorWins(double processor, double card) => processor < card * 0.8;

    /// <summary>The processor threads used for a setting.</summary>
    /// <param name="threads">The setting (0: half of the processors).</param>
    /// <returns>Threads.</returns>
    public static int ThreadsFor(int threads) => threads > 0 ? threads : Math.Max(1, Environment.ProcessorCount / 2);

    /// <summary>Gets the processor threads it uses.</summary>
    public int Threads => _threads;

    /// <summary>
    /// Gets or sets how much of its half minute Whisper reads for a short file heard on its own, in fiftieths of a
    /// second (1500: all of it), given its length in seconds and the model. A line heard again is a few seconds of voice and
    /// the rest is empty. Measured on 28 lines of a film (talk, battle, whispers, other languages) with turbo and
    /// large-v3: 20 seconds instead of 30 take half the time, with the same words. Less than that and it starts to say the same sentence twice.
    /// </summary>
    public Func<double, string, int> Reads { get; set; } = (seconds, model) => seconds <= 12 && (model.Contains("turbo", StringComparison.OrdinalIgnoreCase) || model.Contains("large-v3", StringComparison.OrdinalIgnoreCase)) ? 1024 : 1500;

    /// <summary>Gets or sets what was heard in the clips of this film in earlier jobs, if anything is kept.</summary>
    public ClipMemory? Memory { get; set; }

    /// <summary>Gets or sets the engine that listens in Whisper's place, in the languages it knows: Whisper is left with finding the
    /// voices and telling languages apart.</summary>
    public ParakeetEngine? Instead { get; set; }

    /// <summary>Gets or sets how long it takes to say which language is spoken in a window, in seconds, where it is known.</summary>
    public double? AskSeconds { get; set; }

    /// <summary>Gets what asking for the language costs against hearing a window: less than hearing it with the same engine,
    /// much more than hearing it with one ten times as fast.</summary>
    public double AskCost => Instead is null ? Jobs.JobClock.Ask : Math.Clamp((AskSeconds ?? 10) / Jobs.JobClock.EarSeconds, Jobs.JobClock.Ask / 3, 12);

    /// <summary>The same engine with another number of threads.</summary>
    /// <param name="threads">Threads.</param>
    /// <returns>The engine.</returns>
    public WhisperCppEngine WithThreads(int threads) => new(_binary, _model, _vadModel, Math.Max(1, threads), _speed, Device, _translateModel, _accurateModel) { Reads = Reads, Memory = Memory, Instead = Instead?.WithThreads(threads), AskSeconds = AskSeconds };

    /// <summary>
    /// How hard Whisper tries again on a sentence it isn't sure of (music, noise). It can repeat a sentence up to five
    /// times at higher "temperature", and a long memory of the text before can lock it into repeating itself.
    /// Fast: no retries; balanced: fewer, larger steps; accurate: whisper.cpp's own way. All keep a shorter memory.
    /// </summary>
    /// <param name="speed">fast, balanced or accurate.</param>
    /// <returns>Extra whisper-cli options.</returns>
    public static string[] Retries(string? speed) => speed switch
    {
        "fast" => ["-nf", "-mc", "64"],
        "accurate" => ["-mc", "128"],
        _ => ["-tpi", "0.4", "-mc", "64"],
    };

    /// <inheritdoc />
    public string AudioFormat => "wav";

    /// <inheritdoc />
    public string Device { get; }

    /// <summary>
    /// Candidates kept while decoding. whisper-cli keeps 5 by default; 1 (greedy) is about twice as fast on a
    /// processor and makes a few more mistakes on hard audio; 3 is close to 5 for much less work.
    /// </summary>
    /// <param name="speed">fast, balanced or accurate.</param>
    /// <returns>Beam size.</returns>
    public static int Beam(string? speed) => speed switch
    {
        "fast" => 1,
        "accurate" => 5,
        _ => 3,
    };

    /// <summary>Reads "progress = NN%" from whisper-cli's output.</summary>
    /// <param name="line">A line of its error output.</param>
    /// <returns>0 to 1, or null.</returns>
    public static double? ProgressOf(string line)
    {
        var i = line.IndexOf("progress =", StringComparison.Ordinal);
        if (i < 0)
        {
            return null;
        }

        var digits = line[(i + 10)..].Trim().TrimEnd('%').Trim();
        return int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? Math.Clamp(n / 100.0, 0, 1) : null;
    }

    /// <inheritdoc />
    public async Task<Transcript> TranscribeAsync(string audioPath, string? language, string prompt, bool toEnglish, IProgress<double>? progress, CancellationToken ct)
    {
        var outBase = Path.Combine(Path.GetDirectoryName(audioPath)!, Path.GetFileNameWithoutExtension(audioPath) + ".whisper");
        var beam = _beam.ToString(CultureInfo.InvariantCulture);
        var model = ModelFor(toEnglish, false);

        // -ojf: full JSON, with how sure Whisper is of every token (used to find stretches in other languages).
        // -sns: no sound marks ("*groans*", "[music]", dashes before a new speaker), as Whisper itself does by default.
        var args = new List<string> { "-m", model, "-f", audioPath, "-l", string.IsNullOrEmpty(language) ? "auto" : language, "-t", _threads.ToString(CultureInfo.InvariantCulture), "-ojf", "-of", outBase, "-ml", "1", "-sow", "-sns", "-np", "-pp", "-bs", beam, "-bo", beam };
        args.AddRange(Retries(_speed));
        if (!_gpu)
        {
            args.Add("-ng");
        }

        if (!string.IsNullOrWhiteSpace(prompt))
        {
            args.Add("--prompt");
            args.Add(prompt);
        }

        if (toEnglish)
        {
            args.Add("-tr");
        }

        if (!string.IsNullOrEmpty(_vadModel) && File.Exists(_vadModel))
        {
            args.Add("--vad");
            args.Add("-vm");
            args.Add(_vadModel);
        }

        var (code, log, json) = await RunAsync(args, progress, outBase + ".json", ct).ConfigureAwait(false);
        if (code != 0 || json is null)
        {
            throw new InvalidOperationException("whisper.cpp failed (" + code + "): " + Last(log));
        }

        return Parse(json);
    }

    /// <summary>Runs whisper-cli at low priority.</summary>
    /// <returns>Exit code, the last lines of its log, and the JSON it wrote (if asked and written).</returns>

    /// <summary>
    /// Where there are voices in each part of a film, from whisper.cpp's voice detection, and which language Whisper
    /// hears in them. The threshold is low on purpose: a voice under music or a whisper scores little, and hearing a
    /// moment of music costs nothing (on a film's music alone Whisper wrote only the words of a song in it), while a
    /// voice left out is a line lost.
    /// </summary>
    /// <param name="folder">Folder of the parts.</param>
    /// <param name="files">File names in it (16 kHz mono WAV).</param>
    /// <param name="ct">Cancellation.</param>
    /// <param name="progress">How much is done, 0 to 1.</param>
    /// <returns>For each part its voices, the language and how sure Whisper is of it; null when this whisper.cpp can't say.</returns>
    public async Task<List<(List<Stretch> Voices, string Code, double P)>?> VoicesAsync(string folder, IReadOnlyList<string> files, CancellationToken ct, IProgress<double>? progress = null)
    {
        if (string.IsNullOrEmpty(_vadModel) || !File.Exists(_vadModel))
        {
            return null;
        }

        // Asking only for the language (-dl) runs the voice detection on everything and Whisper on one window a part.
        var args = new List<string> { "-m", Path.GetFullPath(_model), "-dl", "-t", _threads.ToString(CultureInfo.InvariantCulture), "--vad", "-vm", Path.GetFullPath(_vadModel), "-vt", VoiceThreshold, "-vp", "0" };
        if (!_gpu)
        {
            args.Add("-ng");
        }

        foreach (var f in files)
        {
            args.AddRange(["-f", f]);
        }

        var parts = files.Select(_ => (Voices: new List<Stretch>(), Code: string.Empty, P: 0.0, Seen: false)).ToList();
        var current = -1;
        void Line(string text)
        {
            if (text.Contains(Processing, StringComparison.Ordinal))
            {
                current++;
                return;
            }

            if (current < 0 || current >= parts.Count)
            {
                return;
            }

            var part = parts[current];
            var m = VoiceLine.Match(text);
            if (m.Success)
            {
                part.Voices.Add(new Stretch(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)));
            }
            else if (text.Contains("Final speech segments", StringComparison.Ordinal))
            {
                part.Seen = true;
            }
            else if (text.Contains("auto-detected language", StringComparison.Ordinal))
            {
                (part.Code, part.P) = DetectedLanguage(text);
                progress?.Report((current + 1.0) / files.Count);
            }

            parts[current] = part;
        }

        var (exit, log, _) = await RunAsync(args, null, null, ct, folder, Line).ConfigureAwait(false);
        if (exit != 0)
        {
            throw new InvalidOperationException("whisper.cpp failed (" + exit + "): " + Last(log));
        }

        return parts.All(p => p.Seen) ? parts.Select(p => (VoiceWindows.Merge(p.Voices), p.Code, p.P)).ToList() : null;
    }

    /// <summary>Listens to several short files in one run (the model is loaded once), each on its own.</summary>
    /// <param name="folder">Their folder.</param>
    /// <param name="files">File names in it, at most half a minute each.</param>
    /// <param name="language">The language to write, or null to let Whisper tell.</param>
    /// <param name="prompt">Names and context that help spelling, given to every file.</param>
    /// <param name="toEnglish">Translate into English.</param>
    /// <param name="fresh">A second listen: the most careful search, and the accurate model when it is there.</param>
    /// <param name="progress">How much is done, 0 to 1.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>What was heard in each file, in order.</returns>
    public async Task<List<Transcript>> TranscribeManyAsync(string folder, IReadOnlyList<string> files, string? language, string prompt, bool toEnglish, bool fresh, IProgress<double>? progress, CancellationToken ct)
    {
        if (Instead is { } other && !toEnglish && ParakeetEngine.Knows(language))
        {
            return await other.HearAsync(folder, files, language!, fresh ? Memory : null, progress, ct).ConfigureAwait(false);
        }

        var result = new Transcript[files.Count];
        var finished = 0;

        // Files of about the same length go together: how much Whisper reads of each is one setting for the whole run.
        var reads = files.Select(f => fresh ? Math.Clamp(Reads(WavAudio.Read(Path.Combine(folder, f)).Seconds, Path.GetFileName(ModelFor(toEnglish, fresh))), 128, 1500) : 1500).ToList();

        // Clips already heard this same way in an earlier job (or before a stop) need no hearing.
        var keys = fresh && Memory is not null
            ? files.Select((f, i) => ClipMemory.Key(Path.Combine(folder, f), string.Join('|', How(ModelFor(toEnglish, fresh)), language, prompt, toEnglish, reads[i]))).ToList()
            : null;
        for (var i = 0; keys is not null && i < files.Count; i++)
        {
            result[i] = Memory!.Heard(keys[i])!;
            finished += result[i] is null ? 0 : 1;
        }

        if (finished > 0)
        {
            progress?.Report((double)finished / files.Count);
        }

        foreach (var group in Enumerable.Range(0, files.Count).Where(i => result[i] is null).GroupBy(i => reads[i]).SelectMany(g => g.Chunk(MostFiles)))
        {
            var beam = (fresh ? 5 : _beam).ToString(CultureInfo.InvariantCulture);
            var args = new List<string> { "-m", Path.GetFullPath(ModelFor(toEnglish, fresh)), "-l", string.IsNullOrEmpty(language) ? "auto" : language, "-t", _threads.ToString(CultureInfo.InvariantCulture), "-ojf", "-ml", "1", "-sow", "-sns", "-np", "-bs", beam, "-bo", beam };

            // Every file is a window of its own: no text from before to lead it astray, and the whole prompt (up to
            // 224 tokens) reaches each one. One long file only got the last 64 tokens of it, in its first half minute.
            args.AddRange(_speed switch { "fast" => ["-nf"], "accurate" => [], _ => new[] { "-tpi", "0.4" } });
            args.AddRange(["-mc", "224"]);
            if (reads[group[0]] < 1500)
            {
                args.AddRange(["-ac", reads[group[0]].ToString(CultureInfo.InvariantCulture)]);
            }

            if (!_gpu)
            {
                args.Add("-ng");
            }

            if (!string.IsNullOrWhiteSpace(prompt))
            {
                args.AddRange(["--prompt", prompt]);
            }

            if (toEnglish)
            {
                args.Add("-tr");
            }

            foreach (var f in group.Select(i => files[i]))
            {
                File.Delete(Path.Combine(folder, f + ".json"));
                args.AddRange(["-f", f, "-of", f]);
            }

            var done = finished;
            void Line(string text)
            {
                if (text.Contains("saving output to", StringComparison.Ordinal))
                {
                    progress?.Report((double)Interlocked.Increment(ref done) / files.Count);
                }
            }

            // What is written so far counts even if the job is stopped here.
            void Take()
            {
                foreach (var i in group)
                {
                    var json = Path.Combine(folder, files[i] + ".json");
                    if (!File.Exists(json))
                    {
                        continue;
                    }

                    result[i] = Parse(File.ReadAllText(json));
                    File.Delete(json);
                    if (keys is not null)
                    {
                        Memory!.Put(keys[i], result[i]);
                    }
                }

                if (keys is not null)
                {
                    Memory!.Save();
                }
            }

            int code;
            string log;
            try
            {
                (code, log, _) = await RunAsync(args, null, null, ct, folder, Line).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (keys is not null)
            {
                try
                {
                    Take();
                }
                catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException or InvalidOperationException)
                {
                    // The last one was half written.
                    Memory!.Save();
                }

                throw;
            }

            if (code != 0)
            {
                throw new InvalidOperationException("whisper.cpp failed (" + code + "): " + Last(log));
            }

            Take();
            finished += group.Length;
            foreach (var i in group)
            {
                result[i] ??= new Transcript(string.Empty, new List<Word>());
            }
        }

        return result.ToList();
    }

    /// <summary>Which language each of several short files is in, in one run.</summary>
    /// <param name="folder">Their folder.</param>
    /// <param name="files">File names in it.</param>
    /// <param name="ct">Cancellation.</param>
    /// <param name="progress">How much is done, 0 to 1.</param>
    /// <returns>Code and how sure Whisper is, for each file; empty code where it couldn't tell.</returns>
    public async Task<List<(string Code, double P)>> DetectManyAsync(string folder, IReadOnlyList<string> files, CancellationToken ct, IProgress<double>? progress = null)
    {
        var found = files.Select(_ => (Code: string.Empty, P: 0.0)).ToList();
        var keys = Memory is null ? null : files.Select(f => ClipMemory.Key(Path.Combine(folder, f), How(_model) + "|which language")).ToList();
        var left = new List<int>();
        for (var i = 0; i < files.Count; i++)
        {
            if (keys is not null && Memory!.Language(keys[i]) is { } told)
            {
                found[i] = told;
            }
            else
            {
                left.Add(i);
            }
        }

        var known = files.Count - left.Count;
        if (known > 0)
        {
            progress?.Report((double)known / files.Count);
        }

        for (var at = 0; at < left.Count; at += MostFiles)
        {
            var count = Math.Min(MostFiles, left.Count - at);
            var args = new List<string> { "-m", Path.GetFullPath(_model), "-dl", "-t", _threads.ToString(CultureInfo.InvariantCulture) };
            if (!_gpu)
            {
                args.Add("-ng");
            }

            for (var k = 0; k < count; k++)
            {
                args.AddRange(["-f", files[left[at + k]]]);
            }

            var current = -1;
            void Line(string text)
            {
                if (text.Contains(Processing, StringComparison.Ordinal))
                {
                    current++;
                }
                else if (current >= 0 && current < count && text.Contains("auto-detected language", StringComparison.Ordinal))
                {
                    var i = left[at + current];
                    found[i] = DetectedLanguage(text);
                    if (keys is not null)
                    {
                        Memory!.Put(keys[i], found[i].Code, found[i].P);
                    }

                    progress?.Report((known + at + current + 1.0) / files.Count);
                }
            }

            int code;
            string log;
            try
            {
                (code, log, _) = await RunAsync(args, null, null, ct, folder, Line).ConfigureAwait(false);
            }
            finally
            {
                Memory?.Save();
            }

            if (code != 0)
            {
                throw new InvalidOperationException("whisper.cpp failed (" + code + "): " + Last(log));
            }
        }

        return found;
    }

    // What decides what comes out of a clip, besides the clip: the engine, the model and how hard it looks.
    private string How(string model) => string.Join('|', new FileInfo(_binary) is { Exists: true } b ? b.Length : 0, Path.GetFileName(model), _speed);

    // large-v3 (not turbo) makes fewer mistakes outside English: the accurate speed uses it for the whole film, and
    // every speed for second listens, when it is downloaded. Turbo was trained without translation: for English use a
    // model that can, when it is there.
    private string ModelFor(bool toEnglish, bool fresh)
    {
        var model = _accurateModel is not null && (fresh || _speed == "accurate") ? _accurateModel : _model;
        return toEnglish && model.Contains("turbo", StringComparison.OrdinalIgnoreCase) && _translateModel is not null ? _translateModel : model;
    }

    /// <summary>Reads "auto-detected language: fr (p = 0.998919)" from whisper-cli's log.</summary>
    /// <param name="log">The log.</param>
    /// <returns>Code and probability; empty code if not found.</returns>
    public static (string Code, double P) DetectedLanguage(string log)
    {
        var m = System.Text.RegularExpressions.Regex.Match(log, @"auto-detected language:\s*([a-z]{2,3})\s*\(p\s*=\s*([0-9.]+)\)");
        return m.Success && double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var pr) ? (m.Groups[1].Value, pr) : (string.Empty, 0);
    }

    private async Task<(int Code, string Log, string? Json)> RunAsync(IEnumerable<string> args, IProgress<double>? progress, string? jsonPath, CancellationToken ct, string? folder = null, Action<string>? line = null)
    {
        var psi = new ProcessStartInfo(File.Exists(_binary) ? Path.GetFullPath(_binary) : _binary)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = folder ?? Path.GetDirectoryName(_binary) ?? string.Empty,
        };
        foreach (var a in args)
        {
            psi.ArgumentList.Add(a);
        }

        using var p = new Process { StartInfo = psi };
        var err = new Queue<string>();
        p.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null)
            {
                return;
            }

            if (ProgressOf(e.Data) is double done)
            {
                progress?.Report(done);
                return;
            }

            line?.Invoke(e.Data);
            lock (err)
            {
                err.Enqueue(e.Data);
                if (err.Count > 40)
                {
                    err.Dequeue();
                }
            }
        };
        p.OutputDataReceived += (_, _) => { };
        p.Start();
        try
        {
            p.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (Exception)
        {
            // Not allowed on some systems: keep the normal priority.
        }

        p.BeginErrorReadLine();
        p.BeginOutputReadLine();
        try
        {
            await p.WaitForExitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                p.Kill(true);
            }
            catch (InvalidOperationException)
            {
            }

            throw;
        }

        string log;
        lock (err)
        {
            log = string.Join('\n', err);
        }

        string? json = null;
        if (jsonPath is not null && File.Exists(jsonPath))
        {
            json = await File.ReadAllTextAsync(jsonPath, ct).ConfigureAwait(false);
            File.Delete(jsonPath);
        }

        return (p.ExitCode, log, json);
    }

    /// <summary>Reads whisper.cpp's JSON output (one segment per word, with -ml 1 -sow).</summary>
    /// <param name="json">The JSON.</param>
    /// <returns>The transcript.</returns>
    public static Transcript Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var lang = root.TryGetProperty("result", out var r) && r.TryGetProperty("language", out var l) ? l.GetString() : null;
        var words = new List<Word>();
        if (root.TryGetProperty("transcription", out var tr))
        {
            foreach (var seg in tr.EnumerateArray())
            {
                var text = seg.TryGetProperty("text", out var t) ? t.GetString() ?? string.Empty : string.Empty;
                if (!seg.TryGetProperty("offsets", out var o))
                {
                    continue;
                }

                var from = o.GetProperty("from").GetDouble() / 1000.0;
                var to = o.GetProperty("to").GetDouble() / 1000.0;
                if (text.Trim().Length == 0 || text.Contains("[BLANK_AUDIO]", StringComparison.Ordinal))
                {
                    continue;
                }

                // How sure Whisper is of the word: the mean of its text tokens (special ones like [_BEG_] left out).
                double sum = 0;
                var count = 0;
                if (seg.TryGetProperty("tokens", out var tokens) && tokens.ValueKind == JsonValueKind.Array)
                {
                    foreach (var tk in tokens.EnumerateArray())
                    {
                        var tt = tk.TryGetProperty("text", out var tx) ? tx.GetString() ?? string.Empty : string.Empty;
                        if (tt.StartsWith("[_", StringComparison.Ordinal) || !tk.TryGetProperty("p", out var pv) || pv.ValueKind != JsonValueKind.Number)
                        {
                            continue;
                        }

                        sum += pv.GetDouble();
                        count++;
                    }
                }

                words.Add(new Word(from, to, text.Trim(), count > 0 ? sum / count : 1));
            }
        }

        return new Transcript(EngineText.Code(lang), words);
    }

    private static string Last(string s)
    {
        var lines = s.Trim().Split('\n');
        return string.Join(" ", lines[Math.Max(0, lines.Length - 3)..]).Trim();
    }
}
