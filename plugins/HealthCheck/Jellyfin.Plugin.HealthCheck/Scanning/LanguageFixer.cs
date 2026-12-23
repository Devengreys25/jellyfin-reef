using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.HealthCheck.Data;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.IO;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.HealthCheck.Scanning;

/// <summary>A track without a language, as shown to the user.</summary>
/// <param name="Index">Jellyfin's stream index.</param>
/// <param name="Type">audio or subtitle.</param>
/// <param name="Number">1-based position among the tracks of that type.</param>
/// <param name="Codec">Codec.</param>
/// <param name="Title">The track's own title, if any.</param>
/// <param name="Channels">Audio channels.</param>
/// <param name="External">Whether it's a separate subtitle file.</param>
/// <param name="FileName">The subtitle file's name, when external.</param>
/// <param name="IsDefault">Default track.</param>
/// <param name="IsForced">Forced track.</param>
public sealed record UntaggedTrack(int Index, string Type, int Number, string Codec, string? Title, int? Channels, bool External, string? FileName, bool IsDefault, bool IsForced);

/// <summary>What fixing would do.</summary>
/// <param name="Name">Title.</param>
/// <param name="Tracks">Tracks without a language.</param>
/// <param name="EmbeddedMethod">mkvpropedit, ffmpeg or none.</param>
/// <param name="FileSize">Size of the video file.</param>
/// <param name="EnoughSpace">For ffmpeg: whether there's room for a temporary copy.</param>
public sealed record FixPlan(string Name, List<UntaggedTrack> Tracks, string EmbeddedMethod, long FileSize, bool EnoughSpace);

/// <summary>Outcome of a fix.</summary>
/// <param name="Ok">Whether everything worked.</param>
/// <param name="Error">A code the page translates: not_found, bad_language, no_permission, no_space, tool_failed, verify_failed, busy, nothing.</param>
/// <param name="Message">Technical detail.</param>
/// <param name="Changed">Tracks changed.</param>
public sealed record FixResult(bool Ok, string? Error, string? Message, int Changed);

/// <summary>
/// Sets the language of tracks that have none: renames external subtitles (Film.srt to Film.ita.srt),
/// edits MKV headers in place with mkvpropedit when the server has it, otherwise rewrites the file
/// with ffmpeg (stream copy, no re-encoding) through a temporary copy that is checked before it
/// replaces the original. Then asks Jellyfin to re-read the item.
/// </summary>
public class LanguageFixer
{
    private static readonly Regex LanguageCode = new("^[a-z]{3}$", RegexOptions.Compiled);
    private static readonly HashSet<string> MatroskaExtensions = new(StringComparer.OrdinalIgnoreCase) { ".mkv", ".mka", ".mks", ".mk3d", ".webm" };
    private static readonly Dictionary<string, string> BibliographicCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["fre"] = "fr", ["ger"] = "de", ["chi"] = "zh", ["dut"] = "nl", ["gre"] = "el", ["cze"] = "cs", ["per"] = "fa", ["rum"] = "ro",
        ["slo"] = "sk", ["alb"] = "sq", ["arm"] = "hy", ["baq"] = "eu", ["bur"] = "my", ["geo"] = "ka", ["ice"] = "is", ["mac"] = "mk",
        ["mao"] = "mi", ["may"] = "ms", ["tib"] = "bo", ["wel"] = "cy"
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ILibraryManager _library;
    private readonly IProviderManager _providers;
    private readonly IFileSystem _fileSystem;
    private readonly ToolRunner _tools;
    private readonly HealthStore _store;
    private readonly ILogger<LanguageFixer> _logger;
    private string? _mkvpropedit;
    private bool _mkvpropeditSearched;

    /// <summary>Initializes a new instance of the <see cref="LanguageFixer"/> class.</summary>
    /// <param name="library">Library manager.</param>
    /// <param name="providers">Provider manager, to refresh the item.</param>
    /// <param name="fileSystem">File system.</param>
    /// <param name="tools">Tool runner.</param>
    /// <param name="store">Database.</param>
    /// <param name="logger">Logger.</param>
    public LanguageFixer(ILibraryManager library, IProviderManager providers, IFileSystem fileSystem, ToolRunner tools, HealthStore store, ILogger<LanguageFixer> logger)
    {
        _library = library;
        _providers = providers;
        _fileSystem = fileSystem;
        _tools = tools;
        _store = store;
        _logger = logger;
    }

    /// <summary>Gets the mkvpropedit program, if the server has one.</summary>
    public string? Mkvpropedit
    {
        get
        {
            if (!_mkvpropeditSearched)
            {
                _mkvpropedit = FindProgram(OperatingSystem.IsWindows() ? "mkvpropedit.exe" : "mkvpropedit");
                _mkvpropeditSearched = true;
            }

            return _mkvpropedit;
        }
    }

    /// <summary>Whether a language value means "none".</summary>
    /// <param name="lang">The value.</param>
    /// <returns>True when missing.</returns>
    public static bool NoLanguage(string? lang) =>
        string.IsNullOrWhiteSpace(lang) || lang.Equals("und", StringComparison.OrdinalIgnoreCase) || lang.Equals("unknown", StringComparison.OrdinalIgnoreCase);

    /// <summary>Describes the tracks without a language for a problem.</summary>
    /// <param name="issueId">The problem.</param>
    /// <returns>The plan, or null if the problem or title is gone.</returns>
    public FixPlan? Describe(long issueId)
    {
        var item = ItemFor(issueId);
        if (item is null)
        {
            return null;
        }

        var tracks = UntaggedTracks(item);
        var method = "none";
        long size = 0;
        var space = true;
        if (tracks.Any(t => !t.External))
        {
            var info = new FileInfo(item.Path);
            size = info.Exists ? info.Length : 0;
            if (MatroskaExtensions.Contains(info.Extension) && Mkvpropedit is not null)
            {
                method = "mkvpropedit";
            }
            else
            {
                method = "ffmpeg";
                space = HasRoomFor(info);
            }
        }

        return new FixPlan(QuickChecker.Title(item), tracks, method, size, space);
    }

    /// <summary>Sets the languages chosen.</summary>
    /// <param name="issueId">The problem.</param>
    /// <param name="languages">Stream index to ISO 639-2 code.</param>
    /// <param name="cancellationToken">Cancellation (the page closing stops an ffmpeg rewrite and removes its temporary file).</param>
    /// <returns>What happened.</returns>
    public async Task<FixResult> ApplyAsync(long issueId, IReadOnlyDictionary<int, string> languages, CancellationToken cancellationToken)
    {
        if (!await _gate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            return new FixResult(false, "busy", null, 0);
        }

        try
        {
            var item = ItemFor(issueId);
            if (item is null)
            {
                return new FixResult(false, "not_found", null, 0);
            }

            var result = await ApplyToItemAsync(item, languages, true, cancellationToken).ConfigureAwait(false);
            if (result.Ok && UntaggedTracks(item).All(t => languages.ContainsKey(t.Index)))
            {
                _store.DeleteIssue(issueId);
            }

            if (result.Changed > 0)
            {
                Refresh(item);
            }

            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Sets languages on one title's tracks. No refresh, no database change.</summary>
    /// <param name="item">The title.</param>
    /// <param name="languages">Stream index to ISO 639-2 code.</param>
    /// <param name="allowRewrite">Whether rewriting the whole video with ffmpeg is allowed (otherwise only renames and mkvpropedit).</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>What happened.</returns>
    public async Task<FixResult> ApplyToItemAsync(BaseItem item, IReadOnlyDictionary<int, string> languages, bool allowRewrite, CancellationToken cancellationToken)
    {
        if (languages.Count == 0)
        {
            return new FixResult(false, "nothing", null, 0);
        }

        foreach (var code in languages.Values)
        {
            if (code is null || !LanguageCode.IsMatch(code))
            {
                return new FixResult(false, "bad_language", code, 0);
            }
        }

        var changed = 0;
        try
        {
            var all = item.GetMediaStreams();
            var tracks = UntaggedTracks(item).Where(t => languages.ContainsKey(t.Index)).ToList();
            if (tracks.Count == 0)
            {
                return new FixResult(false, "nothing", null, 0);
            }

            var embedded = tracks.Where(t => !t.External).ToList();
            var info = new FileInfo(item.Path);
            var inPlace = MatroskaExtensions.Contains(info.Extension) && Mkvpropedit is not null;
            if (embedded.Count > 0 && !inPlace && !allowRewrite)
            {
                embedded.Clear(); // left for a manual fix
            }

            // External subtitles: put the language in the file name.
            var renamed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var t in tracks.Where(t => t.External))
            {
                var stream = all.First(s => s.Index == t.Index && s.IsExternal);
                if (renamed.Contains(stream.Path))
                {
                    changed++; // the other half of a pair already renamed
                    continue;
                }

                var target = SubtitleNameWithLanguage(item.Path, stream.Path, languages[t.Index]);
                var other = OtherHalf(stream.Path);
                var otherTarget = other is null ? null : Path.ChangeExtension(target, Path.GetExtension(other));
                if (File.Exists(target) || (otherTarget is not null && File.Exists(otherTarget)))
                {
                    return new FixResult(false, "exists", Path.GetFileName(target), changed);
                }

                File.Move(stream.Path, target);
                if (other is not null)
                {
                    try
                    {
                        File.Move(other, otherTarget!);
                    }
                    catch
                    {
                        File.Move(target, stream.Path);
                        throw;
                    }

                    renamed.Add(other);
                }

                _logger.LogInformation("Health Check: renamed {From} to {To}", stream.Path, target);
                changed++;
            }

            // Tracks inside the file.
            if (embedded.Count > 0)
            {
                var result = inPlace
                    ? await EditMatroskaAsync(item, info, embedded, languages, cancellationToken).ConfigureAwait(false)
                    : await RewriteAsync(item, info, embedded, languages, cancellationToken).ConfigureAwait(false);
                if (!result.Ok)
                {
                    return result with { Changed = changed };
                }

                changed += embedded.Count;
            }

            if (changed == 0)
            {
                return new FixResult(false, "needs_rewrite", null, 0);
            }

            return new FixResult(true, null, null, changed);
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Health Check: no permission to change the file");
            return new FixResult(false, "no_permission", ex.Message, changed);
        }
        catch (OperationCanceledException)
        {
            return new FixResult(false, "cancelled", null, changed);
        }
        catch (IOException ex)
        {
            _logger.LogWarning(ex, "Health Check: could not change the file");
            return new FixResult(false, ex.Message.Contains("ermission", StringComparison.Ordinal) ? "no_permission" : "io", ex.Message, changed);
        }
    }

    /// <summary>Asks Jellyfin to re-read a title (probe included) and waits for it.</summary>
    /// <param name="item">The title.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>A task.</returns>
    /// <param name="images">Also look for missing images.</param>
    public async Task RefreshAndWaitAsync(BaseItem item, CancellationToken cancellationToken, bool images = false)
    {
        var options = RefreshOptions();
        if (images)
        {
            options.ImageRefreshMode = MetadataRefreshMode.FullRefresh;
        }

        await _providers.RefreshFullItem(item, options, cancellationToken).ConfigureAwait(false);
    }

    private static string SubtitleNameWithLanguage(string videoPath, string subtitlePath, string code)
    {
        var dir = Path.GetDirectoryName(subtitlePath) ?? string.Empty;
        var name = Path.GetFileName(subtitlePath);
        var videoBase = Path.GetFileNameWithoutExtension(videoPath);

        // Film.forced.srt -> Film.ita.forced.srt ; other.srt -> other.ita.srt
        string newName;
        if (name.StartsWith(videoBase + ".", StringComparison.OrdinalIgnoreCase))
        {
            newName = name.Substring(0, videoBase.Length) + "." + code + name.Substring(videoBase.Length);
        }
        else
        {
            newName = Path.GetFileNameWithoutExtension(name) + "." + code + Path.GetExtension(name);
        }

        return Path.Combine(dir, newName);
    }

    // DVD subtitles are two files, .idx and .sub, that only work together and with the same name.
    private static string? OtherHalf(string path)
    {
        var ext = Path.GetExtension(path);
        var wanted = ext.Equals(".sub", StringComparison.OrdinalIgnoreCase) ? ".idx" : ext.Equals(".idx", StringComparison.OrdinalIgnoreCase) ? ".sub" : null;
        return wanted is null ? null : new[] { wanted, wanted.ToUpperInvariant() }.Select(e => Path.ChangeExtension(path, e)).FirstOrDefault(File.Exists);
    }

    private static string IetfFor(string code)
    {
        if (BibliographicCodes.TryGetValue(code, out var two))
        {
            return two;
        }

        foreach (var c in CultureInfo.GetCultures(CultureTypes.NeutralCultures))
        {
            if (string.Equals(c.ThreeLetterISOLanguageName, code, StringComparison.OrdinalIgnoreCase) && c.TwoLetterISOLanguageName.Length == 2)
            {
                return c.TwoLetterISOLanguageName;
            }
        }

        return code;
    }

    private static bool HasRoomFor(FileInfo info)
    {
        try
        {
            var root = Path.GetPathRoot(info.FullName);
            if (string.IsNullOrEmpty(root) || !info.Exists)
            {
                return true;
            }

            var drive = new DriveInfo(info.DirectoryName ?? root);
            return drive.AvailableFreeSpace > info.Length + (200L * 1024 * 1024);
        }
        catch (Exception)
        {
            return true; // can't tell: let ffmpeg try, it fails cleanly
        }
    }

    private static string? FindProgram(string name)
    {
        var dirs = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).ToList();
        dirs.AddRange(new[] { "/usr/bin", "/usr/local/bin", "/opt/homebrew/bin", @"C:\Program Files\MKVToolNix" });
        foreach (var d in dirs)
        {
            try
            {
                var p = Path.Combine(d, name);
                if (File.Exists(p))
                {
                    return p;
                }
            }
            catch (ArgumentException)
            {
            }
        }

        return null;
    }

    private BaseItem? ItemFor(long issueId)
    {
        var issue = _store.GetIssue(issueId);
        if (issue is null || issue.ItemId == Guid.Empty)
        {
            return null;
        }

        var item = _library.GetItemById(issue.ItemId);
        return item is not null && string.Equals(item.Path, issue.Path, StringComparison.Ordinal) ? item : null;
    }

    /// <summary>The audio and subtitle tracks of a title that have no language.</summary>
    /// <param name="item">The title.</param>
    /// <returns>The tracks.</returns>
    public List<UntaggedTrack> UntaggedTracks(BaseItem item)
    {
        var streams = item.GetMediaStreams();
        var list = new List<UntaggedTrack>();
        foreach (var type in new[] { MediaStreamType.Audio, MediaStreamType.Subtitle })
        {
            var ofType = streams.Where(s => s.Type == type).OrderBy(s => s.IsExternal).ThenBy(s => s.Index).ToList();
            for (var i = 0; i < ofType.Count; i++)
            {
                var s = ofType[i];
                if (!NoLanguage(s.Language) || (s.IsExternal && string.IsNullOrEmpty(s.Path)))
                {
                    continue;
                }

                list.Add(new UntaggedTrack(
                    s.Index,
                    type == MediaStreamType.Audio ? "audio" : "subtitle",
                    i + 1,
                    s.Codec ?? string.Empty,
                    s.Title,
                    type == MediaStreamType.Audio ? s.Channels : null,
                    s.IsExternal,
                    s.IsExternal ? Path.GetFileName(s.Path) : null,
                    s.IsDefault,
                    s.IsForced));
            }
        }

        return list;
    }

    /// <summary>Position of a stream among the embedded streams of its type (0-based).</summary>
    /// <param name="item">The title.</param>
    /// <param name="index">Jellyfin's stream index.</param>
    /// <param name="type">Audio or subtitle.</param>
    /// <returns>The position, or -1.</returns>
    public static int Position(BaseItem item, int index, MediaStreamType type)
    {
        return item.GetMediaStreams().Where(s => s.Type == type && !s.IsExternal).OrderBy(s => s.Index).ToList().FindIndex(s => s.Index == index);
    }

    private async Task<FixResult> EditMatroskaAsync(BaseItem item, FileInfo info, List<UntaggedTrack> tracks, IReadOnlyDictionary<int, string> languages, CancellationToken cancellationToken)
    {
        var args = new List<string> { info.FullName };
        var argsIetf = new List<string> { info.FullName };
        foreach (var t in tracks)
        {
            var type = t.Type == "audio" ? MediaStreamType.Audio : MediaStreamType.Subtitle;
            var pos = Position(item, t.Index, type);
            if (pos < 0)
            {
                return new FixResult(false, "not_found", "track " + t.Index.ToString(CultureInfo.InvariantCulture), 0);
            }

            var selector = "track:" + (t.Type == "audio" ? "a" : "s") + (pos + 1).ToString(CultureInfo.InvariantCulture);
            var code = languages[t.Index];
            args.AddRange(new[] { "--edit", selector, "--set", "language=" + code });
            argsIetf.AddRange(new[] { "--edit", selector, "--set", "language=" + code, "--set", "language-ietf=" + IetfFor(code) });
        }

        // Newer MKVToolNix also keeps a BCP 47 language; set both, and fall back for old versions.
        var result = await _tools.RunAsync(Mkvpropedit!, argsIetf, TimeSpan.FromMinutes(2), cancellationToken).ConfigureAwait(false);
        if (result.ExitCode is not 0 and not 1)
        {
            result = await _tools.RunAsync(Mkvpropedit!, args, TimeSpan.FromMinutes(2), cancellationToken).ConfigureAwait(false);
        }

        // mkvpropedit: 0 = ok, 1 = ok with warnings, 2 = error.
        if (result.ExitCode is 0 or 1)
        {
            _logger.LogInformation("Health Check: set {Count} track languages in {Path} with mkvpropedit", tracks.Count, info.FullName);
            return new FixResult(true, null, null, tracks.Count);
        }

        var message = result.Errors.FirstOrDefault() ?? result.Output.Split('\n').LastOrDefault(l => l.Length > 0);
        if (message is not null && message.Contains("ermission", StringComparison.Ordinal))
        {
            return new FixResult(false, "no_permission", message, 0);
        }

        return new FixResult(false, "tool_failed", message, 0);
    }

    private async Task<FixResult> RewriteAsync(BaseItem item, FileInfo info, List<UntaggedTrack> tracks, IReadOnlyDictionary<int, string> languages, CancellationToken cancellationToken)
    {
        if (!HasRoomFor(info))
        {
            return new FixResult(false, "no_space", null, 0);
        }

        var dir = info.DirectoryName ?? ".";
        var temp = Path.Combine(dir, "." + Path.GetFileNameWithoutExtension(info.Name) + ".healthcheck-tmp" + info.Extension);
        var args = new List<string>
        {
            "-nostdin", "-hide_banner", "-v", "error", "-y", "-ignore_unknown",
            "-i", info.FullName,
            "-map", "0", "-c", "copy", "-map_metadata", "0", "-map_chapters", "0"
        };
        foreach (var t in tracks)
        {
            var type = t.Type == "audio" ? MediaStreamType.Audio : MediaStreamType.Subtitle;
            var pos = Position(item, t.Index, type);
            if (pos < 0)
            {
                return new FixResult(false, "not_found", "track " + t.Index.ToString(CultureInfo.InvariantCulture), 0);
            }

            args.Add("-metadata:s:" + (t.Type == "audio" ? "a:" : "s:") + pos.ToString(CultureInfo.InvariantCulture));
            args.Add("language=" + languages[t.Index]);
        }

        args.Add(temp);
        try
        {
            // Writing to the temporary file in the same folder: a permission problem shows up here, before anything changes.
            using (File.Create(temp))
            {
            }

            var result = await _tools.RunAsync(_tools.FfmpegPath, args, TimeSpan.FromHours(2), cancellationToken).ConfigureAwait(false);
            var tempInfo = new FileInfo(temp);
            if (result.ExitCode != 0 || result.TimedOut || !tempInfo.Exists || tempInfo.Length < info.Length / 2)
            {
                return new FixResult(false, "tool_failed", result.Errors.FirstOrDefault() ?? "ffmpeg exit code " + result.ExitCode.ToString(CultureInfo.InvariantCulture), 0);
            }

            // The copy must have the same tracks as the original, and all of its length.
            var before = await VideoFiles.ShapeAsync(_tools, info.FullName, cancellationToken).ConfigureAwait(false);
            var after = await VideoFiles.ShapeAsync(_tools, temp, cancellationToken).ConfigureAwait(false);
            if (before is null)
            {
                return new FixResult(false, "verify_failed", null, 0);
            }

            if (VideoFiles.Refuse(after, before) is { } refused)
            {
                return new FixResult(false, refused.Code, refused.Detail, 0);
            }

            VideoFiles.Replace(temp, info, Plugin.Instance?.Configuration.FixKeepBackup ?? true);
            _logger.LogInformation("Health Check: set {Count} track languages in {Path} with ffmpeg (stream copy)", tracks.Count, info.FullName);
            return new FixResult(true, null, null, tracks.Count);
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
    }

    private MetadataRefreshOptions RefreshOptions() => new(new DirectoryService(_fileSystem))
    {
        MetadataRefreshMode = MetadataRefreshMode.FullRefresh,
        ImageRefreshMode = MetadataRefreshMode.ValidationOnly,
        ReplaceAllMetadata = false,
        ReplaceAllImages = false
    };

    private void Refresh(BaseItem item)
    {
        _providers.QueueRefresh(item.Id, RefreshOptions(), RefreshPriority.High);
    }
}
