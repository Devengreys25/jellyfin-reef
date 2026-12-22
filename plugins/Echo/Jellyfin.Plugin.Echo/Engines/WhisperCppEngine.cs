using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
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

    /// <summary>Initializes a new instance of the <see cref="WhisperCppEngine"/> class.</summary>
    /// <param name="binary">Path of whisper-cli.</param>
    /// <param name="model">Path of the model.</param>
    /// <param name="vadModel">Path of the voice detection model, if present.</param>
    /// <param name="threads">Threads (0: half of the processors).</param>
    public WhisperCppEngine(string binary, string model, string? vadModel, int threads)
    {
        _binary = binary;
        _model = model;
        _vadModel = vadModel;
        _threads = threads > 0 ? threads : Math.Max(1, Environment.ProcessorCount / 2);
    }

    /// <inheritdoc />
    public string AudioFormat => "wav";

    /// <inheritdoc />
    public async Task<Transcript> TranscribeAsync(string audioPath, string? language, string prompt, bool toEnglish, CancellationToken ct)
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
        foreach (var a in new[] { "-m", _model, "-f", audioPath, "-l", string.IsNullOrEmpty(language) ? "auto" : language, "-t", _threads.ToString(CultureInfo.InvariantCulture), "-oj", "-of", outBase, "-ml", "1", "-sow", "-np" })
        {
            psi.ArgumentList.Add(a);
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
        var err = new StringBuilder();
        p.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null && err.Length < 4000)
            {
                err.AppendLine(e.Data);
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
            throw new InvalidOperationException("whisper.cpp failed (" + p.ExitCode + "): " + Last(err.ToString()));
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
