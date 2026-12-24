using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.HealthCheck.Configuration;
using Jellyfin.Plugin.HealthCheck.Data;
using Jellyfin.Plugin.HealthCheck.Models;
using Jellyfin.Plugin.HealthCheck.Notifications;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.HealthCheck.Scanning;

/// <summary>Runs the quick and deep scans (one at a time) and records the results.</summary>
public class ScanCoordinator
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly HealthStore _store;
    private readonly LibraryWalker _walker;
    private readonly QuickChecker _quick;
    private readonly DeepChecker _deep;
    private readonly WebhookNotifier _webhook;
    private readonly FileFixer _fixer;
    private readonly LibraryAnalyzer _analyzer;
    private readonly Playing _playing;
    private readonly ILogger<ScanCoordinator> _logger;

    /// <summary>Initializes a new instance of the <see cref="ScanCoordinator"/> class.</summary>
    /// <param name="store">Database.</param>
    /// <param name="walker">Library walker.</param>
    /// <param name="quick">Quick checker.</param>
    /// <param name="deep">Deep checker.</param>
    /// <param name="webhook">Webhook notifier.</param>
    /// <param name="fixer">Automatic fixes.</param>
    /// <param name="analyzer">Whole-library checks.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="playing">Whether someone is watching.</param>
    public ScanCoordinator(HealthStore store, LibraryWalker walker, QuickChecker quick, DeepChecker deep, WebhookNotifier webhook, FileFixer fixer, LibraryAnalyzer analyzer, ILogger<ScanCoordinator> logger, Playing playing)
    {
        _playing = playing;
        _analyzer = analyzer;
        _fixer = fixer;
        _store = store;
        _walker = walker;
        _quick = quick;
        _deep = deep;
        _webhook = webhook;
        _logger = logger;
    }

    private volatile LiveStatus? _live;

    /// <summary>Gets what the running scan is doing right now, or null when none is running.</summary>
    public LiveStatus? Live => _live;

    private volatile bool _manualQuick;
    private volatile string? _running;

    /// <summary>Gets quick or deep while a scan holds the lock, otherwise null.</summary>
    public string? RunningMode => _running;

    /// <summary>Marks the next quick scan as started by hand (it always runs, whatever the frequency).</summary>
    public void MarkManualQuick() => _manualQuick = true;

    /// <summary>Whether the quick scan starting now is a scheduled run that the monthly frequency should skip.</summary>
    /// <returns>True to skip it.</returns>
    public bool SkipScheduledQuick()
    {
        var manual = _manualQuick;
        _manualQuick = false;
        var config = Config;
        if (manual || !string.Equals(config.QuickFrequency, "monthly", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // The trigger is every Sunday at the chosen hour; the monthly scan keeps only the first Sunday of the month.
        // A run at any other moment was started by hand from Scheduled tasks: let it run.
        var now = DateTime.Now;
        var atTrigger = now.DayOfWeek == DayOfWeek.Sunday && now.Hour == Math.Clamp(config.QuickHour, 0, 23) && now.Minute < 45;
        return atTrigger && now.Day > 7;
    }

    /// <summary>Forgets every check, unless a scan is running.</summary>
    /// <param name="keepIgnored">Keep the ignored problems.</param>
    /// <returns>False when a scan is running.</returns>
    public bool Reset(bool keepIgnored)
    {
        if (!_gate.Wait(0))
        {
            return false;
        }

        try
        {
            _store.Reset(keepIgnored);
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Keeps scans waiting while files are being changed; waits first for a scan in progress to end.</summary>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>Dispose it to let the scans go.</returns>
    public async Task<IDisposable> HoldAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new Hold(_gate);
    }

    /// <summary>The same without waiting.</summary>
    /// <returns>Null when a scan or a fix is in progress.</returns>
    public IDisposable? TryHold() => _gate.Wait(0) ? new Hold(_gate) : null;

    private sealed class Hold : IDisposable
    {
        private SemaphoreSlim? _held;

        public Hold(SemaphoreSlim held) => _held = held;

        public void Dispose() => Interlocked.Exchange(ref _held, null)?.Release();
    }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    /// <summary>The quick scan of every file.</summary>
    /// <param name="progress">Progress 0-100.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>A task.</returns>
    public async Task RunQuickAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        _running = "quick";
        var run = _store.StartRun("quick");
        int checkedFiles = 0, found = 0;
        var fresh = new List<Issue>();
        var status = "ok";
        try
        {
            var config = Config;
            var files = _walker.Files(config.ExcludedLibraries);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            _logger.LogInformation("Health Check: quick scan of {Count} files", files.Count);
            var live = new LiveStatus("quick", files.Count);
            _live = live;
            var missing = new List<(MediaFile File, List<Issue> Issues)>();
            for (var i = 0; i < files.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var file = files[i];
                seen.Add(file.Path);
                live.Current = QuickChecker.Title(file.Item);
                try
                {
                    var (issues, state) = await _quick.CheckAsync(file, _store.GetState(file.Path), config, cancellationToken).ConfigureAwait(false);
                    if (issues.Any(x => x.Kind == IssueKind.FileMissing))
                    {
                        // Written at the end, once it is clear whether files are gone or a whole disk is away.
                        missing.Add((file, issues));
                        checkedFiles++;
                        live.Done = i + 1;
                        continue;
                    }

                    if (state is not null)
                    {
                        _store.SaveQuickState(state);
                    }

                    found += issues.Count;
                    fresh.AddRange(_store.ReplaceIssues(file.Path, "quick", issues));
                    checkedFiles++;
                    live.Found = found;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Health Check: could not check {Path}", file.Path);
                }

                live.Done = i + 1;
                progress.Report(100.0 * (i + 1) / Math.Max(1, files.Count));
            }

            var folders = _walker.Folders();
            var (away, gone) = OfflineFolders.Split(missing.Select(m => m.File), folders.Select(f => f.Path).ToHashSet(StringComparer.Ordinal));
            foreach (var (file, issues) in missing.Where(m => gone.Contains(m.File)))
            {
                found += issues.Count;
                fresh.AddRange(_store.ReplaceIssues(file.Path, "quick", issues));
            }

            // Whole-library checks: duplicates, missing episodes, missing metadata.
            Dictionary<string, List<Issue>> library = new(StringComparer.Ordinal);
            try
            {
                live.Current = null;
                library = _analyzer.Analyze(files, config);
                seen.UnionWith(library.Keys);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Health Check: library checks failed");
            }

            // A disk away is one problem. What is known of its files stays as it was, ignored problems and notes included.
            foreach (var (folder, titles) in away)
            {
                _logger.LogWarning("Health Check: {Folder} isn't there or is empty: {Count} titles left as they were", folder, titles.Count);
                foreach (var f in titles)
                {
                    _store.ReplaceIssues(f.Path, "quick", new List<Issue>(), new HashSet<string>(StringComparer.Ordinal) { IssueKind.FileMissing });
                }

                library[folder] = new List<Issue>
                {
                    new()
                    {
                        Path = folder, ItemId = titles[0].LibraryId, Name = titles[0].Library, Library = titles[0].Library, LibraryId = titles[0].LibraryId,
                        Kind = IssueKind.FolderOffline, Severity = Severity.Error, Detail = titles.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), Mode = LibraryAnalyzer.Mode
                    }
                };
            }

            seen.UnionWith(library.Keys);
            var pruned = _store.Prune(seen, config.ExcludedLibraries);
            if (pruned > 0)
            {
                _logger.LogInformation("Health Check: forgot {Count} files no longer in the libraries", pruned);
            }

            foreach (var path in _store.PathsWithMode(LibraryAnalyzer.Mode).Where(seen.Contains).Union(library.Keys, StringComparer.Ordinal).ToList())
            {
                var list = library.TryGetValue(path, out var l) ? l : new List<Issue>();
                found += list.Count;
                fresh.AddRange(_store.ReplaceIssues(path, LibraryAnalyzer.Mode, list));
            }

            live.Found = found;
            await AutoFixAsync(config, live, cancellationToken).ConfigureAwait(false);

            // What it has just fixed by itself is no news.
            fresh = _store.StillOpen(fresh);
        }
        catch (OperationCanceledException)
        {
            status = "cancelled";
            throw;
        }
        catch (Exception ex)
        {
            status = "failed";
            _logger.LogError(ex, "Health Check: quick scan failed");
            throw;
        }
        finally
        {
            _live = null;
            _running = null;
            _store.FinishRun(run, checkedFiles, found, fresh.Count, status);
            _gate.Release();
            _logger.LogInformation("Health Check: quick scan {Status}: {Files} files, {Found} problems, {New} new", status, checkedFiles, found, fresh.Count);
            await NotifyAsync("quick", fresh, checkedFiles).ConfigureAwait(false);
        }
    }

    /// <summary>The deep scan: decodes new or changed files (or all), within the limits set.</summary>
    /// <param name="progress">Progress 0-100.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>A task.</returns>
    public async Task RunDeepAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        _running = "deep";
        var run = _store.StartRun("deep");
        int checkedFiles = 0, found = 0;
        var fresh = new List<Issue>();
        var status = "ok";
        try
        {
            var config = Config;
            var clock = Stopwatch.StartNew();
            var maxTime = config.DeepMaxHours > 0 ? TimeSpan.FromHours(config.DeepMaxHours) : TimeSpan.MaxValue;
            var timeout = TimeSpan.FromMinutes(Math.Clamp(config.DeepTimeoutMinutes, 5, 24 * 60));

            // Never checked first, then the ones checked longest ago.
            var todo = new List<(MediaFile File, FileInfo Info, DateTime Last)>();
            foreach (var f in _walker.Files(config.ExcludedLibraries))
            {
                var info = new FileInfo(f.Path);
                if (!info.Exists || info.Length == 0)
                {
                    continue; // the quick scan reports these
                }

                var state = _store.GetState(f.Path);
                var unchanged = state?.DeepAt is not null && state.DeepSize == info.Length && state.DeepMTime == info.LastWriteTimeUtc.Ticks;
                if (config.DeepOnlyNewOrChanged && unchanged)
                {
                    continue;
                }

                todo.Add((f, info, unchanged ? state!.DeepAt!.Value : DateTime.MinValue));
            }

            todo = todo.OrderBy(t => t.Last).ToList();
            if (config.DeepMaxFilesPerRun > 0 && todo.Count > config.DeepMaxFilesPerRun)
            {
                todo = todo.Take(config.DeepMaxFilesPerRun).ToList();
            }

            _logger.LogInformation("Health Check: deep scan of {Count} files", todo.Count);
            var live = new LiveStatus("deep", todo.Count) { Clock = clock };
            _live = live;
            bool Watching()
            {
                var now = config.PauseWhilePlaying && _playing.Now;
                live.Waiting = now;
                if (now && clock.IsRunning)
                {
                    clock.Stop();
                }
                else if (!now && !clock.IsRunning)
                {
                    clock.Start();
                }

                return now;
            }

            for (var i = 0; i < todo.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Someone is watching: wait for them, without using up the hours of this run.
                while (Watching())
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken).ConfigureAwait(false);
                }

                if (clock.Elapsed > maxTime)
                {
                    _logger.LogInformation("Health Check: deep scan reached its time limit; the rest goes to the next run");
                    break;
                }

                var (file, info, _) = todo[i];
                live.Current = QuickChecker.Title(file.Item);
                try
                {
                    var (issues, finished) = await _deep.CheckAsync(file, timeout, cancellationToken, Watching).ConfigureAwait(false);
                    if (issues.Count > 0 && !File.Exists(file.Path))
                    {
                        // It went away while it was being read (a disk disconnected): nothing to say about the file.
                        live.Done = i + 1;
                        continue;
                    }

                    if (finished)
                    {
                        _store.SaveDeep(file.Path, info.Length, info.LastWriteTimeUtc.Ticks, issues.Count == 0);
                    }

                    found += issues.Count;
                    fresh.AddRange(_store.ReplaceIssues(file.Path, "deep", issues));
                    checkedFiles++;
                    live.Found = found;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Health Check: could not decode {Path}", file.Path);
                }

                live.Done = i + 1;
                progress.Report(100.0 * (i + 1) / Math.Max(1, todo.Count));
            }
        }
        catch (OperationCanceledException)
        {
            status = "cancelled";
            throw;
        }
        catch (Exception ex)
        {
            status = "failed";
            _logger.LogError(ex, "Health Check: deep scan failed");
            throw;
        }
        finally
        {
            _live = null;
            _running = null;
            _store.FinishRun(run, checkedFiles, found, fresh.Count, status);
            _gate.Release();
            _logger.LogInformation("Health Check: deep scan {Status}: {Files} files, {Found} problems, {New} new", status, checkedFiles, found, fresh.Count);
            await NotifyAsync("deep", fresh, checkedFiles).ConfigureAwait(false);
        }
    }

    // The safe fixes chosen in the settings, after the quick scan. Never rewrites whole video files.
    private async Task AutoFixAsync(PluginConfiguration config, LiveStatus live, CancellationToken cancellationToken)
    {
        var kinds = new HashSet<string>((config.AutoFixKinds ?? Array.Empty<string>()).Where(FileFixer.SafeKinds.Contains), StringComparer.Ordinal);
        if (kinds.Count == 0)
        {
            return;
        }

        var todo = _store.ListIssues(null, null, null, false, 10000).Where(i => kinds.Contains(i.Kind)).ToList();
        if (todo.Count == 0)
        {
            return;
        }

        _logger.LogInformation("Health Check: trying to fix {Count} problems by themselves", todo.Count);
        int fixedCount = 0, done = 0;
        foreach (var issue in todo)
        {
            cancellationToken.ThrowIfCancellationRequested();
            live.Current = issue.Name;
            var outcome = await _fixer.FixAsync(issue.Id, false, TimeSpan.FromMinutes(10), null, cancellationToken).ConfigureAwait(false);
            if (outcome.Status == "fixed")
            {
                fixedCount++;
            }

            done++;
        }

        _logger.LogInformation("Health Check: automatic fixes done: {Fixed} of {Count} fixed", fixedCount, done);
    }

    private async Task NotifyAsync(string mode, List<Issue> fresh, int files)
    {
        try
        {
            await _webhook.SendAsync(mode, fresh, files, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Health Check: webhook failed");
        }
    }
}

/// <summary>What a running scan is doing.</summary>
public sealed class LiveStatus
{
    /// <summary>Initializes a new instance of the <see cref="LiveStatus"/> class.</summary>
    /// <param name="mode">quick or deep.</param>
    /// <param name="total">Files to check.</param>
    public LiveStatus(string mode, int total)
    {
        Mode = mode;
        Total = total;
        Started = DateTime.UtcNow;
    }

    /// <summary>Gets quick or deep.</summary>
    public string Mode { get; }

    /// <summary>Gets the number of files to check.</summary>
    public int Total { get; }

    /// <summary>Gets when the scan started.</summary>
    public DateTime Started { get; }

    /// <summary>Gets or sets the watch that stops while someone is watching.</summary>
    public Stopwatch? Clock { get; set; }

    /// <summary>Gets the seconds of work so far, without the time spent waiting: the time left is worked out from these.</summary>
    public double Worked => Clock?.Elapsed.TotalSeconds ?? (DateTime.UtcNow - Started).TotalSeconds;

    /// <summary>Gets or sets the files done so far.</summary>
    public int Done { get; set; }

    /// <summary>Gets or sets the problems found so far.</summary>
    public int Found { get; set; }

    /// <summary>Gets or sets a value indicating whether it stands still because someone is watching.</summary>
    public bool Waiting { get; set; }

    /// <summary>Gets or sets the title being checked.</summary>
    public string? Current { get; set; }
}
