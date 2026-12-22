using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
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
/// From a film or episode to subtitle files: pick the audio, build the dossier, listen piece by piece,
/// clean and fix names, cut subtitles by the rules, write them, translate them, tell Jellyfin.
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

    /// <summary>The speech engine chosen in the settings.</summary>
    /// <param name="c">Settings.</param>
    /// <returns>The engine.</returns>
    public ISpeechEngine Engine(PluginConfiguration c)
    {
        switch (c.Engine)
        {
            case "asr":
                return new AsrWebserviceEngine(_http, Need(c.EngineUrl, "address of the Whisper ASR Webservice"), c.EngineKey);
            case "openai":
                return new OpenAiEngine(_http, Need(c.EngineUrl, "address of the speech server"), c.EngineKey, c.EngineModel);
            default:
                var (bin, model, binPath, modelPath) = _setup.State(c);
                if (!bin)
                {
                    throw new InvalidOperationException(c.Engine == "local" ? "whisper-cli not found: " + binPath : "whisper.cpp is not installed yet: press \"Install\" in the settings.");
                }

                if (!model)
                {
                    throw new InvalidOperationException("The model is not downloaded yet: press \"Install\" in the settings.");
                }

                return new WhisperCppEngine(binPath, modelPath, _setup.VadModel, c.Threads);
        }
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

        var engine = Engine(c);
        var audio = PickAudio(item, c);
        var audioLang = Languages.Find(audio?.Language)?.Code;
        var duration = item.RunTimeTicks is long ticks && ticks > 0 ? ticks / 10_000_000.0 : 4 * 3600;
        var work = Path.Combine(_setup.Temp, item.Id.ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            progress.Report(new JobProgress("dossier", string.Empty, 0.01));
            var dossier = await _dossiers.BuildAsync(item, audioLang ?? targets[0], c, false, ct).ConfigureAwait(false);
            var prompt = dossier.Prompt();

            // 1. Listen, piece by piece (so long films need little space and show progress).
            var (lang, words) = await ListenAsync(item, audio, engine, audioLang, prompt, false, duration, work, 0.05, 0.75, progress, ct).ConfigureAwait(false);
            audioLang ??= string.IsNullOrEmpty(lang) ? targets[0] : lang;
            entry.AudioSeconds = duration;

            // 2. Clean what was invented, fix the names, cut by the rules.
            progress.Report(new JobProgress("writing", audioLang, 0.78));
            words = Hallucinations.Remove(words);
            words = GlossaryFixer.Fix(words, dossier.AllTerms, out var fixes);
            entry.NameFixes = fixes;
            var rules = Rules(c);
            var source = Segmenter.Build(words, rules, audioLang);
            if (source.Count == 0)
            {
                throw new InvalidOperationException("No speech found in the audio.");
            }

            if (targets.Contains(audioLang))
            {
                Write(item, audioLang, source, c, dossier.Glossary.Title);
                entry.Languages.Add(audioLang);
                entry.Cues = source.Count;
            }

            // 3. The other languages: translated scene by scene, or English from the engine itself.
            var translator = TranslatorFactory.Create(_http, c);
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
                    var (_, english) = await ListenAsync(item, audio, engine, audioLang, prompt, true, duration, work, from, 0.15, progress, ct).ConfigureAwait(false);
                    cues = Segmenter.Build(Hallucinations.Remove(english), rules, "en");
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
        finally
        {
            entry.Seconds = watch.Elapsed.TotalSeconds;
            try
            {
                Directory.Delete(work, true);
            }
            catch (IOException)
            {
            }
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

    private async Task<(string Lang, List<Word> Words)> ListenAsync(BaseItem item, MediaStream? audio, ISpeechEngine engine, string? lang, string prompt, bool toEnglish, double duration, string work, double from, double span, IProgress<JobProgress> progress, CancellationToken ct)
    {
        var words = new List<Word>();
        var pieces = Math.Max(1, (int)Math.Ceiling(duration / PieceSeconds));
        var detected = lang ?? string.Empty;
        for (var i = 0; i < pieces; i++)
        {
            ct.ThrowIfCancellationRequested();
            var start = i * PieceSeconds;
            var file = Path.Combine(work, "piece" + i.ToString(CultureInfo.InvariantCulture) + "." + engine.AudioFormat);
            progress.Report(new JobProgress(toEnglish ? "english" : "listening", (i + 1) + "/" + pieces, from + (span * i / pieces)));
            if (!await ExtractAsync(item.Path!, audio, start, PieceSeconds, file, engine.AudioFormat, ct).ConfigureAwait(false))
            {
                break; // past the end of the file
            }

            // The last words heard help the next piece keep spelling and style.
            var tail = string.Join(' ', words.Skip(Math.Max(0, words.Count - 25)).Select(w => w.Text));
            var t = await engine.TranscribeAsync(file, string.IsNullOrEmpty(detected) ? null : detected, (prompt + " " + tail).Trim(), toEnglish, ct).ConfigureAwait(false);
            if (string.IsNullOrEmpty(detected) && !string.IsNullOrEmpty(t.Language))
            {
                detected = t.Language;
            }

            words.AddRange(t.Words.Select(w => w with { Start = w.Start + start, End = w.End + start }));
            File.Delete(file);
        }

        return (detected, Segmenter.Clean(words));
    }

    private async Task<bool> ExtractAsync(string input, MediaStream? audio, double start, double length, string output, string format, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(_encoder.EncoderPath)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        var args = new List<string> { "-nostdin", "-hide_banner", "-loglevel", "error", "-ss", start.ToString(CultureInfo.InvariantCulture), "-t", length.ToString(CultureInfo.InvariantCulture), "-i", input, "-map", audio is null ? "0:a:0" : "0:" + audio.Index.ToString(CultureInfo.InvariantCulture), "-vn", "-sn", "-dn", "-ac", "1", "-ar", "16000" };
        args.AddRange(format == "wav" ? ["-c:a", "pcm_s16le", "-f", "wav"] : ["-c:a", "libmp3lame", "-b:a", "48k", "-f", "mp3"]);
        args.Add("-y");
        args.Add(output);
        foreach (var a in args)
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
        await p.WaitForExitAsync(ct).ConfigureAwait(false);
        if (p.ExitCode != 0)
        {
            throw new InvalidOperationException("ffmpeg could not read the audio: " + err.ToString().Trim());
        }

        // A piece with (almost) no audio means we went past the end.
        return File.Exists(output) && new FileInfo(output).Length > (format == "wav" ? 32_000 : 4_000);
    }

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
