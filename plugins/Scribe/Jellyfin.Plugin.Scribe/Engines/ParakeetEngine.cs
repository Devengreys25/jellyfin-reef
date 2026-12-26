using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Engines;

/// <summary>The sound a little changed before it is heard.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Later">Silence before it, in seconds.</param>
/// <param name="Speed">How fast it goes.</param>
public sealed record Change(string Name, double Later, double Speed);

/// <summary>
/// The second engine: NVIDIA's Parakeet TDT 0.6B v3, run by sherpa-onnx on the processor. Measured on 48 half minutes of
/// Italian (a table, a battle, people talking over each other) it gets 4 words in 100 wrong where Whisper's turbo gets
/// 3.3, in a twentieth of the time and with no graphics card. Its mistakes are others than Whisper's: a word both write is
/// wrong once in a hundred times. It tells the language by itself and can't be told names.
/// </summary>
public sealed class ParakeetEngine
{
    // Files heard together are read together: each takes about 0.4 GB more, on top of 1 GB for the model.
    private const int Together = 3;

    private static readonly HashSet<string> Known = new(StringComparer.Ordinal)
    {
        "bg", "hr", "cs", "da", "nl", "en", "et", "fi", "fr", "de", "el", "hu", "it", "lv", "lt", "mt", "pl", "pt", "ro", "sk", "sl", "es", "sv", "ru", "uk",
    };

    /// <summary>Two ways to change the sound a little and hear it again. Where Whisper and Parakeet differ, and Parakeet is the
    /// surer, it was right 30 times and wrong 15; without the places where one of these times it wrote what Whisper had, right 30
    /// and wrong 9 (48 windows). A smaller change says less: at 0.94 wrong 12.</summary>
    public static readonly IReadOnlyList<Change> Changes = [new("later", 0.34, 1), new("slower", 0, 0.9)];

    private readonly string _program;
    private readonly string _model;
    private readonly int _threads;

    /// <summary>Initializes a new instance of the <see cref="ParakeetEngine"/> class.</summary>
    /// <param name="program">Path of sherpa-onnx-offline.</param>
    /// <param name="model">The folder of the model.</param>
    /// <param name="threads">Threads (0: half of the processors, four at least where there are as many).</param>
    public ParakeetEngine(string program, string model, int threads)
    {
        _program = program;
        _model = model;
        _threads = threads > 0 ? threads : Math.Max(WhisperCppEngine.ThreadsFor(0), Math.Min(4, Environment.ProcessorCount));
    }

    /// <summary>Gets the threads it uses.</summary>
    public int Threads => _threads;

    /// <summary>Whether it knows a language: 25 of Europe.</summary>
    /// <param name="language">ISO 639-1 code, or null when it isn't known yet.</param>
    /// <returns>True if so.</returns>
    public static bool Knows(string? language) => language is not null && Known.Contains(language);

    /// <summary>Gets how the sound is changed before it is heard; null when it isn't.</summary>
    public Change? Otherwise { get; private init; }

    /// <summary>The same engine with another number of threads.</summary>
    /// <param name="threads">Threads.</param>
    /// <returns>The engine.</returns>
    public ParakeetEngine WithThreads(int threads) => new(_program, _model, Math.Max(1, threads)) { Otherwise = Otherwise };

    /// <summary>The same engine, hearing the sound a little changed.</summary>
    /// <param name="change">How.</param>
    /// <returns>The engine.</returns>
    public ParakeetEngine With(Change? change) => new(_program, _model, _threads) { Otherwise = change };

    /// <summary>Listens to short files (half a minute at most each).</summary>
    /// <param name="folder">Their folder.</param>
    /// <param name="files">File names in it (16 kHz mono WAV).</param>
    /// <param name="language">The language of the film, for the answer.</param>
    /// <param name="memory">What was heard in earlier jobs, or null to keep nothing.</param>
    /// <param name="progress">How much is done, 0 to 1.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>What was heard in each file, in order.</returns>
    public async Task<List<Transcript>> HearAsync(string folder, IReadOnlyList<string> files, string language, ClipMemory? memory, IProgress<double>? progress, CancellationToken ct)
    {
        var result = new Transcript?[files.Count];
        var keys = memory is null ? null : files.Select(f => ClipMemory.Key(Path.Combine(folder, f), "parakeet-v3-int8-1" + Otherwise?.Name)).ToList();
        for (var i = 0; keys is not null && i < files.Count; i++)
        {
            result[i] = memory!.Heard(keys[i]);
        }

        var left = Enumerable.Range(0, files.Count).Where(i => result[i] is null).ToList();
        var done = files.Count - left.Count;
        foreach (var some in left.Chunk(Together))
        {
            var said = await ChangedAsync(folder, some.Select(i => files[i]).ToList(), ct).ConfigureAwait(false);
            for (var k = 0; k < some.Length; k++)
            {
                result[some[k]] = new Transcript(language, said[k]);
                if (keys is not null)
                {
                    memory!.Put(keys[some[k]], result[some[k]]!);
                }
            }

            memory?.Save();
            done += some.Length;
            progress?.Report((double)done / files.Count);
        }

        return result.Select(r => r!).ToList();
    }

    /// <summary>Reads what sherpa-onnx says of a file.</summary>
    /// <param name="json">A line of its output.</param>
    /// <returns>The words, with how sure it is of each.</returns>
    public static List<Word> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        List<double> Numbers(string name) => root.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray().Select(x => x.GetDouble()).ToList() : [];
        var tokens = root.TryGetProperty("tokens", out var t) && t.ValueKind == JsonValueKind.Array ? t.EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToList() : [];
        var at = Numbers("timestamps");
        var lasts = Numbers("durations");
        var sure = Numbers("ys_log_probs");
        var words = new List<Word>();
        double sum = 0;
        var count = 0;
        var space = false;
        for (var i = 0; i < tokens.Count && i < at.Count; i++)
        {
            var piece = tokens[i].Replace('\u2581', ' ');
            var text = piece.Trim();
            if (text.Length == 0)
            {
                // The space on its own, as before a number ("alle" " " "1" "0").
                space |= piece.Length > 0;
                continue;
            }

            var end = at[i] + Math.Max(0.08, i < lasts.Count ? lasts[i] : 0.08);
            var p = i < sure.Count ? Math.Exp(Math.Min(0, sure[i])) : 1;
            var mark = !text.Any(char.IsLetterOrDigit);

            // A space starts a word; a mark on its own belongs to the word before.
            if (words.Count == 0 || ((space || piece[0] == ' ') && !(mark && text is not "¿" and not "¡" and not "«" and not "\"")))
            {
                words.Add(new Word(at[i], end, text, p));
                space = false;
                (sum, count) = (mark ? 0 : p, mark ? 0 : 1);
                continue;
            }

            // How sure it is of the word, not of the mark after it.
            space = false;
            (sum, count) = mark ? (sum, count) : (sum + p, count + 1);
            var last = words[^1];
            words[^1] = last with { Text = last.Text + text, End = mark ? last.End : Math.Max(last.End, end), P = count > 0 ? sum / count : last.P };
        }

        return words.Where(w => w.Text.Any(char.IsLetterOrDigit)).ToList();
    }

    // The files as they are, or changed; the times are always those of the files.
    private async Task<List<List<Word>>> ChangedAsync(string folder, List<string> files, CancellationToken ct)
    {
        if (Otherwise is not { } how)
        {
            return await RunAsync(folder, files, ct).ConfigureAwait(false);
        }

        var other = files.Select(f => how.Name + "-" + f).ToList();
        try
        {
            foreach (var (f, o) in files.Zip(other))
            {
                WavAudio.WriteChanged(Path.Combine(folder, f), Path.Combine(folder, o), how.Later, how.Speed);
            }

            double Back(double t) => Math.Max(0, (t - how.Later) * how.Speed);
            return (await RunAsync(folder, other, ct).ConfigureAwait(false)).Select(l => l.Select(w => w with { Start = Back(w.Start), End = Back(w.End) }).ToList()).ToList();
        }
        finally
        {
            foreach (var o in other)
            {
                File.Delete(Path.Combine(folder, o));
            }
        }
    }

    private async Task<List<List<Word>>> RunAsync(string folder, IReadOnlyList<string> files, CancellationToken ct)
    {
        string M(string name) => Path.GetFullPath(Path.Combine(_model, name));
        var psi = new ProcessStartInfo(Path.GetFullPath(_program))
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = folder,
        };
        foreach (var a in new[] { "--encoder=" + M("encoder.int8.onnx"), "--decoder=" + M("decoder.int8.onnx"), "--joiner=" + M("joiner.int8.onnx"), "--tokens=" + M("tokens.txt"), "--model-type=nemo_transducer", "--num-threads=" + _threads.ToString(CultureInfo.InvariantCulture) }.Concat(files))
        {
            psi.ArgumentList.Add(a);
        }

        using var p = new Process { StartInfo = psi };
        try
        {
            p.Start();
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            throw new InvalidOperationException("Parakeet couldn't start: " + e.Message, e);
        }

        try
        {
            p.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (Exception)
        {
            // Not allowed on some systems: keep the normal priority.
        }

        var said = p.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var log = p.StandardError.ReadToEndAsync(CancellationToken.None);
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

        var lines = (await said.ConfigureAwait(false)).Split('\n').Where(l => l.StartsWith('{')).ToList();
        if (p.ExitCode != 0 || lines.Count != files.Count)
        {
            var end = (await log.ConfigureAwait(false)).Trim().Split('\n');
            throw new InvalidOperationException("Parakeet failed (" + p.ExitCode.ToString(CultureInfo.InvariantCulture) + "): " + string.Join(' ', end.TakeLast(2)).Trim());
        }

        return lines.Select(Parse).ToList();
    }
}
