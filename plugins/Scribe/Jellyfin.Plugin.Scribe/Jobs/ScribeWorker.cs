using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.Scribe.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Scribe.Jobs;

/// <summary>A title someone asked subtitles for.</summary>
public sealed class QueueEntry
{
    /// <summary>Gets or sets the item id.</summary>
    public Guid ItemId { get; set; }

    /// <summary>Gets or sets the title shown.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the chosen languages are made again even if present.</summary>
    public bool Force { get; set; }

    /// <summary>Gets or sets a value indicating whether what was heard in an earlier job is forgotten first.</summary>
    public bool Fresh { get; set; }

    /// <summary>Gets or sets the languages asked for; empty means the default ones in the settings.</summary>
    public List<string> Languages { get; set; } = new();

    /// <summary>Gets or sets who asked.</summary>
    public string By { get; set; } = string.Empty;

    /// <summary>Gets or sets how: "web" (download only), "make" (make with Scribe) or empty (as the settings say).</summary>
    public string Mode { get; set; } = string.Empty;
}

/// <summary>
/// Works through the requests, one title at a time, only when someone asks. Nothing runs on a schedule.
/// The queue is saved, so requests (and the part of a film already heard) survive a restart of Jellyfin.
/// </summary>
public sealed class ScribeWorker : BackgroundService
{
    private readonly Pipeline _pipeline;
    private readonly ScribeStore _store;
    private readonly ILibraryManager _library;
    private readonly ILogger<ScribeWorker> _logger;
    private readonly JobNews _news;
    private readonly List<QueueEntry> _queue;
    private readonly object _lock = new();
    private readonly SemaphoreSlim _signal = new(0);
    private CancellationTokenSource? _current;
    private bool _stopAsked;

    /// <summary>Initializes a new instance of the <see cref="ScribeWorker"/> class.</summary>
    /// <param name="pipeline">The pipeline.</param>
    /// <param name="store">History and saved queue.</param>
    /// <param name="library">Library.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="news">Notifications.</param>
    public ScribeWorker(Pipeline pipeline, ScribeStore store, ILibraryManager library, ILogger<ScribeWorker> logger, JobNews news)
    {
        _news = news;
        _pipeline = pipeline;
        _store = store;
        _library = library;
        _logger = logger;
        _queue = store.SavedQueue();
    }

    /// <summary>Gets the title being worked on.</summary>
    public QueueEntry? Current { get; private set; }

    /// <summary>Gets where the current job is.</summary>
    public JobProgress? Progress { get; private set; }

    // How long the current job still takes.
    private JobClock _clock = new();

    /// <summary>Gets when the current job started.</summary>
    public DateTime? StartedAt { get; private set; }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    /// <summary>How far the current job is, and how long it still takes.</summary>
    /// <returns>The share done (0 to 1), the seconds left or null, and whether they are being worked out.</returns>
    public (double Fraction, double? Left, bool Timing) Time()
    {
        if (Progress is not { } p)
        {
            return (0, null, false);
        }

        var clock = _clock;
        if (!clock.Known)
        {
            return (p.Fraction, null, false);
        }

        var (fraction, left) = clock.Now();
        return (Math.Max(0.01, fraction), left, left is null);
    }

    /// <summary>The queue, in order.</summary>
    /// <returns>A copy.</returns>
    public List<QueueEntry> Queue()
    {
        lock (_lock)
        {
            return _queue.ToList();
        }
    }

    /// <summary>Adds a request (a series or season adds its episodes, in order).</summary>
    /// <param name="item">Film, episode, season or series.</param>
    /// <param name="force">Make the languages again even if present.</param>
    /// <param name="languages">Languages asked for; empty for the default ones.</param>
    /// <param name="by">Who asked.</param>
    /// <returns>How many titles were added.</returns>
    /// <param name="mode">"web", "make" or empty, as in <see cref="QueueEntry.Mode"/>.</param>
    /// <param name="fresh">Hear the film from the start even if what was heard in an earlier job is there.</param>
    public int Enqueue(BaseItem item, bool force, IEnumerable<string>? languages, string by, string mode = "", bool fresh = false)
    {
        var items = item is Series or Season
            ? _library.GetItemList(new InternalItemsQuery { AncestorIds = Reef.Shared.WholeSeries.Ids(_library, item), IncludeItemTypes = [BaseItemKind.Episode], Recursive = true, IsVirtualItem = false })
                .OfType<Episode>().OrderBy(e => e.ParentIndexNumber).ThenBy(e => e.IndexNumber).Cast<BaseItem>().ToList()
            : new List<BaseItem> { item };
        var langs = (languages ?? Array.Empty<string>()).Where(l => Text.Languages.Find(l) is not null).Select(l => Text.Languages.Find(l)!.Code).Distinct().ToList();
        var added = 0;
        lock (_lock)
        {
            foreach (var it in items)
            {
                var running = Current is { } now && now.ItemId == it.Id ? now : null;
                var existing = _queue.FirstOrDefault(q => q.ItemId == it.Id && !ReferenceEquals(q, running));
                if (existing is not null)
                {
                    // Asked again: the new choice wins.
                    existing.Force |= force;
                    existing.Fresh |= fresh;
                    existing.Languages = langs;
                    existing.Mode = mode;
                    continue;
                }

                // Being worked on right now: only languages it isn't already making are a new request.
                if (running is not null && !force && Pipeline.Wanted(Config, langs).All(Pipeline.Wanted(Config, running.Languages).Contains))
                {
                    continue;
                }

                _queue.Add(new QueueEntry { ItemId = it.Id, Name = Pipeline.Title(it), Force = force, Fresh = fresh, Languages = langs, By = by, Mode = mode });
                added++;
            }

            Persist();
        }

        _signal.Release();
        return added;
    }

    /// <summary>Removes a title from the queue.</summary>
    /// <param name="id">Item id.</param>
    public void Remove(Guid id)
    {
        lock (_lock)
        {
            _queue.RemoveAll(q => q.ItemId == id && !ReferenceEquals(q, Current));
            Persist();
        }

        Tell();
    }

    /// <summary>Empties the queue.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            _queue.RemoveAll(q => !ReferenceEquals(q, Current));
            Persist();
        }

        Tell();
    }

    /// <summary>Stops the current job. What was heard is kept: asking again goes on from there.</summary>
    public void StopCurrent()
    {
        _stopAsked = true;
        _current?.Cancel();
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // What was still to tell when Jellyfin stopped.
        _ = Task.Delay(TimeSpan.FromMinutes(1), stoppingToken).ContinueWith(_ => Tell(), stoppingToken, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
        while (!stoppingToken.IsCancellationRequested)
        {
            QueueEntry? next;
            lock (_lock)
            {
                next = _queue.FirstOrDefault();
            }

            if (next is null)
            {
                try
                {
                    await _signal.WaitAsync(stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                continue;
            }

            var item = _library.GetItemById(next.ItemId);
            if (item is null)
            {
                Remove(next.ItemId);
                continue;
            }

            if (next.Fresh)
            {
                // Once: if Jellyfin restarts in the middle, what this job has heard by then counts.
                _pipeline.ForgetHeard(item);
                lock (_lock)
                {
                    next.Fresh = false;
                    Persist();
                }
            }

            Current = next;
            StartedAt = DateTime.UtcNow;
            _clock = new JobClock();
            Progress = new JobProgress("starting", string.Empty, 0);
            _stopAsked = false;
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            _current = cts;
            HistoryEntry? entry = null;
            var keep = false;
            try
            {
                entry = await _pipeline.RunAsync(item, Config, next.Force, next.Languages, new Engines.Straight<JobProgress>(p => Progress = p), cts.Token, next.Mode ?? string.Empty, _clock).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Jellyfin is shutting down: the request stays first in the saved queue and goes on at the next start.
                keep = true;
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
                entry = new HistoryEntry { ItemId = next.ItemId.ToString("N"), Name = next.Name, At = DateTime.UtcNow, Ok = false, Message = _stopAsked ? "stopped" : "cancelled" };
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Scribe: subtitles for {Name} failed", next.Name);
                entry = new HistoryEntry { ItemId = next.ItemId.ToString("N"), Name = next.Name, At = DateTime.UtcNow, Ok = false, Message = e.Message };
            }
            finally
            {
                _current = null;
                Current = null;
                Progress = null;
                StartedAt = null;
            }

            if (!keep)
            {
                lock (_lock)
                {
                    _queue.Remove(next);
                    Persist();
                }
            }

            if (entry is not null)
            {
                entry.By = next.By;
                JobNews.Mark(entry);
                _store.Add(entry);
                Tell();
            }
        }
    }

    // In the background: a service that is slow to answer doesn't keep the next title waiting.
    private void Tell() => _ = Task.Run(() => _news.TellAsync(Waiting));

    private List<Guid> Waiting()
    {
        var waiting = Queue().Select(q => q.ItemId).ToList();
        if (Current is { } now)
        {
            waiting.Add(now.ItemId);
        }

        return waiting;
    }

    private void Persist() => _store.SaveQueue(_queue);
}
