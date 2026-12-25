using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.HealthCheck.Configuration;
using Jellyfin.Plugin.HealthCheck.Models;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.HealthCheck.Scanning;

/// <summary>
/// The quick check: uses what Jellyfin already knows about the file, plus a light ffprobe only
/// when the file is new or has changed since the last run.
/// </summary>
public class QuickChecker
{
    private const int MaxSubtitleBytes = 8 * 1024 * 1024;
    private static readonly HashSet<string> TextSubtitles = new(StringComparer.OrdinalIgnoreCase) { ".srt", ".ass", ".ssa", ".vtt", ".sub", ".smi", ".txt" };
    private static readonly Regex Garbled = new("Ã[\u0080-\u00BF]|â€[\u0080-\u00BF™œ\u009d]|Â[\u00A0-\u00BF]", RegexOptions.Compiled);
    private readonly ToolRunner _tools;

    /// <summary>Initializes a new instance of the <see cref="QuickChecker"/> class.</summary>
    /// <param name="tools">ffprobe runner.</param>
    public QuickChecker(ToolRunner tools)
    {
        _tools = tools;
    }

    /// <summary>Checks one file.</summary>
    /// <param name="file">The file.</param>
    /// <param name="previous">What was remembered about it, or null.</param>
    /// <param name="config">Settings.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <param name="forceProbe">Run ffprobe even if the file didn't change (single check, after a fix).</param>
    /// <param name="probeTimeout">ffprobe time limit instead of the one in the settings.</param>
    /// <returns>The problems and the updated state (null if the file is missing).</returns>
    public async Task<(List<Issue> Issues, FileState? State)> CheckAsync(MediaFile file, FileState? previous, PluginConfiguration config, CancellationToken cancellationToken, bool forceProbe = false, TimeSpan? probeTimeout = null)
    {
        var issues = new List<Issue>();
        var info = new FileInfo(file.Path);
        if (!info.Exists)
        {
            issues.Add(Make(file, IssueKind.FileMissing, Severity.Error, string.Empty));
            return (issues, null);
        }

        var state = new FileState { Path = file.Path, Size = info.Length, MTime = info.LastWriteTimeUtc.Ticks };
        if (info.Length == 0)
        {
            issues.Add(Make(file, IssueKind.EmptyFile, Severity.Error, string.Empty));
            return (issues, state);
        }

        // ffprobe only for new or changed files; otherwise reuse what it said last time. Unless it couldn't read the
        // file: that can be the file or the disk of that moment, and a broken file is told in an instant anyway. One
        // that took too long is tried again only with more time than it had.
        var limit = probeTimeout ?? TimeSpan.FromSeconds(Math.Clamp(config.FfprobeTimeoutSeconds, 5, 1800));
        var changed = previous is null || previous.Size != state.Size || previous.MTime != state.MTime || previous.ProbeOk is null
            || (previous.ProbeOk == false && (previous.ProbeError != ProbeTimedOut || (previous.ProbeDuration ?? 0) < limit.TotalSeconds));
        if ((changed && config.QuickUseFfprobe) || forceProbe)
        {
            await ProbeAsync(state, limit, cancellationToken).ConfigureAwait(false);
        }
        else if (previous is not null)
        {
            state.ProbeOk = previous.ProbeOk;
            state.ProbeDuration = previous.ProbeDuration;
            state.ProbeError = previous.ProbeError;
            state.ProbeAudio = previous.ProbeAudio;
        }

        if (state.ProbeOk == false && !File.Exists(file.Path))
        {
            // It went away while it was being read (a disk disconnected just now): missing, not broken.
            issues.Add(Make(file, IssueKind.FileMissing, Severity.Error, string.Empty));
            return (issues, null);
        }

        if (state.ProbeOk == false && state.ProbeError == ProbeTimedOut)
        {
            issues.Add(Make(file, IssueKind.ProbeTimeout, Severity.Warning, string.Empty));
            return (issues, state);
        }

        if (state.ProbeOk == false)
        {
            issues.Add(Make(file, IssueKind.Unreadable, Severity.Error, state.ProbeError ?? string.Empty));
            return (issues, state);
        }

        var streams = file.Item.GetMediaStreams() ?? new List<MediaStream>();
        var internalStreams = streams.Where(s => !s.IsExternal).ToList();

        // A video without audio. Jellyfin's own data first, ffprobe's count when Jellyfin has none.
        if (file.Item is Video)
        {
            var hasVideoInfo = internalStreams.Count > 0;
            var audio = hasVideoInfo ? internalStreams.Count(s => s.Type == MediaStreamType.Audio) : state.ProbeAudio;
            if (audio == 0)
            {
                issues.Add(Make(file, IssueKind.NoAudio, Severity.Warning, string.Empty));
            }
        }

        // Tracks without a language.
        if (config.ReportMissingLanguage)
        {
            var missing = streams
                .Where(s => (s.Type == MediaStreamType.Audio || s.Type == MediaStreamType.Subtitle) && NoLanguage(s.Language) && (!s.IsExternal || !string.IsNullOrEmpty(s.Path)))
                .Select(s => (s.Type == MediaStreamType.Audio ? "audio" : "subtitle") + " #" + s.Index.ToString(CultureInfo.InvariantCulture))
                .ToList();
            if (missing.Count > 0)
            {
                issues.Add(Make(file, IssueKind.NoLanguage, Severity.Info, string.Join(", ", missing)));
            }
        }

        // Real length against the metadata.
        var metaSeconds = file.Item.RunTimeTicks is long ticks && ticks > 0 ? TimeSpan.FromTicks(ticks).TotalSeconds : 0;
        if (metaSeconds > 0 && state.ProbeDuration is double real && real > 0)
        {
            var diff = Math.Abs(real - metaSeconds);
            var off = Math.Max(metaSeconds * Math.Clamp(config.DurationTolerancePercent, 1, 90) / 100.0, Math.Max(10, config.DurationToleranceSeconds));
            if (diff > off)
            {
                issues.Add(Make(file, IssueKind.DurationMismatch, Severity.Warning, "file " + Clock(real) + " / metadata " + Clock(metaSeconds)));
            }
        }

        // External subtitles.
        if (config.CheckExternalSubtitles)
        {
            foreach (var sub in streams.Where(s => s.IsExternal && s.Type == MediaStreamType.Subtitle && !string.IsNullOrEmpty(s.Path)))
            {
                var problem = CheckSubtitle(sub.Path!);
                if (problem is not null)
                {
                    var i = Make(file, problem.Value.Kind, problem.Value.Severity, problem.Value.Detail);
                    i.SubPath = sub.Path!;
                    issues.Add(i);
                }
            }
        }

        if (config.CheckCompatibility && file.Item is Video)
        {
            issues.AddRange(Compatibility(file, streams));
        }

        if (config.WantedSubtitles is { Length: > 0 } wanted && file.Item is MediaBrowser.Controller.Entities.Movies.Movie or MediaBrowser.Controller.Entities.TV.Episode)
        {
            var lacking = LackingSubtitles(streams, wanted, config.SubtitlesOnlyIfForeign);
            if (lacking.Count > 0)
            {
                issues.Add(Make(file, IssueKind.NoSubtitles, Severity.Info, string.Join(',', lacking)));
            }
        }

        return (issues, state);
    }

    /// <summary>The wanted languages a title has no subtitles in. Forced ones (signs, a few foreign lines) don't count.</summary>
    /// <param name="streams">Its tracks.</param>
    /// <param name="wanted">Language codes.</param>
    /// <param name="onlyIfForeign">Skip a language its audio is already in.</param>
    /// <returns>The languages, two letters each.</returns>
    public static List<string> LackingSubtitles(IReadOnlyList<MediaStream> streams, IEnumerable<string> wanted, bool onlyIfForeign)
    {
        var subs = streams.Where(s => s.Type == MediaStreamType.Subtitle && !s.IsForced).Select(s => LanguageCodes.Normalize(s.Language)).ToHashSet(StringComparer.Ordinal);
        var audio = streams.Where(s => s.Type == MediaStreamType.Audio).Select(s => LanguageCodes.Normalize(s.Language)).ToHashSet(StringComparer.Ordinal);
        return wanted.Select(LanguageCodes.Normalize).Where(l => l.Length > 0).Distinct(StringComparer.Ordinal)
            .Where(l => !subs.Contains(l) && !(onlyIfForeign && audio.Contains(l))).ToList();
    }

    /// <summary>Codecs almost every device plays without transcoding.</summary>
    private static readonly HashSet<string> GoodAudio = new(StringComparer.OrdinalIgnoreCase) { "aac", "ac3", "eac3", "mp3", "opus", "flac", "alac", "mp2" };

    private static readonly HashSet<string> GoodVideo = new(StringComparer.OrdinalIgnoreCase) { "h264", "hevc", "h265", "av1", "vp9" };

    private static readonly HashSet<string> PictureSubtitles = new(StringComparer.OrdinalIgnoreCase)
    {
        "pgssub", "hdmv_pgs_subtitle", "pgs", "dvdsub", "dvd_subtitle", "vobsub", "dvbsub", "dvb_subtitle", "xsub"
    };

    private static IEnumerable<Issue> Compatibility(MediaFile file, IReadOnlyList<MediaStream> streams)
    {
        var audio = streams.Where(s => s.Type == MediaStreamType.Audio).ToList();
        if (audio.Count > 0 && !audio.Any(a => GoodAudio.Contains(a.Codec ?? string.Empty)))
        {
            var what = string.Join(", ", audio.Select(a => (a.Codec ?? "?").ToUpperInvariant() + (a.Channels is int c && c > 0 ? " " + Channels(c) : string.Empty)).Distinct());
            yield return Make(file, IssueKind.CompatAudio, Severity.Info, what);
        }

        var video = streams.FirstOrDefault(s => s.Type == MediaStreamType.Video && !string.Equals(s.Codec, "mjpeg", StringComparison.OrdinalIgnoreCase) && !string.Equals(s.Codec, "png", StringComparison.OrdinalIgnoreCase));
        if (video is not null)
        {
            var codec = video.Codec ?? string.Empty;
            if (!GoodVideo.Contains(codec))
            {
                yield return Make(file, IssueKind.CompatVideo, Severity.Info, codec.ToUpperInvariant());
            }
            else if (string.Equals(codec, "h264", StringComparison.OrdinalIgnoreCase) && video.BitDepth is int depth && depth > 8)
            {
                yield return Make(file, IssueKind.CompatVideo, Severity.Info, "H264 " + depth.ToString(CultureInfo.InvariantCulture) + "-bit (Hi10P)");
            }
        }

        var subs = streams.Where(s => s.Type == MediaStreamType.Subtitle).ToList();
        if (subs.Count > 0 && subs.All(s => PictureSubtitles.Contains(s.Codec ?? string.Empty)))
        {
            var what = string.Join(", ", subs.GroupBy(s => (s.Codec ?? "?").ToUpperInvariant()).Select(g => g.Key + " \u00d7" + g.Count().ToString(CultureInfo.InvariantCulture)));
            yield return Make(file, IssueKind.CompatSubtitle, Severity.Info, what);
        }
    }

    private static string Channels(int c) => c switch
    {
        1 => "1.0",
        2 => "2.0",
        6 => "5.1",
        8 => "7.1",
        _ => c.ToString(CultureInfo.InvariantCulture) + "ch"
    };

    /// <summary>Checks an external subtitle file: readable, UTF-8, not garbled, matching its format.</summary>
    /// <param name="path">The subtitle file.</param>
    /// <returns>The problem, or null.</returns>
    public static (string Kind, string Severity, string Detail)? CheckSubtitle(string path)
    {
        var name = Path.GetFileName(path);
        var ext = Path.GetExtension(path);
        byte[] bytes;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                return (IssueKind.SubtitleUnreadable, Severity.Warning, name + ": missing");
            }

            if (info.Length == 0)
            {
                return (IssueKind.SubtitleUnreadable, Severity.Warning, name + ": empty");
            }

            if (!TextSubtitles.Contains(ext))
            {
                return null; // picture subtitles (.sup, .idx): only checked for existence
            }

            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var len = (int)Math.Min(info.Length, MaxSubtitleBytes);
            bytes = new byte[len];
            var read = 0;
            while (read < len)
            {
                var n = fs.Read(bytes, read, len - read);
                if (n == 0)
                {
                    break;
                }

                read += n;
            }

            if (SubtitleRepair.IsPictures(bytes))
            {
                return null; // a DVD subtitle: pictures, whatever its extension says
            }

            if (info.Length > len && Array.LastIndexOf(bytes, (byte)'\n') is > 0 and var end)
            {
                Array.Resize(ref bytes, end); // only the first part was read: stop at a whole line, not in the middle of a letter
            }
        }
        catch (Exception ex)
        {
            return (IssueKind.SubtitleUnreadable, Severity.Warning, name + ": " + ex.Message);
        }

        string text;
        if (bytes.Length >= 2 && ((bytes[0] == 0xFF && bytes[1] == 0xFE) || (bytes[0] == 0xFE && bytes[1] == 0xFF)))
        {
            text = (bytes[0] == 0xFF ? Encoding.Unicode : Encoding.BigEndianUnicode).GetString(bytes, 2, bytes.Length - 2);
        }
        else
        {
            var start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
            try
            {
                text = new UTF8Encoding(false, true).GetString(bytes, start, bytes.Length - start);
            }
            catch (DecoderFallbackException)
            {
                // Usually Windows-1252 / ISO-8859-1: accented letters show as "?" or boxes on some players.
                return (IssueKind.SubtitleEncoding, Severity.Warning, name + ": not UTF-8 (probably Windows-1252/Latin-1)");
            }
        }

        var garbled = Garbled.Matches(text).Count;
        if (garbled >= 3)
        {
            return (IssueKind.SubtitleGarbled, Severity.Warning, name + ": " + garbled.ToString(CultureInfo.InvariantCulture) + " garbled characters (e.g. \"Ã¨\" for \"è\")");
        }

        var ok = ext.ToLowerInvariant() switch
        {
            ".srt" => text.Contains("-->", StringComparison.Ordinal),
            ".vtt" => text.TrimStart('\uFEFF', ' ', '\r', '\n').StartsWith("WEBVTT", StringComparison.Ordinal),
            ".ass" or ".ssa" => text.Contains("[Events]", StringComparison.OrdinalIgnoreCase) && text.Contains("Dialogue:", StringComparison.OrdinalIgnoreCase),
            _ => true
        };
        return ok ? null : (IssueKind.SubtitleFormat, Severity.Warning, name + ": content doesn't look like " + ext.TrimStart('.').ToUpperInvariant());
    }

    private static bool NoLanguage(string? lang) => LanguageFixer.NoLanguage(lang);

    private static string Clock(double seconds)
    {
        var t = TimeSpan.FromSeconds(seconds);
        return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture) : t.ToString(@"m\:ss", CultureInfo.InvariantCulture);
    }

    private static Issue Make(MediaFile file, string kind, string severity, string detail) => new()
    {
        Path = file.Path,
        ItemId = file.Item.Id,
        Name = Title(file.Item),
        Library = file.Library,
        LibraryId = file.LibraryId,
        Kind = kind,
        Severity = severity,
        Detail = detail,
        Mode = "quick"
    };

    /// <summary>A readable title: "Show S01E02 – Episode" for episodes.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The title.</returns>
    public static string Title(BaseItem item)
    {
        if (item is MediaBrowser.Controller.Entities.TV.Episode ep)
        {
            var s = ep.ParentIndexNumber?.ToString("00", CultureInfo.InvariantCulture) ?? "??";
            var e = ep.IndexNumber?.ToString("00", CultureInfo.InvariantCulture) ?? "??";
            return (ep.SeriesName ?? string.Empty) + " S" + s + "E" + e + " – " + (ep.Name ?? string.Empty);
        }

        return item.ProductionYear is int y ? (item.Name ?? string.Empty) + " (" + y.ToString(CultureInfo.InvariantCulture) + ")" : item.Name ?? string.Empty;
    }

    /// <summary>What the state says when ffprobe ran out of time.</summary>
    public const string ProbeTimedOut = "ffprobe timed out";

    private async Task ProbeAsync(FileState state, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var result = await _tools.RunAsync(
            _tools.FfprobePath,
            new[] { "-v", "error", "-show_entries", "format=duration,format_name,probe_score:stream=codec_type", "-of", "json", state.Path },
            timeout,
            cancellationToken).ConfigureAwait(false);

        if (result.TimedOut)
        {
            state.ProbeOk = false;
            state.ProbeError = ProbeTimedOut;
            state.ProbeDuration = timeout.TotalSeconds;
            return;
        }

        int streams = 0, audio = 0;
        double? duration = null;
        var score = 100;
        string? container = null;
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(result.Output) ? "{}" : result.Output);
            if (doc.RootElement.TryGetProperty("streams", out var list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (var s in list.EnumerateArray())
                {
                    streams++;
                    if (s.TryGetProperty("codec_type", out var t) && t.GetString() == "audio")
                    {
                        audio++;
                    }
                }
            }

            if (doc.RootElement.TryGetProperty("format", out var f) && f.ValueKind == JsonValueKind.Object)
            {
                if (f.TryGetProperty("duration", out var d) && double.TryParse(d.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var secs))
                {
                    duration = secs;
                }

                score = f.TryGetProperty("probe_score", out var p) && p.TryGetInt32(out var points) ? points : score;
                container = f.TryGetProperty("format_name", out var n) ? n.GetString() : null;
            }
        }
        catch (JsonException)
        {
            // Treated as unreadable below.
        }

        if (result.ExitCode != 0 || streams == 0)
        {
            state.ProbeOk = false;
            state.ProbeError = result.Errors.FirstOrDefault() ?? (streams == 0 ? "no streams found" : "ffprobe exit code " + result.ExitCode.ToString(CultureInfo.InvariantCulture));
            return;
        }

        if (VideoFiles.OnlyAGuess(state.Path, score, duration))
        {
            state.ProbeOk = false;
            state.ProbeError = "not a video: ffprobe finds no container, only bytes that look like " + container;
            return;
        }

        state.ProbeOk = true;
        state.ProbeError = null;
        state.ProbeDuration = duration;
        state.ProbeAudio = audio;
    }
}
