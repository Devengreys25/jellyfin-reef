using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;

namespace Reef.Shared;

/// <summary>
/// A series whose seasons are in several folders of a library (on two disks, say) is one series for who watches: Jellyfin
/// shows the first and puts the episodes together. Inside, though, every folder is a series of its own, and asking for the
/// episodes under one gives only those of that folder.
/// </summary>
internal static class WholeSeries
{
    /// <summary>What the parts of a series have in common; for anything else, and where Jellyfin isn't set to join them, the item's own id.</summary>
    /// <param name="item">A series or season.</param>
    /// <returns>The key.</returns>
    public static string Key(BaseItem item) => string.IsNullOrEmpty(item.PresentationUniqueKey) ? item.Id.ToString("N") : item.PresentationUniqueKey;

    /// <summary>The first of the parts, the one Jellyfin shows.</summary>
    /// <typeparam name="T">Kind of item.</typeparam>
    /// <param name="parts">The parts.</param>
    /// <returns>The first.</returns>
    public static T First<T>(IEnumerable<T> parts)
        where T : BaseItem => parts.OrderBy(p => p.Id.ToString("N"), StringComparer.Ordinal).First();

    /// <summary>All the parts of a series or season, itself included; just itself for anything else.</summary>
    /// <param name="library">Jellyfin's library.</param>
    /// <param name="item">The item.</param>
    /// <returns>The ids, to ask for what is under them.</returns>
    public static Guid[] Ids(ILibraryManager library, BaseItem item) => Parts(library, item).Select(p => p.Id).ToArray();

    /// <summary>The item Jellyfin shows for a series: itself, or the first of its parts.</summary>
    /// <param name="library">Jellyfin's library.</param>
    /// <param name="item">The item.</param>
    /// <returns>The item shown.</returns>
    public static BaseItem Shown(ILibraryManager library, BaseItem item) => First(Parts(library, item));

    private static List<BaseItem> Parts(ILibraryManager library, BaseItem item)
    {
        if (item is not (Series or Season) || string.IsNullOrEmpty(item.PresentationUniqueKey) || item.PresentationUniqueKey == item.Id.ToString("N"))
        {
            return [item];
        }

        var parts = library.GetItemList(new InternalItemsQuery
        {
            IncludeItemTypes = [item is Series ? BaseItemKind.Series : BaseItemKind.Season],
            PresentationUniqueKey = item.PresentationUniqueKey,
            Recursive = true,
        }).Where(p => p.Id != item.Id).ToList();
        parts.Add(item);
        return parts;
    }
}
