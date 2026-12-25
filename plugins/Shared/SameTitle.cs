using System.Collections.Generic;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;

namespace Reef.Shared;

/// <summary>
/// A film or series kept in two libraries (one in HD and one in 4K, say) is two titles for Jellyfin, each with its own
/// "watched". For who chooses what to watch it is one.
/// </summary>
internal static class SameTitle
{
    /// <summary>What the copies of a film or series have in common: its id on TMDB, IMDb or TVDB. The item's own id when it has none.</summary>
    /// <param name="item">A film or series, with its provider ids loaded.</param>
    /// <returns>The key.</returns>
    public static string Key(BaseItem item)
    {
        var kind = item is Movie ? "film" : item is Series ? "series" : null;
        if (kind is not null && item.ProviderIds is { Count: > 0 } ids)
        {
            foreach (var site in new[] { "Tmdb", "Imdb", "Tvdb" })
            {
                if (ids.TryGetValue(site, out var id) && !string.IsNullOrWhiteSpace(id))
                {
                    return kind + ":" + site + ":" + id.Trim();
                }
            }
        }

        return item.Id.ToString("N");
    }
}
