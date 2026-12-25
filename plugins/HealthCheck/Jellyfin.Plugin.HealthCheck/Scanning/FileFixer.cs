using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.HealthCheck.Configuration;
using Jellyfin.Plugin.HealthCheck.Data;
using Jellyfin.Plugin.HealthCheck.Models;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.HealthCheck.Scanning;

/// <summary>How one fix went.</summary>
public sealed class FixOutcome
{
    /// <summary>Gets or sets the problem.</summary>
    public long IssueId { get; set; }

    /// <summary>Gets or sets the title.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the kind of problem.</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Gets or sets fixed, not_fixed, no_fix, skipped, pending or failed.</summary>
    public string Status { get; set; } = "failed";

    /// <summary>Gets or sets a code the page translates (what was done, or why not).</summary>
    public string? Code { get; set; }

    /// <summary>Gets or sets technical detail.</summary>
    public string? Detail { get; set; }
}

/// <summary>
/// Tries to fix a problem by itself, then checks the file again to see whether it worked.
/// Safe fixes (re-reading the file, subtitle repairs, renames, MKV header edits) can run on their own after
/// the nightly scan; fixes that rewrite a whole video (remux) only run when asked from the page.
/// </summary>
public class FileFixer
{
    /// <summary>Kinds that may be fixed automatically after a scan.</summary>
    public static readonly HashSet<string> SafeKinds = new(StringComparer.Ordinal)
    {
        IssueKind.FileMissing, IssueKind.NoAudio, IssueKind.DurationMismatch, IssueKind.NoLanguage,
        IssueKind.SubtitleEncoding, IssueKind.SubtitleGarbled, IssueKind.SubtitleFormat, IssueKind.ProbeTimeout, IssueKind.MetadataMissing
    };

    private static readonly HashSet<string> TextSubtitleCodecs = new(StringComparer.OrdinalIgnoreCase) { "subrip", "srt", "ass", "ssa", "webvtt", "mov_text", "text", "vtt" };
    private readonly ILibraryManager _library;
    private readonly ITaskManager _tasks;
    private readonly LibraryWalker _walker;
    private readonly FileVerifier _verifier;
    private readonly LanguageFixer _languages;
    private readonly ToolRunner _tools;
    private readonly HealthStore _store;
    private readonly ILogger<FileFixer> _logger;
    private readonly OtherPlugins _others;

    /// <summary>Initializes a new instance of the <see cref="FileFixer"/> class.</summary>
    /// <param name="library">Library manager.</param>
    /// <param name="tasks">Scheduled tasks (for a library scan).</param>
    /// <param name="walker">Library walker.</param>
    /// <param name="verifier">Single-file checker.</param>
    /// <param name="languages">Language fixer.</param>
    /// <param name="tools">Tool runner.</param>
    /// <param name="store">Database.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="others">Scribe, when it is installed.</param>
    public FileFixer(ILibraryManager library, ITaskManager tasks, LibraryWalker walker, FileVerifier verifier, LanguageFixer languages, ToolRunner tools, HealthStore store, ILogger<FileFixer> logger, OtherPlugins others)
    {
        _others = others;
        _library = library;
        _tasks = tasks;
        _walker = walker;
        _verifier = verifier;
        _languages = languages;
        _tools = tools;
        _store = store;
        _logger = logger;
    }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    /// <summary>Tries to fix one problem and checks the file again.</summary>
    /// <param name="issueId">The problem.</param>
    /// <param name="allowRewrite">Whether whole video files may be rewritten (remux, ffmpeg language edit).</param>
    /// <param name="probeTimeout">For an ffprobe timeout: the new time limit.</param>
    /// <param name="step">Reports the current step.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>How it went.</returns>
    public async Task<FixOutcome> FixAsync(long issueId, bool allowRewrite, TimeSpan? probeTimeout, Action<string>? step, CancellationToken cancellationToken)
    {
        var outcome = await FixCoreAsync(issueId, allowRewrite, probeTimeout, step, cancellationToken).ConfigureAwait(false);
        if (outcome.Code == "no_permission")
        {
            // Say which folder and which system user, so it can be fixed on the server.
            var issue = _store.GetIssue(issueId);
            var target = issue is null ? null : (!string.IsNullOrEmpty(issue.SubPath) ? issue.SubPath : issue.Path);
            var folder = target is null ? string.Empty : (Directory.Exists(target) ? target : Path.GetDirectoryName(target) ?? string.Empty);
            _logger.LogWarning("Health Check: user {User} can't write in {Folder} ({Detail})", Environment.UserName, folder, outcome.Detail);
            outcome.Detail = Environment.UserName + "|" + folder;
        }

        return outcome;
    }

    private async Task<FixOutcome> FixCoreAsync(long issueId, bool allowRewrite, TimeSpan? probeTimeout, Action<string>? step, CancellationToken cancellationToken)
    {
        var issue = _store.GetIssue(issueId);
        var outcome = new FixOutcome { IssueId = issueId };
        if (issue is null)
        {
            outcome.Status = "skipped";
            outcome.Code = "gone";
            return outcome;
        }

        outcome.Name = issue.Name;
        outcome.Kind = issue.Kind;
        try
        {
            var item = issue.ItemId == Guid.Empty ? null : _library.GetItemById(issue.ItemId);
            if (issue.Kind is IssueKind.Duplicate or IssueKind.MissingEpisodes or IssueKind.CompatVideo or IssueKind.CompatSubtitle or IssueKind.FolderOffline)
            {
                return NoFix(outcome, "manual_" + issue.Kind);
            }

            if (issue.Kind == IssueKind.NoSubtitles && item is not null)
            {
                // Scribe makes them in its own time: the next quick scan sees them.
                var answer = _others.AskScribe(item.Id, issue.Detail.Split(',', StringSplitOptions.RemoveEmptyEntries));
                outcome.Status = answer == "queued" ? "pending" : "no_fix";
                outcome.Code = answer switch { "queued" => "scribe_asked", "not_ready" => "scribe_not_ready", _ => "scribe_missing" };
                return outcome;
            }

            if (issue.Kind == IssueKind.MetadataMissing && item is not null)
            {
                step?.Invoke("metadata");
                await _languages.RefreshAndWaitAsync(item, cancellationToken, true).ConfigureAwait(false);
                var fresh = _library.GetItemById(item.Id) ?? item;
                _verifier.UpdateMetadata(fresh);
                var left = LibraryAnalyzer.MetadataProblems(fresh);
                outcome.Status = left is null ? "fixed" : "not_fixed";
                outcome.Code = left is null ? "metadata_found" : "metadata_still";
                outcome.Detail = left;
                return outcome;
            }

            if (issue.Kind == IssueKind.FileMissing || item is null || !File.Exists(issue.Path))
            {
                return await MissingAsync(issue, item, outcome, step, cancellationToken).ConfigureAwait(false);
            }

            var file = _walker.ForItem(item);
            if (file is null)
            {
                outcome.Status = "no_fix";
                outcome.Code = "not_local";
                return outcome;
            }

            var deepVerify = issue.Mode == "deep";
            TimeSpan? deepTimeout = null;
            TimeSpan? verifyProbe = null;
            switch (issue.Kind)
            {
                case IssueKind.EmptyFile:
                    return NoFix(outcome, "empty_file");

                case IssueKind.ProbeTimeout:
                    // Nothing to change: just give ffprobe the time it needs.
                    verifyProbe = probeTimeout ?? TimeSpan.FromMinutes(30);
                    outcome.Code = "probe_more_time";
                    break;

                case IssueKind.NoAudio:
                    step?.Invoke("refresh");
                    await _languages.RefreshAndWaitAsync(item, cancellationToken).ConfigureAwait(false);
                    outcome.Code = "refreshed";
                    break;

                case IssueKind.DurationMismatch:
                    step?.Invoke("refresh");
                    await _languages.RefreshAndWaitAsync(item, cancellationToken).ConfigureAwait(false);
                    outcome.Code = "refreshed";
                    file = Reload(item) ?? file;
                    var first = await _verifier.CheckAsync(file, false, step, cancellationToken).ConfigureAwait(false);
                    if (StillThere(first, issue) && allowRewrite)
                    {
                        var err = await RemuxAndRefreshAsync(item, step, cancellationToken, wrongLength: true).ConfigureAwait(false);
                        if (err is not null)
                        {
                            return Failed(outcome, err.Value.Code, err.Value.Detail);
                        }

                        outcome.Code = "remuxed";
                    }
                    else if (StillThere(first, issue))
                    {
                        outcome.Status = "not_fixed";
                        outcome.Code = "needs_remux";
                        return outcome;
                    }

                    break;

                case IssueKind.CompatAudio:
                    if (!allowRewrite)
                    {
                        return NoFix(outcome, "needs_remux");
                    }

                    var aac = await RemuxAndRefreshAsync(item, step, cancellationToken, AddAacArgs(item)).ConfigureAwait(false);
                    if (aac is not null)
                    {
                        return Failed(outcome, aac.Value.Code, aac.Value.Detail);
                    }

                    outcome.Code = "aac_added";
                    break;

                case IssueKind.Unreadable:
                case IssueKind.DecodeErrors:
                    if (!allowRewrite)
                    {
                        return NoFix(outcome, "needs_remux");
                    }

                    var remux = await RemuxAndRefreshAsync(item, step, cancellationToken).ConfigureAwait(false);
                    if (remux is not null)
                    {
                        return Failed(outcome, remux.Value.Code, remux.Value.Detail);
                    }

                    outcome.Code = "remuxed";
                    deepVerify = deepVerify || issue.Kind == IssueKind.DecodeErrors;
                    break;

                case IssueKind.DeepTimeout:
                    deepVerify = true;
                    deepTimeout = TimeSpan.FromHours(24);
                    outcome.Code = "deep_more_time";
                    break;

                case IssueKind.NoLanguage:
                    step?.Invoke("language");
                    var chosen = await GuessLanguagesAsync(item, cancellationToken).ConfigureAwait(false);
                    if (chosen.Count == 0)
                    {
                        return NoFix(outcome, "lang_unknown");
                    }

                    var applied = await _languages.ApplyToItemAsync(item, chosen, allowRewrite, cancellationToken).ConfigureAwait(false);
                    if (!applied.Ok)
                    {
                        if (applied.Changed > 0)
                        {
                            // Some tracks took it (a subtitle next to the film, renamed) before another one didn't.
                            await _languages.RefreshAndWaitAsync(item, cancellationToken).ConfigureAwait(false);
                        }

                        return applied.Error == "needs_rewrite" ? NoFix(outcome, "needs_rewrite") : Failed(outcome, applied.Error ?? "io", applied.Message);
                    }

                    outcome.Detail = string.Join(", ", chosen.Values.Distinct());
                    outcome.Code = "language_set";
                    step?.Invoke("refresh");
                    await _languages.RefreshAndWaitAsync(item, cancellationToken).ConfigureAwait(false);
                    break;

                case IssueKind.SubtitleEncoding:
                case IssueKind.SubtitleGarbled:
                case IssueKind.SubtitleFormat:
                case IssueKind.SubtitleUnreadable:
                    var sub = await SubtitleAsync(issue, item, outcome, step, cancellationToken).ConfigureAwait(false);
                    if (sub is not null)
                    {
                        return sub;
                    }

                    break;

                default:
                    return NoFix(outcome, "unknown");
            }

            // Check the file again.
            step?.Invoke("verify");
            file = Reload(item) ?? file;
            var report = await _verifier.CheckAsync(file, deepVerify, step, cancellationToken, verifyProbe, deepTimeout).ConfigureAwait(false);
            if (StillThere(report, issue))
            {
                outcome.Status = "not_fixed";
                outcome.Code = issue.Kind switch
                {
                    IssueKind.NoAudio => "no_audio_real",
                    IssueKind.DecodeErrors => "decode_still",
                    IssueKind.Unreadable => "unreadable_still",
                    IssueKind.ProbeTimeout => "probe_still",
                    IssueKind.DeepTimeout => "deep_still",
                    IssueKind.DurationMismatch => "duration_still",
                    IssueKind.NoLanguage => "lang_partial",
                    _ => "still_there"
                };
            }
            else
            {
                outcome.Status = "fixed";
            }

            _logger.LogInformation("Health Check: fix of {Kind} on {Path}: {Status} ({Code})", issue.Kind, issue.Path, outcome.Status, outcome.Code);
            return outcome;
        }
        catch (OperationCanceledException)
        {
            return Failed(outcome, "cancelled", null);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Failed(outcome, "no_permission", ex.Message);
        }
        catch (IOException ex) when (ex.Message.StartsWith("exists:", StringComparison.Ordinal))
        {
            return Failed(outcome, "exists", ex.Message.Substring(7));
        }
        catch (IOException ex)
        {
            return Failed(outcome, ex.Message.Contains("ermission", StringComparison.Ordinal) ? "no_permission" : "io", ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Health Check: fix of {Kind} on {Path} failed", issue.Kind, issue.Path);
            return Failed(outcome, "io", ex.Message);
        }
    }

    private static FixOutcome NoFix(FixOutcome o, string code)
    {
        o.Status = "no_fix";
        o.Code = code;
        return o;
    }

    private static FixOutcome Failed(FixOutcome o, string code, string? detail)
    {
        o.Status = "failed";
        o.Code = code;
        o.Detail = detail;
        return o;
    }

    private static bool StillThere(FileReport report, Issue issue) =>
        report.Issues.Any(i => i.Kind == issue.Kind && !i.Ignored
            && (string.IsNullOrEmpty(issue.SubPath) || i.SubPath == issue.SubPath || !File.Exists(issue.SubPath)));

    private MediaFile? Reload(BaseItem item)
    {
        var fresh = _library.GetItemById(item.Id) ?? item;
        return _walker.ForItem(fresh);
    }

    private async Task<FixOutcome> MissingAsync(Issue issue, BaseItem? item, FixOutcome outcome, Action<string>? step, CancellationToken cancellationToken)
    {
        if (File.Exists(issue.Path) && item is not null && _walker.ForItem(item) is MediaFile back)
        {
            // It's back (a disk that was offline): check it again.
            step?.Invoke("verify");
            var report = await _verifier.CheckAsync(back, false, step, cancellationToken).ConfigureAwait(false);
            outcome.Status = StillThere(report, issue) ? "not_fixed" : "fixed";
            outcome.Code = "found_again";
            return outcome;
        }

        // Let Jellyfin scan the libraries: it drops titles whose file is gone, or finds them where they moved.
        step?.Invoke("library_scan");
        var scan = _tasks.ScheduledTasks.FirstOrDefault(w => string.Equals(w.ScheduledTask.Key, "RefreshLibrary", StringComparison.Ordinal));
        if (scan is not null && scan.State == TaskState.Idle)
        {
            _ = _tasks.Execute(scan, new TaskOptions());
        }

        if (item is null)
        {
            _store.DeleteIssue(issue.Id); // the title is no longer in Jellyfin
            outcome.Status = "fixed";
            outcome.Code = "title_gone";
            return outcome;
        }

        outcome.Status = "pending";
        outcome.Code = "library_scan";
        return outcome;
    }

    private async Task<FixOutcome?> SubtitleAsync(Issue issue, BaseItem item, FixOutcome outcome, Action<string>? step, CancellationToken cancellationToken)
    {
        var path = issue.SubPath;
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return NoFix(outcome, "subtitle_missing");
        }

        if (new FileInfo(path).Length == 0)
        {
            return NoFix(outcome, "subtitle_empty");
        }

        if (!SubtitleRepair.TextExtensions.Contains(Path.GetExtension(path)) || SubtitleRepair.IsPictures(path))
        {
            return NoFix(outcome, "subtitle_picture");
        }

        step?.Invoke("subtitle");
        var language = LanguageCodes.Normalize(item.GetMediaStreams().FirstOrDefault(s => s.IsExternal && s.Path == path)?.Language);
        switch (issue.Kind)
        {
            case IssueKind.SubtitleEncoding:
                var used = SubtitleRepair.ConvertToUtf8(path, Config.SubtitleFallbackEncoding, language);
                outcome.Code = "converted";
                outcome.Detail = used;
                break;
            case IssueKind.SubtitleGarbled:
                var n = SubtitleRepair.RepairGarbled(path);
                if (n == 0)
                {
                    return NoFix(outcome, "garbled_unknown");
                }

                outcome.Code = "garbled_repaired";
                outcome.Detail = n.ToString(CultureInfo.InvariantCulture);
                break;
            case IssueKind.SubtitleFormat:
                var done = SubtitleRepair.FixFormat(path, out var newPath, language);
                if (done is null)
                {
                    return NoFix(outcome, "format_unknown");
                }

                outcome.Code = "format_" + done.Replace(".", string.Empty, StringComparison.Ordinal);
                outcome.Detail = Path.GetFileName(newPath);
                break;
            default:
                return NoFix(outcome, "subtitle_unreadable");
        }

        step?.Invoke("refresh");
        await _languages.RefreshAndWaitAsync(item, cancellationToken).ConfigureAwait(false);
        return null;
    }

    private async Task<Dictionary<int, string>> GuessLanguagesAsync(BaseItem item, CancellationToken cancellationToken)
    {
        var chosen = new Dictionary<int, string>();
        var streams = item.GetMediaStreams();
        foreach (var track in _languages.UntaggedTracks(item))
        {
            if (track.Type == "subtitle")
            {
                string? text = null;
                var stream = streams.FirstOrDefault(s => s.Index == track.Index && s.IsExternal == track.External);
                if (track.External && stream?.Path is string subPath && SubtitleRepair.TextExtensions.Contains(Path.GetExtension(subPath)) && !SubtitleRepair.IsPictures(subPath))
                {
                    text = SubtitleRepair.ReadText(subPath);
                }
                else if (!track.External && TextSubtitleCodecs.Contains(track.Codec))
                {
                    var pos = LanguageFixer.Position(item, track.Index, MediaStreamType.Subtitle);
                    if (pos >= 0)
                    {
                        var r = await _tools.RunAsync(
                            _tools.FfmpegPath,
                            new[] { "-nostdin", "-hide_banner", "-v", "error", "-i", item.Path, "-map", "0:s:" + pos.ToString(CultureInfo.InvariantCulture), "-f", "srt", "-" },
                            TimeSpan.FromMinutes(10),
                            cancellationToken).ConfigureAwait(false);
                        text = r.ExitCode == 0 ? r.Output : null;
                    }
                }

                var guess = text is null ? null : SubtitleRepair.GuessLanguage(text);
                if (guess is not null)
                {
                    chosen[track.Index] = guess;
                }
            }
            else if (track.Type == "audio" && !track.External)
            {
                // Only when the file has just this one audio track, and you chose a language for that case.
                var lang = Config.DefaultAudioLanguage;
                var audioTracks = streams.Count(s => s.Type == MediaStreamType.Audio && !s.IsExternal);
                if (!string.IsNullOrEmpty(lang) && audioTracks == 1)
                {
                    chosen[track.Index] = lang;
                }
            }
        }

        return chosen;
    }

    // Adds a stereo AAC copy of the first audio track, after all the others, same language, not default.
    private static List<string> AddAacArgs(BaseItem item)
    {
        var streams = item.GetMediaStreams();
        var audio = streams.Where(s => s.Type == MediaStreamType.Audio && !s.IsExternal).OrderBy(s => s.Index).ToList();
        var source = audio.FirstOrDefault(a => a.IsDefault) ?? audio.FirstOrDefault();
        var pos = source is null ? 0 : audio.IndexOf(source);
        var n = audio.Count;
        var args = new List<string>
        {
            "-map", "0:a:" + pos.ToString(CultureInfo.InvariantCulture),
            "-c:a:" + n.ToString(CultureInfo.InvariantCulture), "aac",
            "-b:a:" + n.ToString(CultureInfo.InvariantCulture), "192k",
            "-ac:a:" + n.ToString(CultureInfo.InvariantCulture), "2",
            "-disposition:a:" + n.ToString(CultureInfo.InvariantCulture), "0",
            "-metadata:s:a:" + n.ToString(CultureInfo.InvariantCulture), "title=AAC 2.0 (Health Check)"
        };
        if (!string.IsNullOrEmpty(source?.Language))
        {
            args.Add("-metadata:s:a:" + n.ToString(CultureInfo.InvariantCulture));
            args.Add("language=" + source.Language);
        }

        return args;
    }

    /// <summary>What the rebuilt file has to hold: what the original holds, or what Jellyfin knew of it when it no longer opens.</summary>
    private static FileShape Expected(FileShape? original, BaseItem item, bool wrongLength, bool extraAudio)
    {
        var known = item.GetMediaStreams().Where(s => !s.IsExternal).ToList();
        var length = item.RunTimeTicks is long ticks && ticks > 0 ? TimeSpan.FromTicks(ticks).TotalSeconds : 0;
        if (known.Count == 0 || wrongLength)
        {
            length *= 0.7; // from an online database, or the very thing being doubted: good only to notice a film cut in half
        }

        var shape = original ?? new FileShape(
            known.Count(s => s.Type == MediaStreamType.Video),
            known.Count(s => s.Type == MediaStreamType.Audio),
            known.Count(s => s.Type == MediaStreamType.Subtitle),
            0);
        var duration = shape.Duration <= 0 ? length : (wrongLength && length > 0 ? Math.Min(shape.Duration, length) : shape.Duration);
        return shape with { Audio = shape.Audio + (extraAudio ? 1 : 0), Duration = duration };
    }

    private async Task<(string Code, string? Detail)?> RemuxAndRefreshAsync(BaseItem item, Action<string>? step, CancellationToken cancellationToken, List<string>? extra = null, bool wrongLength = false)
    {
        step?.Invoke(extra is null ? "remux" : "aac");
        var info = new FileInfo(item.Path);
        if (!HasRoomFor(info))
        {
            return ("no_space", null);
        }

        // Bytes that only look like a video would become a proper file full of nothing: the original stays as it is.
        var original = await VideoFiles.ShapeAsync(_tools, info.FullName, cancellationToken).ConfigureAwait(false);
        if (original is { Guess: true })
        {
            return ("unreadable_still", null);
        }

        var dir = info.DirectoryName ?? ".";
        var temp = Path.Combine(dir, "." + Path.GetFileNameWithoutExtension(info.Name) + ".healthcheck-tmp" + info.Extension);
        try
        {
            using (File.Create(temp))
            {
            }

            var args = new List<string>
            {
                "-nostdin", "-hide_banner", "-v", "error", "-y",
                "-fflags", "+genpts+discardcorrupt", "-err_detect", "ignore_err", "-ignore_unknown",
                "-i", info.FullName,
                "-map", "0"
            };
            if (extra is not null)
            {
                // The extra outputs come after the full copy; "-c copy" applies to everything else.
                args.AddRange(new[] { "-c", "copy" });
                args.AddRange(extra);
            }
            else
            {
                args.AddRange(new[] { "-c", "copy" });
            }

            args.AddRange(new[] { "-map_metadata", "0", "-map_chapters", "0", "-strict", "-2", temp });
            var result = await _tools.RunAsync(_tools.FfmpegPath, args, TimeSpan.FromHours(3), cancellationToken).ConfigureAwait(false);
            var tempInfo = new FileInfo(temp);

            // On a damaged file ffmpeg can end with an error and still have saved everything there was: the checks below
            // decide. On a good one (a track being added) an error is an error.
            if (result.TimedOut || !tempInfo.Exists || tempInfo.Length == 0 || (extra is not null && result.ExitCode != 0))
            {
                return ("tool_failed", result.Errors.FirstOrDefault() ?? "ffmpeg exit code " + result.ExitCode.ToString(CultureInfo.InvariantCulture));
            }

            // The new file must open and hold what the original held: every track, the whole length.
            var copy = await VideoFiles.ShapeAsync(_tools, temp, cancellationToken).ConfigureAwait(false);
            if (VideoFiles.Refuse(copy, Expected(original, item, wrongLength, extra is not null)) is { } refused)
            {
                _logger.LogWarning("Health Check: the rebuilt copy of {Path} was thrown away: {Code} {Detail}", info.FullName, refused.Code, refused.Detail);
                return (refused.Code, refused.Detail ?? result.Errors.FirstOrDefault());
            }

            VideoFiles.Replace(temp, info, Config.FixKeepBackup);
            _logger.LogInformation("Health Check: rebuilt the container of {Path} (stream copy)", info.FullName);
        }
        finally
        {
            try
            {
                if (File.Exists(temp))
                {
                    File.Delete(temp);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        step?.Invoke("refresh");
        await _languages.RefreshAndWaitAsync(item, cancellationToken).ConfigureAwait(false);
        return null;
    }

    private static bool HasRoomFor(FileInfo info)
    {
        try
        {
            var drive = new DriveInfo(info.DirectoryName ?? Path.GetPathRoot(info.FullName) ?? "/");
            return drive.AvailableFreeSpace > info.Length + (200L * 1024 * 1024);
        }
        catch (Exception)
        {
            return true;
        }
    }
}
