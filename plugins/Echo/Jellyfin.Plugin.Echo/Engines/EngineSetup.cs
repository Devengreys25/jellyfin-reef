using System;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Echo.Configuration;
using MediaBrowser.Common.Configuration;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Echo.Engines;

/// <summary>Where Echo keeps its files, and the download of whisper.cpp and its models.</summary>
public sealed class EngineSetup
{
    /// <summary>The whisper.cpp version Echo downloads.</summary>
    public const string WhisperVersion = "1.9.3";

    private const string ReefReleases = "https://github.com/Devengreys25/jellyfin-reef/releases/download/engine-whispercpp-" + WhisperVersion + "/";
    private const string Models = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/";
    private const string VadUrl = "https://huggingface.co/ggml-org/whisper-vad/resolve/main/ggml-silero-v5.1.2.bin";

    private readonly IHttpClientFactory _http;
    private readonly ILogger<EngineSetup> _logger;
    private readonly object _lock = new();
    private Task? _download;

    /// <summary>Initializes a new instance of the <see cref="EngineSetup"/> class.</summary>
    /// <param name="paths">Application paths.</param>
    /// <param name="http">HTTP clients.</param>
    /// <param name="logger">Logger.</param>
    public EngineSetup(IApplicationPaths paths, IHttpClientFactory http, ILogger<EngineSetup> logger)
    {
        _http = http;
        _logger = logger;
        Root = Path.Combine(paths.DataPath, "echo");
        Temp = Path.Combine(paths.CachePath, "echo");
        Directory.CreateDirectory(Path.Combine(Root, "engine"));
        Directory.CreateDirectory(Path.Combine(Root, "models"));
        Directory.CreateDirectory(Temp);
    }

    /// <summary>Gets Echo's data folder.</summary>
    public string Root { get; }

    /// <summary>Gets Echo's folder for temporary audio.</summary>
    public string Temp { get; }

    /// <summary>Gets what is being downloaded, if anything.</summary>
    public string? Downloading { get; private set; }

    /// <summary>Gets the download progress, 0 to 1.</summary>
    public double Progress { get; private set; }

    /// <summary>Gets the last download error.</summary>
    public string? Error { get; private set; }

    /// <summary>Gets the path of the bundled whisper-cli.</summary>
    public string BundledBinary => Path.Combine(Root, "engine", RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "whisper-cli.exe" : "whisper-cli");

    /// <summary>Gets the path of the voice detection model.</summary>
    public string VadModel => Path.Combine(Root, "models", "ggml-silero-v5.1.2.bin");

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
            if (c.Engine == "bundled" && !File.Exists(BundledBinary))
            {
                var platform = Platform ?? throw new InvalidOperationException("No ready-made whisper.cpp for this system: install whisper.cpp yourself (\"already installed\") or use a speech server.");
                var archive = Path.Combine(Temp, "engine-" + platform + (platform.StartsWith("windows", StringComparison.Ordinal) ? ".zip" : ".tar.gz"));
                var url = platform == "windows-x64"
                    ? "https://github.com/ggml-org/whisper.cpp/releases/download/v" + WhisperVersion + "/whisper-bin-x64.zip"
                    : ReefReleases + "whisper-cli-" + platform + ".tar.gz";
                await FetchAsync(url, archive, "whisper.cpp " + WhisperVersion, ct).ConfigureAwait(false);
                Unpack(archive, Path.Combine(Root, "engine"));
                File.Delete(archive);
                if (!File.Exists(BundledBinary))
                {
                    var found = Directory.GetFiles(Path.Combine(Root, "engine"), Path.GetFileName(BundledBinary), SearchOption.AllDirectories).FirstOrDefault();
                    if (found is null)
                    {
                        throw new InvalidOperationException("whisper-cli not found in the download.");
                    }

                    // Windows zips keep the program and its DLLs in a folder: bring them up next to each other.
                    foreach (var f in Directory.GetFiles(Path.GetDirectoryName(found)!))
                    {
                        File.Move(f, Path.Combine(Root, "engine", Path.GetFileName(f)), true);
                    }
                }

                if (!OperatingSystem.IsWindows())
                {
                    File.SetUnixFileMode(BundledBinary, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                }
            }

            if (c.Engine is "bundled" or "local" && !(c.Engine == "local" && !string.IsNullOrWhiteSpace(c.ModelPath)) && !File.Exists(ModelFile(c.Model)))
            {
                await FetchAsync(Models + "ggml-" + Clean(c.Model) + ".bin", ModelFile(c.Model), "model " + c.Model, ct).ConfigureAwait(false);
            }

            if (c.Engine is "bundled" or "local" && !File.Exists(VadModel))
            {
                try
                {
                    await FetchAsync(VadUrl, VadModel, "voice detection", ct).ConfigureAwait(false);
                }
                catch (Exception e) when (e is HttpRequestException or IOException)
                {
                    _logger.LogWarning("Echo: voice detection model not downloaded ({Message}); working without it", e.Message);
                }
            }
        }
        catch (Exception e) when (e is HttpRequestException or IOException or InvalidOperationException or InvalidDataException or UnauthorizedAccessException or TaskCanceledException)
        {
            Error = e.Message;
            _logger.LogError("Echo: download failed: {Message}", e.Message);
        }
        finally
        {
            Downloading = null;
            Progress = 0;
        }
    }

    private async Task FetchAsync(string url, string target, string what, CancellationToken ct)
    {
        Downloading = what;
        Progress = 0;
        _logger.LogInformation("Echo: downloading {What} from {Url}", what, url);
        using var client = _http.CreateClient("Echo");
        client.Timeout = TimeSpan.FromHours(2);
        using var res = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        res.EnsureSuccessStatusCode();
        var total = res.Content.Headers.ContentLength ?? 0;
        var part = target + ".part";
        await using (var src = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
        await using (var dst = File.Create(part))
        {
            var buffer = new byte[1 << 16];
            long done = 0;
            int n;
            while ((n = await src.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
            {
                await dst.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
                done += n;
                Progress = total > 0 ? (double)done / total : 0;
            }
        }

        File.Move(part, target, true);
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
