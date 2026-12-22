using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Echo.Configuration;
using Jellyfin.Plugin.Echo.Dossier;
using Jellyfin.Plugin.Echo.Engines;
using Jellyfin.Plugin.Echo.Text;
using Jellyfin.Plugin.Echo.Translation;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.IO;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Echo.Jobs;

/// <summary>Where a job is.</summary>
/// <param name="Stage">What it is doing (a key the page translates).</param>
/// <param name="Detail">Extra words (a language, a piece number).</param>
/// <param name="Fraction">0 to 1.</param>
public sealed record JobProgress(string Stage, string Detail, double Fraction);

/// <summary>
/// From a film or episode to subtitle files: pick the audio, build the dossier, translate subtitles already there or
/// listen piece by piece, clean and fix names, cut subtitles by the rules, write them, translate them, tell Jellyfin.
/// </summary>
public sealed class Pipeline
{
    private const double PieceSeconds = 600;

    private readonly IMediaEncoder _encoder;
    private readonly IHttpClientFactory _http;
    private readonly EngineSetup _setup;
    private readonly DossierBuilder _dossiers;
    private readonly IProviderManager _providers;
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<Pipeline> _logger;

    /// <summary>Initializes a new instance of the <see cref="Pipeline"/> class.</summary>
    /// <param name="encoder">Jellyfin's ffmpeg.</param>
    /// <param name="http">HTTP clients.</param>
    /// <param name="setup">Echo's folders and engine.</param>
    /// <param name="dossiers">Dossier builder.</param>
    /// <param name="providers">Metadata refresh.</param>
    /// <param name="fileSystem">File system.</param>
    /// <param name="logger">Logger.</param>
    public Pipeline(IMediaEncoder encoder, IHttpClientFactory http, EngineSetup setup, DossierBuilder dossiers, IProviderManager providers, IFileSystem fileSystem, ILogger<Pipeline> logger)
    {
        _encoder = encoder;
        _http = http;
        _setup = setup;
        _dossiers = dossiers;
        _providers = providers;
        _fileSystem = fileSystem;
        _logger = logger;
    }

    /// <summary>The speech engine chosen in the settings, on the graphics card when there is a usable one.</summary>
    /// <param name="c">Settings.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The engine.</returns>
    public async Task<ISpeechEngine> EngineAsync(PluginConfiguration c, CancellationToken ct)
    {
        if (c.Engine is "asr" or "openai")
        {
            return Engine(c, "server");
        }

        var (_, _, _, modelPath) = Ready(c);
        var device = await _setup.DeviceAsync(c, modelPath, ct).ConfigureAwait(false);
        return Engine(c, device);
    }

    /// <summary>The speech engine chosen in the settings, on the given device.</summary>
    /// <param name="c">Settings.</param>
    /// <param name="device">"cpu", "gpu:&lt;name&gt;" or "server".</param>
    /// <returns>The engine.</returns>
    public ISpeechEngine Engine(PluginConfiguration c, string device)
    {
        switch (c.Engine)
        {
            case "asr":
                return new AsrWebserviceEngine(_http, Need(c.EngineUrl, "address of the Whisper ASR Webservice"), c.EngineKey);
            case "openai":
                return new OpenAiEngine(_http, Need(c.EngineUrl, "address of the speech server"), c.EngineKey, c.EngineModel);
            default:
                var (_, _, binPath, modelPath) = Ready(c);
                var gpu = device.StartsWith("gpu", StringComparison.Ordinal) && c.Engine == "bundled" && File.Exists(_setup.VulkanBinary);
                return new WhisperCppEngine(gpu ? _setup.VulkanBinary : binPath, modelPath, _setup.VadModel, c.Threads, c.Speed, gpu ? device : "cpu");
        }
    }

    private (bool Binary, bool Model, string BinaryPath, string ModelPath) Ready(PluginConfiguration c)
    {
        var state = _setup.State(c);
        if (!state.Binary)
        {
            throw new InvalidOperationException(c.Engine == "local" ? "whisper-cli not found: " + state.BinaryPath : "whisper.cpp is not installed yet: press \"Install\" in the settings.");
        }

        if (!state.Model)
        {
            throw new InvalidOperationException("The model is not downloaded yet: press \"Install\" in the settings.");
        }

        return state;
    }

    /// <summary>The subtitle languages a title still lacks.</summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="c">Settings.</param>
    /// <returns>Language codes.</returns>
    public static List<string> Missing(BaseItem item, PluginConfiguration c)
    {
        var have = (item.GetMediaStreams() ?? new List<MediaStream>())
            .Where(s => s.Type == MediaStreamType.Subtitle && !s.IsForced)
            .Select(s => Languages.Find(s.Language)?.Code)
            .OfType<string>()
            .ToHashSet();
        return (c.Targets ?? Array.Empty<string>()).Where(t => Languages.Find(t) is not null && (c.EvenIfPresent || !have.Contains(t))).Distinct().ToList();
    }

    /// <summary>Makes the subtitles of one film or episode.</summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="c">Settings.</param>
    /// <param name="force">Make every chosen language, even those already present.</param>
    /// <param name="progress">Progress.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>What happened.</returns>
    public async Task<HistoryEntry> RunAsync(BaseItem item, PluginConfiguration c, bool force, IProgress<JobProgress> progress, CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var entry = new HistoryEntry { ItemId = item.Id.ToString("N"), Name = Title(item), At = DateTime.UtcNow };
        var targets = force ? (c.Targets ?? Array.Empty<string>()).Where(t => Languages.Find(t) is not null).Distinct().ToList() : Missing(item, c);
        if (targets.Count == 0)
        {
            entry.Ok = true;
            entry.Message = "nothing_missing";
            return entry;
        }

        if (string.IsNullOrEmpty(item.Path) || !File.Exists(item.Path))
        {
            throw new InvalidOperationException("The video file can't be read: " + item.Path);
        }

        CleanOldWork();
        var audio = PickAudio(item, c);
        var audioLang = Languages.Find(audio?.Language)?.Code;
        var work = Path.Combine(_setup.Temp, item.Id.ToString("N"));
        Directory.CreateDirectory(work);
        var stopped = false;
        ISpeechEngine? engine = null;
        try
        {
            progress.Report(new JobProgress("dossier", string.Empty, 0.01));
            var dossier = await _dossiers.BuildAsync(item, audioLang ?? targets[0], c, false, ct).ConfigureAwait(false);
            var prompt = dossier.Prompt();
            var rules = Rules(c);
            var translator = TranslatorFactory.Create(_http, c);

            // 0. Subtitles in the spoken language already there: translate them, no need to listen at all.
            List<Cue>? source = null;
            if (c.ReuseSubtitles && !force && translator is not null && audioLang is not null && !targets.Contains(audioLang))
            {
                progress.Report(new JobProgress("reading_subtitles", audioLang, 0.03));
                source = await ExistingAsync(item, audioLang, work, ct).ConfigureAwait(false);
                if (source is { Count: > 0 })
                {
                    entry.Source = "subtitles";
                    entry.Device = string.Empty;
                    _logger.LogInformation("Echo: {Name} already has {Lang} subtitles: translating them instead of listening", item.Name, audioLang);
                }
            }

            if (source is not { Count: > 0 })
            {
                // 1. Listen: the audio is read once, cut in pauses, and every piece heard is kept until the job ends,
                //    so a job stopped at the end of the night goes on from there the next night.
                engine = await EngineAsync(c, ct).ConfigureAwait(false);
                var heard = await ListenAsync(item, audio, c, engine, audioLang, prompt, false, work, 0.04, 0.74, progress, ct).ConfigureAwait(false);
                engine = heard.Engine;
                entry.Device = engine.Device;
                entry.Resumed = heard.Resumed;
                entry.AudioSeconds = heard.Seconds;
                audioLang ??= string.IsNullOrEmpty(heard.Lang) ? targets[0] : heard.Lang;

                // 2. Clean what was invented, fix the names, cut by the rules.
                progress.Report(new JobProgress("writing", audioLang, 0.78));
                var words = Hallucinations.Remove(heard.Words);
                words = GlossaryFixer.Fix(words, dossier.AllTerms, out var fixes);
                entry.NameFixes = fixes;
                source = Segmenter.Build(words, rules, audioLang);
                if (source.Count == 0)
                {
                    throw new InvalidOperationException("No speech found in the audio.");
                }
            }
            else
            {
                entry.AudioSeconds = item.RunTimeTicks is long ticks && ticks > 0 ? ticks / 10_000_000.0 : source[^1].End;
            }

            if (targets.Contains(audioLang))
            {
                Write(item, audioLang, source, c, dossier.Glossary.Title);
                entry.Languages.Add(audioLang);
                entry.Cues = source.Count;
            }

            // 3. The other languages: translated scene by scene, or English from the engine itself.
            var others = targets.Where(t => t != audioLang).ToList();
            var skipped = new List<string>();
            for (var i = 0; i < others.Count; i++)
            {
                var to = others[i];
                var from = 0.8 + (0.18 * i / Math.Max(1, others.Count));
                progress.Report(new JobProgress("translating", to, from));
                List<Cue>? cues = null;
                if (translator is not null)
                {
                    try
                    {
                        var context = new TranslationContext(dossier.Glossary.Title, dossier.Plot, dossier.AllTerms);
                        var texts = await translator.TranslateAsync(source.Select(s => s.Text).ToList(), audioLang, to, context, ct).ConfigureAwait(false);
                        cues = source.Select((s, k) => new Cue
                        {
                            Start = s.Start,
                            End = s.End,
                            Lines = LineBreaker.Break(k < texts.Count ? texts[k] : s.Text, rules.MaxCharsPerLine, rules.MaxLines, to) ?? LineBreaker.ForceTwo(k < texts.Count ? texts[k] : s.Text, rules.MaxCharsPerLine),
                        }).ToList();
                    }
                    catch (Exception e) when (e is HttpRequestException or InvalidOperationException or System.Text.Json.JsonException or TaskCanceledException && !ct.IsCancellationRequested)
                    {
                        _logger.LogWarning("Echo: translation into {To} failed: {Message}", to, e.Message);
                        skipped.Add(to + ": " + e.Message);
                        continue;
                    }
                }
                else if (to == "en" && c.EnglishFromEngine)
                {
                    engine ??= await EngineAsync(c, ct).ConfigureAwait(false);
                    var english = await ListenAsync(item, audio, c, engine, audioLang, prompt, true, work, from, 0.15, progress, ct).ConfigureAwait(false);
                    engine = english.Engine;
                    cues = Segmenter.Build(Hallucinations.Remove(english.Words), rules, "en");
                }
                else
                {
                    skipped.Add(to + ": no_translator");
                    continue;
                }

                if (cues is { Count: > 0 })
                {
                    Write(item, to, cues, c, dossier.Glossary.Title);
                    entry.Languages.Add(to);
                    entry.Cues = Math.Max(entry.Cues, cues.Count);
                }
            }

            if (!targets.Contains(audioLang) && entry.Languages.Count == 0)
            {
                skipped.Insert(0, "audio_is:" + audioLang);
            }

            entry.Message = string.Join("; ", skipped);
            entry.Ok = entry.Languages.Count > 0;
            if (entry.Ok)
            {
                _providers.QueueRefresh(item.Id, new MetadataRefreshOptions(new DirectoryService(_fileSystem))
                {
                    MetadataRefreshMode = MetadataRefreshMode.Default,
                    ImageRefreshMode = MetadataRefreshMode.None,
                }, RefreshPriority.High);
            }

            progress.Report(new JobProgress("done", string.Empty, 1));
            return entry;
        }
        catch (OperationCanceledException)
        {
            stopped = true;
            throw;
        }
        finally
        {
            entry.Seconds = watch.Elapsed.TotalSeconds;
            Tidy(work, stopped);
        }
    }

    /// <summary>The subtitle rules from the settings.</summary>
    /// <param name="c">Settings.</param>
    /// <returns>The rules.</returns>
    public static SubtitleRules Rules(PluginConfiguration c) => new()
    {
        MaxCharsPerLine = Math.Clamp(c.MaxCharsPerLine, 20, 60),
        MaxCps = Math.Clamp(c.MaxCps, 8, 30),
        MaxDuration = Math.Clamp(c.MaxDuration, 3, 12),
    };

    /// <summary>What the engine heard in the whole film.</summary>
    /// <param name="Lang">The language it heard.</param>
    /// <param name="Words">The words, with times from the start of the film.</param>
    /// <param name="Seconds">Length of the audio.</param>
    /// <param name="Resumed">How much was already heard before an earlier stop, 0 to 1.</param>
    /// <param name="Engine">The engine that finished the work (the processor if the graphics card failed).</param>
    private sealed record Heard(string Lang, List<Word> Words, double Seconds, double Resumed, ISpeechEngine Engine);

    private async Task<Heard> ListenAsync(BaseItem item, MediaStream? audio, PluginConfiguration c, ISpeechEngine engine, string? lang, string prompt, bool toEnglish, string work, double from, double span, IProgress<JobProgress> progress, CancellationToken ct)
    {
        // Everything heard is kept in a folder named after what was asked: other audio, engine or model starts afresh.
        var info = new FileInfo(item.Path!);
        var what = string.Join('|', info.Length, info.LastWriteTimeUtc.Ticks, audio?.Index ?? -1, c.Engine, c.Model, c.EngineUrl, c.EngineModel, toEnglish);
        var dir = Path.Combine(work, (toEnglish ? "en-" : "src-") + Hash(what));
        Directory.CreateDirectory(dir);

        // 1. The audio of the whole film, once (16 kHz mono: about 115 MB an hour).
        var full = Path.Combine(work, "audio.wav");
        if (!File.Exists(full))
        {
            progress.Report(new JobProgress("reading_audio", string.Empty, from));
            await FfmpegAsync(["-i", item.Path!, "-map", audio is null ? "0:a:0" : "0:" + audio.Index.ToString(CultureInfo.InvariantCulture), "-vn", "-sn", "-dn", "-ac", "1", "-ar", "16000", "-c:a", "pcm_s16le", "-f", "wav", full + ".part"], ct).ConfigureAwait(false);
            File.Move(full + ".part", full, true);
        }

        var wav = WavAudio.Read(full);
        if (wav.Seconds < 1)
        {
            throw new InvalidOperationException("No audio in the file.");
        }

        // 2. Pieces of about ten minutes, cut in pauses.
        var plan = WavAudio.Plan(WavAudio.Energy(full, wav), 0.1, wav.Seconds, PieceSeconds);
        var detected = lang ?? ReadText(Path.Combine(dir, "lang.txt"));
        var words = new List<Word>();
        double done = 0, resumed = 0;
        for (var i = 0; i < plan.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var (start, end) = plan[i];
            var share = (end - start) / wav.Seconds;
            var saved = Path.Combine(dir, "piece" + i.ToString(CultureInfo.InvariantCulture) + ".json");
            if (File.Exists(saved))
            {
                words.AddRange(JsonSerializer.Deserialize<List<Word>>(await File.ReadAllTextAsync(saved, ct).ConfigureAwait(false)) ?? new List<Word>());
                done += share;
                resumed += share;
                continue;
            }

            var label = (i + 1) + "/" + plan.Count;
            var before = done;
            progress.Report(new JobProgress(toEnglish ? "english" : "listening", label, from + (span * before)));
            var inPiece = new Progress<double>(f => progress.Report(new JobProgress(toEnglish ? "english" : "listening", label, from + (span * (before + (share * f))))));
            var file = Path.Combine(work, "piece." + engine.AudioFormat);
            if (engine.AudioFormat == "wav")
            {
                WavAudio.WriteSlice(full, wav, start, end, file);
            }
            else
            {
                await FfmpegAsync(["-ss", start.ToString("0.###", CultureInfo.InvariantCulture), "-t", (end - start).ToString("0.###", CultureInfo.InvariantCulture), "-i", full, "-c:a", "libmp3lame", "-b:a", "48k", "-f", "mp3", file], ct).ConfigureAwait(false);
            }

            // The last words heard help the next piece keep spelling and style.
            var tail = string.Join(' ', words.Skip(Math.Max(0, words.Count - 25)).Select(w => w.Text));
            Transcript t;
            try
            {
                t = await engine.TranscribeAsync(file, string.IsNullOrEmpty(detected) ? null : detected, (prompt + " " + tail).Trim(), toEnglish, inPiece, ct).ConfigureAwait(false);
            }
            catch (InvalidOperationException e) when (engine.Device.StartsWith("gpu", StringComparison.Ordinal))
            {
                // The graphics card failed: go on with the processor, and don't try the card again until the next check.
                _logger.LogWarning("Echo: the graphics card failed ({Message}); going on with the processor", e.Message);
                _setup.GpuFailed(e.Message);
                engine = Engine(c, "cpu");
                t = await engine.TranscribeAsync(file, string.IsNullOrEmpty(detected) ? null : detected, (prompt + " " + tail).Trim(), toEnglish, inPiece, ct).ConfigureAwait(false);
            }

            File.Delete(file);
            if (string.IsNullOrEmpty(detected) && !string.IsNullOrEmpty(t.Language))
            {
                detected = t.Language;
                await File.WriteAllTextAsync(Path.Combine(dir, "lang.txt"), detected, ct).ConfigureAwait(false);
            }

            var piece = t.Words.Select(w => w with { Start = w.Start + start, End = Math.Min(w.End + start, end + 1) }).ToList();
            await File.WriteAllTextAsync(saved, JsonSerializer.Serialize(piece), ct).ConfigureAwait(false);
            words.AddRange(piece);
            done += share;
        }

        return new Heard(detected ?? string.Empty, Segmenter.Clean(words), wav.Seconds, resumed, engine);
    }

    /// <summary>Subtitles in the spoken language that came with the title (a text file next to it, or text inside it).</summary>
    private async Task<List<Cue>?> ExistingAsync(BaseItem item, string lang, string work, CancellationToken ct)
    {
        var text = new[] { "subrip", "srt", "ass", "ssa", "webvtt", "vtt", "mov_text", "text" };
        var candidates = (item.GetMediaStreams() ?? new List<MediaStream>())
            .Where(s => s.Type == MediaStreamType.Subtitle && !s.IsForced && Languages.Find(s.Language)?.Code == lang && text.Contains((s.Codec ?? string.Empty).ToLowerInvariant()))
            .OrderBy(s => (s.Title ?? string.Empty).Contains("SDH", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            .ThenBy(s => s.IsExternal ? 0 : 1)
            .ToList();
        foreach (var s in candidates)
        {
            try
            {
                string srt;
                if (s.IsExternal && !string.IsNullOrEmpty(s.Path) && s.Path.EndsWith(".srt", StringComparison.OrdinalIgnoreCase))
                {
                    srt = await File.ReadAllTextAsync(s.Path, ct).ConfigureAwait(false);
                }
                else
                {
                    var file = Path.Combine(work, "existing.srt");
                    var args = s.IsExternal && !string.IsNullOrEmpty(s.Path)
                        ? new List<string> { "-i", s.Path, "-f", "srt", file }
                        : new List<string> { "-i", item.Path!, "-map", "0:" + s.Index.ToString(CultureInfo.InvariantCulture), "-f", "srt", file };
                    await FfmpegAsync(args, ct).ConfigureAwait(false);
                    srt = await File.ReadAllTextAsync(file, ct).ConfigureAwait(false);
                    File.Delete(file);
                }

                var cues = SubtitleCleaner.Clean(SubtitleWriter.ReadSrt(srt));
                if (cues.Count >= 20)
                {
                    return cues;
                }
            }
            catch (Exception e) when (e is IOException or InvalidOperationException or UnauthorizedAccessException)
            {
                _logger.LogDebug("Echo: could not read subtitle stream {Index}: {Message}", s.Index, e.Message);
            }
        }

        return null;
    }

    private async Task FfmpegAsync(IEnumerable<string> args, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(_encoder.EncoderPath)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var a in new[] { "-nostdin", "-hide_banner", "-loglevel", "error", "-y" }.Concat(args))
        {
            psi.ArgumentList.Add(a);
        }

        using var p = new Process { StartInfo = psi };
        var err = new StringBuilder();
        p.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null && err.Length < 2000)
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

        if (p.ExitCode != 0)
        {
            throw new InvalidOperationException("ffmpeg could not read the audio: " + err.ToString().Trim());
        }
    }

    /// <summary>After a job: keep what was heard if it was stopped (to go on later), delete everything otherwise.</summary>
    private static void Tidy(string work, bool stopped)
    {
        try
        {
            if (!stopped)
            {
                Directory.Delete(work, true);
                return;
            }

            // The film's audio is quick to read again and large: only the pieces heard are worth keeping.
            foreach (var f in Directory.GetFiles(work).Where(f => !f.EndsWith(".json", StringComparison.Ordinal)))
            {
                File.Delete(f);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Removes the work of jobs stopped more than two weeks ago and never finished.</summary>
    private void CleanOldWork()
    {
        try
        {
            foreach (var d in Directory.GetDirectories(_setup.Temp).Where(d => Path.GetFileName(d).Length == 32 && Directory.GetLastWriteTimeUtc(d) < DateTime.UtcNow.AddDays(-14)))
            {
                Directory.Delete(d, true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static string ReadText(string path) => File.Exists(path) ? File.ReadAllText(path).Trim() : string.Empty;

    private static string Hash(string text) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..12].ToLowerInvariant();

    private static MediaStream? PickAudio(BaseItem item, PluginConfiguration c)
    {
        var audio = (item.GetMediaStreams() ?? new List<MediaStream>()).Where(s => s.Type == MediaStreamType.Audio && !s.IsExternal).ToList();
        foreach (var pref in c.AudioPreference ?? Array.Empty<string>())
        {
            var hit = audio.FirstOrDefault(s => Languages.Find(s.Language)?.Code == pref && !(s.Title ?? string.Empty).Contains("comment", StringComparison.OrdinalIgnoreCase));
            if (hit is not null)
            {
                return hit;
            }
        }

        return audio.FirstOrDefault(s => s.IsDefault) ?? audio.FirstOrDefault();
    }

    private void Write(BaseItem item, string lang, List<Cue> cues, PluginConfiguration c, string title)
    {
        var dir = Path.GetDirectoryName(item.Path!)!;
        var name = Path.GetFileNameWithoutExtension(item.Path!);
        var basePath = Path.Combine(dir, name + "." + lang + ".echo");
        if (c.Format is "srt" or "both")
        {
            File.WriteAllText(basePath + ".srt", SubtitleWriter.Srt(cues), new UTF8Encoding(false));
        }

        if (c.Format is "ass" or "both")
        {
            File.WriteAllText(basePath + ".ass", SubtitleWriter.Ass(cues, StylePresets.Resolve(c), title), new UTF8Encoding(false));
        }

        _logger.LogInformation("Echo: wrote {Count} subtitles in {Lang} for {Name}", cues.Count, lang, item.Name);
    }

    /// <summary>The title shown in the history.</summary>
    /// <param name="item">Film or episode.</param>
    /// <returns>The title.</returns>
    public static string Title(BaseItem item) => item switch
    {
        MediaBrowser.Controller.Entities.TV.Episode ep => (ep.SeriesName ?? string.Empty) + " " + string.Format(CultureInfo.InvariantCulture, "S{0:00}E{1:00}", ep.ParentIndexNumber ?? 0, ep.IndexNumber ?? 0) + (string.IsNullOrEmpty(ep.Name) ? string.Empty : " · " + ep.Name),
        _ => (item.Name ?? string.Empty) + (item.ProductionYear is int y ? " (" + y + ")" : string.Empty),
    };

    private static string Need(string v, string what) => string.IsNullOrWhiteSpace(v) ? throw new InvalidOperationException("Missing " + what + " in the settings.") : v;
}
