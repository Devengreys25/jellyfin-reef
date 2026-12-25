using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.SeriesRadar.Data;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using Reef.Shared;

namespace Jellyfin.Plugin.SeriesRadar.Radar;

/// <summary>Reads the series of the libraries and which episodes you have.</summary>
public class SeriesReader
{
    private readonly ILibraryManager _library;

    /// <summary>Initializes a new instance of the <see cref="SeriesReader"/> class.</summary>
    /// <param name="library">Library manager.</param>
    public SeriesReader(ILibraryManager library)
    {
        _library = library;
    }

    /// <summary>The libraries of the server (id "N" and name).</summary>
    /// <returns>The libraries.</returns>
    public List<KeyValuePair<string, string>> Libraries()
    {
        return _library.GetVirtualFolders()
            .Where(v => Guid.TryParse(v.ItemId, out _))
            .Select(v => new KeyValuePair<string, string>(Guid.Parse(v.ItemId).ToString("N"), v.Name ?? string.Empty))
            .OrderBy(v => v.Value, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>The series a user can see in Jellyfin: their libraries, their parental control.</summary>
    /// <param name="user">The user.</param>
    /// <returns>Series ids ("N").</returns>
    public HashSet<string> VisibleTo(User user)
    {
        return _library.GetItemList(new InternalItemsQuery(user) { IncludeItemTypes = new[] { BaseItemKind.Series }, Recursive = true, GroupByPresentationUniqueKey = false })
            .Select(i => i.Id.ToString("N"))
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>The series in the libraries, except excluded ones.</summary>
    /// <param name="excluded">Excluded library ids ("N").</param>
    /// <returns>The series.</returns>
    public List<SeriesRecord> Series(IReadOnlyCollection<string> excluded)
    {
        var skip = new HashSet<string>(excluded.Select(x => x.Replace("-", string.Empty, StringComparison.Ordinal).ToLowerInvariant()), StringComparer.Ordinal);
        var locations = Locations();
        var list = new List<SeriesRecord>();
        foreach (var item in _library.GetItemList(new InternalItemsQuery { IncludeItemTypes = new[] { BaseItemKind.Series }, Recursive = true }).GroupBy(WholeSeries.Key).Select(WholeSeries.First))
        {
            if (item is not Series s || string.IsNullOrEmpty(s.Path))
            {
                continue;
            }

            var (libName, libId) = ByLocation(locations, s.Path);
            if (libId == Guid.Empty)
            {
                var folder = _library.GetCollectionFolders(s).FirstOrDefault();
                (libName, libId) = folder is null ? (string.Empty, Guid.Empty) : (folder.Name ?? string.Empty, folder.Id);
            }

            if (skip.Contains(libId.ToString("N")))
            {
                continue;
            }

            list.Add(new SeriesRecord
            {
                SeriesId = s.Id.ToString("N"),
                Name = s.Name ?? string.Empty,
                Path = s.Path,
                Library = libName,
                LibraryId = libId.ToString("N"),
                Year = s.ProductionYear ?? s.PremiereDate?.Year
            });
        }

        return list;
    }

    /// <summary>The id a series goes by here: Jellyfin has one for every folder it is in, and shows the first.</summary>
    /// <param name="seriesId">The id of the series in one of its folders.</param>
    /// <returns>The id.</returns>
    public string Shown(string seriesId) => Guid.TryParse(seriesId, out var id) && _library.GetItemById(id) is Series s ? WholeSeries.Shown(_library, s).Id.ToString("N") : seriesId;

    /// <summary>The plot Jellyfin has for a series.</summary>
    /// <param name="seriesId">Series id.</param>
    /// <returns>The plot, or empty.</returns>
    public string Overview(string seriesId)
    {
        var text = Guid.TryParse(seriesId, out var id) && _library.GetItemById(id) is BaseItem item ? item.Overview ?? string.Empty : string.Empty;
        return text.Length > 500 ? text[..500].TrimEnd() + "\u2026" : text;
    }

    /// <summary>The ids Jellyfin knows for a series.</summary>
    /// <param name="seriesId">Series id.</param>
    /// <returns>TheTVDB and IMDb ids.</returns>
    public (string? Tvdb, string? Imdb) Ids(string seriesId)
    {
        var all = AllIds(seriesId);
        all.TryGetValue("Tvdb", out var tvdb);
        all.TryGetValue("Imdb", out var imdb);
        return (tvdb, imdb);
    }

    /// <summary>Every provider id Jellyfin knows for a series (Tvdb, Imdb, Tmdb…).</summary>
    /// <param name="seriesId">Series id.</param>
    /// <returns>The ids.</returns>
    public Dictionary<string, string> AllIds(string seriesId)
    {
        if (!Guid.TryParse(seriesId, out var id) || _library.GetItemById(id) is not BaseItem item)
        {
            return new Dictionary<string, string>();
        }

        return new Dictionary<string, string>(item.ProviderIds ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The episodes you have of a series, as (season, episode).</summary>
    /// <param name="seriesId">Series id.</param>
    /// <returns>The episodes.</returns>
    public HashSet<(int Season, int Episode)> Owned(string seriesId)
    {
        var have = new HashSet<(int, int)>();
        if (!Guid.TryParse(seriesId, out var id))
        {
            return have;
        }

        // In every folder the series is in: its seasons can be on several disks.
        var folders = _library.GetItemById(id) is { } series ? WholeSeries.Ids(_library, series) : [id];

        foreach (var item in _library.GetItemList(new InternalItemsQuery
        {
            IncludeItemTypes = new[] { BaseItemKind.Episode },
            IsVirtualItem = false,
            Recursive = true,
            AncestorIds = folders
        }))
        {
            if (item is Episode found && Numbered(found) is { IndexNumber: int n } e && !string.IsNullOrEmpty(e.Path))
            {
                var season = e.ParentIndexNumber ?? 1;
                for (var k = n; k <= (e.IndexNumberEnd ?? n) && k < n + 50; k++)
                {
                    have.Add((season, k));
                }
            }
        }

        return have;
    }

    /// <summary>
    /// An episode's numbers. Jellyfin doesn't give any to the episodes added to a series whose metadata is locked: they are
    /// read from the file name then, the way Jellyfin itself does, without changing its data.
    /// </summary>
    /// <param name="e">The episode.</param>
    /// <returns>The same episode, or a stand-in with the numbers.</returns>
    private Episode Numbered(Episode e)
    {
        if (e.IndexNumber is not null || e.IsVirtualItem || string.IsNullOrEmpty(e.Path))
        {
            return e;
        }

        var twin = new Episode { Id = e.Id, Path = e.Path, ParentId = e.ParentId, SeriesId = e.SeriesId, SeasonId = e.SeasonId, VideoType = e.VideoType, ParentIndexNumber = e.ParentIndexNumber };
        try
        {
            _library.FillMissingEpisodeNumbersFromPath(twin, false);
        }
        catch (Exception ex) when (ex is NullReferenceException or ArgumentException or InvalidOperationException)
        {
            return e;
        }

        return twin;
    }

    private static (string Name, Guid Id) ByLocation(List<(string Path, string Name, Guid Id)> locations, string path)
    {
        foreach (var l in locations)
        {
            if (string.Equals(path, l.Path, StringComparison.Ordinal)
                || (path.Length > l.Path.Length && path.StartsWith(l.Path, StringComparison.Ordinal) && (path[l.Path.Length] == '/' || path[l.Path.Length] == '\\')))
            {
                return (l.Name, l.Id);
            }
        }

        return (string.Empty, Guid.Empty);
    }

    private List<(string Path, string Name, Guid Id)> Locations()
    {
        var list = new List<(string Path, string Name, Guid Id)>();
        foreach (var v in _library.GetVirtualFolders())
        {
            if (!Guid.TryParse(v.ItemId, out var id))
            {
                continue;
            }

            foreach (var loc in v.Locations ?? Array.Empty<string>())
            {
                if (!string.IsNullOrWhiteSpace(loc))
                {
                    list.Add((loc.TrimEnd('/', '\\'), v.Name ?? string.Empty, id));
                }
            }
        }

        return list.OrderByDescending(l => l.Path.Length).ToList();
    }
}
