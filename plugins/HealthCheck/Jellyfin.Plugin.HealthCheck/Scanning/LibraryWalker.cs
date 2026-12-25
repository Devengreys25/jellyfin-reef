using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;

namespace Jellyfin.Plugin.HealthCheck.Scanning;

/// <summary>A video file to check, with what Jellyfin knows about it.</summary>
/// <param name="Item">The library item.</param>
/// <param name="Path">The file path.</param>
/// <param name="Library">The library name.</param>
/// <param name="LibraryId">The library id.</param>
public sealed record MediaFile(BaseItem Item, string Path, string Library, Guid LibraryId);

/// <summary>Lists the video files of the libraries to check.</summary>
public class LibraryWalker
{
    private static readonly HashSet<string> SkipExtensions = new(StringComparer.OrdinalIgnoreCase) { ".strm", ".iso", ".img" };
    private readonly ILibraryManager _library;

    /// <summary>Initializes a new instance of the <see cref="LibraryWalker"/> class.</summary>
    /// <param name="library">Library manager.</param>
    public LibraryWalker(ILibraryManager library)
    {
        _library = library;
    }

    /// <summary>Whether a file belongs to another title: a second version of a film, or its second part. It has no
    /// poster, plot or number of its own, and it isn't a duplicate.</summary>
    /// <param name="item">The item.</param>
    /// <returns>True when it does.</returns>
    public static bool OfAnother(BaseItem item) => item.OwnerId != Guid.Empty || (item is Video { PrimaryVersionId: Guid first } && first != Guid.Empty);

    /// <summary>All video files of the libraries that aren't excluded.</summary>
    /// <param name="excluded">Excluded library ids ("N" format).</param>
    /// <returns>The files.</returns>
    public List<MediaFile> Files(IReadOnlyCollection<string> excluded)
    {
        var skip = new HashSet<string>(excluded, StringComparer.OrdinalIgnoreCase);
        var items = _library.GetItemList(new InternalItemsQuery
        {
            IncludeItemTypes = new[] { BaseItemKind.Movie, BaseItemKind.Episode, BaseItemKind.MusicVideo, BaseItemKind.Video },
            IsVirtualItem = false,
            Recursive = true,

            // The other versions of a film (1080p next to 4K) and its other parts (cd1, cd2) are files too: Jellyfin
            // shows only the first and leaves the others out of its lists unless asked.
            IncludeOwnedItems = true
        });

        var locations = Locations();
        var libraries = new Dictionary<Guid, (string Name, Guid Id)>();
        var result = new List<MediaFile>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var path = item.Path;
            if (string.IsNullOrEmpty(path) || item.IsShortcut || path.Contains("://", StringComparison.Ordinal)
                || SkipExtensions.Contains(System.IO.Path.GetExtension(path)) || !seen.Add(path))
            {
                continue;
            }

            // The library whose folder contains the file; otherwise ask Jellyfin (cached by parent folder).
            var lib = ByLocation(locations, path);
            if (lib.Id == Guid.Empty)
            {
                var parent = item.ParentId;
                if (parent == Guid.Empty || !libraries.TryGetValue(parent, out lib))
                {
                    var folder = _library.GetCollectionFolders(item).FirstOrDefault();
                    lib = folder is null ? (string.Empty, Guid.Empty) : (folder.Name ?? string.Empty, folder.Id);
                    if (parent != Guid.Empty)
                    {
                        libraries[parent] = lib;
                    }
                }
            }

            if (skip.Contains(lib.Id.ToString("N")))
            {
                continue;
            }

            result.Add(new MediaFile(item, path, lib.Name, lib.Id));
        }

        return result;
    }

    /// <summary>One title as a file to check, with its library.</summary>
    /// <param name="item">The title.</param>
    /// <returns>The file, or null if it has no local path.</returns>
    public MediaFile? ForItem(BaseItem item)
    {
        if (string.IsNullOrEmpty(item.Path) || item.Path.Contains("://", StringComparison.Ordinal))
        {
            return null;
        }

        var lib = ByLocation(Locations(), item.Path);
        if (lib.Id == Guid.Empty)
        {
            var folder = _library.GetCollectionFolders(item).FirstOrDefault();
            lib = folder is null ? (string.Empty, Guid.Empty) : (folder.Name ?? string.Empty, folder.Id);
        }

        return new MediaFile(item, item.Path, lib.Name, lib.Id);
    }

    /// <summary>The folders of the libraries.</summary>
    /// <returns>Each folder with its library.</returns>
    public List<(string Path, string Name, Guid Id)> Folders() => Locations();

    // Every folder of every library, longest first, so the most specific one wins.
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

    private static (string Name, Guid Id) ByLocation(List<(string Path, string Name, Guid Id)> locations, string path)
    {
        foreach (var l in locations)
        {
            if (path.Length > l.Path.Length && path.StartsWith(l.Path, StringComparison.Ordinal) && (path[l.Path.Length] == '/' || path[l.Path.Length] == '\\'))
            {
                return (l.Name, l.Id);
            }

            if (string.Equals(path, l.Path, StringComparison.Ordinal))
            {
                return (l.Name, l.Id);
            }
        }

        return (string.Empty, Guid.Empty);
    }

    /// <summary>Video titles whose name contains the text, for the single check.</summary>
    /// <param name="text">What to look for.</param>
    /// <param name="limit">At most this many.</param>
    /// <returns>Matching titles.</returns>
    public List<BaseItem> Search(string text, int limit)
    {
        return _library.GetItemList(new InternalItemsQuery
        {
            SearchTerm = text,
            IncludeItemTypes = new[] { BaseItemKind.Movie, BaseItemKind.Episode, BaseItemKind.MusicVideo, BaseItemKind.Video },
            IsVirtualItem = false,
            Recursive = true,
            Limit = limit
        }).Where(i => !string.IsNullOrEmpty(i.Path)).ToList();
    }

    /// <summary>The libraries of the server (id to name), to choose which to skip.</summary>
    /// <returns>The libraries.</returns>
    public List<KeyValuePair<string, string>> Libraries()
    {
        return _library.GetVirtualFolders()
            .Where(v => !string.IsNullOrEmpty(v.ItemId))
            .Select(v => new KeyValuePair<string, string>(Guid.TryParse(v.ItemId, out var g) ? g.ToString("N") : v.ItemId, v.Name ?? string.Empty))
            .OrderBy(v => v.Value, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }
}
