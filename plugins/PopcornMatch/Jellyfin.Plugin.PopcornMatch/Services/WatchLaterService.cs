using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Playlists;
using MediaBrowser.Model.Playlists;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.PopcornMatch.Services;

/// <summary>
/// Keeps each user's "watch later" list as a normal Jellyfin playlist,
/// so it is visible in every Jellyfin app, TV included.
/// </summary>
public class WatchLaterService
{
    private readonly IPlaylistManager _playlistManager;
    private readonly ILogger<WatchLaterService> _logger;

    /// <summary>Initializes a new instance of the <see cref="WatchLaterService"/> class.</summary>
    /// <param name="playlistManager">Playlist manager.</param>
    /// <param name="logger">Logger.</param>
    public WatchLaterService(IPlaylistManager playlistManager, ILogger<WatchLaterService> logger)
    {
        _playlistManager = playlistManager;
        _logger = logger;
    }

    /// <summary>Gets the playlist name for a language.</summary>
    /// <param name="language">"it" or "en".</param>
    /// <returns>The name.</returns>
    public static string PlaylistName(string language)
    {
        var custom = Plugin.Instance?.Configuration.WatchLaterPlaylistName;
        if (!string.IsNullOrWhiteSpace(custom))
        {
            return custom.Trim();
        }

        return language == "it" ? "Da vedere" : "Watch later";
    }

    /// <summary>Lists the item ids in the user's playlist.</summary>
    /// <param name="userId">User.</param>
    /// <param name="language">Language for the default name.</param>
    /// <returns>The ids.</returns>
    public HashSet<Guid> GetSaved(Guid userId, string language)
    {
        var result = new HashSet<Guid>();
        try
        {
            var playlist = Find(userId, language);
            if (playlist is null)
            {
                return result;
            }

            foreach (var entry in playlist.GetManageableItems())
            {
                result.Add(entry.Item2.Id);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Popcorn Match: could not read the watch later playlist");
        }

        return result;
    }

    /// <summary>Adds the item, or removes it if it is already there.</summary>
    /// <param name="userId">User.</param>
    /// <param name="itemId">Item.</param>
    /// <param name="language">Language for the default name.</param>
    /// <returns>True if the item is now saved.</returns>
    public async Task<bool> Toggle(Guid userId, Guid itemId, string language)
    {
        var playlist = Find(userId, language);
        if (playlist is null)
        {
            await _playlistManager.CreatePlaylist(new PlaylistCreationRequest
            {
                Name = PlaylistName(language),
                ItemIdList = new[] { itemId },
                MediaType = MediaType.Video,
                UserId = userId
            }).ConfigureAwait(false);
            return true;
        }

        var existing = playlist.GetManageableItems().FirstOrDefault(e => e.Item2.Id == itemId);
        if (existing is not null)
        {
            var entryId = existing.Item1.ItemId?.ToString("N") ?? itemId.ToString("N");
            await _playlistManager.RemoveItemFromPlaylistAsync(playlist.Id.ToString("N"), new[] { entryId }).ConfigureAwait(false);
            return false;
        }

        await _playlistManager.AddItemToPlaylistAsync(playlist.Id, new[] { itemId }, null, userId).ConfigureAwait(false);
        return true;
    }

    private Playlist? Find(Guid userId, string language)
    {
        var name = PlaylistName(language);
        return _playlistManager.GetPlaylists(userId)
            .FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
    }
}
