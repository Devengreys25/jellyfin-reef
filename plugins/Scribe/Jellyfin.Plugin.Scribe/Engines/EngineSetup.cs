using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Scribe.Configuration;
using Jellyfin.Plugin.Scribe.Text;
using MediaBrowser.Common.Configuration;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Scribe.Engines;

/// <summary>Where Scribe keeps its files, and the download of whisper.cpp and its models.</summary>
public sealed class EngineSetup
{
    /// <summary>The model used to translate into English while listening (large-v3-turbo can't translate).</summary>
    public const string TranslateModel = "medium-q5_0";

    /// <summary>The careful model: used for the whole film at the accurate speed, and for second listens.</summary>
    public const string AccurateModel = "large-v3-q5_0";

    /// <summary>The whisper.cpp version Scribe downloads.</summary>
    public const string WhisperVersion = EngineFiles.WhisperVersion;

    private const string VoiceFile = "ggml-silero-v5.1.2.bin";

    private readonly IHttpClientFactory _http;
    private readonly ILogger<EngineSetup> _logger;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, IReadOnlyDictionary<string, int>?> _words = new();
    private readonly object _lock = new();
    private readonly SemaphoreSlim _probeLock = new(1, 1);
    private Task? _download;
    private string? _probeKey;
    private string? _probeDevice;
    private bool _notCompared;

    /// <summary>Initializes a new instance of the <see cref="EngineSetup"/> class.</summary>
    /// <param name="paths">Application paths.</param>
    /// <param name="http">HTTP clients.</param>
    /// <param name="logger">Logger.</param>
    public EngineSetup(IApplicationPaths paths, IHttpClientFactory http, ILogger<EngineSetup> logger)
    {
        _http = http;
        _logger = logger;
        Root = Path.Combine(paths.DataPath, "scribe");
        Temp = Path.Combine(paths.CachePath, "scribe");

        // Scribe was called Echo: bring along its engine, models, history and glossaries, and unfinished work.
        foreach (var (old, now) in new[] { (Path.Combine(paths.DataPath, "echo"), Root), (Path.Combine(paths.CachePath, "echo"), Temp) })
        {
            try
            {
                if (Directory.Exists(old) && !Directory.Exists(now))
                {
                    Directory.Move(old, now);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning("Scribe: could not move {Old} to {New}: {Message}", old, now, e.Message);
            }
        }

        Directory.CreateDirectory(Path.Combine(Root, "engine"));
        Directory.CreateDirectory(Path.Combine(Root, "models"));
        Directory.CreateDirectory(Temp);
    }

    /// <summary>Gets Scribe's data folder.</summary>
    public string Root { get; }

    /// <summary>Gets Scribe's folder for temporary audio.</summary>
    public string Temp { get; }

    /// <summary>Gets what is being downloaded, if anything.</summary>
    public string? Downloading { get; private set; }

    /// <summary>Gets the download progress, 0 to 1.</summary>
    public double Progress { get; private set; }

    /// <summary>Gets the last download error.</summary>
    public string? Error { get; private set; }

    /// <summary>Gets the path of the bundled whisper-cli.</summary>
    public string BundledBinary => Path.Combine(Root, "engine", RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "whisper-cli.exe" : "whisper-cli");

    /// <summary>Gets the path of the bundled whisper-cli built with Vulkan, for graphics cards.</summary>
    public string VulkanBinary => Path.Combine(Root, "engine-vulkan", RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "whisper-cli.exe" : "whisper-cli");

    // Beside the program, which version it is.
    private static string Mark(string binary) => Path.Combine(Path.GetDirectoryName(binary)!, "version");

    // Here, but of another version than this Scribe's: a newer one takes its place, and if it can't be had this one goes on.
    private static bool Outdated(string binary)
    {
        try
        {
            return File.Exists(binary) && !(File.Exists(Mark(binary)) && File.ReadAllText(Mark(binary)).Trim() == WhisperVersion);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Whether the engine installed by an older Scribe should be replaced with this one's.</summary>
    /// <param name="c">Settings.</param>
    /// <returns>True if so.</returns>
    public bool Outdated(PluginConfiguration c) => c.Engine == "bundled" && Platform is not null && (Outdated(BundledBinary) || (c.Gpu != "off" && VulkanPlatform is not null && Outdated(VulkanBinary)));

    /// <summary>Replaces an engine installed by an older Scribe, before a job; when it can't, the old one works as ever.</summary>
    /// <param name="c">Settings.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>A task.</returns>
    public async Task RenewAsync(PluginConfiguration c, CancellationToken ct)
    {
        if (Outdated(c))
        {
            StartDownload(c);
            if (_download is { } going)
            {
                await going.WaitAsync(ct).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Gets the path of the program that runs the second engine.</summary>
    public string ParakeetBinary => Path.Combine(Root, "engine-parakeet", RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "sherpa-onnx-offline.exe" : "sherpa-onnx-offline");

    /// <summary>Gets the folder of the second engine's model.</summary>
    public string ParakeetFolder => Path.Combine(Root, "models", "parakeet-tdt-0.6b-v3-int8");

    /// <summary>Gets a value indicating whether the second engine is here, ready to listen.</summary>
    public bool ParakeetReady => File.Exists(ParakeetBinary) && File.Exists(Path.Combine(ParakeetFolder, "tokens.txt"));

    /// <summary>Whether the settings ask for the second engine: with Scribe's own Whisper or one installed by hand, not with a speech server.</summary>
    /// <param name="c">Settings.</param>
    /// <returns>True if so.</returns>
    public static bool WantsParakeet(PluginConfiguration c) => (c.Ears is "both" or "parakeet") && (c.Engine is "bundled" or "local");

    /// <summary>The second engine, when the settings ask for it and it is installed.</summary>
    /// <param name="c">Settings.</param>
    /// <returns>The engine, or null.</returns>
    public ParakeetEngine? Second(PluginConfiguration c) => WantsParakeet(c) && ParakeetReady ? new ParakeetEngine(ParakeetBinary, ParakeetFolder, c.Threads) : null;

    /// <summary>Waits for the second engine when a job needs it and it isn't here yet, downloading it now.</summary>
    /// <param name="c">Settings.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>Null when it is ready or not wanted; otherwise why it isn't.</returns>
    public async Task<string?> SecondReadyAsync(PluginConfiguration c, CancellationToken ct)
    {
        if (!WantsParakeet(c) || ParakeetReady)
        {
            return null;
        }

        if (Platform is null)
        {
            return "no ready-made Parakeet for this system";
        }

        StartDownload(c);
        if (_download is { } going)
        {
            await going.WaitAsync(ct).ConfigureAwait(false);
        }

        return ParakeetReady ? null : Error ?? "not downloaded";
    }

    /// <summary>Gets the graphics card found by the last check: its name, empty if none was usable, null if not checked yet.</summary>
    public string? GpuName { get; private set; }

    /// <summary>Gets why the graphics card can't be used, from the last check.</summary>
    public string? GpuNote { get; private set; }

    /// <summary>Gets the seconds the graphics card inside the processor takes for half a minute of film, when it was measured.</summary>
    public double? GpuSeconds { get; private set; }

    /// <summary>Gets the seconds the processor takes for half a minute of film, when it was measured.</summary>
    public double? CpuSeconds { get; private set; }

    /// <summary>Gets a value indicating whether the graphics card found is left alone because the processor is faster.</summary>
    public bool ProcessorFaster => GpuSeconds is { } card && CpuSeconds is { } chip && WhisperCppEngine.ProcessorWins(chip, card);

    /// <summary>Gets the Vulkan build for this system, if there is one.</summary>
    public static string? VulkanPlatform => Platform is "linux-x64" or "windows-x64" ? Platform + "-vulkan" : null;

    /// <summary>Gets the path of the voice detection model.</summary>
    public string VadModel => Path.Combine(Root, "models", VoiceFile);

    /// <summary>The path of a downloaded model.</summary>
    /// <param name="model">Model name, e.g. large-v3-turbo-q5_0.</param>
    /// <returns>The path.</returns>
    public string ModelFile(string model) => Path.Combine(Root, "models", "ggml-" + Clean(model) + ".bin");

    /// <summary>Gets a value indicating whether this system can use the bundled engine.</summary>
    public static string? Platform =>
        RuntimeInformation.IsOSPlatform(OSPlatform.Linux) && RuntimeInformation.OSArchitecture == Architecture.X64 ? "linux-x64"
        : RuntimeInformation.IsOSPlatform(OSPlatform.Linux) && RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "linux-arm64"
        : RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && RuntimeInformation.OSArchitecture == Architecture.X64 ? "windows-x64"
        : null;

    /// <summary>What is ready for the configured engine.</summary>
    /// <param name="c">Settings.</param>
    /// <returns>Binary and model state.</returns>
    public (bool Binary, bool Model, string BinaryPath, string ModelPath) State(PluginConfiguration c)
    {
        var bin = c.Engine == "local" ? c.WhisperPath : BundledBinary;
        var model = c.Engine == "local" && !string.IsNullOrWhiteSpace(c.ModelPath) ? c.ModelPath : ModelFile(c.Model);
        return (!string.IsNullOrWhiteSpace(bin) && File.Exists(bin), File.Exists(model), bin, model);
    }

    /// <summary>Starts downloading what is missing (engine, model, voice detection) in the background.</summary>
    /// <param name="c">Settings.</param>
    /// <returns>False if a download is already running.</returns>
    public bool StartDownload(PluginConfiguration c)
    {
        lock (_lock)
        {
            if (_download is { IsCompleted: false })
            {
                return false;
            }

            Error = null;
            _download = Task.Run(() => DownloadAsync(c, CancellationToken.None));
            return true;
        }
    }

    private async Task DownloadAsync(PluginConfiguration c, CancellationToken ct)
    {
        try
        {
            var (old, oldCard) = (Outdated(BundledBinary), Outdated(VulkanBinary));
            if (c.Engine == "bundled" && (old || !File.Exists(BundledBinary)))
            {
                var platform = Platform ?? throw new InvalidOperationException("No ready-made whisper.cpp for this system: install whisper.cpp yourself (\"already installed\") or use a speech server.");
                try
                {
                    await InstallAsync(EngineFiles.Engine, "whisper-cli-" + platform + Packed(platform), BundledBinary, "whisper.cpp " + WhisperVersion, ct, WhisperVersion).ConfigureAwait(false);
                }
                catch (Exception e) when (old && e is (HttpRequestException or IOException or InvalidOperationException or InvalidDataException or UnauthorizedAccessException))
                {
                    _logger.LogWarning("Scribe: the new engine was not installed ({Message}); going on with the one here", e.Message);
                }
            }

            if (c.Engine == "bundled" && c.Gpu != "off" && VulkanPlatform is { } vulkan && (oldCard || !File.Exists(VulkanBinary)))
            {
                try
                {
                    await InstallAsync(EngineFiles.Engine, "whisper-cli-" + vulkan + Packed(vulkan), VulkanBinary, "whisper.cpp " + WhisperVersion + " (graphics card)", ct, WhisperVersion).ConfigureAwait(false);
                    ForgetGpu();
                }
                catch (Exception e) when (e is HttpRequestException or IOException or InvalidOperationException or InvalidDataException or UnauthorizedAccessException)
                {
                    GpuNote = oldCard ? GpuNote : e.Message;
                    _logger.LogWarning("Scribe: graphics card build not downloaded ({Message}); {Rest}", e.Message, oldCard ? "going on with the one here" : "using the processor");
                }
            }

            if (c.Engine is "bundled" or "local" && !(c.Engine == "local" && !string.IsNullOrWhiteSpace(c.ModelPath)) && !File.Exists(ModelFile(c.Model)))
            {
                await FetchAsync(EngineFiles.Models, "ggml-" + Clean(c.Model) + ".bin", ModelFile(c.Model), "model " + c.Model, ct).ConfigureAwait(false);
            }

            // English straight from Whisper with no translator: the turbo model can't translate, so fetch one that can.
            if (c.Engine is "bundled" or "local" && c.EnglishFromEngine && c.Translator == "none" && (c.Model ?? string.Empty).Contains("turbo", StringComparison.Ordinal) && !File.Exists(ModelFile(TranslateModel)))
            {
                try
                {
                    await FetchAsync(EngineFiles.Models, "ggml-" + TranslateModel + ".bin", ModelFile(TranslateModel), "model " + TranslateModel + " (English)", ct).ConfigureAwait(false);
                }
                catch (Exception e) when (e is HttpRequestException or IOException or InvalidDataException)
                {
                    _logger.LogWarning("Scribe: model for English not downloaded ({Message})", e.Message);
                }
            }

            // The accurate speed listens with large-v3 (about 1 GB), slower than turbo but with fewer mistakes outside English.
            if (c.Engine is "bundled" or "local" && c.Speed == "accurate" && (c.Model ?? string.Empty).Contains("turbo", StringComparison.Ordinal) && !File.Exists(ModelFile(AccurateModel)))
            {
                try
                {
                    await FetchAsync(EngineFiles.Models, "ggml-" + AccurateModel + ".bin", ModelFile(AccurateModel), "model " + AccurateModel + " (accurate)", ct).ConfigureAwait(false);
                }
                catch (Exception e) when (e is HttpRequestException or IOException or InvalidDataException)
                {
                    _logger.LogWarning("Scribe: accurate model not downloaded ({Message}); using {Model}", e.Message, c.Model);
                }
            }

            // The second engine, only when it is asked for: about half a gigabyte.
            if (WantsParakeet(c) && !ParakeetReady && Platform is { } system)
            {
                try
                {
                    if (!File.Exists(ParakeetBinary))
                    {
                        await InstallAsync(EngineFiles.Parakeet, "parakeet-" + system + Packed(system), ParakeetBinary, "Parakeet", ct).ConfigureAwait(false);
                    }

                    // Unpacked beside its place and moved there when it is whole: half a model is no model.
                    var archive = Path.Combine(Temp, EngineFiles.ParakeetModel);
                    var unpacked = ParakeetFolder + ".part";
                    if (Directory.Exists(unpacked))
                    {
                        Directory.Delete(unpacked, true);
                    }

                    await FetchAsync(EngineFiles.Parakeet, EngineFiles.ParakeetModel, archive, "Parakeet", ct).ConfigureAwait(false);
                    Directory.CreateDirectory(unpacked);
                    const long Unpacked = 672_000_000;
                    if (!Jobs.Disk.HasRoom(unpacked, Unpacked, out var free))
                    {
                        throw new IOException(Jobs.Disk.NoRoom(Unpacked, free));
                    }

                    Unpack(archive, unpacked);
                    File.Delete(archive);
                    if (Directory.Exists(ParakeetFolder))
                    {
                        Directory.Delete(ParakeetFolder, true);
                    }

                    Directory.Move(unpacked, ParakeetFolder);
                }
                catch (Exception e) when (e is HttpRequestException or IOException or InvalidOperationException or InvalidDataException or UnauthorizedAccessException)
                {
                    Error = "Parakeet: " + e.Message;
                    _logger.LogWarning("Scribe: the second engine was not installed ({Message}); Whisper works alone", e.Message);
                }
            }

            if (c.Engine is "bundled" or "local" && !File.Exists(VadModel))
            {
                try
                {
                    await FetchAsync(EngineFiles.Voice, VoiceFile, VadModel, "voice detection", ct).ConfigureAwait(false);
                }
                catch (Exception e) when (e is HttpRequestException or IOException or InvalidDataException)
                {
                    _logger.LogWarning("Scribe: voice detection model not downloaded ({Message}); working without it", e.Message);
                }
            }
        }
        catch (Exception e) when (e is HttpRequestException or IOException or InvalidOperationException or InvalidDataException or UnauthorizedAccessException or TaskCanceledException)
        {
            Error = e.Message;
            _logger.LogError("Scribe: download failed: {Message}", e.Message);
        }
        finally
        {
            Downloading = null;
            Progress = 0;
        }
    }

    /// <summary>Forgets the last graphics card check, so the next job checks again.</summary>
    public void ForgetGpu()
    {
        _probeKey = null;
        _probeDevice = null;
        GpuName = null;
        GpuNote = null;
    }

    /// <summary>
    /// What the bundled engine will run on: "gpu:&lt;name&gt;" when the Vulkan build finds a real graphics card
    /// and listens correctly on it, otherwise "cpu". Checked once (a few seconds), then remembered.
    /// </summary>
    /// <param name="c">Settings.</param>
    /// <param name="modelPath">The model to try.</param>
    /// <param name="ct">Cancellation.</param>
    /// <param name="compare">For a job: a card inside the processor is timed against it, once in a while.</param>
    /// <returns>The device.</returns>
    public async Task<string> DeviceAsync(PluginConfiguration c, string modelPath, CancellationToken ct, bool compare = false)
    {
        if (c.Engine != "bundled" || c.Gpu == "off" || !File.Exists(VulkanBinary) || !File.Exists(modelPath))
        {
            return "cpu";
        }

        var key = File.GetLastWriteTimeUtc(VulkanBinary).Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + modelPath + "|" + c.Threads.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (_probeKey == key && _probeDevice is not null && !(compare && _notCompared))
        {
            return _probeDevice;
        }

        await _probeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_probeKey == key && _probeDevice is not null && !(compare && _notCompared))
            {
                return _probeDevice;
            }

            var (name, note) = await ProbeAsync(modelPath, ct).ConfigureAwait(false);
            _notCompared = false;
            GpuName = name ?? string.Empty;
            GpuNote = note;
            _probeDevice = string.IsNullOrEmpty(name) || await ProcessorWinsAsync(name, modelPath, WhisperCppEngine.ThreadsFor(c.Threads), compare, ct).ConfigureAwait(false) ? "cpu" : "gpu:" + name;
            _probeKey = key;
            _logger.LogInformation("Scribe: speech engine runs on {Device}{Note}", _probeDevice, note is null ? string.Empty : " (" + note + ")");
            return _probeDevice;
        }
        finally
        {
            _probeLock.Release();
        }
    }

    /// <summary>Marks the graphics card as not usable after it failed during a job.</summary>
    /// <param name="why">The error.</param>
    public void GpuFailed(string why)
    {
        _probeDevice = "cpu";
        _notCompared = false;
        GpuSeconds = CpuSeconds = null;
        GpuName = string.Empty;
        GpuNote = why;
    }

    /// <summary>Finds the graphics card whisper.cpp's Vulkan build uses, from its log.</summary>
    /// <param name="log">What whisper-cli wrote while loading.</param>
    /// <returns>The card's name, or null if it uses none (or only a software one).</returns>
    public static string? GpuFromLog(string log)
    {
        if (log.Contains("no GPU found", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var names = Regex.Matches(log, @"ggml_vulkan: \d+ = (.+?)(?: \(| \|)").Select(m => m.Groups[1].Value.Trim()).ToList();
        var used = Regex.IsMatch(log, @"Vulkan\d", RegexOptions.None) || log.Contains("using Vulkan", StringComparison.OrdinalIgnoreCase);
        var real = names.Where(n => !Regex.IsMatch(n, "llvmpipe|lavapipe|swiftshader|basic render", RegexOptions.IgnoreCase)).ToList();
        if (!used || (names.Count > 0 && real.Count == 0))
        {
            return null;
        }

        return real.FirstOrDefault() ?? "Vulkan";
    }

    private async Task<(string? Name, string? Note)> ProbeAsync(string modelPath, CancellationToken ct)
    {
        var (exit, log, why) = await TryAsync(VulkanBinary, modelPath, 1, [], TimeSpan.FromMinutes(3), ct).ConfigureAwait(false);
        if (exit is null)
        {
            return (null, why ?? "the graphics card did not answer in time");
        }

        if (exit != 0)
        {
            // Typically: no Vulkan driver (libvulkan / vulkan-1.dll) on this system.
            return (null, "Vulkan not available (" + exit + "): " + string.Join(' ', log.Split('\n').TakeLast(2)).Trim());
        }

        var name = GpuFromLog(log);
        return (name, name is null ? "no graphics card found" : null);
    }

    /// <summary>
    /// A graphics card inside the processor isn't always the faster of the two: half a minute of film is read by each,
    /// once for all, with the threads a job would use. The processor is chosen only when it is clearly faster.
    /// </summary>
    private async Task<bool> ProcessorWinsAsync(string gpu, string modelPath, int threads, bool compare, CancellationToken ct)
    {
        GpuSeconds = CpuSeconds = null;
        if (!Advisor.Integrated(gpu) || !File.Exists(BundledBinary))
        {
            return false;
        }

        // Kept on disk: it is the same after a restart, until the engine, the model or the threads change. Measured again
        // now and then all the same, in case the server was busy that time.
        var saved = Path.Combine(Root, "speeds.json");
        var key = string.Join('|', gpu, Path.GetFileName(modelPath), threads, new FileInfo(VulkanBinary).Length, new FileInfo(BundledBinary).Length);
        try
        {
            if (File.Exists(saved) && System.Text.Json.JsonSerializer.Deserialize<Speeds>(await File.ReadAllTextAsync(saved, ct).ConfigureAwait(false)) is { } known && known.Key == key && (!compare || known.At > DateTime.UtcNow.AddDays(-30)))
            {
                (GpuSeconds, CpuSeconds) = (known.Gpu, known.Cpu);
                return WhisperCppEngine.ProcessorWins(known.Cpu, known.Gpu);
            }
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            // Measured again.
        }

        // It takes a minute or two on a slow machine: nothing for a job of hours, too long for a page that waits.
        if (!compare)
        {
            _notCompared = true;
            return false;
        }

        // The card prepares its programs the first time: two half minutes, and their average. The processor is stopped as
        // soon as it is clear that it is slower.
        var t = threads.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var (one, card, _) = await TryAsync(VulkanBinary, modelPath, 2, ["-t", t], TimeSpan.FromMinutes(6), ct).ConfigureAwait(false);
        if (one != 0 || WhisperCppEngine.Encoding(card) is not { } onCard)
        {
            return false;
        }

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var (two, chip, _) = await TryAsync(BundledBinary, modelPath, 1, ["-t", t, "-ng"], TimeSpan.FromSeconds((onCard * 1.5) + 30), ct).ConfigureAwait(false);
        var onChip = two == 0 && WhisperCppEngine.Encoding(chip) is { } found ? found : watch.Elapsed.TotalSeconds;
        (GpuSeconds, CpuSeconds) = (onCard, onChip);
        _logger.LogInformation("Scribe: half a minute of film takes {Gpu:0.0} s on {Name} and {Cpu:0.0} s on the processor", onCard, gpu, onChip);
        try
        {
            await File.WriteAllTextAsync(saved, System.Text.Json.JsonSerializer.Serialize(new Speeds(key, onCard, onChip, DateTime.UtcNow)), ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _logger.LogDebug("Scribe: the speeds couldn't be saved: {Message}", e.Message);
        }

        return WhisperCppEngine.ProcessorWins(onChip, onCard);
    }

    private sealed record Speeds(string Key, double Gpu, double Cpu, DateTime At);

    // Runs an engine on some seconds of nothing (it reads half a minute all the same) and gives back its log; no exit code
    // when it didn't start or didn't finish in time.
    private async Task<(int? Exit, string Log, string? Why)> TryAsync(string binary, string modelPath, int times, string[] more, TimeSpan most, CancellationToken ct)
    {
        var dir = Path.Combine(Temp, "probe");
        Directory.CreateDirectory(dir);
        var wav = Path.Combine(dir, "probe.wav");
        WavAudio.WriteTest(wav, 2, 0);
        var psi = new ProcessStartInfo(binary)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(binary) ?? string.Empty,
        };
        foreach (var a in new[] { "-m", modelPath }.Concat(Enumerable.Range(0, times).SelectMany(_ => new[] { "-f", wav })).Concat(["-l", "en", "-bs", "1", "-bo", "1"]).Concat(more.Contains("-t") ? more : [.. more, "-t", "2"]))
        {
            psi.ArgumentList.Add(a);
        }

        var log = new List<string>();
        try
        {
            using var p = new Process { StartInfo = psi };
            p.ErrorDataReceived += (_, e) =>
            {
                if (e.Data is not null)
                {
                    lock (log)
                    {
                        if (log.Count < 400)
                        {
                            log.Add(e.Data);
                        }
                    }
                }
            };
            p.OutputDataReceived += (_, _) => { };
            p.Start();
            p.BeginErrorReadLine();
            p.BeginOutputReadLine();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(most);
            try
            {
                await p.WaitForExitAsync(cts.Token).ConfigureAwait(false);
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

                ct.ThrowIfCancellationRequested();
                return (null, string.Empty, null);
            }

            lock (log)
            {
                return (p.ExitCode, string.Join('\n', log), null);
            }
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return (null, string.Empty, e.Message);
        }
        finally
        {
            try
            {
                Directory.Delete(dir, true);
            }
            catch (IOException)
            {
            }
        }
    }

    private static string Packed(string platform) => platform.StartsWith("windows", StringComparison.Ordinal) ? ".zip" : ".tar.gz";

    private async Task InstallAsync(string from, string name, string binary, string what, CancellationToken ct, string? version = null)
    {
        var folder = Path.GetDirectoryName(binary)!;
        Directory.CreateDirectory(folder);
        var archive = Path.Combine(Temp, "engine-" + name);
        await FetchAsync(from, name, archive, what, ct).ConfigureAwait(false);

        // Unpacked beside, and moved in its place when it is whole.
        var fresh = folder + ".new";
        if (Directory.Exists(fresh))
        {
            Directory.Delete(fresh, true);
        }

        Directory.CreateDirectory(fresh);
        Unpack(archive, fresh);
        File.Delete(archive);

        // Windows zips keep the program and its DLLs in a folder: from there on, all that is with it.
        var home = Path.GetDirectoryName(Directory.GetFiles(fresh, Path.GetFileName(binary), SearchOption.AllDirectories).OrderBy(f => f.Length).FirstOrDefault()
            ?? throw new InvalidOperationException(Path.GetFileName(binary) + " not found in the download."))!;
        foreach (var f in Directory.GetFiles(home, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(folder, Path.GetRelativePath(home, f));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Move(f, target, true);
        }

        Directory.Delete(fresh, true);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(binary, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        }

        if (version is not null)
        {
            await File.WriteAllTextAsync(Mark(binary), version, ct).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// How often each word appears in film and TV subtitles of a language (FrequencyWords, from OpenSubtitles,
    /// CC BY-SA 4.0), to fix words Whisper got a letter wrong. Downloaded the first time a language is needed
    /// (a few MB, words seen fewer than 5 times left out) and kept in memory; null if it can't be had.
    /// </summary>
    /// <param name="lang">ISO 639-1 code.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The counts, or null.</returns>
    public async Task<IReadOnlyDictionary<string, int>?> WordsAsync(string lang, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(lang) || !System.Text.RegularExpressions.Regex.IsMatch(lang, "^[a-z]{2}$"))
        {
            return null;
        }

        if (_words.TryGetValue(lang, out var cached))
        {
            return cached;
        }

        // One at a time: the forecast of the time left can ask for it while the film is still being heard.
        await _wordsGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return _words.TryGetValue(lang, out cached) ? cached : await LoadWordsAsync(lang, ct).ConfigureAwait(false);
        }
        finally
        {
            _wordsGate.Release();
        }
    }

    private readonly SemaphoreSlim _wordsGate = new(1, 1);

    private async Task<IReadOnlyDictionary<string, int>?> LoadWordsAsync(string lang, CancellationToken ct)
    {
        var path = Path.Combine(Root, "models", "words-" + lang + ".txt");
        try
        {
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var client = _http.CreateClient("Scribe");
                client.Timeout = TimeSpan.FromMinutes(5);
                var url = EngineFiles.Words + lang + "/" + lang + "_full.txt";
                using var res = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                if (!res.IsSuccessStatusCode)
                {
                    _logger.LogInformation("Scribe: no word list for {Lang} ({Status}); spelling left as heard", lang, (int)res.StatusCode);
                    if (res.StatusCode == System.Net.HttpStatusCode.NotFound)
                    {
                        _words[lang] = null; // there is none; any other answer may be another one next time
                    }

                    return null;
                }

                await using var stream = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
                var kept = new System.Text.StringBuilder();
                string? line;
                while ((line = await reader.ReadLineAsync(ct).ConfigureAwait(false)) is not null)
                {
                    var space = line.LastIndexOf(' ');
                    if (space > 0 && int.TryParse(line.AsSpan(space + 1), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var n) && n >= Text.SpellFix.Known)
                    {
                        kept.Append(line).Append('\n');
                    }
                }

                await File.WriteAllTextAsync(path + ".part", kept.ToString(), ct).ConfigureAwait(false);
                File.Move(path + ".part", path, true);
            }

            var counts = Text.SpellFix.Load(path);
            _words[lang] = counts;
            return counts;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or TaskCanceledException or UnauthorizedAccessException)
        {
            _logger.LogInformation("Scribe: word list for {Lang} not available ({Message}); spelling left as heard", lang, e.Message);
            return null;
        }
    }

    /// <summary>
    /// Which words go together in a language (40 MB), downloaded the first time it is needed: it tells which of two hearings
    /// makes sense, and stops a spelling fix that doesn't. Read again for each film, not kept in memory between one and the next.
    /// </summary>
    /// <param name="lang">ISO 639-1 code.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The table, or null when there is none or it couldn't be downloaded: Scribe goes on without.</returns>
    public async Task<Text.Phrases?> PhrasesAsync(string lang, CancellationToken ct)
    {
        var name = "phrases-" + lang + ".bin";
        if (!EngineFiles.Has(name))
        {
            return null;
        }

        await _wordsGate.WaitAsync(ct).ConfigureAwait(false);
        var path = Path.Combine(Root, "models", EngineFiles.PhrasesVersion + "-" + name);
        try
        {
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                foreach (var old in Directory.EnumerateFiles(Path.GetDirectoryName(path)!, "*-" + name))
                {
                    File.Delete(old);
                }

                await FetchAsync(EngineFiles.Phrases, name, path, "phrases " + lang, ct).ConfigureAwait(false);
            }

            return Text.Phrases.Load(path);
        }
        catch (InvalidDataException e)
        {
            _logger.LogWarning("Scribe: {Message}", e.Message);
            File.Delete(path);
            return null;
        }
        catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            _logger.LogInformation("Scribe: which words go together in {Lang} is not available ({Message}); going on without", lang, e.Message);
            return null;
        }
        finally
        {
            Downloading = null;
            _wordsGate.Release();
        }
    }

    // Downloads a file Scribe knows and keeps it only if its fingerprint is the expected one.
    private async Task FetchAsync(string folder, string name, string target, string what, CancellationToken ct)
    {
        var sha256 = EngineFiles.Fingerprint(name);
        Downloading = what;
        Progress = 0;
        _logger.LogInformation("Scribe: downloading {What} from {Url}", what, folder + name);
        using var client = _http.CreateClient("Scribe");
        client.Timeout = TimeSpan.FromHours(2);
        using var res = await client.GetAsync(folder + name, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        res.EnsureSuccessStatusCode();
        var total = res.Content.Headers.ContentLength ?? 0;
        if (!Jobs.Disk.HasRoom(Path.GetDirectoryName(target)!, total, out var free))
        {
            throw new IOException(Jobs.Disk.NoRoom(total, free));
        }

        await using var src = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await EngineFiles.SaveAsync(src, target, sha256, done => Progress = total > 0 ? (double)done / total : 0, ct).ConfigureAwait(false);
        _logger.LogInformation("Scribe: {What} downloaded, fingerprint checked", what);
    }

    private static void Unpack(string archive, string folder)
    {
        if (archive.EndsWith(".zip", StringComparison.Ordinal))
        {
            ZipFile.ExtractToDirectory(archive, folder, true);
            return;
        }

        using var file = File.OpenRead(archive);
        using var gz = new GZipStream(file, CompressionMode.Decompress);
        TarFile.ExtractToDirectory(gz, folder, true);
    }

    private static string Clean(string model) => new string((model ?? "base").Where(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' or '.').ToArray());
}
