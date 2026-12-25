using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.PopcornMatch.Models;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;
using Reef.Shared;

namespace Jellyfin.Plugin.PopcornMatch.Services;

/// <summary>
/// Builds the deck from the user's library.
/// </summary>
public class CardBuilder
{
    // With fewer titles left than this, those refused lately come back, after the others.
    private const int SmallDeck = 10;

    private readonly ILibraryManager _libraryManager;
    private readonly ILogger<CardBuilder> _logger;

    /// <summary>Initializes a new instance of the <see cref="CardBuilder"/> class.</summary>
    /// <param name="libraryManager">Library manager.</param>
    /// <param name="logger">Logger.</param>
    public CardBuilder(ILibraryManager libraryManager, ILogger<CardBuilder> logger)
    {
        _libraryManager = libraryManager;
        _logger = logger;
    }

    /// <summary>Picks random titles that fit the filters and builds their cards.</summary>
    /// <param name="user">The user whose library and watch state is used.</param>
    /// <param name="request">Filters.</param>
    /// <param name="deckSize">How many cards.</param>
    /// <param name="exclude">Items already used, to leave out.</param>
    /// <param name="others">The other people in the session: only titles they can see too, and haven't watched if that was asked.</param>
    /// <param name="refused">Titles everybody refused lately: only if there is little else.</param>
    /// <returns>The cards.</returns>
    public List<CardDto> BuildDeck(User user, CreateSessionRequest request, int deckSize, ISet<Guid>? exclude = null, IEnumerable<User>? others = null, ISet<Guid>? refused = null)
    {
        var kind = string.Equals(request.ItemType, "Series", StringComparison.OrdinalIgnoreCase)
            ? BaseItemKind.Series
            : BaseItemKind.Movie;

        var query = new InternalItemsQuery(user)
        {
            IncludeItemTypes = new[] { kind },
            Recursive = true,
            IsVirtualItem = false
        };

        if (request.UnwatchedOnly)
        {
            query.IsPlayed = false;
        }

        if (request.Genres.Count > 0)
        {
            query.Genres = request.Genres;
        }

        IEnumerable<BaseItem> items = _libraryManager.GetItemList(query);

        if (kind == BaseItemKind.Movie && request.MaxRuntimeMinutes is > 0)
        {
            var maxTicks = TimeSpan.FromMinutes(request.MaxRuntimeMinutes.Value).Ticks;
            items = items.Where(i => i.RunTimeTicks is null || i.RunTimeTicks <= maxTicks);
        }

        // The same film in two libraries (HD and 4K) is one card: used, refused or watched in one, it is in the other too.
        if (exclude is not null && exclude.Count > 0)
        {
            var used = Keys(exclude);
            items = items.Where(i => !used.Contains(SameTitle.Key(i)));
        }

        if (request.UnwatchedOnly)
        {
            var watched = WatchedKeys(user, request);
            items = items.Where(i => !watched.Contains(SameTitle.Key(i)));
        }

        foreach (var other in others ?? Array.Empty<User>())
        {
            var good = Visible(other, request, request.UnwatchedOnly);
            var watched = request.UnwatchedOnly ? WatchedKeys(other, request) : new HashSet<string>();
            items = items.Where(i => good.Contains(i.Id) && !watched.Contains(SameTitle.Key(i)));
        }

        var list = items.ToList();
        Shuffle(list);
        list = list.DistinctBy(SameTitle.Key).ToList();
        if (refused is { Count: > 0 })
        {
            var no = Keys(refused);
            var fresh = list.Where(i => !no.Contains(SameTitle.Key(i))).ToList();
            var few = Math.Min(SmallDeck, deckSize);
            if (fresh.Count < few)
            {
                fresh.AddRange(list.Where(i => no.Contains(SameTitle.Key(i))).Take(few - fresh.Count));
            }

            list = fresh;
        }

        return list.Take(Math.Clamp(deckSize, 1, 200)).Select(BuildCard).ToList();
    }

    /// <summary>Which of these titles a user can't see in Jellyfin: parental control, or a library that isn't theirs.</summary>
    /// <param name="user">The user.</param>
    /// <param name="request">The session's filters.</param>
    /// <param name="titles">The titles.</param>
    /// <returns>The ones to keep from them.</returns>
    public HashSet<Guid> HiddenFrom(User user, CreateSessionRequest request, IEnumerable<Guid> titles)
    {
        var seen = Visible(user, request, false);
        return titles.Where(id => !seen.Contains(id)).ToHashSet();
    }

    /// <summary>Which of these titles a user has already watched.</summary>
    /// <param name="user">The user.</param>
    /// <param name="request">The session's filters.</param>
    /// <param name="titles">The titles.</param>
    /// <returns>The ones they have watched.</returns>
    public HashSet<Guid> WatchedBy(User user, CreateSessionRequest request, IEnumerable<Guid> titles)
    {
        var all = Visible(user, request, false);
        var unwatched = Visible(user, request, true);
        var watched = WatchedKeys(user, request);
        return titles.Where(id => (all.Contains(id) && !unwatched.Contains(id)) || (_libraryManager.GetItemById(id) is { } item && watched.Contains(SameTitle.Key(item)))).ToHashSet();
    }

    /// <summary>The matches of past evenings, with what a user can still see of them in Jellyfin.</summary>
    /// <param name="user">The user.</param>
    /// <param name="evenings">The evenings.</param>
    /// <returns>Those with something left to show.</returns>
    public List<EveningDto> Evenings(User user, IEnumerable<EveningLog.Evening> evenings) => evenings.Select(e => new EveningDto
    {
        Id = e.Id,
        At = e.At,
        ItemType = e.ItemType,
        Names = e.Names,
        Titles = e.Matches.Select(id => _libraryManager.GetItemById<BaseItem>(id, user)).OfType<BaseItem>()
            .Select(i => new EveningTitleDto { Id = i.Id, Title = i.Name ?? string.Empty, Year = i.ProductionYear, Watched = i.IsPlayed(user, null!) }).ToList(),
    }).Where(e => e.Titles.Count > 0).ToList();

    private HashSet<string> Keys(IEnumerable<Guid> ids) => ids.Select(id => _libraryManager.GetItemById(id)).OfType<BaseItem>().Select(SameTitle.Key).ToHashSet(StringComparer.Ordinal);

    private HashSet<string> WatchedKeys(User user, CreateSessionRequest request) => _libraryManager.GetItemList(new InternalItemsQuery(user)
    {
        IncludeItemTypes = new[] { string.Equals(request.ItemType, "Series", StringComparison.OrdinalIgnoreCase) ? BaseItemKind.Series : BaseItemKind.Movie },
        Recursive = true,
        IsVirtualItem = false,
        IsPlayed = true,
        DtoOptions = new MediaBrowser.Controller.Dto.DtoOptions(false) { Fields = new[] { MediaBrowser.Model.Querying.ItemFields.ProviderIds }, EnableImages = false, EnableUserData = false }
    }).Select(SameTitle.Key).ToHashSet(StringComparer.Ordinal);

    private HashSet<Guid> Visible(User user, CreateSessionRequest request, bool unwatched)
    {
        var kind = string.Equals(request.ItemType, "Series", StringComparison.OrdinalIgnoreCase)
            ? BaseItemKind.Series
            : BaseItemKind.Movie;
        return _libraryManager.GetItemIds(new InternalItemsQuery(user)
        {
            IncludeItemTypes = new[] { kind },
            Recursive = true,
            IsVirtualItem = false,
            IsPlayed = unwatched ? false : null,
            GroupByPresentationUniqueKey = false
        }).ToHashSet();
    }

    /// <summary>Lists the genres present for a type of item.</summary>
    /// <param name="user">User.</param>
    /// <param name="itemType">"Movie" or "Series".</param>
    /// <returns>Genres sorted by how common they are.</returns>
    public List<string> GetGenres(User user, string itemType)
    {
        var kind = string.Equals(itemType, "Series", StringComparison.OrdinalIgnoreCase)
            ? BaseItemKind.Series
            : BaseItemKind.Movie;

        var items = _libraryManager.GetItemList(new InternalItemsQuery(user)
        {
            IncludeItemTypes = new[] { kind },
            Recursive = true,
            IsVirtualItem = false
        });

        return items
            .SelectMany(i => i.Genres ?? Array.Empty<string>())
            .GroupBy(g => g, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .Take(30)
            .ToList();
    }

    private CardDto BuildCard(BaseItem item)
    {
        var card = new CardDto
        {
            Id = item.Id,
            Title = item.Name ?? string.Empty,
            Year = item.ProductionYear,
            RuntimeMinutes = item.RunTimeTicks.HasValue ? (int)Math.Round(TimeSpan.FromTicks(item.RunTimeTicks.Value).TotalMinutes) : null,
            Genres = (item.Genres ?? Array.Empty<string>()).Take(3).ToList(),
            Rating = item.CommunityRating,
            CriticRating = item.CriticRating,
            OfficialRating = item.OfficialRating,
            Tagline = item.Tagline,
            Overview = item.Overview
        };

        try
        {
            var people = _libraryManager.GetPeople(item);
            card.Directors = people.Where(p => p.Type == PersonKind.Director).Select(p => p.Name).Distinct().Take(2).ToList();
            card.Cast = people.Where(p => p.Type == PersonKind.Actor).Select(p => p.Name).Distinct().Take(5).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Popcorn Match: could not read people for {Item}", item.Id);
        }

        try
        {
            var streams = item.GetMediaStreams();
            card.AudioLanguages = streams
                .Where(s => s.Type == MediaStreamType.Audio && !string.IsNullOrEmpty(s.Language))
                .Select(s => Code(s.Language)).Distinct().Take(4).ToList();
            card.SubtitleLanguages = streams
                .Where(s => s.Type == MediaStreamType.Subtitle && !string.IsNullOrEmpty(s.Language))
                .Select(s => Code(s.Language)).Distinct().Take(4).ToList();

            var video = streams.FirstOrDefault(s => s.Type == MediaStreamType.Video);
            if (video is not null)
            {
                var height = video.Height ?? 0;
                var width = video.Width ?? 0;
                var label = height >= 1600 || width >= 3200 ? "4K"
                    : height >= 1000 || width >= 1800 ? "1080p"
                    : height >= 700 || width >= 1200 ? "720p"
                    : height > 0 ? "SD" : null;
                if (label is not null && video.VideoRange == VideoRange.HDR)
                {
                    label += " HDR";
                }

                card.Quality = label;
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Popcorn Match: could not read streams for {Item}", item.Id);
        }

        return card;
    }

    // For a subtitle beside the film Jellyfin writes Greek by name: "Greek, Modern (1453-)".
    private static string Code(string language) => language.StartsWith("Greek", StringComparison.OrdinalIgnoreCase) ? "el" : language.ToLowerInvariant();

    private static void Shuffle<T>(IList<T> list)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
