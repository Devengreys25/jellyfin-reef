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
using Jellyfin.Plugin.Scribe.Configuration;
using Jellyfin.Plugin.Scribe.Dossier;
using Jellyfin.Plugin.Scribe.Engines;
using Jellyfin.Plugin.Scribe.Text;
using Jellyfin.Plugin.Scribe.Translation;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Subtitles;
using MediaBrowser.Model.Providers;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.MediaSegments;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.MediaSegments;
using Jellyfin.Database.Implementations.Enums;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.IO;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Scribe.Jobs;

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
    // Pieces of about ten minutes on the processor (little is lost if a job stops), half an hour on a graphics card
    // (where loading the model again for every piece would weigh more than the listening itself).
    private const double PieceSecondsCpu = 600;
    private const double PieceSecondsGpu = 1800;

    // Half-minute windows heard in one run of whisper.cpp. A job stopped goes on from the last run finished; each run
    // loads the model again (a second or two).
    private const int WindowsPerRunCpu = 12;
    private const int WindowsPerRunGpu = 80;

    private readonly IMediaEncoder _encoder;
    private readonly IHttpClientFactory _http;
    private readonly EngineSetup _setup;
    private readonly DossierBuilder _dossiers;
    private readonly Corrections _corrections;
    private readonly WordTimes _words;
    private readonly object _correcting = new();

    // A listen or two at a time: each is an ffmpeg on the film.
    private readonly SemaphoreSlim _sound = new(2, 2);
    private readonly IProviderManager _providers;
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<Pipeline> _logger;
    private readonly ISessionManager _sessions;
    private readonly IMediaSegmentManager _segments;
    private readonly ILibraryManager _library;
    private readonly ISubtitleManager _subtitles;
    private readonly ScribeStore _store;

    /// <summary>Initializes a new instance of the <see cref="Pipeline"/> class.</summary>
    /// <param name="encoder">Jellyfin's ffmpeg.</param>
    /// <param name="http">HTTP clients.</param>
    /// <param name="setup">Scribe's folders and engine.</param>
    /// <param name="dossiers">Dossier builder.</param>
    /// <param name="providers">Metadata refresh.</param>
    /// <param name="fileSystem">File system.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="sessions">Who is watching (to leave them processors).</param>
    /// <param name="segments">Intros and credits Jellyfin knows about.</param>
    /// <param name="library">Library.</param>
    /// <param name="subtitles">Jellyfin's subtitle downloads.</param>
    /// <param name="store">How fast the last jobs were.</param>
    public Pipeline(IMediaEncoder encoder, IHttpClientFactory http, EngineSetup setup, DossierBuilder dossiers, IProviderManager providers, IFileSystem fileSystem, ILogger<Pipeline> logger, ISessionManager sessions, IMediaSegmentManager segments, ILibraryManager library, ISubtitleManager subtitles, ScribeStore store)
    {
        _store = store;
        _subtitles = subtitles;
        _sessions = sessions;
        _segments = segments;
        _library = library;
        _encoder = encoder;
        _http = http;
        _setup = setup;
        _dossiers = dossiers;
        _corrections = new Corrections(setup);
        _words = new WordTimes(Path.Combine(setup.Root, "words"));
        _providers = providers;
        _fileSystem = fileSystem;
        _logger = logger;
    }

    /// <summary>The speech engine chosen in the settings, on the graphics card when there is a usable one.</summary>
    /// <param name="c">Settings.</param>
    /// <param name="ct">Cancellation.</param>
    /// <param name="compare">For a job: see which of a card inside the processor and the processor is faster.</param>
    /// <returns>The engine.</returns>
    public async Task<ISpeechEngine> EngineAsync(PluginConfiguration c, CancellationToken ct, bool compare = false)
    {
        if (c.Engine is "asr" or "openai")
        {
            return Engine(c, "server");
        }

        var (_, _, _, modelPath) = Ready(c);
        var device = await _setup.DeviceAsync(c, modelPath, ct, compare).ConfigureAwait(false);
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
                var translateModel = _setup.ModelFile(EngineSetup.TranslateModel);
                var accurateModel = _setup.ModelFile(EngineSetup.AccurateModel);
                return new WhisperCppEngine(gpu ? _setup.VulkanBinary : binPath, modelPath, _setup.VadModel, c.Threads, c.Speed, gpu ? device : "cpu", File.Exists(translateModel) ? translateModel : null, File.Exists(accurateModel) ? accurateModel : null)
                {
                    Instead = c.Ears == "parakeet" ? _setup.Second(c) : null,
                    AskSeconds = device.StartsWith("gpu", StringComparison.Ordinal) ? _setup.GpuSeconds : _setup.CpuSeconds,
                };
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
    /// <param name="wanted">Languages asked for; null or empty for the default ones.</param>
    /// <returns>Language codes.</returns>
    public static List<string> Missing(BaseItem item, PluginConfiguration c, IReadOnlyCollection<string>? wanted = null)
    {
        var have = (item.GetMediaStreams() ?? new List<MediaStream>())
            .Where(s => s.Type == MediaStreamType.Subtitle && !s.IsForced && !ScribeFiles.IsDraft(s.Path))
            .Select(s => Languages.Find(s.Language)?.Code)
            .OfType<string>()
            .ToHashSet();
        return Wanted(c, wanted).Where(t => c.EvenIfPresent || !have.Contains(t)).ToList();
    }

    /// <summary>Makes the subtitles of one film or episode.</summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="c">Settings.</param>
    /// <param name="force">Make the languages again, even those already present.</param>
    /// <param name="languages">Languages asked for; empty for the default ones.</param>
    /// <param name="progress">Progress.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>What happened.</returns>
    /// <param name="mode">"web": only download what exists; "make": only make with Scribe; empty: as the settings say.</param>
    /// <param name="clock">Told what there is to do and how far it is, for the time left.</param>
    public async Task<HistoryEntry> RunAsync(BaseItem item, PluginConfiguration c, bool force, IReadOnlyCollection<string>? languages, IProgress<JobProgress> progress, CancellationToken ct, string mode = "", JobClock? clock = null)
    {
        _clock = clock ?? new JobClock();
        CleanOldWork();
        _audioMade = null;
        try
        {
            return await WorkAsync(item, c, force, languages, progress, ct, mode).ConfigureAwait(false);
        }
        finally
        {
            _tracks = null;

            // Read only to put a downloaded subtitle in time: a film's audio is hundreds of megabytes.
            if (_audioMade is not null)
            {
                Forget(_audioMade);
            }
        }
    }

    // What there is to do in this job and how far it is.
    private JobClock _clock = new();

    // The film's tracks when the job started.
    private (Guid Item, List<MediaStream> Streams)? _tracks;

    private List<MediaStream> Tracks(BaseItem item)
        => _tracks is { } t && t.Item == item.Id ? t.Streams : (item.GetMediaStreams() ?? new List<MediaStream>()).ToList();

    // The audio this job wrote, until it is the listening's (which keeps it for a job stopped halfway).
    private string? _audioMade;

    private static void Forget(string audio)
    {
        try
        {
            File.Delete(audio);
            File.Delete(SidesPath(audio));
            if (Path.GetDirectoryName(audio) is { } work && !Directory.EnumerateFileSystemEntries(work).Any())
            {
                Directory.Delete(work);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // It goes in a few days with the other leftovers.
        }
    }

    private async Task<HistoryEntry> WorkAsync(BaseItem item, PluginConfiguration c, bool force, IReadOnlyCollection<string>? languages, IProgress<JobProgress> progress, CancellationToken ct, string mode)
    {
        var watch = Stopwatch.StartNew();
        var entry = new HistoryEntry { ItemId = item.Id.ToString("N"), Name = Title(item), At = DateTime.UtcNow, Version = typeof(Pipeline).Assembly.GetName().Version?.ToString(3) ?? string.Empty };
        var targets = force ? Wanted(c, languages) : Missing(item, c, languages);

        // Languages already there, made by someone else, with no copy in the chosen look yet: the copy is made, the
        // original is left as it is.
        var restyle = force || !c.StyledCopy ? new List<string>() : Wanted(c, languages).Where(l => !targets.Contains(l) && NeedsStyledCopy(item, l)).ToList();
        if (targets.Count == 0 && restyle.Count == 0)
        {
            entry.Ok = true;
            entry.Message = "nothing_missing";
            return entry;
        }

        if (string.IsNullOrEmpty(item.Path) || !File.Exists(item.Path))
        {
            throw new InvalidOperationException("The video file can't be read: " + item.Path);
        }

        var styleWork = Path.Combine(_setup.Temp, item.Id.ToString("N"));
        Directory.CreateDirectory(styleWork);
        foreach (var lang in restyle)
        {
            progress.Report(new JobProgress("styling", lang, 0.01));
            var cues = await ExistingAsync(item, lang, styleWork, ct, original: true).ConfigureAwait(false);
            if (cues is { Count: > 0 })
            {
                await StyledCopyAsync(item, entry, lang, cues, c, styleWork, progress, ct).ConfigureAwait(false);
            }
        }

        if (targets.Count == 0)
        {
            entry.Ok = true;
            entry.Seconds = watch.Elapsed.TotalSeconds;
            Refresh(item);
            progress.Report(new JobProgress("done", string.Empty, 1));
            return entry;
        }

        // Subtitles someone already made, from the subtitle sources installed in Jellyfin (such as the Open
        // Subtitles plugin): downloaded instead of made, when the setting asks for it. Not when making again.
        var download = mode == "web" || (mode != "make" && c.InternetFirst);
        if (download && !force && item is Video video)
        {
            var downloaded = new Dictionary<string, (byte[] Data, string Format)>();
            var got = await DownloadAsync(video, targets, entry, downloaded, progress, ct).ConfigureAwait(false);
            if (got.Count > 0)
            {
                entry.Languages.AddRange(got);
                if (c.StyledCopy)
                {
                    foreach (var (lang, file) in downloaded)
                    {
                        var cues = await ReadAnyAsync(file.Data, file.Format, lang, styleWork, ct).ConfigureAwait(false);
                        if (cues.Count > 0)
                        {
                            await StyledCopyAsync(item, entry, lang, cues, c, styleWork, progress, ct).ConfigureAwait(false);
                        }
                    }
                }

                Refresh(item);
                targets = targets.Except(got).ToList();
                if (targets.Count == 0)
                {
                    entry.Ok = true;
                    entry.Seconds = watch.Elapsed.TotalSeconds;
                    progress.Report(new JobProgress("done", string.Empty, 1));
                    return entry;
                }
            }
        }

        // Only downloading was asked: what wasn't found is told, not made.
        if (mode == "web" && !force)
        {
            entry.NotFound.AddRange(targets);
            entry.Ok = entry.Languages.Count > 0 || entry.Styled.Count > 0;
            entry.Message = "not_found_online";
            entry.Seconds = watch.Elapsed.TotalSeconds;
            progress.Report(new JobProgress("done", string.Empty, 1));
            return entry;
        }

        _audioMade = null;

        // The tracks as they are now: when a subtitle file is added (the draft) Jellyfin numbers them all again.
        _tracks = (item.Id, (item.GetMediaStreams() ?? new List<MediaStream>()).ToList());
        var translatorSet = TranslatorFactory.Create(_http, c) is not null;
        var original = c.PreferOriginal && translatorSet && HasSeveralAudioLanguages(item) ? await _dossiers.OriginalLanguageAsync(item, ct).ConfigureAwait(false) : null;
        var audio = PickAudio(item, c, original, targets);
        var audioLang = Languages.Find(audio?.Language)?.Code;
        var work = Path.Combine(_setup.Temp, item.Id.ToString("N"));
        Directory.CreateDirectory(work);

        // Where the subtitles will go: checked now, not after hours of listening.
        var outDir = OutputFolder(item, entry);
        var stopped = false;
        var report = new JobReport();
        ISpeechEngine? engine = null;
        try
        {
            progress.Report(new JobProgress("dossier", string.Empty, 0.01));
            var dossier = await _dossiers.BuildAsync(item, audioLang ?? targets[0], c, false, ct).ConfigureAwait(false);
            report.Add($"Scribe {entry.Version}, {entry.At:yyyy-MM-dd HH:mm} UTC, {entry.Name}");
            report.Add($"asked: {string.Join(", ", targets)}{(force ? ", again" : string.Empty)}");
            report.Add($"audio: {(audio is null ? "the first track" : $"track {audio.Index}, {audio.Codec}, {audio.Channels} channels, labelled {audio.Language ?? "nothing"}")}");
            report.Add($"settings: engine {c.Engine}, model {c.Model}, {c.Speed}, who listens {c.Ears}, only dialogue {c.DialogueFocus}, silences again {c.FillGaps}, other languages marked {c.MarkForeign}, intros skipped {c.SkipIntros}");
            report.Add($"names, from {string.Join(", ", dossier.Glossary.Sources)}: {string.Join(", ", dossier.AllTerms)}");
            var prompt = dossier.Prompt();
            var rules = Rules(c);
            var translator = TranslatorFactory.Create(_http, c);

            // The steps, for the time left: each listen, and the other languages after it.
            var length = item.RunTimeTicks is long runs && runs > 0 ? runs / 10_000_000.0 : 5400;
            void PlanListen(string key, MediaStream? track)
            {
                var whisper = c.Engine is not ("asr" or "openai");
                _clock.Listen(key, length, !File.Exists(AudioPath(item, track, c, work)), whisper && c.FillGaps, whisper, c.Ears == "both" && EngineSetup.WantsParakeet(c));
                _clock.Other("write" + key, 2);
            }

            void PlanOthers(string from)
            {
                var after = targets.Where(t => t != from).ToList();
                if (translator is not null && after.Count > 1 && c.Translator is "deepl" or "libre")
                {
                    _clock.Translation("translate", length);
                    return;
                }

                foreach (var to in after)
                {
                    if (translator is not null)
                    {
                        _clock.Translation("translate " + to, length);
                    }
                    else if (entry.Source != "subtitles" && AudioIn(item, to) is { } dubbed && dubbed.Index != audio?.Index)
                    {
                        PlanListen(" " + to, dubbed);
                    }
                    else if (to == "en" && c.EnglishFromEngine)
                    {
                        PlanListen(" " + to, audio);
                    }
                }
            }

            // 0. Subtitles in the spoken language already there: translate them, no need to listen at all.
            List<Cue>? source = null;
            if (c.ReuseSubtitles && !force && translator is not null && audioLang is not null && !targets.Contains(audioLang))
            {
                progress.Report(new JobProgress("reading_subtitles", audioLang, 0.01));
                source = await ExistingAsync(item, audioLang, work, ct).ConfigureAwait(false);
                if (source is { Count: > 0 })
                {
                    entry.Source = "subtitles";
                    entry.Device = string.Empty;
                    _logger.LogInformation("Scribe: {Name} already has {Lang} subtitles: translating them instead of listening", item.Name, audioLang);
                }
            }

            // Only English is wanted and there is no translator: Whisper translates while it listens, in one pass.
            if (source is not { Count: > 0 } && translator is null && c.EnglishFromEngine && targets.Count == 1 && targets[0] == "en" && audioLang != "en")
            {
                await SecondReadyAsync(c, entry, report, progress, ct).ConfigureAwait(false);
                engine = await EngineAsync(c, ct, true).ConfigureAwait(false);
                _clock.AskCost = (engine as WhisperCppEngine)?.AskCost ?? JobClock.Ask;
                _clock.Remember(_store.PaceOf(Kind(c, engine.Device)));
                PlanListen(string.Empty, audio);
                var english = await ListenAsync(item, audio, c, engine, audioLang, prompt, true, work, string.Empty, "en", dossier.AllTerms, null, progress, ct).ConfigureAwait(false);
                entry.Device = english.Engine.Device;
                entry.Resumed = english.Resumed;
                entry.Skipped = english.Skipped;
                entry.AudioSeconds = english.Seconds;
                var spokenLang = english.Lang.Length > 0 ? english.Lang : audioLang ?? string.Empty;
                var cues = Corrected(item, "en", await CuesAsync(english, spokenLang, "en", c, rules, dossier, work, entry, report, progress, string.Empty, null, ct).ConfigureAwait(false), dossier, rules, report);
                if (cues.Count == 0)
                {
                    throw new InvalidOperationException("No speech found in the audio.");
                }

                Write(item, outDir, "en", cues, c, dossier.Glossary.Title);
                entry.Languages.Add("en");
                entry.Cues = cues.Count;
                entry.Ok = true;
                Refresh(item);
                progress.Report(new JobProgress("done", string.Empty, 1));
                return entry;
            }

            var gapMemory = new GapMemory();
            if (source is not { Count: > 0 })
            {
                // 1. Listen: the audio is read once, cut in pauses, and every piece heard is kept until the job ends,
                //    so a job stopped at the end of the night goes on from there the next night.
                await SecondReadyAsync(c, entry, report, progress, ct).ConfigureAwait(false);
                engine = await EngineAsync(c, ct, true).ConfigureAwait(false);
                _clock.AskCost = (engine as WhisperCppEngine)?.AskCost ?? JobClock.Ask;
                _clock.Remember(_store.PaceOf(Kind(c, engine.Device)), _store.PaceOf(TranslatorKind(c)));
                PlanListen(string.Empty, audio);
                PlanOthers(audioLang ?? targets[0]);
                var heard = await ListenAsync(item, audio, c, engine, audioLang, prompt, false, work, string.Empty, null, dossier.AllTerms, null, progress, ct).ConfigureAwait(false);
                engine = heard.Engine;
                entry.Ears = heard.Second is not null ? "both" : engine is WhisperCppEngine { Instead: not null } && ParakeetEngine.Knows(heard.Lang) ? "parakeet" : string.Empty;
                if (heard.EarNote is { } note)
                {
                    report.Add("the second engine failed, Whisper alone: " + note);
                    entry.EarNote = note;
                }

                entry.Device = entry.Ears == "parakeet" ? "cpu" : engine.Device;
                entry.Resumed = heard.Resumed;
                entry.Skipped = heard.Skipped;
                entry.AudioSeconds = heard.Seconds;
                var expected = audioLang ?? targets[0];
                audioLang = heard.Lang.Length > 0 ? heard.Lang : expected;
                if (audioLang != expected)
                {
                    _clock.After("write");
                    PlanOthers(audioLang);
                }

                if (c.Draft && targets.Contains(audioLang))
                {
                    await DraftAsync(item, outDir, audioLang, heard, c, rules, dossier.AllTerms, dossier.Glossary.Fixes, report, ct).ConfigureAwait(false);
                }

                // 2. Other languages marked, invented text out, names fixed, cut by the rules.
                source = Corrected(item, audioLang, await CuesAsync(heard, audioLang, audioLang, c, rules, dossier, work, entry, report, progress, string.Empty, gapMemory, ct).ConfigureAwait(false), dossier, rules, report);
                if (source.Count == 0)
                {
                    throw new InvalidOperationException("No speech found in the audio.");
                }
            }
            else
            {
                entry.AudioSeconds = item.RunTimeTicks is long ticks && ticks > 0 ? ticks / 10_000_000.0 : source[^1].End;
                _clock.Remember(null, _store.PaceOf(TranslatorKind(c)));
                PlanOthers(audioLang!);
            }

            var spoken = audioLang ?? targets[0];
            if (targets.Contains(spoken))
            {
                Write(item, outDir, spoken, source, c, dossier.Glossary.Title);
                entry.Languages.Add(spoken);
                entry.Cues = source.Count;
            }

            // 3. The other languages: translated scene by scene, or English from the engine itself.
            //    Online translators (DeepL, LibreTranslate) do all languages at once; a language model one at a time.
            var others = targets.Where(t => t != spoken).ToList();
            var skipped = new List<string>();
            var context = new TranslationContext(dossier.Glossary.Title, dossier.Plot, dossier.AllTerms);
            async Task<List<Cue>?> TranslateOne(string to, string step)
            {
                try
                {
                    var texts = await translator!.TranslateAsync(source.Select(s => s.Text).ToList(), spoken, to, context, ct, new Straight<double>(p => _clock.At(step, p))).ConfigureAwait(false);
                    return source.Select((s, k) => new Cue
                    {
                        Start = s.Start,
                        End = s.End,
                        Lines = LineBreaker.Break(k < texts.Count ? texts[k] : s.Text, rules.MaxCharsPerLine, rules.MaxLines, to) ?? LineBreaker.ForceTwo(k < texts.Count ? texts[k] : s.Text, rules.MaxCharsPerLine),
                    }).ToList();
                }
                catch (Exception e) when (e is HttpRequestException or InvalidOperationException or System.Text.Json.JsonException or KeyNotFoundException or IndexOutOfRangeException or TaskCanceledException && !ct.IsCancellationRequested)
                {
                    _logger.LogWarning("Scribe: translation into {To} failed: {Message}", to, e.Message);
                    lock (skipped)
                    {
                        skipped.Add(to + ": " + e.Message);
                    }

                    return null;
                }
            }

            var results = new Dictionary<string, List<Cue>?>();
            if (translator is not null && others.Count > 1 && c.Translator is "deepl" or "libre")
            {
                progress.Report(new JobProgress("translating", string.Join(",", others), 0.5));
                _clock.At("translate", 0);
                var all = await Task.WhenAll(others.Select(async to => (to, await TranslateOne(to, "translate").ConfigureAwait(false)))).ConfigureAwait(false);
                foreach (var (to, cues) in all)
                {
                    results[to] = cues;
                }
            }
            else
            {
                for (var i = 0; i < others.Count; i++)
                {
                    var to = others[i];
                    progress.Report(new JobProgress("translating", to, 0.5));
                    if (translator is not null)
                    {
                        _clock.At("translate " + to, 0);
                        results[to] = await TranslateOne(to, "translate " + to).ConfigureAwait(false);
                    }
                    else if (entry.Source != "subtitles" && AudioIn(item, to) is { } dubbed && dubbed.Index != audio?.Index)
                    {
                        // The film has a track in this language too: its own words, better than a translation.
                        engine ??= await EngineAsync(c, ct, true).ConfigureAwait(false);
                        var other = await ListenAsync(item, dubbed, c, engine, to, prompt, false, work, " " + to, null, dossier.AllTerms, null, progress, ct).ConfigureAwait(false);
                        engine = other.Engine;
                        if (other.Lang.Length == 0 || other.Lang == to)
                        {
                            results[to] = await CuesAsync(other, to, to, c, rules, dossier, work, null, report, progress, " " + to, null, ct).ConfigureAwait(false);
                        }
                        else
                        {
                            skipped.Add("audio_is:" + other.Lang);
                        }
                    }
                    else if (to == "en" && c.EnglishFromEngine)
                    {
                        engine ??= await EngineAsync(c, ct, true).ConfigureAwait(false);
                        var english = await ListenAsync(item, audio, c, engine, spoken, prompt, true, work, " " + to, "en", dossier.AllTerms, gapMemory, progress, ct).ConfigureAwait(false);
                        engine = english.Engine;
                        results[to] = await CuesAsync(english, spoken, "en", c, rules, dossier, work, null, report, progress, " " + to, gapMemory, ct).ConfigureAwait(false);
                    }
                    else
                    {
                        skipped.Add(to + ": no_translator");
                    }
                }
            }

            foreach (var to in others)
            {
                if (results.TryGetValue(to, out var cues) && cues is { Count: > 0 })
                {
                    cues = Corrected(item, to, cues, dossier, rules, report);
                    Write(item, outDir, to, cues, c, dossier.Glossary.Title);
                    entry.Languages.Add(to);
                    entry.Cues = Math.Max(entry.Cues, cues.Count);
                }
            }

            if (!targets.Contains(spoken) && entry.Languages.Count == 0)
            {
                skipped.Insert(0, "audio_is:" + spoken);
            }

            entry.Message = string.Join("; ", skipped);
            entry.Ok = entry.Languages.Count > 0;
            if (entry.Ok)
            {
                Refresh(item);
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
            if (!stopped && report.Any)
            {
                try
                {
                    // What each step took, and what the next job can expect from this server.
                    if (entry.Ok)
                    {
                        _store.Learn(Kind(c, engine?.Device ?? string.Empty), _clock.Learned(entry.AudioSeconds));
                        _store.Learn(TranslatorKind(c), _clock.LearnedTranslator());
                    }

                    report.Part("Time");
                    foreach (var line in _clock.Notes())
                    {
                        report.Add(line);
                    }

                    report.Save(Path.Combine(ScribeStore.ReportFolder(_setup), entry.Id + ".txt"));
                    entry.Report = true;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    _logger.LogDebug("Scribe: the notes of the job couldn't be saved: {Message}", e.Message);
                }
            }

            // Keep what was heard unless the job went through: asking again goes on from there.
            Tidy(work, stopped || !entry.Ok);
        }
    }

    // Jobs that go at the same speed: the time of one tells that of the next.
    private static string Kind(PluginConfiguration c, string device) => string.Join('|', c.Engine, device, c.Engine is "openai" ? c.EngineModel : c.Model, c.Speed, c.Threads) + (c.Ears == "parakeet" && EngineSetup.WantsParakeet(c) ? "|parakeet" : string.Empty);

    private static string TranslatorKind(PluginConfiguration c) => string.Join('|', "translator", c.Translator, c.TranslatorModel);

    private static string Percent(double done, double total) => total > 0 ? Math.Round(100 * Math.Clamp(done / total, 0, 1)).ToString(CultureInfo.InvariantCulture) + "%" : string.Empty;

    /// <summary>The languages asked for, or the default ones, as known codes.</summary>
    /// <param name="c">Settings.</param>
    /// <param name="wanted">Languages asked for.</param>
    /// <returns>Codes.</returns>
    public static List<string> Wanted(PluginConfiguration c, IReadOnlyCollection<string>? wanted)
        => ((wanted is { Count: > 0 } ? wanted : c.Targets) ?? Array.Empty<string>()).Select(t => Languages.Find(t)?.Code).OfType<string>().Distinct().ToList();

    /// <summary>
    /// Looks for subtitles of each language with the subtitle sources installed in Jellyfin and downloads the best
    /// one: made for this very file first (hash match), then the most downloaded. Machine or AI translations and
    /// forced-only tracks are left out. Jellyfin saves them as it does its own downloads.
    /// </summary>
    private async Task<List<string>> DownloadAsync(Video video, List<string> targets, HistoryEntry entry, Dictionary<string, (byte[] Data, string Format)> downloaded, IProgress<JobProgress> progress, CancellationToken ct)
    {
        var got = new List<string>();
        if (_subtitles.GetSupportedProviders(video).Length == 0)
        {
            _logger.LogInformation("Scribe: no subtitle source is installed in Jellyfin, nothing to download for {Name}", video.Name);
            return got;
        }

        foreach (var lang in targets)
        {
            var iso3 = Languages.Find(lang)?.Iso3.FirstOrDefault();
            if (iso3 is null)
            {
                continue;
            }

            progress.Report(new JobProgress("downloading", lang, 0.01));
            RemoteSubtitleInfo[] found;
            try
            {
                found = await _subtitles.SearchSubtitles(video, iso3, null, true, ct).ConfigureAwait(false);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                // A site that doesn't answer in time counts too (it comes as a cancellation): the next language goes on.
                _logger.LogWarning("Scribe: searching subtitles in {Lang} for {Name} failed: {Message}", lang, video.Name, e.Message);
                continue;
            }

            var ranked = found
                .Where(f => !string.IsNullOrEmpty(f.Id) && f.Forced != true && f.AiTranslated != true && f.MachineTranslated != true)
                .Where(f => Languages.Find(f.ThreeLetterISOLanguageName)?.Code is not { } l || l == lang)
                .OrderByDescending(f => f.IsHashMatch == true)
                .ThenBy(f => f.HearingImpaired == true)
                .ThenByDescending(f => f.DownloadCount ?? 0)
                .Take(2)
                .ToList();
            foreach (var pick in ranked)
            {
                try
                {
                    // Fetched once: saved as it came (the way Jellyfin saves an uploaded subtitle), and kept for the
                    // copy with the look.
                    var remote = await _subtitles.GetRemoteSubtitles(pick.Id, ct).ConfigureAwait(false);
                    using var bytes = new MemoryStream();
                    await remote.Stream.CopyToAsync(bytes, ct).ConfigureAwait(false);
                    var data = bytes.ToArray();
                    await _subtitles.UploadSubtitle(video, new SubtitleResponse { Language = remote.Language ?? iso3, Format = remote.Format ?? "srt", IsForced = false, IsHearingImpaired = remote.IsHearingImpaired, Stream = new MemoryStream(data) }).ConfigureAwait(false);
                    downloaded[lang] = (data, remote.Format ?? "srt");
                    got.Add(lang);
                    entry.Downloaded.Add(lang + ": " + (pick.ProviderName ?? string.Empty) + (pick.IsHashMatch == true ? " (hash)" : string.Empty));
                    _logger.LogInformation("Scribe: downloaded {Lang} subtitles for {Name} from {Provider} ({File})", lang, video.Name, pick.ProviderName, pick.Name);
                    break;
                }
                catch (Exception e) when (!ct.IsCancellationRequested)
                {
                    _logger.LogWarning("Scribe: downloading {File} failed: {Message}", pick.Name, e.Message);
                }
            }
        }

        return got;
    }

    /// <summary>Deletes one of Scribe's subtitle files for a title and has Jellyfin read the folder again.</summary>
    /// <param name="item">The film or episode.</param>
    /// <param name="where">"media" or "metadata".</param>
    /// <param name="name">The file name, as <see cref="ScribeFiles.Find"/> gives it.</param>
    /// <returns>Whether a file was deleted.</returns>
    public bool DeleteSubtitle(BaseItem item, string where, string name)
    {
        var file = ScribeFiles.Find(item).FirstOrDefault(f => f.Where == where && f.Name == name);
        if (file is null)
        {
            return false;
        }

        File.Delete(file.FullPath);
        _logger.LogInformation("Scribe: deleted {File} on request", file.FullPath);
        if (file.Kind == "made" && !ScribeFiles.Find(item).Any(f => f.Kind == "made" && f.Language == file.Language))
        {
            _words.Forget(item.Id, file.Language);
        }

        Refresh(item);
        return true;
    }

    /// <summary>Has Jellyfin read a title's folders again, so the subtitle list matches the files.</summary>
    /// <param name="item">The film or episode.</param>
    public void RefreshItem(BaseItem item) => Refresh(item);

    // A full refresh reads the file's streams again, so the new subtitles show at once; nothing already there is replaced.
    private void Refresh(BaseItem item) => _providers.QueueRefresh(item.Id, new MetadataRefreshOptions(new DirectoryService(_fileSystem))
    {
        MetadataRefreshMode = MetadataRefreshMode.FullRefresh,
        ImageRefreshMode = MetadataRefreshMode.ValidationOnly,
        ReplaceAllMetadata = false,
        ReplaceAllImages = false,
    }, RefreshPriority.High);

    /// <summary>
    /// The folder the subtitles go in: next to the video when Jellyfin may write there, otherwise Jellyfin's own
    /// metadata folder for the title (where it keeps downloaded subtitles too, and finds them the same way).
    /// </summary>
    private string OutputFolder(BaseItem item, HistoryEntry entry)
    {
        var media = Path.GetDirectoryName(item.Path!)!;
        if (CanWrite(media))
        {
            return media;
        }

        var meta = item.GetInternalMetadataPath();
        try
        {
            Directory.CreateDirectory(meta);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }

        if (CanWrite(meta))
        {
            _logger.LogWarning("Scribe: Jellyfin can't write in {Folder}; the subtitles of {Name} go in its metadata folder", media, item.Name);
            entry.SavedIn = "metadata";
            return meta;
        }

        throw new InvalidOperationException("Jellyfin can't write in " + media + " nor in its metadata folder: give it write access to the film's folder.");
    }

    private static bool CanWrite(string folder)
    {
        var probe = Path.Combine(folder, ".scribe-" + Guid.NewGuid().ToString("N")[..8] + ".tmp");
        try
        {
            File.WriteAllText(probe, string.Empty);
            File.Delete(probe);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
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
    /// <param name="Skipped">Seconds of intro and credits not listened to.</param>
    /// <param name="Engine">The engine that finished the work (the processor if the graphics card failed).</param>
    private sealed record Heard(string Lang, List<Word> Words, double Seconds, double Resumed, double Skipped, ISpeechEngine Engine, string AudioPath, string Folder, IReadOnlyList<Stretch>? Voices = null, IReadOnlyList<Stretch>? Lines = null, List<Word>? Second = null, IReadOnlyList<List<Word>>? Again = null, string? EarNote = null);

    /// <summary>
    /// The audio of the whole film (16 kHz mono: about 115 MB an hour, twice that with its sides), read once and kept while the job lasts, so
    /// going on later doesn't read a big video file again. With "dialogue only", the centre speaker of a 5.1 mix (or
    /// the voices pulled out of a stereo one): far less music and noise under the words. If ffmpeg can't do that for
    /// this track, the whole mix.
    /// </summary>
    private async Task<string> AudioFileAsync(BaseItem item, MediaStream? audio, PluginConfiguration c, string work, IProgress<JobProgress> progress, string key, CancellationToken ct)
    {
        var focus = c.DialogueFocus ? AudioFocus.Filter(audio?.Channels) : null;
        var full = AudioPath(item, audio, c, work);
        if (!File.Exists(full))
        {
            progress.Report(new JobProgress("reading_audio", string.Empty, 0.02));
            _clock.At("read" + key, 0);

            // ffmpeg doesn't say how far it is, but the file it writes does: 32000 bytes for each second.
            var length = item.RunTimeTicks is long ticks ? ticks / 10_000_000.0 : 0;
            using var watching = CancellationTokenSource.CreateLinkedTokenSource(ct);
            using var watch = new Timer(
                _ =>
                {
                    try
                    {
                        if (length > 0 && !watching.IsCancellationRequested && new FileInfo(full + ".part") is { Exists: true } part)
                        {
                            var read = Math.Min(length, part.Length / 32000.0);
                            _clock.At("read" + key, read, length);
                            progress.Report(new JobProgress("reading_audio", Percent(read, length), 0.02));
                        }
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException or ObjectDisposedException)
                    {
                        // Only the progress shown.
                    }
                },
                null,
                TimeSpan.FromSeconds(2),
                TimeSpan.FromSeconds(2));
            // The track by its place among the audio tracks ("the second audio track"), not by Jellyfin's stream
            // number: that one can differ from ffmpeg's (pictures, attachments, a file replaced since the last scan).
            var map = TypeMap(item, audio, MediaStreamType.Audio, "a");
            var tail = new[] { "-ac", "1", "-ar", "16000", "-c:a", "pcm_s16le", "-f", "wav", full + ".part" };

            // With the audio, so a big file is read only once, what helps with the silences: what is at the sides of the
            // sound, and the other subtitles in the file, which say when somebody speaks (always with it: the ones kept
            // may be of a file the film had before).
            var helps = c.FillGaps && c.Engine is not ("asr" or "openai");
            var sides = helps ? AudioFocus.Sides(audio?.Channels) : null;
            var others = helps ? OthersTrack(item) : null;

            // Better to say at once that the disk is too full than to stop halfway through a big file.
            var bytes = (long)(length * 32000);
            if (sides is not null && !Disk.HasRoom(work, bytes * 2, out _))
            {
                sides = null;
            }

            if (!Disk.HasRoom(work, bytes, out var free))
            {
                throw new InvalidOperationException(Disk.NoRoom(bytes, free));
            }

            var raw = Path.Combine(work, "lines.raw");
            File.Delete(Path.Combine(work, Lines));
            string[] Aside() => sides is null ? [] : ["-map", map, "-vn", "-sn", "-dn", "-af", sides, "-ac", "1", "-ar", "16000", "-c:a", "pcm_s16le", "-f", "wav", SidesPath(full) + ".part"];
            string[] And() => others is null or { IsExternal: true } ? [] : ["-map", TypeMap(item, others, MediaStreamType.Subtitle, "s"), .. IsPictures(others) ? new[] { "-c:s", "copy", "-f", "sup" } : ["-f", "srt"], raw];
            async Task Read(string[] args)
            {
                // They are only a help: without the subtitles if those are the ones that can't be read, and then the audio alone.
                for (; ;)
                {
                    try
                    {
                        await FfmpegAsync([.. args, .. Aside(), .. And()], ct).ConfigureAwait(false);
                        return;
                    }
                    catch (InvalidOperationException e) when (others is { IsExternal: false })
                    {
                        _logger.LogInformation("Scribe: subtitle track {Index} of {Name} can't be read with the audio: {Message}", others.Index, item.Name, e.Message);
                        others = null;
                    }
                    catch (InvalidOperationException e) when (sides is not null)
                    {
                        _logger.LogInformation("Scribe: the sides of the sound of {Name} can't be read: {Message}", item.Name, e.Message);
                        sides = null;
                    }
                }
            }

            if (focus is not null)
            {
                try
                {
                    await Read(new[] { "-i", item.Path!, "-map", map, "-vn", "-sn", "-dn", "-af", focus }.Concat(tail).ToArray()).ConfigureAwait(false);
                    if (AudioFocus.AlmostSilent(WavAudio.Energy(full + ".part", WavAudio.Read(full + ".part"))))
                    {
                        _logger.LogInformation("Scribe: almost nothing in the dialogue channel of {Name}; listening to the whole mix", item.Name);
                        focus = null;
                    }
                }
                catch (InvalidOperationException e)
                {
                    _logger.LogInformation("Scribe: dialogue-only audio not possible for {Name} ({Message}); listening to the whole mix", item.Name, e.Message);
                    focus = null;
                }
            }

            if (focus is null)
            {
                try
                {
                    await Read(new[] { "-i", item.Path!, "-map", map, "-vn", "-sn", "-dn" }.Concat(tail).ToArray()).ConfigureAwait(false);
                }
                catch (InvalidOperationException e) when (map != "0:a:0")
                {
                    // That track isn't there for ffmpeg: the first audio track rather than no subtitles at all.
                    _logger.LogWarning("Scribe: audio track {Map} not found in {Name} ({Message}); using the first one", map, item.Name, e.Message);
                    await FfmpegAsync(new[] { "-i", item.Path!, "-map", "0:a:0", "-vn", "-sn", "-dn" }.Concat(tail).ToArray(), ct).ConfigureAwait(false);
                }
            }

            await watching.CancelAsync().ConfigureAwait(false);
            if (others is not null)
            {
                await KeepLinesAsync(others, raw, work, ct).ConfigureAwait(false);
            }

            if (sides is not null && File.Exists(SidesPath(full) + ".part"))
            {
                File.Move(SidesPath(full) + ".part", SidesPath(full), true);
            }

            File.Move(full + ".part", full, true);
            _audioMade = full;
        }

        return full;
    }

    // Subtitles of the film made by others, in any language, whole (not only the parts in another language, nor a
    // commentary): text first, the pictures of a Blu-ray otherwise.
    private MediaStream? OthersTrack(BaseItem item)
    {
        var not = new[] { "forced", "forzat", "sign", "song", "canzon", "comment", "lyric" };
        return Tracks(item)
            .Where(s => s.Type == MediaStreamType.Subtitle && !s.IsForced && !ScribeFiles.IsOurs(s.Path) && (IsText(s) || (IsPictures(s) && !s.IsExternal)) && !not.Any(n => (s.Title ?? string.Empty).Contains(n, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(s => IsText(s) ? 0 : 1)
            .ThenBy(s => s.IsExternal ? 1 : 0)
            .FirstOrDefault();
    }

    private static bool IsText(MediaStream s) => TextCodecs.Contains((s.Codec ?? string.Empty).ToLowerInvariant());

    private static bool IsPictures(MediaStream s) => (s.Codec ?? string.Empty).ToLowerInvariant() is "pgssub" or "hdmv_pgs_subtitle" or "pgs";

    private static readonly string[] TextCodecs = ["subrip", "srt", "ass", "ssa", "webvtt", "vtt", "mov_text", "text"];

    // Only when their lines come and go is kept: never what they say.
    private async Task KeepLinesAsync(MediaStream track, string raw, string work, CancellationToken ct)
    {
        try
        {
            List<Stretch> lines;
            if (track.IsExternal)
            {
                lines = SubtitleGuide.FromCues(await ReadAnyAsync(await File.ReadAllBytesAsync(track.Path!, ct).ConfigureAwait(false), Path.GetExtension(track.Path!).TrimStart('.'), Languages.Find(track.Language)?.Code ?? "en", work, ct).ConfigureAwait(false));
            }
            else
            {
                var data = await File.ReadAllBytesAsync(raw, ct).ConfigureAwait(false);
                lines = IsPictures(track) ? SubtitleGuide.FromSup(data) : SubtitleGuide.FromCues(SubtitleWriter.ReadSrt(Encoding.UTF8.GetString(data)));
                File.Delete(raw);
            }

            await File.WriteAllTextAsync(Path.Combine(work, Lines), JsonSerializer.Serialize(lines), ct).ConfigureAwait(false);
            _logger.LogInformation("Scribe: subtitle track {Index} ({Lang}) has {Count} lines: their times tell where somebody speaks", track.Index, track.Language, lines.Count);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or UnauthorizedAccessException or FormatException)
        {
            _logger.LogDebug("Scribe: the times of subtitle track {Index} can't be read: {Message}", track.Index, e.Message);
        }
    }

    private static List<Stretch>? SavedLines(string work)
    {
        try
        {
            var path = Path.Combine(work, Lines);
            return File.Exists(path) && JsonSerializer.Deserialize<List<Stretch>>(File.ReadAllText(path)) is { Count: > 0 } lines ? lines : null;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Names of what is kept of a film: the clips heard again, the times of other subtitles, and the mark of a film
    // heard from start to end, with what it was heard with.
    private const string Clips = "again.json";
    private const string Lines = "lines.json";
    private const string Whole = "whole.txt";

    // What a listen depends on: the file and how it is heard.
    private static string Stamp(BaseItem item, PluginConfiguration c, bool instead)
    {
        var info = new FileInfo(item.Path!);
        return string.Join('|', info.Length, info.LastWriteTimeUtc.Ticks, c.Engine, c.Model, c.EngineUrl, c.EngineModel, c.Speed, c.SkipIntros, c.DialogueFocus) + (instead ? "|parakeet" : string.Empty);
    }

    /// <summary>When a film was heard from start to end as it would be heard now, if what was heard is still there.</summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="c">Settings.</param>
    /// <returns>The moment (UTC), or null.</returns>
    public DateTime? HeardBefore(BaseItem item, PluginConfiguration c)
    {
        try
        {
            var work = Path.Combine(_setup.Temp, item.Id.ToString("N"));
            if (string.IsNullOrEmpty(item.Path) || !Directory.Exists(work) || !File.Exists(item.Path))
            {
                return null;
            }

            var stamp = Stamp(item, c, c.Ears == "parakeet" && _setup.Second(c) is not null);
            return Directory.GetDirectories(work, "src-*").Select(d => Path.Combine(d, Whole)).Where(f => File.Exists(f) && File.ReadAllText(f) == stamp).Select(File.GetLastWriteTimeUtc).Cast<DateTime?>().Max();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Forgets what was heard of a film: the next job hears it from the start.</summary>
    /// <param name="item">Film or episode.</param>
    public void ForgetHeard(BaseItem item)
    {
        var work = Path.Combine(_setup.Temp, item.Id.ToString("N"));
        try
        {
            if (Directory.Exists(work))
            {
                Directory.Delete(work, true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning("Scribe: what was heard of {Name} can't be deleted: {Message}", item.Name, e.Message);
        }
    }

    // What is at the sides of the sound, beside the audio listened to.
    private static string SidesPath(string audio) => audio[..^4] + "-sides.wav";

    // Named after the film's file too: a job stopped and then a better copy of the film must not go on with the old audio.
    private string AudioPath(BaseItem item, MediaStream? audio, PluginConfiguration c, string work)
    {
        var info = new FileInfo(item.Path!);
        return Path.Combine(work, "audio-" + Hash(string.Join('|', info.Exists ? info.Length : 0, info.Exists ? info.LastWriteTimeUtc.Ticks : 0, TypeMap(item, audio, MediaStreamType.Audio, "a"), c.DialogueFocus ? AudioFocus.Filter(audio?.Channels) : null, c.SkipIntros)) + ".wav");
    }

    /// <summary>
    /// How much there will be to hear again, from the part of the film heard so far, for the time left. Now and then,
    /// beside the listening, and only a forecast: whatever goes wrong here changes nothing in the subtitles.
    /// </summary>
    private void Foresee(JobClock clock, string key, string audio, WhisperCppEngine engine, List<Word> words, double heard, string written, IReadOnlyCollection<string> terms, bool gaps, GapMemory? memory, double seconds, IReadOnlyList<Stretch>? voices, IReadOnlyList<Stretch>? lines, string folder)
    {
        if (Interlocked.CompareExchange(ref _foreseeing, 1, 0) != 0)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                words = Segmenter.Clean(words);
                var known = await _setup.WordsAsync(written, CancellationToken.None).ConfigureAwait(false);
                var names = known is null ? null : new Vocabulary(known, terms);
                var silences = !gaps ? 0
                    : memory is { Done: true } ? (int)Math.Round(memory.Hits.Count * heard)
                    : GapFill.Gaps(words, GapFill.Loudness(audio), most: lines is null ? int.MaxValue : GapFill.Most(engine), voices: voices, told: Told(lines, words), whispers: GapFill.WhispersIn(audio)).Count;
                words = GlossaryFixer.Fix(words, terms, out _, names);
                var doubts = LanguageCheck.Questions(words.OrderBy(w => w.Start).ToList(), written, TextLanguage.Knows(written) ? names : null, seconds, LanguageCheck.MostMisheard(engine)).Count;
                clock.Forecast(key, heard, silences, doubts, GapFill.Most(engine), LanguageCheck.Most(engine), new ClipMemory(Path.Combine(folder, Clips)).Count, File.Exists(SidesPath(audio)) && memory is not { Done: true } ? GapFill.MostBeside(engine) : 0);
            }
            catch (Exception e)
            {
                _logger.LogDebug("Scribe: no forecast of the time left: {Message}", e.Message);
            }
            finally
            {
                Interlocked.Exchange(ref _foreseeing, 0);
            }
        });
    }

    // In a film half heard only the lines up to there can be missing.
    private static List<Stretch>? Told(IReadOnlyList<Stretch>? lines, List<Word> words)
        => lines is null || words.Count == 0 || lines.Where(l => l.End <= words.Max(w => w.End)).ToList() is not { } so || !SubtitleGuide.Fits(so, words, out _) ? null : SubtitleGuide.Missing(so, words);

    private int _foreseeing;

    private async Task<Heard> ListenAsync(BaseItem item, MediaStream? audio, PluginConfiguration c, ISpeechEngine engine, string? lang, string prompt, bool toEnglish, string work, string key, string? written, IReadOnlyCollection<string> terms, GapMemory? memory, IProgress<JobProgress> progress, CancellationToken ct)
    {
        var gpu = engine.Device.StartsWith("gpu", StringComparison.Ordinal);
        var instead = engine is WhisperCppEngine { Instead: not null };
        string? failed = null;

        // Everything heard is kept in a folder named after what was asked: other audio, engine, model or piece length starts afresh.
        var info = new FileInfo(item.Path!);
        string Folder(bool big) => Path.Combine(work, (toEnglish ? "en-" : "src-") + Hash(string.Join('|', info.Length, info.LastWriteTimeUtc.Ticks, TypeMap(item, audio, MediaStreamType.Audio, "a"), c.Engine, c.Model, c.EngineUrl, c.EngineModel, toEnglish, big ? PieceSecondsGpu : PieceSecondsCpu, c.SkipIntros, c.DialogueFocus, c.Speed, "windows-1") + (instead ? "|parakeet" : string.Empty)));

        // Heard to the end on the graphics card and now on the processor, or the other way round: it is still good.
        var longPieces = File.Exists(Path.Combine(Folder(!gpu), Whole)) && !File.Exists(Path.Combine(Folder(gpu), Whole)) ? !gpu : gpu;
        var dir = Folder(longPieces);
        Directory.CreateDirectory(dir);

        // 1. The audio of the whole film, once.
        var full = await AudioFileAsync(item, audio, c, work, progress, key, ct).ConfigureAwait(false);
        _audioMade = null;
        var lines = c.FillGaps && engine is WhisperCppEngine ? SavedLines(work) : null;

        var wav = WavAudio.Read(full);
        if (wav.Seconds < 1)
        {
            throw new InvalidOperationException("No audio in the file.");
        }

        // 2. Intros and end credits Jellyfin knows about (Intro Skipper and similar): silenced, so Whisper skips them.
        var skipped = c.SkipIntros ? await SilenceSegmentsAsync(item, full, wav, ct).ConfigureAwait(false) : 0;

        // 3. What to listen to in one go. whisper.cpp: half-minute windows of whole stretches around the voices, some
        //    windows a run. Other engines: pieces of the film cut in pauses.
        var detected = lang ?? ReadText(Path.Combine(dir, "lang.txt"));
        FilmVoices? voices = null;
        if (engine is WhisperCppEngine finder)
        {
            progress.Report(new JobProgress("finding_voices", string.Empty, 0.04));
            _clock.At("voices" + key, 0);
            var search = new Straight<double>(p =>
            {
                _clock.At("voices" + key, p);
                progress.Report(new JobProgress("finding_voices", Percent(p, 1), 0.04));
            });
            voices = await VoicesAsync(finder, full, work, Path.Combine(dir, "voices.json"), c, search, ct).ConfigureAwait(false);
        }

        if (voices is not null)
        {
            var told = detected;
            detected = voices.Language(told);
            if (!string.IsNullOrEmpty(told) && detected != told)
            {
                _logger.LogWarning("Scribe: the audio of {Name} is labelled {Told}, but {Heard} is spoken in it", item.Name, told, detected);
            }

            if (voices.Stretches.Count == 0)
            {
                return new Heard(detected ?? string.Empty, new List<Word>(), wav.Seconds, 0, skipped, engine, full, dir, voices.Stretches);
            }
        }

        var plan = voices is null
            ? WavAudio.Plan(WavAudio.Energy(full, wav), 0.1, wav.Seconds, longPieces ? PieceSecondsGpu : PieceSecondsCpu).Select(p => new Piece(p.Start, p.End, null)).ToList()
            : VoiceWindows.Windows(voices.Stretches).Chunk(longPieces ? WindowsPerRunGpu : WindowsPerRunCpu).Select(run => new Piece(run[0][0].Start, run[^1][^1].End, run)).ToList();
        var total = plan.Sum(p => p.Weight);
        var heard = new List<Word>?[plan.Count];
        var fraction = new double[plan.Count];
        double resumed = 0;
        for (var i = 0; i < plan.Count; i++)
        {
            var saved = Path.Combine(dir, "piece" + i.ToString(CultureInfo.InvariantCulture) + ".json");
            if (File.Exists(saved))
            {
                heard[i] = JsonSerializer.Deserialize<List<Word>>(await File.ReadAllTextAsync(saved, ct).ConfigureAwait(false)) ?? new List<Word>();
                fraction[i] = 1;
                resumed += plan[i].Weight / total;
            }
        }

        var windows = voices is null ? total / 30 : total;
        void Report(string label)
        {
            double done = 0;
            for (var k = 0; k < plan.Count; k++)
            {
                done += fraction[k] * plan[k].Weight / total;
            }

            _clock.At("listen" + key, windows * done, windows, windows * resumed);
            progress.Report(new JobProgress(toEnglish ? "english" : "listening", label, 0.05 + (0.6 * done)));
        }

        // How much there will be to hear again, from the pieces heard so far, from the first on.
        void Look()
        {
            var ready = heard.TakeWhile(h => h is not null).ToList();
            if (engine is WhisperCppEngine whisper && ready.Count > 0 && !string.IsNullOrEmpty(detected))
            {
                Foresee(_clock, key, full, whisper, ready.SelectMany(h => h!).ToList(), plan.Take(ready.Count).Sum(p => p.Weight) / total, written ?? detected, terms, c.FillGaps, memory, wav.Seconds, voices?.Stretches, lines, dir);
            }
        }

        Report(string.Empty);
        Look();

        // 4. Listen to what is left. On a big processor (16 threads or more) two pieces at once: Whisper gains little
        //    past about eight threads each. Fewer threads while someone watches with transcoding.
        var cpuOnly = engine is WhisperCppEngine && !gpu;
        var workers = cpuOnly && c.Threads == 0 && Environment.ProcessorCount >= 16 ? 2 : 1;
        var gate = new SemaphoreSlim(workers, workers);
        var failedOver = false;
        var tasks = new List<Task>();
        for (var i = 0; i < plan.Count; i++)
        {
            if (heard[i] is not null)
            {
                continue;
            }

            // The language must be known before pieces run side by side.
            if (string.IsNullOrEmpty(detected) && tasks.Count > 0)
            {
                await Task.WhenAll(tasks).ConfigureAwait(false);
                tasks.Clear();
            }

            await gate.WaitAsync(ct).ConfigureAwait(false);
            var index = i;
            var task = Task.Run(
                async () =>
                {
                    try
                    {
                        var (start, end, run) = plan[index];
                        var label = (index + 1) + "/" + plan.Count;
                        Report(label);
                        var inPiece = new Straight<double>(f =>
                        {
                            fraction[index] = Math.Max(fraction[index], f);
                            Report(label);
                        });

                        var perWorker = workers > 1 ? Math.Min(8, (Environment.ProcessorCount - 2) / 2) : 0;
                        var use = engine is WhisperCppEngine cpuEngine && (!gpu || cpuEngine.Instead is not null)
                            ? (Busy(c) ? cpuEngine.WithThreads(Math.Max(1, (perWorker > 0 ? perWorker : cpuEngine.Threads) / 2)) : perWorker > 0 ? cpuEngine.WithThreads(perWorker) : cpuEngine)
                            : engine;
                        var spoken = string.IsNullOrEmpty(detected) ? null : detected;
                        Func<ISpeechEngine, Task<Transcript>> listen;
                        string? file = null;
                        if (run is not null)
                        {
                            listen = e => FilmVoices.ListenAsync((WhisperCppEngine)e, full, run, Path.Combine(work, "run" + index.ToString(CultureInfo.InvariantCulture)), spoken, prompt, toEnglish, inPiece, ct);
                        }
                        else
                        {
                            file = Path.Combine(work, "piece" + index.ToString(CultureInfo.InvariantCulture) + "." + engine.AudioFormat);
                            if (engine.AudioFormat == "wav")
                            {
                                WavAudio.WriteSlice(full, wav, start, end, file);
                            }
                            else
                            {
                                await FfmpegAsync(["-ss", start.ToString("0.###", CultureInfo.InvariantCulture), "-t", (end - start).ToString("0.###", CultureInfo.InvariantCulture), "-i", full, "-c:a", "libmp3lame", "-b:a", "48k", "-f", "mp3", file], ct).ConfigureAwait(false);
                            }

                            // The last words of the piece before (when it is already heard) keep spelling and style.
                            // Text without punctuation or in invented words would teach the next piece the same bad habit.
                            var before = index > 0 ? heard[index - 1] : null;
                            var tail = before is null ? string.Empty : string.Join(' ', before.Skip(Math.Max(0, before.Count - 25)).Select(w => w.Text));
                            if (tail.IndexOfAny(['.', '?', '!']) < 0 || (spoken is not null && TextLanguage.LooksForeign(tail, spoken)))
                            {
                                tail = string.Empty;
                            }

                            listen = async e =>
                            {
                                var t = await e.TranscribeAsync(file, spoken, (prompt + " " + tail).Trim(), toEnglish, inPiece, ct).ConfigureAwait(false);
                                return new Transcript(t.Language, t.Words.Select(w => w with { Start = w.Start + start, End = Math.Min(w.End + start, end + 1) }).ToList());
                            };
                        }

                        string language;
                        List<Word> piece;
                        try
                        {
                            (language, piece) = await listen(use).ConfigureAwait(false);
                        }
                        catch (InvalidOperationException e) when (use is WhisperCppEngine { Instead: not null })
                        {
                            // The second engine doesn't work here: Whisper, as ever, for the rest of the film.
                            _logger.LogWarning("Scribe: Parakeet failed ({Message}); going on with Whisper", e.Message);
                            failed = e.Message;
                            engine = Engine(c, gpu ? engine.Device : "cpu");
                            ((WhisperCppEngine)engine).Instead = null;
                            (language, piece) = await listen(engine).ConfigureAwait(false);
                        }
                        catch (InvalidOperationException e) when (use.Device.StartsWith("gpu", StringComparison.Ordinal))
                        {
                            // The graphics card failed: go on with the processor, and don't try the card again until the next check.
                            _logger.LogWarning("Scribe: the graphics card failed ({Message}); going on with the processor", e.Message);
                            _setup.GpuFailed(e.Message);
                            engine = Engine(c, "cpu");
                            failedOver = true;
                            (language, piece) = await listen(engine).ConfigureAwait(false);
                        }

                        if (file is not null)
                        {
                            File.Delete(file);
                        }

                        if (string.IsNullOrEmpty(detected) && !string.IsNullOrEmpty(language))
                        {
                            detected = language;
                            await File.WriteAllTextAsync(Path.Combine(dir, "lang.txt"), detected, ct).ConfigureAwait(false);
                        }

                        await File.WriteAllTextAsync(Path.Combine(dir, "piece" + index.ToString(CultureInfo.InvariantCulture) + ".json"), JsonSerializer.Serialize(piece), ct).ConfigureAwait(false);
                        heard[index] = piece;
                        fraction[index] = 1;
                        Look();
                    }
                    finally
                    {
                        gate.Release();
                    }
                },
                ct);
            tasks.Add(task);
            if (workers == 1 || string.IsNullOrEmpty(detected))
            {
                await task.ConfigureAwait(false);
            }
        }

        await Task.WhenAll(tasks).ConfigureAwait(false);
        if (failedOver)
        {
            _logger.LogInformation("Scribe: {Name} finished on the processor", item.Name);
        }

        var words = heard.SelectMany(h => h ?? new List<Word>()).ToList();
        await File.WriteAllTextAsync(Path.Combine(dir, Whole), Stamp(item, c, instead), ct).ConfigureAwait(false);
        var (second, again, earNote) = voices is not null && !toEnglish && c.Ears == "both" && engine is WhisperCppEngine both && _setup.Second(c) is { } ear && ParakeetEngine.Knows(detected)
            ? await SecondAsync(both, ear, full, plan, words, dir, work, detected!, key, progress, c, ct).ConfigureAwait(false)
            : (null, null, instead && engine is WhisperCppEngine { Instead: null } ? failed : null);
        return new Heard(detected ?? string.Empty, Segmenter.Clean(words), wav.Seconds, resumed, skipped, engine, full, dir, voices?.Stretches, lines, second, again, earNote);
    }

    /// <summary>Downloads the second engine when a job needs it for the first time; without it Whisper works alone, and the notes say so.</summary>
    private async Task SecondReadyAsync(PluginConfiguration c, HistoryEntry entry, JobReport report, IProgress<JobProgress> progress, CancellationToken ct)
    {
        if (EngineSetup.WantsParakeet(c) && !_setup.ParakeetReady)
        {
            progress.Report(new JobProgress("getting_engine", string.Empty, 0.01));
            if (await _setup.SecondReadyAsync(c, ct).ConfigureAwait(false) is { } why)
            {
                report.Add("second engine not ready (" + why + "): Whisper alone");
                entry.EarNote = why;
            }
        }
    }

    /// <summary>
    /// The same windows heard by the second engine, a few minutes for a film. Kept beside what Whisper heard: neither is
    /// asked twice for the same film. Then once more for each small change of the sound, only the seconds where the two differ
    /// and it may be the right one: a word it writes every time is worth more. Null when it doesn't work here.
    /// </summary>
    private async Task<(List<Word>? Words, List<List<Word>>? Again, string? Note)> SecondAsync(WhisperCppEngine whisper, ParakeetEngine ear, string audio, List<Piece> plan, List<Word> first, string dir, string work, string language, string key, IProgress<JobProgress> progress, PluginConfiguration c, CancellationToken ct)
    {
        var times = new List<List<Word>>();
        double film = Math.Max(1, plan.Sum(p => p.Run!.Count)), total = film * JobClock.EarTimes, done = 0;
        async Task<List<Word>> Hear(IReadOnlyList<List<Stretch>> windows, string name, Change? change)
        {
            var before = done;
            var tell = new Straight<double>(p =>
            {
                var at = Math.Min(1, (before + (windows.Count * p)) / total);
                _clock.At("ear" + key, at);
                progress.Report(new JobProgress("second_ear", Percent(at, 1), 0.66));
            });
            tell.Report(0);
            done += windows.Count;
            var saved = Path.Combine(dir, name + ".json");
            if (File.Exists(saved))
            {
                return JsonSerializer.Deserialize<List<Word>>(await File.ReadAllTextAsync(saved, ct).ConfigureAwait(false)) ?? [];
            }

            if (windows.Count == 0)
            {
                return [];
            }

            var use = whisper.WithThreads(whisper.Threads);
            use.Instead = (Busy(c) ? ear.WithThreads(Math.Max(1, ear.Threads / 2)) : ear).With(change);
            var said = (await FilmVoices.ListenAsync(use, audio, windows, Path.Combine(work, name), language, string.Empty, false, tell, ct).ConfigureAwait(false)).Words;
            await File.WriteAllTextAsync(saved, JsonSerializer.Serialize(said), ct).ConfigureAwait(false);
            return said;
        }

        try
        {
            var words = new List<Word>();
            foreach (var (piece, i) in plan.Select((p, i) => (p, i)))
            {
                words.AddRange(await Hear(piece.Run!, FormattableString.Invariant($"parakeet{i}"), null).ConfigureAwait(false));
            }

            times.Add(words);
            var again = TwoEars.Again(Segmenter.Clean(first), words, WavAudio.Read(audio).Seconds);
            total = film + (again.Count * ParakeetEngine.Changes.Count);
            foreach (var change in ParakeetEngine.Changes)
            {
                times.Add(await Hear(again, "parakeet-again-" + change.Name, change).ConfigureAwait(false));
            }

            return (times[0], times.Skip(1).ToList(), null);
        }
        catch (Exception e) when (e is InvalidOperationException || (times.Count > 0 && e is (IOException or InvalidDataException)))
        {
            _logger.LogWarning("Scribe: the second engine failed ({Message}); {Rest}", e.Message, times.Count > 0 ? "what it had heard is used" : "Whisper's words stay as they are");
            return times.Count > 0 ? (times[0], times.Skip(1).ToList(), null) : (null, null, e.Message);
        }
    }

    /// <summary>What is heard in one go: a piece of the film, or the windows of one run of whisper.cpp.</summary>
    private sealed record Piece(double Start, double End, IReadOnlyList<List<Stretch>>? Run)
    {
        /// <summary>Gets how much work it is: the seconds of a piece, or the windows (each costs the same).</summary>
        public double Weight => Run is null ? Math.Max(1, End - Start) : Run.Count;
    }

    /// <summary>Finds the voices; on the processor when the graphics card can't, and null when whisper.cpp can't at all.</summary>
    private async Task<FilmVoices?> VoicesAsync(WhisperCppEngine engine, string audio, string work, string saved, PluginConfiguration c, IProgress<double> progress, CancellationToken ct)
    {
        for (var use = engine; ; use = (WhisperCppEngine)Engine(c, "cpu"))
        {
            try
            {
                return await FilmVoices.FindAsync(use, audio, work, saved, ct, progress).ConfigureAwait(false);
            }
            catch (InvalidOperationException e)
            {
                _logger.LogWarning("Scribe: finding the voices failed on {Device}: {Message}", use.Device, e.Message);
                if (!use.Device.StartsWith("gpu", StringComparison.Ordinal))
                {
                    return null;
                }
            }
        }
    }

    /// <summary>
    /// Finds stretches where Whisper wrote another language or was very unsure, asks the audio which language is
    /// spoken there, and either hears them again (the film's language: Whisper was dragged along by a scene before)
    /// or takes them out to mark them. Only with whisper.cpp, which can say how sure it is and detect the language.
    /// </summary>
    private async Task<(List<Word> Words, List<ForeignStretch> Foreign)> CheckLanguagesAsync(Heard heard, string spoken, string written, PluginConfiguration c, string work, HistoryEntry? entry, IProgress<JobProgress> progress, string key, JobReport? report, CancellationToken ct, IReadOnlyCollection<string> terms, GapMemory? memory = null, List<Doubt>? doubts = null)
    {
        var full = heard.AudioPath;
        if (heard.Engine is not WhisperCppEngine whisper || !File.Exists(full) || string.IsNullOrEmpty(spoken))
        {
            return (heard.Words, new List<ForeignStretch>());
        }

        // How far a second listen is, on the clock and on the page.
        Action<double, double> Work(string step, string stage) => (done, all) =>
        {
            _clock.At(step + key, done, all);
            progress.Report(new JobProgress(stage, Percent(done, all), step == "gaps" ? 0.7 : 0.8));
        };

        var words = heard.Words;
        var clips = new ClipMemory(Path.Combine(heard.Folder, Clips));
        whisper.Memory = clips;
        var known = await _setup.WordsAsync(written, ct).ConfigureAwait(false);
        var names = known is null ? null : new Vocabulary(known, terms);
        var phrases = await _setup.PhrasesAsync(written, ct).ConfigureAwait(false);
        var vocabulary = TextLanguage.Knows(written) ? names : null;
        if (heard.Second is { Count: > 0 } second && spoken == written)
        {
            // Two engines on the same film: what both say stays, where they differ the surer one is taken.
            report?.Part("Where the two engines differ, " + written);
            report?.Add(phrases is null ? "no table of which words go together" : "told also by which words go together");
            report?.Add("in brackets: of the other times the second engine heard it, how many it wrote the first one's words, and how many its own");
            // Misheard names put right in each first, so that the two agree on them.
            words = GlossaryFixer.Fix(words, terms, out _, names);
            second = GlossaryFixer.Fix(Segmenter.Clean(second), terms, out _, names);
            var again = heard.Again?.Select(a => (IReadOnlyList<Word>)GlossaryFixer.Fix(Segmenter.Clean(a), terms, out _, names)).ToList();
            var joined = TwoEars.Join(words, second, names, report is null ? null : report.Add, phrases, again);
            report?.Add($"{joined.Same} words the same in both, {joined.Changed} places put right, {joined.Added} words only the second heard");
            words = joined.Words;
            doubts?.AddRange(joined.Doubts);
            if (entry is not null)
            {
                entry.EarFixes = joined.Changed + joined.Added;
            }
        }

        if (c.FillGaps)
        {
            progress.Report(new JobProgress("filling_gaps", string.Empty, 0.7));
            _clock.At("gaps" + key, 0);
            try
            {
                report?.Part("Silences heard again, " + written);
                var (filled, found) = await GapFill.RunAsync(whisper, full, words, spoken, written == "en" && spoken != "en", work, ct, report is null ? null : report.Add, vocabulary, memory, Work("gaps", "filling_gaps"), heard.Voices, heard.Lines, SidesPath(full), heard.Second is null ? null : _setup.Second(c)).ConfigureAwait(false);
                words = filled;
                if (entry is not null)
                {
                    entry.GapLines = found;
                }

                if (found > 0)
                {
                    _logger.LogInformation("Scribe: {Found} lines found again in the silences of {Name}", found, heard.AudioPath);
                }
            }
            catch (Exception e) when (e is InvalidOperationException or IOException)
            {
                _logger.LogWarning("Scribe: listening again to the silences failed ({Message}); going on without", e.Message);
            }
        }

        // Words Whisper placed seconds after they were said go back after the word before, and misheard names are put
        // right first, so they count as names and not as words of another language.
        float[] energy = [];
        try
        {
            energy = WavAudio.Energy(full, WavAudio.Read(full));
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            _logger.LogDebug("Scribe: word places not checked: {Message}", e.Message);
        }

        report?.Part("Words put right before the check, " + written);
        words = WordRepair.Before(words, energy, written, terms, known, out var moved, out var before, report is null ? null : report.Add, phrases);
        if (moved > 0)
        {
            _logger.LogInformation("Scribe: {Moved} words put back where they were said", moved);
        }

        if (entry is not null)
        {
            entry.NameFixes = before;
        }

        progress.Report(new JobProgress("checking_languages", string.Empty, 0.8));
        _clock.At("check" + key, 0);
        try
        {
            report?.Part("Doubtful lines, " + written);
            var r = await LanguageCheck.RunAsync(whisper, full, words, spoken, written, c.MarkForeign, work, ct, report is null ? null : report.Add, vocabulary, Work("check", "checking_languages")).ConfigureAwait(false);
            if (entry is not null)
            {
                entry.Foreign = r.Foreign.Count;
                entry.Recovered = r.Recovered;
            }

            if (r.Foreign.Count > 0 || r.Recovered > 0)
            {
                _logger.LogInformation("Scribe: {Foreign} stretches in another language, {Recovered} heard again", r.Foreign.Count, r.Recovered);
            }

            clips.Save(true);
            return (r.Words, r.Foreign);
        }
        catch (Exception e) when (e is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            _logger.LogWarning("Scribe: language check skipped: {Message}", e.Message);
            return (words, new List<ForeignStretch>());
        }
        finally
        {
            whisper.Memory = null;
        }
    }

    /// <summary>
    /// From what was heard to the subtitles: stretches in another language marked (or heard again when Whisper was
    /// dragged into it), invented text taken out, names and spelling fixed, lines cut by the rules.
    /// </summary>
    private async Task<List<Cue>> CuesAsync(Heard heard, string spoken, string written, PluginConfiguration c, SubtitleRules rules, Dossier.Dossier dossier, string work, HistoryEntry? entry, JobReport report, IProgress<JobProgress> progress, string key, GapMemory? memory, CancellationToken ct)
    {
        var terms = dossier.AllTerms;
        report.Part("Listening, " + written);
        report.Add($"spoken {spoken}, {heard.Seconds / 60:0} minutes, on {heard.Engine.Device}, {heard.Words.Count} words heard, {heard.Resumed:0%} from an earlier start, {heard.Skipped:0} s of intro and credits skipped");
        var doubts = new List<Doubt>();
        var (words, foreign) = await CheckLanguagesAsync(heard, spoken, written, c, work, entry, progress, key, report, ct, terms, memory, doubts).ConfigureAwait(false);
        progress.Report(new JobProgress("writing", written, 0.9));
        _clock.At("write" + key, 0);
        report.Part("Words changed, " + written);
        var known = await _setup.WordsAsync(written, ct).ConfigureAwait(false);
        words = WordRepair.After(words, written, terms, known, out var fixes, out var spelt, report.Add, await _setup.PhrasesAsync(written, ct).ConfigureAwait(false));
        if (entry is not null)
        {
            entry.SpellFixes = spelt;
            entry.NameFixes += fixes;
        }

        report.Heard("Heard the first time, " + written, heard.Words);
        if (heard.Second is not null)
        {
            report.Heard("Heard by the second engine, " + written, heard.Second);
        }

        report.Heard("Written, " + written, words);
        var cues = Segmenter.Build(words, rules, written);
        if (spoken != written)
        {
            // English from Italian: no word of it is said at any moment.
            cues.ForEach(x => x.Moments = null);
        }
        else
        {
            // What it wasn't sure of, to ask in the window where the lines are corrected.
            Doubts.Place(cues, doubts.Concat(Doubts.Unsure(words)));
        }

        return WithLabels(cues, foreign, written, rules);
    }

    /// <summary>What was put right by hand before: names and words wherever they are, and single lines if they are the same.</summary>
    private List<Cue> Corrected(BaseItem item, string lang, List<Cue> cues, Dossier.Dossier dossier, SubtitleRules rules, JobReport report)
    {
        var fixes = dossier.Glossary.Fixes;
        var edits = _corrections.Of(item.Id, lang);
        if (fixes.Count == 0 && edits.Count == 0)
        {
            return cues;
        }

        cues = LineEdits.Apply(LineEdits.Fix(cues, fixes, rules, lang, out var words), edits, out var lines);
        report.Add($"put right by hand before, {lang}: {words} words, {lines} of {edits.Count} lines");
        return cues;
    }

    /// <summary>The subtitles of a track with the moment each word is said, when the track is one Scribe made from the sound.</summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="index">The track's number.</param>
    /// <returns>The subtitles; empty for any other track.</returns>
    public List<Cue> Spoken(BaseItem item, int index)
    {
        var path = Tracks(item).FirstOrDefault(s => s.Type == MediaStreamType.Subtitle && s.IsExternal && s.Index == index)?.Path;
        var file = path is null ? null : ScribeFiles.Find(item).Find(f => f.Kind == "made" && Path.GetFullPath(f.FullPath) == Path.GetFullPath(path));
        return file is null ? [] : _words.Load(item.Id, file.Language).Where(x => x.Moments is not null).ToList();
    }

    /// <summary>What one of Scribe's files says.</summary>
    /// <param name="file">The file.</param>
    /// <returns>The subtitles.</returns>
    public static List<Cue> Cues(ScribeFile file) => file.Format == "ass" ? SubtitleWriter.ReadAss(File.ReadAllText(file.FullPath)) : SubtitleWriter.ReadSrt(File.ReadAllText(file.FullPath));

    /// <summary>What one of Scribe's files says, with what Scribe isn't sure of.</summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="file">The file.</param>
    /// <returns>The subtitles.</returns>
    public List<Cue> Asked(BaseItem item, ScribeFile file)
    {
        var cues = Cues(file);
        _words.Fill(item.Id, file.Language, cues);
        return cues;
    }

    /// <summary>
    /// Changes lines of a file Scribe made, as asked from its window. What is changed is kept: made again, the subtitles
    /// get the same corrections, and a word put right everywhere is written right in the next episodes too.
    /// </summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="file">The file.</param>
    /// <param name="edits">The lines changed: when they start, what they said, what they say.</param>
    /// <param name="fix">A word to put right everywhere, or null.</param>
    /// <param name="c">Settings.</param>
    /// <param name="settled">Words Scribe wasn't sure of, that somebody has now listened to.</param>
    /// <returns>How many words were put right elsewhere; null when a line isn't there any more (the file was made again meanwhile).</returns>
    public int? Correct(BaseItem item, ScribeFile file, IReadOnlyCollection<LineEdit> edits, WordFix? fix, PluginConfiguration c, string? settled = null)
    {
        lock (_correcting)
        {
            var rules = Rules(c);
            var cues = Cues(file);
            _words.Fill(item.Id, file.Language, cues);
            var done = new List<LineEdit>();
            foreach (var e in edits)
            {
                var i = cues.FindIndex(x => Math.Abs(x.Start - e.Start) < 0.02 && LineEdits.Said(x) == e.Was);
                if (i < 0)
                {
                    return null;
                }

                // Said to be right as it is: not a letter changes, and that is worth remembering too.
                var same = e.Now == e.Was;
                var lines = same ? cues[i].Lines : LineEdits.Lines(e.Now, rules, file.Language);
                var asks = Doubts.Carry(cues[i].Asks?.Where(a => settled is null || a.From != settled).ToList(), lines);
                if (!same || asks is null)
                {
                    done.Add(new LineEdit { Start = cues[i].Start, Was = e.Was, Now = string.Join('\n', lines), Sure = same });
                }

                if (lines.Count == 0)
                {
                    cues.RemoveAt(i);
                }
                else
                {
                    cues[i] = new Cue { Start = cues[i].Start, End = cues[i].End, Lines = lines, Moments = Moments.Carry(cues[i].Lines, cues[i].Moments, lines), Asks = asks };
                }
            }

            var words = 0;
            var owner = Dossier.DossierBuilder.Owner(item);
            var glossary = _dossiers.Load(owner.Id.ToString("N")) ?? new Dossier.Glossary { Key = owner.Id.ToString("N"), Title = owner.Name ?? string.Empty };
            if (fix is not null && LineEdits.Sound(fix))
            {
                fix = new WordFix { From = fix.From.Trim(), To = fix.To.Trim() };
                cues = LineEdits.Fix(cues, [fix], rules, file.Language, out words);
            }

            // The same subtitles in the other format too, when there are both.
            var twin = Path.ChangeExtension(file.FullPath, file.Format == "ass" ? ".srt" : ".ass");
            foreach (var path in new[] { file.FullPath, twin }.Where(p => File.Exists(p) && (words > 0 || edits.Any(e => e.Now != e.Was))))
            {
                Disk.Save(path, path.EndsWith(".ass", StringComparison.OrdinalIgnoreCase) ? SubtitleWriter.Ass(cues, StylePresets.Resolve(c), glossary.Title, StylePresets.Highlight(c)) : SubtitleWriter.Srt(cues));
            }

            if (file.Kind == "made")
            {
                Remember(item, file.Language, cues);
            }

            _corrections.Add(item.Id, file.Language, done);
            if (fix is not null && LineEdits.Sound(fix))
            {
                // Only the latest word on each; and a name is worth telling the engine about.
                glossary.Fixes.RemoveAll(f => f.From == fix.From || (f.From == fix.To && f.To == fix.From));
                glossary.Fixes.Add(fix);
                if (char.IsUpper(fix.To[0]) && !glossary.Terms().Contains(fix.To, StringComparer.OrdinalIgnoreCase))
                {
                    glossary.Removed.RemoveAll(r => r.Equals(fix.To, StringComparison.OrdinalIgnoreCase));
                    glossary.Added.Add(fix.To);
                }

                _dossiers.Save(glossary);
            }

            _logger.LogInformation("Scribe: {Lines} lines and {Words} words of {Name} put right by hand", done.Count, words, item.Name);
            return words;
        }
    }

    /// <summary>A few seconds of a film's sound, to hear what a line says.</summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="lang">The language of the subtitles: its audio track when there is one.</param>
    /// <param name="from">Start, in seconds.</param>
    /// <param name="to">End, in seconds.</param>
    /// <param name="c">Settings.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>An mp3.</returns>
    public async Task<byte[]> SoundAsync(BaseItem item, string lang, double from, double to, PluginConfiguration c, CancellationToken ct)
    {
        from = Math.Max(0, from);
        var seconds = Math.Clamp(to - from, 0.5, 20);
        var file = Path.Combine(_setup.Temp, "sound-" + Guid.NewGuid().ToString("N") + ".mp3");
        await _sound.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            var track = TypeMap(item, AudioIn(item, lang) ?? PickAudio(item, c, null, [lang]), MediaStreamType.Audio, "a");
            await FfmpegAsync(["-ss", N(from), "-t", N(seconds), "-i", item.Path!, "-map", track, "-vn", "-sn", "-dn", "-ac", "2", "-ar", "44100", "-c:a", "libmp3lame", "-b:a", "128k", "-f", "mp3", file], ct).ConfigureAwait(false);
            return await File.ReadAllBytesAsync(file, ct).ConfigureAwait(false);
        }
        finally
        {
            _sound.Release();
            File.Delete(file);
        }
    }

    /// <summary>
    /// Subtitles to watch with while the silences and the doubtful lines are heard again, which in a hard film takes
    /// hours: what was heard so far without the lines in doubt. "Draft" is in the name, and the finished ones take their place.
    /// Only when there are none of Scribe's yet.
    /// </summary>
    private async Task DraftAsync(BaseItem item, string dir, string lang, Heard heard, PluginConfiguration c, SubtitleRules rules, IReadOnlyCollection<string> terms, IReadOnlyCollection<WordFix> fixes, JobReport report, CancellationToken ct)
    {
        if (heard.Engine is not WhisperCppEngine || ScribeFiles.Find(item).Any(f => f.Language == lang && f.Kind == "made"))
        {
            return;
        }

        try
        {
            var known = await _setup.WordsAsync(lang, ct).ConfigureAwait(false);
            var names = known is null ? null : new Vocabulary(known, terms);
            var words = WordRepair.Before(Hallucinations.Remove(heard.Words), [], lang, terms, known, out _, out _);
            var doubts = LanguageCheck.Questions(words, lang, TextLanguage.Knows(lang) ? names : null, heard.Seconds);
            words = words.Where(w => !doubts.Any(q => w.Start < q.To && w.End > q.From)).ToList();
            var cues = LineEdits.Fix(Segmenter.Build(WordRepair.After(words, lang, terms, known, out _, out _), rules, lang), fixes, rules, lang, out _);
            if (cues.Count == 0)
            {
                return;
            }

            if (c.DropFinalPeriod)
            {
                cues = FinalPeriod.Drop(cues);
            }

            foreach (var old in ScribeFiles.Find(item).Where(f => f.Language == lang && f.Kind == "draft"))
            {
                File.Delete(old.FullPath);
            }

            var path = Path.Combine(dir, Path.GetFileNameWithoutExtension(item.Path!) + "." + lang + ".scribe-" + (lang == "it" ? "bozza" : "draft") + ".srt");
            Disk.Save(path, SubtitleWriter.Srt(cues));
            report.Add($"draft written after the first listen: {cues.Count} subtitles, without {doubts.Count} stretches in doubt");
            _logger.LogInformation("Scribe: a draft of the subtitles of {Name} is ready ({Count})", item.Name, cues.Count);
            Refresh(item);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning("Scribe: the draft for {Name} couldn't be written: {Message}", item.Name, e.Message);
        }
    }

    private static List<Cue> WithLabels(List<Cue> cues, List<ForeignStretch> foreign, string subtitleLanguage, SubtitleRules rules)
        => foreign.Count == 0 ? cues : ForeignLabels.Insert(cues, foreign.Select(f => (f.Start, f.End, ForeignLabels.Text(subtitleLanguage, f.Language))), rules);

    /// <summary>Whether someone is watching with transcoding right now (Whisper then leaves them processors).</summary>
    private bool Busy(PluginConfiguration c)
    {
        if (!c.YieldToPlayback)
        {
            return false;
        }

        try
        {
            return _sessions.Sessions.Any(s => s.NowPlayingItem is not null && s.TranscodingInfo is not null);
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Silences the intro and end credits Jellyfin knows about, in Scribe's copy of the audio.</summary>
    /// <returns>Seconds silenced.</returns>
    private async Task<double> SilenceSegmentsAsync(BaseItem item, string full, WavInfo wav, CancellationToken ct)
    {
        try
        {
            var found = await _segments.GetSegmentsAsync(item, [MediaSegmentType.Intro, MediaSegmentType.Outro], _library.GetLibraryOptions(item), true).ConfigureAwait(false);
            double total = 0;
            foreach (var seg in found ?? Enumerable.Empty<MediaSegmentDto>())
            {
                ct.ThrowIfCancellationRequested();
                var start = seg.StartTicks / 10_000_000.0;
                var end = seg.EndTicks / 10_000_000.0;
                if (end - start < 5 || end - start > 600)
                {
                    continue; // too short to matter, or too long to be a real intro or credits
                }

                WavAudio.Silence(full, wav, start, end);
                total += end - start;
            }

            if (total > 0)
            {
                _logger.LogInformation("Scribe: skipping {Seconds:0} s of intro and credits in {Name}", total, item.Name);
            }

            return total;
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or IOException or NotSupportedException)
        {
            _logger.LogDebug("Scribe: media segments not available: {Message}", e.Message);
            return 0;
        }
    }

    /// <summary>Subtitles in the spoken language that came with the title (a text file next to it, or text inside it).</summary>
    /// <param name="original">Only others' subtitles (not Scribe's own or its copies), and their text as it is.</param>
    private async Task<List<Cue>?> ExistingAsync(BaseItem item, string lang, string work, CancellationToken ct, bool original = false)
    {
        var candidates = Tracks(item)
            .Where(s => s.Type == MediaStreamType.Subtitle && !s.IsForced && Languages.Find(s.Language)?.Code == lang && IsText(s) && !ScribeFiles.IsDraft(s.Path))
            .Where(s => !original || !IsScribes(s))
            .OrderBy(s => (s.Title ?? string.Empty).Contains("SDH", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            .ThenBy(s => s.IsExternal ? 0 : 1)
            .ToList();
        foreach (var s in candidates)
        {
            try
            {
                if (IsScribes(s) && s.Path!.EndsWith(".scribe.ass", StringComparison.OrdinalIgnoreCase))
                {
                    return SubtitleWriter.ReadAss(await File.ReadAllTextAsync(s.Path, ct).ConfigureAwait(false));
                }

                string srt;
                if (s.IsExternal && !string.IsNullOrEmpty(s.Path) && s.Path.EndsWith(".srt", StringComparison.OrdinalIgnoreCase))
                {
                    srt = SubtitleEncoding.Read(await File.ReadAllBytesAsync(s.Path, ct).ConfigureAwait(false), lang);
                }
                else
                {
                    var file = Path.Combine(work, "existing.srt");
                    if (s.IsExternal && !string.IsNullOrEmpty(s.Path))
                    {
                        // ffmpeg reads only UTF-8.
                        var plain = Path.Combine(work, "existing-utf8" + Path.GetExtension(s.Path));
                        await File.WriteAllTextAsync(plain, SubtitleEncoding.Read(await File.ReadAllBytesAsync(s.Path, ct).ConfigureAwait(false), lang), ct).ConfigureAwait(false);
                        try
                        {
                            await FfmpegAsync(["-i", plain, "-f", "srt", file], ct).ConfigureAwait(false);
                        }
                        finally
                        {
                            File.Delete(plain);
                        }
                    }
                    else
                    {
                        await FfmpegAsync(["-i", item.Path!, "-map", TypeMap(item, s, MediaStreamType.Subtitle, "s"), "-f", "srt", file], ct).ConfigureAwait(false);
                    }

                    srt = await File.ReadAllTextAsync(file, ct).ConfigureAwait(false);
                    File.Delete(file);
                }

                var cues = original ? SubtitleWriter.ReadSrt(srt) : SubtitleCleaner.Clean(SubtitleWriter.ReadSrt(srt));
                if (cues.Count >= (original ? 1 : 20))
                {
                    return cues;
                }
            }
            catch (Exception e) when (e is IOException or InvalidOperationException or UnauthorizedAccessException)
            {
                _logger.LogDebug("Scribe: could not read subtitle stream {Index}: {Message}", s.Index, e.Message);
            }
        }

        return null;
    }

    private static bool IsScribes(MediaStream s) => s.IsExternal && ScribeFiles.IsOurs(s.Path);

    /// <summary>Whether a language has others' text subtitles and no copy in Scribe's look yet.</summary>
    private static bool NeedsStyledCopy(BaseItem item, string lang)
    {
        var streams = (item.GetMediaStreams() ?? new List<MediaStream>()).Where(s => s.Type == MediaStreamType.Subtitle && !s.IsForced && Languages.Find(s.Language)?.Code == lang).ToList();
        return streams.Any(s => !IsScribes(s) && IsText(s))
            && !ScribeFiles.Find(item).Any(f => f.Language == lang && f.Kind == "styled");
    }

    /// <summary>Reads a subtitle file of any text format (srt, ass, vtt…) through ffmpeg.</summary>
    private async Task<List<Cue>> ReadAnyAsync(byte[] data, string format, string lang, string work, CancellationToken ct)
    {
        var ext = new string((format ?? "srt").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        var input = Path.Combine(work, "downloaded." + (ext.Length > 0 ? ext : "srt"));
        var text = SubtitleEncoding.Read(data, lang);
        await File.WriteAllTextAsync(input, text, ct).ConfigureAwait(false);
        try
        {
            if (ext is "srt" or "subrip")
            {
                return SubtitleWriter.ReadSrt(text);
            }

            var output = Path.Combine(work, "downloaded-read.srt");
            await FfmpegAsync(new[] { "-i", input, "-f", "srt", output }, ct).ConfigureAwait(false);
            var cues = SubtitleWriter.Whole(SubtitleWriter.ReadSrt(await File.ReadAllTextAsync(output, ct).ConfigureAwait(false)));
            File.Delete(output);
            return cues;
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            _logger.LogWarning("Scribe: could not read the downloaded subtitles for the copy with the look: {Message}", e.Message);
            return new List<Cue>();
        }
        finally
        {
            File.Delete(input);
        }
    }

    /// <summary>
    /// Writes a copy of others' subtitles in the chosen look (.styled.ass), for the apps that don't take the web
    /// player's look (TVs). The text is that of the original; the times are first put in step with this copy of the
    /// film when they clearly aren't (see <see cref="SyncFix"/>).
    /// </summary>
    private async Task StyledCopyAsync(BaseItem item, HistoryEntry entry, string lang, List<Cue> cues, PluginConfiguration c, string work, IProgress<JobProgress> progress, CancellationToken ct)
    {
        if (c.SyncCopies)
        {
            try
            {
                progress.Report(new JobProgress("syncing", lang, 0.02));
                var audioFile = await AudioFileAsync(item, PickAudio(item, c, null, [lang]), c, work, progress, string.Empty, ct).ConfigureAwait(false);
                var r = SyncFix.Find(cues, WavAudio.Energy(audioFile, WavAudio.Read(audioFile)));
                if (r.Sure)
                {
                    cues = SyncFix.Apply(cues, r);
                    entry.Synced.Add(lang + ": " + r.Shift.ToString("+0.0;-0.0", CultureInfo.InvariantCulture) + " s" + (r.Drift != 0 ? " (fps)" : string.Empty));
                    _logger.LogInformation("Scribe: {Lang} subtitles of {Name} moved by {Shift:0.0} s (speed {Drift:0.0000})", lang, item.Name, r.Shift, r.Drift);
                }
            }
            catch (Exception e) when (e is IOException or InvalidOperationException)
            {
                _logger.LogWarning("Scribe: could not check the timing of the {Lang} subtitles: {Message}", lang, e.Message);
            }
        }

        WriteStyledCopy(item, OutputFolder(item, entry), lang, cues, c);
        entry.Styled.Add(lang);
    }

    private void WriteStyledCopy(BaseItem item, string dir, string lang, List<Cue> cues, PluginConfiguration c)
    {
        var name = Path.GetFileNameWithoutExtension(item.Path!);
        foreach (var old in ScribeFiles.Find(item).Where(f => f.Language == lang && f.Kind == "styled"))
        {
            try
            {
                File.Delete(old.FullPath);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }

        var path = Path.Combine(dir, name + "." + lang + ".styled.ass");
        Disk.Save(path, SubtitleWriter.Ass(cues, StylePresets.Resolve(c), Title(item)));
        _logger.LogInformation("Scribe: wrote a copy in the chosen look of the {Lang} subtitles of {Name}", lang, item.Name);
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

    /// <summary>
    /// After a job: what was heard is kept, to go on later if it stopped, or to make the subtitles again without
    /// hearing the whole film (a new version of Scribe, a name put right). It takes less than a megabyte; the film's audio,
    /// hundreds, is kept only for a job to go on with.
    /// </summary>
    private static void Tidy(string work, bool stopped)
    {
        try
        {
            if (!stopped)
            {
                foreach (var f in Directory.GetFiles(work).Where(f => Path.GetFileName(f) != Lines))
                {
                    File.Delete(f);
                }

                var heard = Directory.GetDirectories(work).ToLookup(d => File.Exists(Path.Combine(d, Whole)));
                foreach (var d in heard[false])
                {
                    Directory.Delete(d, true);
                }

                if (!heard[true].Any())
                {
                    Directory.Delete(work, true);
                }

                return;
            }

            // Keep the pieces heard and the film's audio (reading a big video file again takes minutes);
            // drop the half-written slices.
            foreach (var f in Directory.GetFiles(work).Where(f => Path.GetFileName(f).StartsWith("piece", StringComparison.Ordinal) || f.EndsWith(".part", StringComparison.Ordinal)))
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

    /// <summary>Removes the work of jobs stopped more than two weeks ago and never finished, what was heard more than three months ago, and old audio.</summary>
    private void CleanOldWork()
    {
        try
        {
            foreach (var d in Directory.GetDirectories(_setup.Temp).Where(d => Path.GetFileName(d).Length == 32))
            {
                var whole = Directory.GetDirectories(d).Any(x => File.Exists(Path.Combine(x, Whole)));
                if (Directory.GetLastWriteTimeUtc(d) < DateTime.UtcNow.AddDays(whole ? -90 : -14))
                {
                    Directory.Delete(d, true);
                    continue;
                }

                // The audio of a stopped job is worth keeping a few days, not more: it is large.
                foreach (var audio in Directory.GetFiles(d, "audio*.wav"))
                {
                    if (File.GetLastWriteTimeUtc(audio) < DateTime.UtcNow.AddDays(-3))
                    {
                        File.Delete(audio);
                    }
                }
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

    /// <summary>An ffmpeg map for a track by its place among the tracks of its kind ("0:a:1"), which stays right when
    /// Jellyfin's stream numbers don't match ffmpeg's.</summary>
    private string TypeMap(BaseItem item, MediaStream? stream, MediaStreamType type, string letter)
    {
        if (stream is null)
        {
            return "0:" + letter + ":0";
        }

        var same = Tracks(item).Where(x => x.Type == type && !x.IsExternal).OrderBy(x => x.Index).ToList();
        var place = same.FindIndex(x => x.Index == stream.Index);
        return "0:" + letter + ":" + Math.Max(0, place).ToString(CultureInfo.InvariantCulture);
    }

    private bool HasSeveralAudioLanguages(BaseItem item)
        => Tracks(item).Where(s => s.Type == MediaStreamType.Audio && !s.IsExternal).Select(s => Languages.Find(s.Language)?.Code).OfType<string>().Distinct().Count() > 1;

    private MediaStream? PickAudio(BaseItem item, PluginConfiguration c, string? original, IReadOnlyList<string> targets)
    {
        // The original-language track first, when asked (and a translator will turn it into the chosen languages).
        foreach (var pref in (original is null ? Array.Empty<string>() : new[] { original }).Concat(c.AudioPreference ?? Array.Empty<string>()))
        {
            if (AudioIn(item, pref) is { } hit)
            {
                return hit;
            }
        }

        // The default track; but when it isn't in a language asked for and another one is, that one: Italian
        // subtitles of a film with English and Italian audio are made from the Italian.
        var audio = AudioTracks(item);
        var usual = audio.FirstOrDefault(s => s.IsDefault) ?? audio.FirstOrDefault();
        return Languages.Find(usual?.Language)?.Code is { } spoken && targets.Contains(spoken) ? AudioIn(item, spoken) ?? usual : targets.Select(t => AudioIn(item, t)).FirstOrDefault(t => t is not null) ?? usual;
    }

    /// <summary>
    /// The audio track in a language, commentaries and descriptions for the blind left out. With dialogue only, one with a
    /// centre speaker before a stereo one of the same language: the voices are on their own there.
    /// </summary>
    private MediaStream? AudioIn(BaseItem item, string lang)
    {
        var not = new[] { "comment", "descri", "non vedenti", "impaired" };
        return AudioTracks(item)
            .Where(s => Languages.Find(s.Language)?.Code == lang && !not.Any(n => (s.Title ?? string.Empty).Contains(n, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(s => (Plugin.Instance?.Configuration.DialogueFocus ?? true) && s.Channels is 6 or 8)
            .ThenByDescending(s => s.IsDefault)
            .FirstOrDefault();
    }

    private List<MediaStream> AudioTracks(BaseItem item)
        => Tracks(item).Where(s => s.Type == MediaStreamType.Audio && !s.IsExternal).ToList();

    // When each word is said, kept whether or not it lights up today: turned on tomorrow, it works on these too.
    private void Remember(BaseItem item, string lang, IReadOnlyList<Cue> cues)
    {
        try
        {
            _words.Save(item.Id, lang, cues);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning("Scribe: the times of the words of {Name} couldn't be kept: {Message}", item.Name, e.Message);
        }
    }

    private void Write(BaseItem item, string dir, string lang, List<Cue> cues, PluginConfiguration c, string title)
    {
        var name = Path.GetFileNameWithoutExtension(item.Path!);
        var basePath = Path.Combine(dir, name + "." + lang + ".scribe");

        // Scribe's older files for this language are replaced, not left beside the new ones: in the other folder
        // (film folder or Jellyfin's metadata folder), in a format no longer chosen, made when Scribe was called Echo,
        // or with the language written another way ("ita", "Italian"). Otherwise Jellyfin lists two tracks.
        var making = c.Format switch { "ass" => new[] { ".ass" }, "both" => new[] { ".srt", ".ass" }, _ => new[] { ".srt" } };
        var keep = making.Select(ext => Path.GetFullPath(basePath + ext)).ToHashSet(StringComparer.Ordinal);
        if (c.DropFinalPeriod)
        {
            cues = FinalPeriod.Drop(cues);
        }

        // The new ones first: if they can't be written, the older ones are still there.
        if (c.Format is not "ass")
        {
            Disk.Save(basePath + ".srt", SubtitleWriter.Srt(cues));
        }

        if (c.Format is "ass" or "both")
        {
            Disk.Save(basePath + ".ass", SubtitleWriter.Ass(cues, StylePresets.Resolve(c), title, StylePresets.Highlight(c)));
        }

        Remember(item, lang, cues);

        foreach (var old in ScribeFiles.Find(item).Where(f => f.Language == lang && (f.Kind is "made" or "draft") && !keep.Contains(Path.GetFullPath(f.FullPath))))
        {
            try
            {
                File.Delete(old.FullPath);
                _logger.LogInformation("Scribe: removed the older {File}", old.FullPath);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning("Scribe: could not remove the older {File}: {Message}", old.FullPath, e.Message);
            }
        }

        _logger.LogInformation("Scribe: wrote {Count} subtitles in {Lang} for {Name}", cues.Count, lang, item.Name);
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
