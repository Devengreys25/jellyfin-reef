using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.HealthCheck.Configuration;
using Jellyfin.Plugin.HealthCheck.Data;
using Jellyfin.Plugin.HealthCheck.Models;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.HealthCheck.Scanning;

/// <summary>A track as shown in the single-file report.</summary>
public sealed class TrackReport
{
    /// <summary>Gets or sets Jellyfin's stream index.</summary>
    public int Index { get; set; }

    /// <summary>Gets or sets video, audio, subtitle or other.</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Gets or sets the codec.</summary>
    public string? Codec { get; set; }

    /// <summary>Gets or sets the language.</summary>
    public string? Language { get; set; }

    /// <summary>Gets or sets the title.</summary>
    public string? Title { get; set; }

    /// <summary>Gets or sets the audio channels.</summary>
    public int? Channels { get; set; }

    /// <summary>Gets or sets the width.</summary>
    public int? Width { get; set; }

    /// <summary>Gets or sets the height.</summary>
    public int? Height { get; set; }

    /// <summary>Gets or sets a value indicating whether it's the default track.</summary>
    public bool IsDefault { get; set; }

    /// <summary>Gets or sets a value indicating whether it's forced.</summary>
    public bool IsForced { get; set; }

    /// <summary>Gets or sets a value indicating whether it's a separate file.</summary>
    public bool External { get; set; }

    /// <summary>Gets or sets the separate file's name.</summary>
    public string? FileName { get; set; }
}

/// <summary>The result of checking one file on its own.</summary>
public sealed class FileReport
{
    /// <summary>Gets or sets the title.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the item id.</summary>
    public Guid ItemId { get; set; }

    /// <summary>Gets or sets the path.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>Gets or sets the library.</summary>
    public string Library { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the file exists.</summary>
    public bool Exists { get; set; }

    /// <summary>Gets or sets the size in bytes.</summary>
    public long Size { get; set; }

    /// <summary>Gets or sets the last change of the file.</summary>
    public DateTime? Modified { get; set; }

    /// <summary>Gets or sets the container as ffprobe names it.</summary>
    public string? Container { get; set; }

    /// <summary>Gets or sets the overall bit rate.</summary>
    public long? BitRate { get; set; }

    /// <summary>Gets or sets the real length in seconds.</summary>
    public double? FileDuration { get; set; }

    /// <summary>Gets or sets the length in Jellyfin's metadata in seconds.</summary>
    public double? MetaDuration { get; set; }

    /// <summary>Gets or sets ffprobe's error, if it failed.</summary>
    public string? ProbeError { get; set; }

    /// <summary>Gets or sets the tracks.</summary>
    public List<TrackReport> Tracks { get; set; } = new();

    /// <summary>Gets or sets a value indicating whether the deep check ran.</summary>
    public bool DeepRan { get; set; }

    /// <summary>Gets or sets a value indicating whether the deep check finished in time.</summary>
    public bool DeepFinished { get; set; }

    /// <summary>Gets or sets the problems the file has now (ignored ones too).</summary>
    public List<Issue> Issues { get; set; } = new();
}

/// <summary>Checks one file right away (single check, and after a fix) and records the result.</summary>
public class FileVerifier
{
    private readonly QuickChecker _quick;
    private readonly DeepChecker _deep;
    private readonly HealthStore _store;
    private readonly ToolRunner _tools;
    private readonly LibraryAnalyzer _analyzer;

    /// <summary>Initializes a new instance of the <see cref="FileVerifier"/> class.</summary>
    /// <param name="quick">Quick checker.</param>
    /// <param name="deep">Deep checker.</param>
    /// <param name="store">Database.</param>
    /// <param name="tools">Tool runner.</param>
    /// <param name="analyzer">Whole-library checks (for the metadata of this title).</param>
    public FileVerifier(QuickChecker quick, DeepChecker deep, HealthStore store, ToolRunner tools, LibraryAnalyzer analyzer)
    {
        _analyzer = analyzer;
        _quick = quick;
        _deep = deep;
        _store = store;
        _tools = tools;
    }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    /// <summary>Checks a file now: quick check with a fresh ffprobe, and the deep check if asked.</summary>
    /// <param name="file">The file.</param>
    /// <param name="deep">Also decode the whole file.</param>
    /// <param name="step">Reports the current step.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <param name="probeTimeout">ffprobe time limit, or null for the one in the settings.</param>
    /// <param name="deepTimeout">Deep check time limit, or null for the one in the settings.</param>
    /// <returns>The report.</returns>
    public async Task<FileReport> CheckAsync(MediaFile file, bool deep, Action<string>? step, CancellationToken cancellationToken, TimeSpan? probeTimeout = null, TimeSpan? deepTimeout = null)
    {
        var config = Config;
        step?.Invoke("probe");
        var (issues, state) = await _quick.CheckAsync(file, _store.GetState(file.Path), config, cancellationToken, true, probeTimeout).ConfigureAwait(false);
        if (state is not null)
        {
            _store.SaveQuickState(state);
        }

        _store.ReplaceIssues(file.Path, "quick", issues);
        UpdateMetadata(file.Item);

        var report = new FileReport
        {
            Name = QuickChecker.Title(file.Item),
            ItemId = file.Item.Id,
            Path = file.Path,
            Library = file.Library,
            MetaDuration = file.Item.RunTimeTicks is long t && t > 0 ? TimeSpan.FromTicks(t).TotalSeconds : null,
            ProbeError = state?.ProbeOk == false ? state.ProbeError : null
        };

        var info = new FileInfo(file.Path);
        report.Exists = info.Exists;
        if (info.Exists)
        {
            report.Size = info.Length;
            report.Modified = info.LastWriteTimeUtc;
            if (state?.ProbeOk == true)
            {
                await DescribeAsync(report, cancellationToken).ConfigureAwait(false);
            }
        }

        foreach (var s in file.Item.GetMediaStreams() ?? new List<MediaStream>())
        {
            report.Tracks.Add(new TrackReport
            {
                Index = s.Index,
                Type = s.Type switch
                {
                    MediaStreamType.Video => "video",
                    MediaStreamType.Audio => "audio",
                    MediaStreamType.Subtitle => "subtitle",
                    _ => "other"
                },
                Codec = s.Codec,
                Language = s.Language,
                Title = s.Title,
                Channels = s.Type == MediaStreamType.Audio ? s.Channels : null,
                Width = s.Type == MediaStreamType.Video ? s.Width : null,
                Height = s.Type == MediaStreamType.Video ? s.Height : null,
                IsDefault = s.IsDefault,
                IsForced = s.IsForced,
                External = s.IsExternal,
                FileName = s.IsExternal && !string.IsNullOrEmpty(s.Path) ? System.IO.Path.GetFileName(s.Path) : null
            });
        }

        if (deep && info.Exists && info.Length > 0)
        {
            step?.Invoke("deep");
            var timeout = deepTimeout ?? TimeSpan.FromMinutes(Math.Clamp(config.DeepTimeoutMinutes, 5, 24 * 60));
            var (deepIssues, finished) = await _deep.CheckAsync(file, timeout, cancellationToken).ConfigureAwait(false);
            if (finished)
            {
                _store.SaveDeep(file.Path, info.Length, info.LastWriteTimeUtc.Ticks, deepIssues.Count == 0);
            }

            _store.ReplaceIssues(file.Path, "deep", deepIssues);
            report.DeepRan = true;
            report.DeepFinished = finished;
        }

        report.Issues = _store.IssuesForPath(file.Path);
        return report;
    }

    /// <summary>Checks the metadata of one film or series again and records it.</summary>
    /// <param name="item">The film or series.</param>
    public void UpdateMetadata(MediaBrowser.Controller.Entities.BaseItem item)
    {
        if (!Config.CheckMetadata || string.IsNullOrEmpty(item.Path))
        {
            return;
        }

        var issue = _analyzer.MetadataIssue(item);
        _store.ReplaceIssues(item.Path, LibraryAnalyzer.Mode, issue is null ? Array.Empty<Issue>() : new[] { issue }, new HashSet<string> { IssueKind.MetadataMissing });
    }

    private async Task DescribeAsync(FileReport report, CancellationToken cancellationToken)
    {
        var result = await _tools.RunAsync(
            _tools.FfprobePath,
            new[] { "-v", "error", "-show_entries", "format=format_name,duration,bit_rate", "-of", "json", report.Path },
            TimeSpan.FromMinutes(5),
            cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            return;
        }

        try
        {
            using var doc = JsonDocument.Parse(result.Output);
            if (!doc.RootElement.TryGetProperty("format", out var f))
            {
                return;
            }

            if (f.TryGetProperty("format_name", out var n))
            {
                report.Container = n.GetString();
            }

            if (f.TryGetProperty("duration", out var d) && double.TryParse(d.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var secs))
            {
                report.FileDuration = secs;
            }

            if (f.TryGetProperty("bit_rate", out var b) && long.TryParse(b.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var rate))
            {
                report.BitRate = rate;
            }
        }
        catch (JsonException)
        {
        }
    }
}
