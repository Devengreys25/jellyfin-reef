using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Echo.Text;

namespace Jellyfin.Plugin.Echo.Engines;

/// <summary>whisper.cpp on this server: downloaded by Echo, or installed by you.</summary>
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

    /// <summary>Initializes a new instance of the <see cref="WhisperCppEngine"/> class.</summary>
    /// <param name="binary">Path of whisper-cli.</param>
    /// <param name="model">Path of the model.</param>
    /// <param name="vadModel">Path of the voice detection model, if present.</param>
    /// <param name="threads">Threads (0: half of the processors).</param>
    /// <param name="speed">fast, balanced or accurate.</param>
    /// <param name="device">"cpu", or "gpu:&lt;name&gt;" when this binary runs on a graphics card.</param>
    /// <param name="translateModel">A model that can translate into English (turbo can't), if downloaded.</param>
    public WhisperCppEngine(string binary, string model, string? vadModel, int threads, string speed, string device, string? translateModel = null)
    {
        _binary = binary;
        _model = model;
        _vadModel = vadModel;
        _threads = threads > 0 ? threads : Math.Max(1, Environment.ProcessorCount / 2);
        _speed = speed ?? "balanced";
        _beam = Beam(speed);
        _translateModel = translateModel;
        Device = device;
        _gpu = device.StartsWith("gpu", StringComparison.Ordinal);
    }

    /// <summary>Gets the processor threads it uses.</summary>
    public int Threads => _threads;

    /// <summary>The same engine with another number of threads.</summary>
    /// <param name="threads">Threads.</param>
    /// <returns>The engine.</returns>
    public WhisperCppEngine WithThreads(int threads) => new(_binary, _model, _vadModel, Math.Max(1, threads), _speed, Device, _translateModel);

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
        var psi = new ProcessStartInfo(_binary)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(_binary) ?? string.Empty,
        };
        var beam = _beam.ToString(CultureInfo.InvariantCulture);
        // large-v3-turbo was trained without translation: for English use a model that can, when it is there.
        var model = toEnglish && _model.Contains("turbo", StringComparison.OrdinalIgnoreCase) && _translateModel is not null ? _translateModel : _model;
        foreach (var a in new[] { "-m", model, "-f", audioPath, "-l", string.IsNullOrEmpty(language) ? "auto" : language, "-t", _threads.ToString(CultureInfo.InvariantCulture), "-oj", "-of", outBase, "-ml", "1", "-sow", "-np", "-pp", "-bs", beam, "-bo", beam })
        {
            psi.ArgumentList.Add(a);
        }

        foreach (var a in Retries(_speed))
        {
            psi.ArgumentList.Add(a);
        }

        if (!_gpu)
        {
            psi.ArgumentList.Add("-ng");
        }

        if (!string.IsNullOrWhiteSpace(prompt))
        {
            psi.ArgumentList.Add("--prompt");
            psi.ArgumentList.Add(prompt);
        }

        if (toEnglish)
        {
            psi.ArgumentList.Add("-tr");
        }

        if (!string.IsNullOrEmpty(_vadModel) && File.Exists(_vadModel))
        {
            psi.ArgumentList.Add("--vad");
            psi.ArgumentList.Add("-vm");
            psi.ArgumentList.Add(_vadModel);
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
                if (err.Count > 20)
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

        var json = outBase + ".json";
        if (p.ExitCode != 0 || !File.Exists(json))
        {
            string tail;
            lock (err)
            {
                tail = string.Join('\n', err);
            }

            throw new InvalidOperationException("whisper.cpp failed (" + p.ExitCode + "): " + Last(tail));
        }

        try
        {
            return Parse(await File.ReadAllTextAsync(json, ct).ConfigureAwait(false));
        }
        finally
        {
            File.Delete(json);
        }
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

                words.Add(new Word(from, to, text.Trim()));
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
