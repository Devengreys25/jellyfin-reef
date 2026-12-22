using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Engines;

/// <summary>whisper.cpp on this server: downloaded by Scribe, or installed by you.</summary>
public sealed class WhisperCppEngine : ISpeechEngine
{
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
        _threads = threads > 0 ? threads : Math.Max(1, Environment.ProcessorCount / 2);
        _speed = speed ?? "balanced";
        _beam = Beam(speed);
        _translateModel = translateModel;
        _accurateModel = accurateModel;
        Device = device;
        _gpu = device.StartsWith("gpu", StringComparison.Ordinal);
    }

    /// <summary>Gets the processor threads it uses.</summary>
    public int Threads => _threads;

    /// <summary>The same engine with another number of threads.</summary>
    /// <param name="threads">Threads.</param>
    /// <returns>The engine.</returns>
    public WhisperCppEngine WithThreads(int threads) => new(_binary, _model, _vadModel, Math.Max(1, threads), _speed, Device, _translateModel, _accurateModel);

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

    /// <summary>Gets the voice detection settings: threshold 0.45 (whisper.cpp: 0.5), 250 ms kept around speech (30).</summary>
    public static string[] VadOptions { get; } = ["-vt", "0.45", "-vp", "250"];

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
    public Task<Transcript> TranscribeAsync(string audioPath, string? language, string prompt, bool toEnglish, IProgress<double>? progress, CancellationToken ct)
        => ListenAsync(audioPath, language, prompt, toEnglish, fresh: false, progress, ct);

    /// <summary>
    /// Listens to a short stretch again from scratch: the language forced, no memory of the text before and no hint.
    /// After a scene in another language Whisper can go on writing in that language over normal dialogue; heard
    /// on its own, the stretch comes out in the right language.
    /// </summary>
    /// <param name="audioPath">The stretch.</param>
    /// <param name="language">The language to write.</param>
    /// <param name="toEnglish">Translate into English.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The words.</returns>
    public Task<Transcript> ListenFreshAsync(string audioPath, string language, bool toEnglish, CancellationToken ct)
        => ListenAsync(audioPath, language, string.Empty, toEnglish, fresh: true, null, ct);

    /// <summary>Which language a stretch of audio is in, as Whisper hears it.</summary>
    /// <param name="audioPath">The stretch (16 kHz mono WAV).</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The language code and how sure Whisper is (0 to 1); empty code if it couldn't tell.</returns>
    public async Task<(string Code, double P)> DetectLanguageAsync(string audioPath, CancellationToken ct)
    {
        var args = new List<string> { "-m", _model, "-f", audioPath, "-dl", "-t", _threads.ToString(CultureInfo.InvariantCulture) };
        if (!_gpu)
        {
            args.Add("-ng");
        }

        var (_, log, _) = await RunAsync(args, null, null, ct).ConfigureAwait(false);
        return DetectedLanguage(log);
    }

    /// <summary>Reads "auto-detected language: fr (p = 0.998919)" from whisper-cli's log.</summary>
    /// <param name="log">The log.</param>
    /// <returns>Code and probability; empty code if not found.</returns>
    public static (string Code, double P) DetectedLanguage(string log)
    {
        var m = System.Text.RegularExpressions.Regex.Match(log, @"auto-detected language:\s*([a-z]{2,3})\s*\(p\s*=\s*([0-9.]+)\)");
        return m.Success && double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var pr) ? (m.Groups[1].Value, pr) : (string.Empty, 0);
    }

    private async Task<Transcript> ListenAsync(string audioPath, string? language, string prompt, bool toEnglish, bool fresh, IProgress<double>? progress, CancellationToken ct)
    {
        var outBase = Path.Combine(Path.GetDirectoryName(audioPath)!, Path.GetFileNameWithoutExtension(audioPath) + ".whisper");
        // A second listen of a short stretch always gets the most careful search: it costs little there.
        var beam = (fresh ? 5 : _beam).ToString(CultureInfo.InvariantCulture);

        // large-v3 (not turbo) makes fewer mistakes outside English: the accurate speed uses it for the whole film,
        // and every speed for second listens, when it is downloaded.
        var model = _accurateModel is not null && (fresh || _speed == "accurate") ? _accurateModel : _model;

        // large-v3-turbo was trained without translation: for English use a model that can, when it is there.
        if (toEnglish && model.Contains("turbo", StringComparison.OrdinalIgnoreCase) && _translateModel is not null)
        {
            model = _translateModel;
        }

        // -ojf: full JSON, with how sure Whisper is of every token (used to find stretches in other languages).
        var args = new List<string> { "-m", model, "-f", audioPath, "-l", string.IsNullOrEmpty(language) ? "auto" : language, "-t", _threads.ToString(CultureInfo.InvariantCulture), "-ojf", "-of", outBase, "-ml", "1", "-sow", "-np", "-pp", "-bs", beam, "-bo", beam };
        // A fresh listen gets no hint and no text from before: a short stretch is a single window for Whisper.
        args.AddRange(Retries(_speed));
        if (!_gpu)
        {
            args.Add("-ng");
        }

        if (!fresh && !string.IsNullOrWhiteSpace(prompt))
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

            // Speech under music is quieter: hear it from a little lower, and keep a quarter of a second around
            // every stretch of voice, so the first and last words aren't clipped.
            args.AddRange(VadOptions);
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
    private async Task<(int Code, string Log, string? Json)> RunAsync(IEnumerable<string> args, IProgress<double>? progress, string? jsonPath, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(_binary)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(_binary) ?? string.Empty,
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
