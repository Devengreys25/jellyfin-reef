using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SeriesRadar.Radar;

/// <summary>
/// Sees episodes as they are added to or removed from the libraries, so an episode you just got stops being "missing"
/// in a minute and not at the next update. TVmaze isn't asked again, except for a series that is new.
/// </summary>
public sealed class LibraryEvents : IHostedService, IDisposable
{
    // A whole season arrives in a burst: one look when it is over.
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(45);
    private readonly ILibraryManager _library;
    private readonly RadarService _radar;
    private readonly ILogger<LibraryEvents> _logger;
    private readonly HashSet<Guid> _changed = new();
    private readonly object _lock = new();
    private readonly Timer _timer;
    private int _busy;

    /// <summary>Initializes a new instance of the <see cref="LibraryEvents"/> class.</summary>
    /// <param name="library">Library manager.</param>
    /// <param name="radar">The radar.</param>
    /// <param name="logger">Logger.</param>
    public LibraryEvents(ILibraryManager library, RadarService radar, ILogger<LibraryEvents> logger)
    {
        _library = library;
        _radar = radar;
        _logger = logger;
        _timer = new Timer(_ => _ = LookAsync(), null, Timeout.Infinite, Timeout.Infinite);
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _library.ItemAdded += OnChange;
        _library.ItemRemoved += OnChange;
        _library.ItemUpdated += OnUpdate;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _library.ItemAdded -= OnChange;
        _library.ItemRemoved -= OnChange;
        _library.ItemUpdated -= OnUpdate;
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void Dispose() => _timer.Dispose();

    // The numbers of an episode can arrive, or be corrected, after it was added.
    private void OnUpdate(object? sender, ItemChangeEventArgs e)
    {
        if (e.Item is Episode && (e.UpdateReason & (ItemUpdateType.MetadataImport | ItemUpdateType.MetadataEdit)) != 0)
        {
            OnChange(sender, e);
        }
    }

    private void OnChange(object? sender, ItemChangeEventArgs e)
    {
        var id = e.Item switch { Episode { IsVirtualItem: false } ep => ep.SeriesId == Guid.Empty ? ep.FindSeriesId() : ep.SeriesId, Series s => s.Id, _ => Guid.Empty };
        if (id == Guid.Empty)
        {
            return;
        }

        lock (_lock)
        {
            _changed.Add(id);
        }

        _timer.Change(Quiet, Timeout.InfiniteTimeSpan);
    }

    private async Task LookAsync()
    {
        // One look at a time: what changes meanwhile starts the timer again.
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            _timer.Change(Quiet, Timeout.InfiniteTimeSpan);
            return;
        }

        try
        {
            List<string> ids;
            lock (_lock)
            {
                ids = _changed.Select(g => g.ToString("N")).ToList();
                _changed.Clear();
            }

            await _radar.LibraryChangedAsync(ids).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            _logger.LogWarning("Series Radar: the changes in the library will be seen at the next update ({Message})", e.Message);
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }
}
