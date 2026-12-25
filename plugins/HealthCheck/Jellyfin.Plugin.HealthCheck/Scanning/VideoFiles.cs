using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.HealthCheck.Scanning;

/// <summary>What a video file holds: how many tracks of each kind (covers left out) and its length.</summary>
/// <param name="Video">Video tracks.</param>
/// <param name="Audio">Audio tracks.</param>
/// <param name="Subtitle">Subtitle tracks.</param>
/// <param name="Duration">Length in seconds, 0 when unknown.</param>
/// <param name="Guess">True when there is no video in there, only bytes that look like one.</param>
public sealed record FileShape(int Video, int Audio, int Subtitle, double Duration, bool Guess = false);

/// <summary>
/// What every rewrite of a video goes through before the copy takes the original's place: does it hold everything
/// the original held, and is the original kept when it should be.
/// </summary>
public static class VideoFiles
{
    /// <summary>
    /// Whether ffprobe is only guessing. Two files of random bytes in a hundred (an encrypted file, a download gone wrong)
    /// happen to look like an old raw video such as H.263. These containers are always told with certainty (100) when they are
    /// real, whatever their extension; a guess scores 25 or less and has no length.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="score">How sure ffprobe is, up to 100.</param>
    /// <param name="duration">The length it found.</param>
    /// <returns>True when there is no video in there.</returns>
    public static bool OnlyAGuess(string path, int score, double? duration)
        => score <= 25 && duration is null
            && Path.GetExtension(path).ToLowerInvariant() is ".mkv" or ".webm" or ".mp4" or ".m4v" or ".mov" or ".avi";

    /// <summary>Asks ffprobe what a file holds.</summary>
    /// <param name="tools">Tool runner.</param>
    /// <param name="path">The file.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>What it holds, or null when ffprobe can't open it.</returns>
    public static async Task<FileShape?> ShapeAsync(ToolRunner tools, string path, CancellationToken cancellationToken)
    {
        var r = await tools.RunAsync(
            tools.FfprobePath,
            new[] { "-v", "error", "-show_entries", "format=duration,probe_score:stream=codec_type:stream_disposition=attached_pic", "-of", "json", path },
            TimeSpan.FromMinutes(10),
            cancellationToken).ConfigureAwait(false);
        if (r.ExitCode != 0)
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(r.Output);
            int video = 0, audio = 0, subtitle = 0;
            if (doc.RootElement.TryGetProperty("streams", out var streams))
            {
                foreach (var s in streams.EnumerateArray())
                {
                    var cover = s.TryGetProperty("disposition", out var d) && d.TryGetProperty("attached_pic", out var pic)
                        && pic.ValueKind == JsonValueKind.Number && pic.GetInt32() == 1;
                    switch (s.TryGetProperty("codec_type", out var type) ? type.GetString() : null)
                    {
                        case "video" when !cover:
                            video++;
                            break;
                        case "audio":
                            audio++;
                            break;
                        case "subtitle":
                            subtitle++;
                            break;
                    }
                }
            }

            double? duration = null;
            var score = 100;
            if (doc.RootElement.TryGetProperty("format", out var f) && f.ValueKind == JsonValueKind.Object)
            {
                duration = f.TryGetProperty("duration", out var length) && double.TryParse(length.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var secs) ? secs : null;
                score = f.TryGetProperty("probe_score", out var p) && p.TryGetInt32(out var points) ? points : score;
            }

            return new FileShape(video, audio, subtitle, duration ?? 0, OnlyAGuess(path, score, duration));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Why a rewritten copy can't take the original's place, or null when it can.</summary>
    /// <param name="copy">What the copy holds.</param>
    /// <param name="original">What it has to hold.</param>
    /// <returns>A code the page translates, with a detail.</returns>
    public static (string Code, string? Detail)? Refuse(FileShape? copy, FileShape original)
    {
        if (copy is null || copy.Video == 0 || copy.Duration <= 0)
        {
            return ("verify_failed", null);
        }

        if (copy.Video < original.Video || copy.Audio < original.Audio || copy.Subtitle < original.Subtitle)
        {
            return ("tracks_lost", Tracks(copy) + " / " + Tracks(original));
        }

        // Rebuilding a file that stops halfway gives a copy that plays perfectly, and is half a film.
        var lost = original.Duration - copy.Duration;
        return lost > Math.Max(5, original.Duration * 0.01) ? ("cut_short", Clock(copy.Duration) + " / " + Clock(original.Duration)) : null;
    }

    /// <summary>Puts the copy in the original's place, with the original's permissions.</summary>
    /// <param name="copy">The copy, in the same folder.</param>
    /// <param name="original">The original.</param>
    /// <param name="keepBackup">Whether the original stays next to it as name.hc-backup.</param>
    public static void Replace(string copy, FileInfo original, bool keepBackup)
    {
        CopyPermissions(original.FullName, copy);
        if (!keepBackup)
        {
            File.Move(copy, original.FullName, true);
            return;
        }

        var backup = original.FullName + ".hc-backup";
        if (File.Exists(backup))
        {
            backup = original.FullName + "." + DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ".hc-backup";
        }

        File.Move(original.FullName, backup);
        try
        {
            File.Move(copy, original.FullName);
        }
        catch
        {
            File.Move(backup, original.FullName);
            throw;
        }
    }

    // A new file is born with the server's default permissions: without this, whoever shares the folder with Jellyfin
    // (Sonarr, Radarr, another user) could no longer change it.
    private static void CopyPermissions(string from, string to)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            File.SetUnixFileMode(to, File.GetUnixFileMode(from));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            // Disks without permissions (exFAT, some network shares): nothing to copy.
        }
    }

    private static string Tracks(FileShape s) =>
        string.Join("+", new[] { s.Video, s.Audio, s.Subtitle }.Select(n => n.ToString(CultureInfo.InvariantCulture)));

    private static string Clock(double seconds) => TimeSpan.FromSeconds(Math.Round(seconds)).ToString(seconds >= 3600 ? @"h\:mm\:ss" : @"m\:ss", CultureInfo.InvariantCulture);
}
