using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Jellyfin.Data;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Plugin.PopcornMatch.Models;
using MediaBrowser.Controller.Collections;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.PopcornMatch.Services;

/// <summary>
/// Puts a session's matches into a Jellyfin collection (new or existing). Follows Jellyfin's
/// own rule: only administrators and users allowed to manage collections can do it.
/// </summary>
public class CollectionService
{
    private readonly ICollectionManager _collections;
    private readonly ILibraryManager _library;
    private readonly ILogger<CollectionService> _logger;

    /// <summary>Initializes a new instance of the <see cref="CollectionService"/> class.</summary>
    /// <param name="collections">Collection manager.</param>
    /// <param name="library">Library manager.</param>
    /// <param name="logger">Logger.</param>
    public CollectionService(ICollectionManager collections, ILibraryManager library, ILogger<CollectionService> logger)
    {
        _collections = collections;
        _library = library;
        _logger = logger;
    }

    /// <summary>Whether this user may create and change collections.</summary>
    /// <param name="user">The user.</param>
    /// <returns>True if allowed.</returns>
    public static bool CanManage(User user) =>
        user.HasPermission(PermissionKind.IsAdministrator) || user.HasPermission(PermissionKind.EnableCollectionManagement);

    /// <summary>The collections this user can see, by name.</summary>
    /// <param name="user">The user.</param>
    /// <returns>The list.</returns>
    public List<CollectionDto> List(User user)
    {
        return _library.GetItemList(new InternalItemsQuery(user)
            {
                IncludeItemTypes = new[] { BaseItemKind.BoxSet },
                Recursive = true
            })
            .OfType<BoxSet>()
            .OrderBy(b => b.Name, StringComparer.CurrentCultureIgnoreCase)
            .Take(200)
            .Select(b => new CollectionDto { Id = b.Id, Name = b.Name ?? string.Empty })
            .ToList();
    }

    /// <summary>Adds titles to an existing collection, or to a new one with the given name.</summary>
    /// <param name="user">The user (must be allowed).</param>
    /// <param name="itemIds">The titles.</param>
    /// <param name="collectionId">Existing collection, or null.</param>
    /// <param name="name">Name for a new collection.</param>
    /// <returns>The collection, or null if not allowed or not found.</returns>
    public async Task<CollectionDto?> Add(User user, IReadOnlyList<Guid> itemIds, Guid? collectionId, string? name)
    {
        if (!CanManage(user) || itemIds.Count == 0)
        {
            return null;
        }

        if (collectionId is Guid id && id != Guid.Empty)
        {
            if (_library.GetItemById(id) is not BoxSet box || !box.IsVisible(user))
            {
                return null;
            }

            var present = new HashSet<Guid>(box.GetLinkedChildren().Select(c => c.Id));
            var missing = itemIds.Where(i => !present.Contains(i)).ToList();
            if (missing.Count > 0)
            {
                await _collections.AddToCollectionAsync(box.Id, missing).ConfigureAwait(false);
            }

            _logger.LogInformation("Popcorn Match: {Count} titles added to collection {Name}", missing.Count, box.Name);
            return new CollectionDto { Id = box.Id, Name = box.Name ?? string.Empty, Added = missing.Count };
        }

        var clean = (name ?? string.Empty).Trim();
        if (clean.Length == 0)
        {
            return null;
        }

        if (clean.Length > 80)
        {
            clean = clean[..80];
        }

        var created = await _collections.CreateCollectionAsync(new CollectionCreationOptions
        {
            Name = clean,
            ItemIdList = itemIds.Select(i => i.ToString("N")).ToArray(),
            UserIds = new[] { user.Id },
            IsLocked = false
        }).ConfigureAwait(false);

        _logger.LogInformation("Popcorn Match: collection {Name} created with {Count} titles", clean, itemIds.Count);
        return new CollectionDto { Id = created.Id, Name = created.Name ?? clean, Added = itemIds.Count };
    }
}
