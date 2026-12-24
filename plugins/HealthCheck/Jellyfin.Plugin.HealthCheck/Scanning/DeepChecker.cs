using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.HealthCheck.Models;

namespace Jellyfin.Plugin.HealthCheck.Scanning;

/// <summary>
/// The deep check: decodes the whole file with <c>ffmpeg -v error -i file -f null -</c>.
/// The only reliable way to find damage in the middle of a file, and slow (about as long as
/// decoding the whole film).
/// </summary>
public class DeepChecker
{
    private readonly ToolRunner _tools;

    /// <summary>Initializes a new instance of the <see cref="DeepChecker"/> class.</summary>
    /// <param name="tools">ffmpeg runner.</param>
    public DeepChecker(ToolRunner tools)
    {
        _tools = tools;
    }

    /// <summary>Decodes one file.</summary>
    /// <param name="file">The file.</param>
    /// <param name="timeout">Time limit.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <param name="hold">Optional: while it says yes, the check stands still.</param>
    /// <returns>The problems (empty = clean) and whether the check finished.</returns>
    public async Task<(List<Issue> Issues, bool Finished)> CheckAsync(MediaFile file, TimeSpan timeout, CancellationToken cancellationToken, Func<bool>? hold = null)
    {
        var result = await _tools.RunAsync(
            _tools.FfmpegPath,
            new[] { "-nostdin", "-hide_banner", "-v", "error", "-i", file.Path, "-map", "0:v?", "-map", "0:a?", "-f", "null", "-" },
            timeout,
            cancellationToken,
            NotAboutTheFile,
            hold).ConfigureAwait(false);

        var issues = new List<Issue>();
        if (result.TimedOut)
        {
            issues.Add(Make(file, IssueKind.DeepTimeout, Severity.Warning, "stopped after " + timeout.TotalMinutes.ToString("0", CultureInfo.InvariantCulture) + " min"));
            return (issues, false);
        }

        if (result.ExitCode != 0 || result.ErrorLines > 0)
        {
            var sample = string.Join(" | ", result.Errors.Distinct().Take(3));
            var detail = result.ErrorLines.ToString(CultureInfo.InvariantCulture) + " error lines" + (sample.Length > 0 ? ": " + sample : string.Empty);
            if (detail.Length > 600)
            {
                detail = detail[..600] + "…";
            }

            issues.Add(Make(file, IssueKind.DecodeErrors, Severity.Error, detail));
        }

        return (issues, true);
    }

    // Decoding to nowhere, some versions of ffmpeg (6.1, the one of Ubuntu 24.04) complain about the timestamps they give
    // to that nowhere: at 23.976 and 24 frames a second, with AAC sound starting 21 thousandths early, one frame in three.
    // It says nothing of the file. Jellyfin's own ffmpeg 8 doesn't do it.
    private static bool NotAboutTheFile(string line) => line.Contains("increasing dts to muxer", StringComparison.Ordinal);

    private static Issue Make(MediaFile file, string kind, string severity, string detail) => new()
    {
        Path = file.Path,
        ItemId = file.Item.Id,
        Name = QuickChecker.Title(file.Item),
        Library = file.Library,
        LibraryId = file.LibraryId,
        Kind = kind,
        Severity = severity,
        Detail = detail,
        Mode = "deep"
    };
}
