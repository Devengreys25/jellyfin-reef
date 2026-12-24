using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.MediaEncoding;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.HealthCheck.Scanning;

/// <summary>Result of running ffprobe or ffmpeg.</summary>
/// <param name="ExitCode">Exit code (-1 if it didn't start).</param>
/// <param name="Output">Standard output (capped).</param>
/// <param name="Errors">Standard error lines (capped).</param>
/// <param name="ErrorLines">How many error lines there were in total.</param>
/// <param name="TimedOut">Whether it was stopped for taking too long.</param>
public sealed record ToolResult(int ExitCode, string Output, List<string> Errors, int ErrorLines, bool TimedOut);

/// <summary>
/// Runs Jellyfin's own ffprobe and ffmpeg (the ones set in the dashboard), at low priority,
/// with a time limit, passing arguments as a list so file names are never interpreted by a shell.
/// </summary>
public class ToolRunner
{
    private const int MaxOutput = 256 * 1024;
    private const int MaxErrorLines = 50;
    private readonly IMediaEncoder _encoder;
    private readonly ILogger<ToolRunner> _logger;

    /// <summary>Initializes a new instance of the <see cref="ToolRunner"/> class.</summary>
    /// <param name="encoder">Jellyfin's media encoder (knows where ffmpeg and ffprobe are).</param>
    /// <param name="logger">Logger.</param>
    public ToolRunner(IMediaEncoder encoder, ILogger<ToolRunner> logger)
    {
        _encoder = encoder;
        _logger = logger;
    }

    /// <summary>Gets the ffprobe path Jellyfin uses.</summary>
    public string FfprobePath => _encoder.ProbePath;

    /// <summary>Gets the ffmpeg path Jellyfin uses.</summary>
    public string FfmpegPath => _encoder.EncoderPath;

    /// <summary>Runs a tool.</summary>
    /// <param name="exe">The program.</param>
    /// <param name="args">Its arguments.</param>
    /// <param name="timeout">Time limit.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <param name="ignore">Error lines that don't count.</param>
    /// <param name="hold">Optional: asked every few seconds; while it says yes the tool stands still, and its time doesn't run.</param>
    /// <returns>What happened.</returns>
    public async Task<ToolResult> RunAsync(string exe, IEnumerable<string> args, TimeSpan timeout, CancellationToken cancellationToken, Func<string, bool>? ignore = null, Func<bool>? hold = null)
    {
        if (string.IsNullOrEmpty(exe))
        {
            return new ToolResult(-1, string.Empty, new List<string> { "ffmpeg/ffprobe path not set in Jellyfin" }, 1, false);
        }

        var psi = new ProcessStartInfo(exe)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = false,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var a in args)
        {
            psi.ArgumentList.Add(a);
        }

        var output = new StringBuilder();
        var errors = new List<string>();
        var errorCount = 0;
        using var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null && output.Length < MaxOutput)
            {
                lock (output)
                {
                    output.AppendLine(e.Data);
                }
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (string.IsNullOrWhiteSpace(e.Data) || ignore?.Invoke(e.Data) == true)
            {
                return;
            }

            lock (errors)
            {
                errorCount++;
                if (errors.Count < MaxErrorLines)
                {
                    errors.Add(e.Data.Trim());
                }
            }
        };

        try
        {
            if (!process.Start())
            {
                return new ToolResult(-1, string.Empty, new List<string> { "could not start " + exe }, 1, false);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Health Check: could not start {Exe}", exe);
            return new ToolResult(-1, string.Empty, new List<string> { ex.Message }, 1, false);
        }

        try
        {
            process.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (Exception)
        {
            // Not allowed on some systems: keep going at normal priority.
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        var timedOut = false;
        try
        {
            timedOut = !await EndsInTimeAsync(process, timeout, hold, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            timedOut = false;
        }

        if (timedOut || cancellationToken.IsCancellationRequested)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception)
            {
                // Already gone.
            }

            cancellationToken.ThrowIfCancellationRequested();
        }

        // Let the last output lines arrive.
        if (!timedOut)
        {
            process.WaitForExit();
        }

        lock (errors)
        {
            return new ToolResult(timedOut ? -1 : process.ExitCode, output.ToString(), new List<string>(errors), errorCount, timedOut);
        }
    }

    // Whether the tool ended before its time was up. The time stands still with the tool.
    private static async Task<bool> EndsInTimeAsync(Process process, TimeSpan timeout, Func<bool>? hold, CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();
        var held = false;
        var end = process.WaitForExitAsync(cancellationToken);
        try
        {
            while (!end.IsCompleted)
            {
                var left = timeout - clock.Elapsed;
                if (left <= TimeSpan.Zero)
                {
                    return false;
                }

                var wait = hold is null || left < TimeSpan.FromSeconds(3) ? left : TimeSpan.FromSeconds(3);
                await Task.WhenAny(end, Task.Delay(held ? TimeSpan.FromSeconds(3) : wait < TimeSpan.FromDays(20) ? wait : TimeSpan.FromDays(20), cancellationToken)).ConfigureAwait(false);
                if (hold is not null && !end.IsCompleted && hold() is var stop && stop != held && Playing.Hold(process, stop))
                {
                    held = stop;
                    if (stop)
                    {
                        clock.Stop();
                    }
                    else
                    {
                        clock.Start();
                    }
                }
            }

            await end.ConfigureAwait(false);
            return true;
        }
        finally
        {
            if (held)
            {
                Playing.Hold(process, false);
            }
        }
    }
}
