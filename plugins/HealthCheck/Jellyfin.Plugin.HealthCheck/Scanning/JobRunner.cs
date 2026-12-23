using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.HealthCheck.Scanning;

/// <summary>What the page's job (a single check or fixes) is doing.</summary>
public sealed class JobStatus
{
    /// <summary>Gets or sets a number that changes with every job.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets check or fix.</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Gets or sets what is being worked on.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets the current step (a code the page translates).</summary>
    public string? Step { get; set; }

    /// <summary>Gets or sets how many are done.</summary>
    public int Done { get; set; }

    /// <summary>Gets or sets how many there are.</summary>
    public int Total { get; set; }

    /// <summary>Gets or sets a value indicating whether it's still running.</summary>
    public bool Running { get; set; }

    /// <summary>Gets or sets when it started.</summary>
    public DateTime Started { get; set; }

    /// <summary>Gets or sets when it ended.</summary>
    public DateTime? Finished { get; set; }

    /// <summary>Gets or sets a value indicating whether it was stopped.</summary>
    public bool Cancelled { get; set; }

    /// <summary>Gets or sets an error code, if it failed.</summary>
    public string? Error { get; set; }

    /// <summary>Gets or sets the report of a single check.</summary>
    public FileReport? Report { get; set; }

    /// <summary>Gets or sets the outcome of each fix.</summary>
    public List<FixOutcome> Results { get; set; } = new();
}

/// <summary>Runs one job at a time in the background for the page: a single-file check or a batch of fixes.</summary>
public class JobRunner
{
    private readonly object _lock = new();
    private readonly ILibraryManager _library;
    private readonly LibraryWalker _walker;
    private readonly FileVerifier _verifier;
    private readonly FileFixer _fixer;
    private readonly ScanCoordinator _scans;
    private readonly ILogger<JobRunner> _logger;
    private CancellationTokenSource? _cts;
    private JobStatus? _current;
    private int _nextId;

    /// <summary>Initializes a new instance of the <see cref="JobRunner"/> class.</summary>
    /// <param name="library">Library manager.</param>
    /// <param name="walker">Library walker.</param>
    /// <param name="verifier">Single-file checker.</param>
    /// <param name="fixer">Fixer.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="scans">Scans (fixes wait for them to end).</param>
    public JobRunner(ILibraryManager library, LibraryWalker walker, FileVerifier verifier, FileFixer fixer, ScanCoordinator scans, ILogger<JobRunner> logger)
    {
        _scans = scans;
        _library = library;
        _walker = walker;
        _verifier = verifier;
        _fixer = fixer;
        _logger = logger;
    }

    /// <summary>Gets the current or last job.</summary>
    public JobStatus? Current
    {
        get
        {
            lock (_lock)
            {
                return _current;
            }
        }
    }

    /// <summary>A copy of the current job, safe to send to the page.</summary>
    /// <returns>The copy, or null.</returns>
    public JobStatus? Snapshot()
    {
        lock (_lock)
        {
            if (_current is null)
            {
                return null;
            }

            var c = _current;
            return new JobStatus
            {
                Id = c.Id, Kind = c.Kind, Title = c.Title, Step = c.Step, Done = c.Done, Total = c.Total, Running = c.Running,
                Started = c.Started, Finished = c.Finished, Cancelled = c.Cancelled, Error = c.Error, Report = c.Report,
                Results = c.Results.ToList()
            };
        }
    }

    /// <summary>Starts checking one title.</summary>
    /// <param name="itemId">The title.</param>
    /// <param name="deep">Also decode the whole file.</param>
    /// <param name="probeMinutes">ffprobe time limit in minutes, 0 for the settings' one.</param>
    /// <returns>not_found, busy, or null when started.</returns>
    public string? StartCheck(Guid itemId, bool deep, int probeMinutes)
    {
        var item = _library.GetItemById(itemId);
        var file = item is null || item is MediaBrowser.Controller.Entities.Folder ? null : _walker.ForItem(item);
        if (file is null)
        {
            return "not_found";
        }

        if (deep && _scans.RunningMode == "deep")
        {
            return "scan_running"; // two full decodes at once would slow both down
        }

        var probe = probeMinutes > 0 ? TimeSpan.FromMinutes(Math.Min(probeMinutes, 360)) : (TimeSpan?)null;
        return Start("check", file.Path, 1, async (job, ct) =>
        {
            job.Title = QuickChecker.Title(file.Item);
            job.Report = await _verifier.CheckAsync(file, deep, s => job.Step = s, ct, probe).ConfigureAwait(false);
            job.Done = 1;
        });
    }

    /// <summary>Starts fixing problems.</summary>
    /// <param name="ids">The problems.</param>
    /// <param name="allowRewrite">Whether whole video files may be rewritten.</param>
    /// <param name="probeMinutes">For ffprobe timeouts: the new limit in minutes (0 = up to 6 hours).</param>
    /// <returns>busy, nothing, or null when started.</returns>
    public string? StartFix(IReadOnlyList<long> ids, bool allowRewrite, int probeMinutes)
    {
        var list = ids.Distinct().Take(5000).ToList();
        if (list.Count == 0)
        {
            return "nothing";
        }

        if (_scans.RunningMode is not null)
        {
            return "scan_running"; // fixes change files the scan may be reading: wait for it to end
        }

        var probe = TimeSpan.FromMinutes(probeMinutes > 0 ? Math.Min(probeMinutes, 360) : 360);
        return Start("fix", string.Empty, list.Count, async (job, ct) =>
        {
            // A scan that comes due meanwhile waits for the last fix, instead of reading files as they change.
            using var held = await _scans.HoldAsync(ct).ConfigureAwait(false);
            foreach (var id in list)
            {
                ct.ThrowIfCancellationRequested();
                job.Step = null;
                var outcome = await _fixer.FixAsync(id, allowRewrite, probe, s => job.Step = s, ct).ConfigureAwait(false);
                job.Title = outcome.Name;
                lock (_lock)
                {
                    job.Results.Add(outcome);
                }

                job.Done++;
            }
        });
    }

    /// <summary>Gets a value indicating whether fixes are running (scans wait for them).</summary>
    public bool FixRunning
    {
        get
        {
            lock (_lock)
            {
                return _current is { Running: true, Kind: "fix" };
            }
        }
    }

    /// <summary>Stops the running job.</summary>
    public void Cancel()
    {
        lock (_lock)
        {
            _cts?.Cancel();
        }
    }

    private string? Start(string kind, string title, int total, Func<JobStatus, CancellationToken, Task> work)
    {
        JobStatus job;
        CancellationTokenSource cts;
        lock (_lock)
        {
            if (_current is { Running: true })
            {
                return "busy";
            }

            _cts?.Dispose();
            cts = new CancellationTokenSource();
            _cts = cts;
            job = new JobStatus { Id = ++_nextId, Kind = kind, Title = title, Total = total, Running = true, Started = DateTime.UtcNow };
            _current = job;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await work(job, cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                job.Cancelled = true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Health Check: {Kind} job failed", kind);
                job.Error = ex.Message;
            }
            finally
            {
                job.Step = null;
                job.Finished = DateTime.UtcNow;
                job.Running = false;
            }
        });
        return null;
    }
}
