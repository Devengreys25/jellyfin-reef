using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.Echo.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Echo.Jobs;

/// <summary>A title waiting for subtitles.</summary>
public sealed class QueueEntry
{
    /// <summary>Gets or sets the item id.</summary>
    public Guid ItemId { get; set; }

    /// <summary>Gets or sets the title shown.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether someone asked for it (works at any hour).</summary>
    public bool Manual { get; set; }

    /// <summary>Gets or sets a value indicating whether every chosen language is made again.</summary>
    public bool Force { get; set; }
}

/// <summary>Works through the queue, one title at a time: requested titles at once, the others in the allowed hours.</summary>
public sealed class EchoWorker : BackgroundService
{
    private readonly Pipeline _pipeline;
    private readonly EchoStore _store;
    private readonly ILibraryManager _library;
    private readonly ILogger<EchoWorker> _logger;
    private readonly List<QueueEntry> _queue = new();
    private readonly object _lock = new();
    private readonly SemaphoreSlim _signal = new(0);
    private CancellationTokenSource? _current;
    private int _doneTonight;
    private DateTime _night = DateTime.MinValue;

    /// <summary>Initializes a new instance of the <see cref="EchoWorker"/> class.</summary>
    /// <param name="pipeline">The pipeline.</param>
    /// <param name="store">History.</param>
    /// <param name="library">Library.</param>
    /// <param name="logger">Logger.</param>
    public EchoWorker(Pipeline pipeline, EchoStore store, ILibraryManager library, ILogger<EchoWorker> logger)
    {
        _pipeline = pipeline;
        _store = store;
        _library = library;
        _logger = logger;
    }

    /// <summary>Gets the title being worked on.</summary>
    public QueueEntry? Current { get; private set; }

    /// <summary>Gets where the current job is.</summary>
    public JobProgress? Progress { get; private set; }

    /// <summary>Gets when the current job started.</summary>
    public DateTime? StartedAt { get; private set; }

    /// <summary>Gets a value indicating whether automatic titles are waiting for the allowed hours.</summary>
    public bool Waiting { get; private set; }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    /// <summary>The queue, in order.</summary>
    /// <returns>A copy.</returns>
    public List<QueueEntry> Queue()
    {
        lock (_lock)
        {
            return _queue.ToList();
        }
    }

    /// <summary>Adds a title (a series adds its episodes).</summary>
    /// <param name="item">Film, episode, season or series.</param>
    /// <param name="manual">Asked by someone.</param>
    /// <param name="force">Make every chosen language again.</param>
    /// <returns>How many titles were added.</returns>
    public int Enqueue(BaseItem item, bool manual, bool force)
    {
        var items = item is Series or Season
            ? _library.GetItemList(new InternalItemsQuery { AncestorIds = [item.Id], IncludeItemTypes = [BaseItemKind.Episode], Recursive = true, IsVirtualItem = false })
                .OfType<Episode>().OrderBy(e => e.ParentIndexNumber).ThenBy(e => e.IndexNumber).Cast<BaseItem>().ToList()
            : new List<BaseItem> { item };
        var added = 0;
        lock (_lock)
        {
            foreach (var it in items)
            {
                var existing = _queue.FirstOrDefault(q => q.ItemId == it.Id);
                if (existing is not null || Current?.ItemId == it.Id)
                {
                    if (existing is not null && manual && !existing.Manual)
                    {
                        // Asked by hand: move it ahead of the automatic ones.
                        _queue.Remove(existing);
                        existing.Manual = true;
                        existing.Force |= force;
                        _queue.Insert(_queue.Count(q => q.Manual), existing);
                    }

                    continue;
                }

                var e = new QueueEntry { ItemId = it.Id, Name = Pipeline.Title(it), Manual = manual, Force = force };
                if (manual)
                {
                    _queue.Insert(_queue.Count(q => q.Manual), e);
                }
                else
                {
                    _queue.Add(e);
                }

                added++;
            }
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
            _queue.RemoveAll(q => q.ItemId == id);
        }
    }

    /// <summary>Empties the queue of automatic titles.</summary>
    public void ClearAutomatic()
    {
        lock (_lock)
        {
            _queue.RemoveAll(q => !q.Manual);
        }
    }

    /// <summary>Stops the current job.</summary>
    public void StopCurrent() => _current?.Cancel();

    /// <summary>Finds the titles that lack subtitles and adds them (automatic).</summary>
    /// <returns>How many were added.</returns>
    public int Scan()
    {
        var c = Config;
        var excluded = new HashSet<string>((c.ExcludedLibraries ?? Array.Empty<string>()).Select(x => x.Replace("-", string.Empty, StringComparison.Ordinal).ToLowerInvariant()));
        var libs = _library.GetVirtualFolders()
            .Where(v => Guid.TryParse(v.ItemId, out var g) && !excluded.Contains(g.ToString("N")))
            .Select(v => Guid.Parse(v.ItemId))
            .ToArray();
        if (libs.Length == 0)
        {
            return 0;
        }

        var query = new InternalItemsQuery
        {
            IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Episode],
            Recursive = true,
            IsVirtualItem = false,
            AncestorIds = libs,
            OrderBy = [(ItemSortBy.DateCreated, Jellyfin.Database.Implementations.Enums.SortOrder.Descending)],
        };
        if (c.Scope == "recent")
        {
            query.MinDateCreated = DateTime.UtcNow.AddDays(-Math.Max(1, c.RecentDays));
        }

        var added = 0;
        foreach (var item in _library.GetItemList(query))
        {
            if (_store.Failures(item.Id.ToString("N")) >= 2 || Pipeline.Missing(item, c).Count == 0)
            {
                continue;
            }

            added += Enqueue(item, false, false);
        }

        _logger.LogInformation("Echo: {Count} titles without subtitles added to the queue", added);
        return added;
    }

    /// <summary>Gets a value indicating whether automatic work may run now.</summary>
    /// <param name="c">Settings.</param>
    /// <param name="now">Local time.</param>
    /// <returns>True inside the allowed hours.</returns>
    public static bool InHours(PluginConfiguration c, DateTime now)
    {
        var h = now.Hour;
        return c.FromHour == c.ToHour || (c.FromHour < c.ToHour ? h >= c.FromHour && h < c.ToHour : h >= c.FromHour || h < c.ToHour);
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var next = Next();
            if (next is null)
            {
                await _signal.WaitAsync(TimeSpan.FromMinutes(5), stoppingToken).ConfigureAwait(false);
                continue;
            }

            var item = _library.GetItemById(next.ItemId);
            if (item is null)
            {
                continue;
            }

            Current = next;
            StartedAt = DateTime.UtcNow;
            Progress = new JobProgress("starting", string.Empty, 0);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            _current = cts;
            var c = Config;
            if (!next.Manual && c.ToHour != c.FromHour)
            {
                // Automatic work stops at the end of the allowed hours.
                var now = DateTime.Now;
                var end = now.Date.AddHours(c.ToHour);
                if (end <= now)
                {
                    end = end.AddDays(1);
                }

                cts.CancelAfter(end - now);
            }

            HistoryEntry entry;
            try
            {
                entry = await _pipeline.RunAsync(item, c, next.Force, new Progress<JobProgress>(p => Progress = p), cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
            {
                entry = new HistoryEntry { ItemId = next.ItemId.ToString("N"), Name = next.Name, At = DateTime.UtcNow, Ok = false, Message = "stopped" };
                if (!next.Manual)
                {
                    lock (_lock)
                    {
                        _queue.Insert(0, next); // try again next night
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                _logger.LogError(e, "Echo: subtitles for {Name} failed", next.Name);
                entry = new HistoryEntry { ItemId = next.ItemId.ToString("N"), Name = next.Name, At = DateTime.UtcNow, Ok = false, Message = e.Message };
            }
            finally
            {
                _current = null;
                Current = null;
                Progress = null;
                StartedAt = null;
            }

            if (entry.Message != "stopped" || next.Manual)
            {
                _store.Add(entry);
            }

            if (!next.Manual)
            {
                _doneTonight++;
            }
        }
    }

    private QueueEntry? Next()
    {
        var c = Config;
        var now = DateTime.Now;
        if (now.Date != _night.Date && now.Hour == c.FromHour)
        {
            _night = now;
            _doneTonight = 0;
        }

        lock (_lock)
        {
            var manual = _queue.FirstOrDefault(q => q.Manual);
            if (manual is not null)
            {
                _queue.Remove(manual);
                Waiting = false;
                return manual;
            }

            var auto = _queue.FirstOrDefault();
            if (auto is null)
            {
                Waiting = false;
                return null;
            }

            var allowed = c.Automatic && InHours(c, now) && (c.MaxPerNight <= 0 || _doneTonight < c.MaxPerNight);
            Waiting = !allowed;
            if (!allowed)
            {
                return null;
            }

            _queue.Remove(auto);
            return auto;
        }
    }
}
