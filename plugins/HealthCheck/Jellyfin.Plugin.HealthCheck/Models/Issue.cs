using System;

namespace Jellyfin.Plugin.HealthCheck.Models;

/// <summary>How serious a problem is.</summary>
public static class Severity
{
    /// <summary>The file can't be played, or only partly.</summary>
    public const string Error = "error";

    /// <summary>It plays, but something is wrong (no audio, wrong length, bad subtitles).</summary>
    public const string Warning = "warning";

    /// <summary>Worth tidying up (tracks without a language).</summary>
    public const string Info = "info";

    /// <summary>Ranks a severity: error 3, warning 2, info 1.</summary>
    /// <param name="severity">The severity.</param>
    /// <returns>The rank.</returns>
    public static int Rank(string? severity) => severity switch
    {
        Error => 3,
        Warning => 2,
        Info => 1,
        _ => 0
    };
}

/// <summary>Kinds of problems.</summary>
public static class IssueKind
{
    /// <summary>The file is not where Jellyfin expects it.</summary>
    public const string FileMissing = "file_missing";

    /// <summary>The file is empty.</summary>
    public const string EmptyFile = "empty_file";

    /// <summary>ffprobe can't read it.</summary>
    public const string Unreadable = "unreadable";

    /// <summary>A video without any audio track.</summary>
    public const string NoAudio = "no_audio";

    /// <summary>Audio or subtitle tracks without a language.</summary>
    public const string NoLanguage = "no_language";

    /// <summary>Real length very different from the metadata.</summary>
    public const string DurationMismatch = "duration_mismatch";

    /// <summary>An external subtitle that can't be read.</summary>
    public const string SubtitleUnreadable = "subtitle_unreadable";

    /// <summary>An external subtitle not in UTF-8.</summary>
    public const string SubtitleEncoding = "subtitle_encoding";

    /// <summary>An external subtitle with garbled characters (wrong conversion).</summary>
    public const string SubtitleGarbled = "subtitle_garbled";

    /// <summary>An external subtitle whose content doesn't match its format.</summary>
    public const string SubtitleFormat = "subtitle_format";

    /// <summary>Decoding the whole file reported errors (corruption).</summary>
    public const string DecodeErrors = "decode_errors";

    /// <summary>The deep check didn't finish in time.</summary>
    public const string DeepTimeout = "deep_timeout";

    /// <summary>ffprobe didn't answer in time (often a very large file or a slow disk).</summary>
    public const string ProbeTimeout = "probe_timeout";

    /// <summary>The same film or episode is in the libraries more than once.</summary>
    public const string Duplicate = "duplicate";

    /// <summary>A series has episodes missing.</summary>
    public const string MissingEpisodes = "missing_episodes";

    /// <summary>A film or series lacks poster, plot, year or identification.</summary>
    public const string MetadataMissing = "metadata_missing";

    /// <summary>No audio track most devices play directly (only DTS, TrueHD, PCM...).</summary>
    public const string CompatAudio = "compat_audio";

    /// <summary>A video codec most devices can't play directly (MPEG-2, VC-1, Xvid, 10-bit H.264...).</summary>
    public const string CompatVideo = "compat_video";

    /// <summary>Only picture subtitles (PGS, VobSub): they get burned in, which means transcoding.</summary>
    public const string CompatSubtitle = "compat_subtitle";

    /// <summary>A folder of a library that isn't there or is empty, with all its titles missing: a disk not connected.</summary>
    public const string FolderOffline = "folder_offline";

    /// <summary>No subtitles in the languages wanted.</summary>
    public const string NoSubtitles = "no_subtitles";
}

/// <summary>A problem found in a file.</summary>
public class Issue
{
    /// <summary>Gets or sets the id.</summary>
    public long Id { get; set; }

    /// <summary>Gets or sets the media file path.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>Gets or sets the extra key (an external subtitle path), or empty.</summary>
    public string SubPath { get; set; } = string.Empty;

    /// <summary>Gets or sets the Jellyfin item id.</summary>
    public Guid ItemId { get; set; }

    /// <summary>Gets or sets the title.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the library name.</summary>
    public string Library { get; set; } = string.Empty;

    /// <summary>Gets or sets the library id.</summary>
    public Guid LibraryId { get; set; }

    /// <summary>Gets or sets the kind (see <see cref="IssueKind"/>).</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Gets or sets the severity (see <see cref="Models.Severity"/>).</summary>
    public string Severity { get; set; } = Models.Severity.Info;

    /// <summary>Gets or sets the details (tool messages, numbers).</summary>
    public string Detail { get; set; } = string.Empty;

    /// <summary>Gets or sets "quick" or "deep".</summary>
    public string Mode { get; set; } = "quick";

    /// <summary>Gets or sets when it was first found.</summary>
    public DateTime FirstSeen { get; set; }

    /// <summary>Gets or sets when it was last confirmed.</summary>
    public DateTime LastSeen { get; set; }

    /// <summary>Gets or sets a value indicating whether an administrator chose to ignore it.</summary>
    public bool Ignored { get; set; }

    /// <summary>Gets or sets a value indicating whether it's on the to-do list.</summary>
    public bool Todo { get; set; }

    /// <summary>Gets or sets the note written for it.</summary>
    public string Note { get; set; } = string.Empty;

    /// <summary>Gets or sets when it was put on the to-do list.</summary>
    public DateTime? TodoAt { get; set; }
}

/// <summary>What is remembered about a file between runs.</summary>
public class FileState
{
    /// <summary>Gets or sets the path.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>Gets or sets the size in bytes at the last quick check.</summary>
    public long Size { get; set; }

    /// <summary>Gets or sets the modification time (ticks, UTC) at the last quick check.</summary>
    public long MTime { get; set; }

    /// <summary>Gets or sets a value indicating whether ffprobe could read it (null = never probed).</summary>
    public bool? ProbeOk { get; set; }

    /// <summary>Gets or sets the length found by ffprobe, in seconds.</summary>
    public double? ProbeDuration { get; set; }

    /// <summary>Gets or sets the first ffprobe error line.</summary>
    public string? ProbeError { get; set; }

    /// <summary>Gets or sets the number of audio streams found by ffprobe.</summary>
    public int? ProbeAudio { get; set; }

    /// <summary>Gets or sets when the deep check last ran (null = never).</summary>
    public DateTime? DeepAt { get; set; }

    /// <summary>Gets or sets a value indicating whether the deep check found no errors.</summary>
    public bool? DeepOk { get; set; }

    /// <summary>Gets or sets the size when the deep check ran.</summary>
    public long DeepSize { get; set; }

    /// <summary>Gets or sets the modification time when the deep check ran.</summary>
    public long DeepMTime { get; set; }
}

/// <summary>One run of a scan.</summary>
public class RunInfo
{
    /// <summary>Gets or sets "quick" or "deep".</summary>
    public string Mode { get; set; } = "quick";

    /// <summary>Gets or sets when it started.</summary>
    public DateTime Started { get; set; }

    /// <summary>Gets or sets when it finished (null while running).</summary>
    public DateTime? Finished { get; set; }

    /// <summary>Gets or sets how many files were checked.</summary>
    public int Files { get; set; }

    /// <summary>Gets or sets how many problems were found in those files.</summary>
    public int Issues { get; set; }

    /// <summary>Gets or sets how many of them are new.</summary>
    public int NewIssues { get; set; }

    /// <summary>Gets or sets "ok", "cancelled" or "failed".</summary>
    public string Status { get; set; } = "running";
}
