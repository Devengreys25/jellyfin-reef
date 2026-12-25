using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Plugin.WhatsNext.Configuration;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Querying;
using Microsoft.Extensions.Logging;
using Reef.Shared;

namespace Jellyfin.Plugin.WhatsNext.Newsletter;

/// <summary>A film or series left halfway.</summary>
public sealed class ContinueTitle
{
    /// <summary>Gets the film, or the series.</summary>
    public required BaseItem Item { get; init; }

    /// <summary>Gets where it stopped: "Next: S2·E5 – Title" or "Stopped at 45 min of 2h 10m".</summary>
    public required string Detail { get; init; }

    /// <summary>Gets when it was last watched (UTC).</summary>
    public DateTime LastPlayed { get; init; }
}

/// <summary>The "in numbers" summary of a period.</summary>
public sealed class WatchStats
{
    public required string Title { get; init; }

    public int Movies { get; init; }

    public int Episodes { get; init; }

    public int Series { get; init; }

    public double Hours { get; init; }

    public IReadOnlyList<string> TopGenres { get; init; } = [];

    public IReadOnlyList<(string Name, int Episodes)> TopSeries { get; init; } = [];
}

/// <summary>The extra sections of the email.</summary>
public partial class NewsletterService
{
    private static readonly int[] RoundYears = [10, 20, 25, 30, 40, 50, 60, 70, 75, 80, 90, 100];

    // ------------------------------------------------------------------ //
    // Themed section: holidays, film days and occasions made in the settings
    // ------------------------------------------------------------------ //

    /// <summary>
    /// Adds up to three titles for an occasion that comes before the next email.
    /// Unseen titles come first; seen ones are offered as a rewatch, as themed films often are.
    /// Titles recommended in the last weeks are used only when there is nothing else, and never those someone said they
    /// aren't interested in.
    /// </summary>
    private void AddThemed(User user, PluginConfiguration cfg, NewsletterContent content, Guid[] libs, HashSet<Guid> recent, IReadOnlyDictionary<Guid, Verdict> said, int seed)
    {
        var now = DateTime.Now;
        var occasion = Occasions.Upcoming(now, Schedule.NextSend(now, cfg), cfg);
        if (occasion is null)
        {
            return;
        }

        string title, intro, pill;
        if (occasion.Custom is { } custom)
        {
            title = custom.Name.Trim();
            intro = string.IsNullOrWhiteSpace(custom.Intro) ? content.Texts.CustomIntro : custom.Intro.Trim();
            pill = title;
        }
        else if (content.Texts.Occasions.TryGetValue(occasion.Id, out var text))
        {
            (title, intro, pill) = text;
        }
        else
        {
            return;
        }

        var inPicks = content.Picks.Select(p => p.Item.Id).ToHashSet();
        var sagasInPicks = cfg.OnePerSaga ? content.Picks.Select(p => SagaKey(p.Item)).OfType<string>().ToHashSet() : [];
        var rnd = new Random(seed);
        var chosen = FindOccasionTitles(user, occasion, libs)
            .Where(i => i is Movie or Series && !inPicks.Contains(i.Id))
            .Where(i => !said.TryGetValue(i.Id, out var x) || x.What != Feedback.No)
            .Where(i => SagaKey(i) is not { } k || !sagasInPicks.Contains(k))
            .DistinctBy(SameTitle.Key)
            .DistinctBy(i => cfg.OnePerSaga ? SagaKey(i) ?? i.Id.ToString("N") : i.Id.ToString("N"))
            .Select(i => (Item: i, Seen: said.ContainsKey(i.Id) || IsSeenOrStarted(user, i), Recent: recent.Contains(i.Id), Order: rnd.Next()))
            .OrderBy(x => x.Recent)
            .ThenBy(x => x.Seen)
            .ThenByDescending(x => x.Item.CommunityRating >= 6.5f)
            .ThenBy(x => x.Order)
            .Take(3)
            .ToList();
        if (chosen.Count == 0)
        {
            return;
        }

        content.ThemeTitle = title;
        content.ThemeIntro = intro;
        foreach (var (item, seen, _, _) in chosen)
        {
            var p = new Pick { Item = item };
            p.Reasons.Add(seen ? content.Texts.Rewatch : pill);
            content.Themed.Add(p);
        }

        _logger.LogInformation("What's Next: themed section \"{Title}\" with {Count} titles", title, chosen.Count);
    }

    private IReadOnlyList<BaseItem> FindOccasionTitles(User user, Occasion occasion, Guid[] libs)
    {
        if (occasion.Custom is { } custom)
        {
            var value = custom.Value.Trim();
            switch (custom.Source)
            {
                case OccasionSource.Collection:
                    // The collection was chosen on purpose: its titles count whatever library they are in.
                    return Guid.TryParse(value, out var id) && _library.GetItemById(id) is BoxSet box
                        ? box.GetLinkedChildren(user)
                        : [];
                case OccasionSource.Genre:
                    return _library.GetItemList(TitlesQuery(user, libs, q => q.Genres = [value]));
                default:
                    return _library.GetItemList(TitlesQuery(user, libs, q => q.Tags = [value]));
            }
        }

        if (occasion.Tags.Length > 0)
        {
            return _library.GetItemList(TitlesQuery(user, libs, q => q.Tags = occasion.Tags));
        }

        var ids = new Dictionary<string, string[]>();
        if (occasion.TmdbCollections.Length > 0)
        {
            ids[nameof(MetadataProvider.TmdbCollection)] = occasion.TmdbCollections;
        }

        if (occasion.TmdbMovies.Length > 0)
        {
            ids[nameof(MetadataProvider.Tmdb)] = occasion.TmdbMovies;
        }

        return _library.GetItemList(TitlesQuery(user, libs, q =>
        {
            q.IncludeItemTypes = [BaseItemKind.Movie];
            q.HasAnyProviderIds = ids;
        }));
    }

    private static InternalItemsQuery TitlesQuery(User user, Guid[] libs, Action<InternalItemsQuery> filter)
    {
        var query = new InternalItemsQuery(user)
        {
            IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Series],
            Recursive = true,
            IsVirtualItem = false,
            AncestorIds = libs,
            Limit = 300,
            DtoOptions = WithIds,
        };
        filter(query);
        return query;
    }

    // ------------------------------------------------------------------ //
    // "To finish": films started and series with a next episode
    // ------------------------------------------------------------------ //

    private void AddContinue(User user, PluginConfiguration cfg, NewsletterContent content)
    {
        var t = content.Texts;
        var idleSince = DateTime.UtcNow.AddDays(-Math.Max(0, cfg.ContinueIdleDays));
        var list = new List<ContinueTitle>();

        // Films started and not finished
        var movies = _library.GetItemList(new InternalItemsQuery(user)
        {
            IncludeItemTypes = [BaseItemKind.Movie],
            Recursive = true,
            IsResumable = true,
            OrderBy = [(ItemSortBy.DatePlayed, SortOrder.Descending)],
            Limit = 30,
            DtoOptions = new DtoOptions(false),
        });
        foreach (var movie in movies)
        {
            var ud = _userData.GetUserData(user, movie);
            if (ud?.LastPlayedDate is not { } last || last > idleSince || ud.PlaybackPositionTicks <= 0)
            {
                continue;
            }

            var at = Duration(ud.PlaybackPositionTicks);
            var detail = movie.RunTimeTicks is long total && total > 0
                ? string.Format(CultureInfo.InvariantCulture, t.StoppedAtOf, at, Duration(total))
                : string.Format(CultureInfo.InvariantCulture, t.StoppedAt, at);
            list.Add(new ContinueTitle { Item = movie, Detail = detail, LastPlayed = last });
        }

        // Series with a next episode to watch
        try
        {
            var nextUp = _tv.GetNextUp(
                new NextUpQuery
                {
                    User = user,
                    Limit = 30,
                    NextUpDateCutoff = DateTime.UtcNow.AddDays(-365),
                    EnableTotalRecordCount = false,
                },
                new DtoOptions(false));
            foreach (var ep in nextUp.Items.OfType<Episode>())
            {
                if (ep.SeriesId.Equals(Guid.Empty) || _library.GetItemById(ep.SeriesId) is not Series part || WholeSeries.Shown(_library, part) is not Series series)
                {
                    continue;
                }

                var lastEpisode = _library.GetItemList(new InternalItemsQuery(user)
                {
                    AncestorIds = WholeSeries.Ids(_library, series),
                    IncludeItemTypes = [BaseItemKind.Episode],
                    Recursive = true,
                    IsPlayed = true,
                    OrderBy = [(ItemSortBy.DatePlayed, SortOrder.Descending)],
                    Limit = 1,
                    DtoOptions = new DtoOptions(false),
                }).FirstOrDefault();
                var last = lastEpisode is null ? null : _userData.GetUserData(user, lastEpisode)?.LastPlayedDate;
                if (last is null || last > idleSince)
                {
                    continue;
                }

                var number = ep.ParentIndexNumber is { } s && ep.IndexNumber is { } e
                    ? string.Format(CultureInfo.InvariantCulture, "S{0}·E{1}", s, e)
                    : string.Empty;
                var name = string.IsNullOrWhiteSpace(number) ? ep.Name : $"{number} – {ep.Name}";
                list.Add(new ContinueTitle
                {
                    Item = series,
                    Detail = string.Format(CultureInfo.InvariantCulture, t.NextEpisode, name),
                    LastPlayed = last.Value,
                });
            }
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "What's Next: next episodes not available");
        }

        content.Continue = list
            .OrderByDescending(c => c.LastPlayed)
            .Take(Math.Max(1, cfg.ContinueCount))
            .ToList();
    }

    private static string Duration(long ticks)
    {
        var mins = (int)(ticks / TimeSpan.TicksPerMinute);
        return mins >= 60 ? $"{mins / 60}h {mins % 60:00}m" : $"{mins} min";
    }

    // ------------------------------------------------------------------ //
    // "In numbers": monthly, every email, and the year in review
    // ------------------------------------------------------------------ //

    /// <summary>
    /// Adds the summary when it is due: the year before in the first email of January (if on), otherwise
    /// the month before in the first email of a month, or the email's own period when set to every email.
    /// The first of a month or a year is told by the email before this one, not by the days of history chosen in the
    /// settings: with 30 days and an email every week, each would look like the first.
    /// </summary>
    private void AddStats(User user, PluginConfiguration cfg, NewsletterContent content, DateTime sinceUtc, DateTime emailBeforeUtc, DateTime nowUtc)
    {
        var t = content.Texts;
        var since = sinceUtc.ToLocalTime();
        var before = emailBeforeUtc.ToLocalTime();
        var now = nowUtc.ToLocalTime();

        DateTime from, to;
        string title;
        if (cfg.YearInReview && before.Year < now.Year)
        {
            from = new DateTime(now.Year - 1, 1, 1, 0, 0, 0, DateTimeKind.Local);
            to = new DateTime(now.Year, 1, 1, 0, 0, 0, DateTimeKind.Local);
            title = string.Format(CultureInfo.InvariantCulture, t.StatsYear, now.Year - 1);
        }
        else if (cfg.Stats == StatsFrequency.Monthly && (before.Year != now.Year || before.Month != now.Month))
        {
            to = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Local);
            from = to.AddMonths(-1);
            title = string.Format(CultureInfo.InvariantCulture, t.StatsMonth, t.Months[from.Month - 1]);
        }
        else if (cfg.Stats == StatsFrequency.EveryEmail)
        {
            from = since;
            to = now;
            title = t.StatsPeriod;
        }
        else
        {
            return;
        }

        var fromUtc = from.ToUniversalTime();
        var toUtc = to.ToUniversalTime();
        var items = _library.GetItemList(new InternalItemsQuery(user)
        {
            IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Episode],
            Recursive = true,
            IsVirtualItem = false,
            IsPlayed = true,
            OrderBy = [(ItemSortBy.DatePlayed, SortOrder.Descending)],
            Limit = 20000,
            DtoOptions = new DtoOptions(false),
        });
        var data = SafeUserDataBatch(items, user);

        var movies = 0;
        var episodes = 0;
        long ticks = 0;
        var genres = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var series = new Dictionary<Guid, (string Name, int Episodes)>();
        var shown = new Dictionary<Guid, BaseItem?>();
        foreach (var item in items)
        {
            var ud = data.TryGetValue(item.Id, out var d) ? d : _userData.GetUserData(user, item);
            if (ud?.LastPlayedDate is not { } last)
            {
                continue;
            }

            if (last < fromUtc)
            {
                break; // sorted by date played: the rest is older
            }

            if (last >= toUtc)
            {
                continue;
            }

            ticks += item.RunTimeTicks ?? 0;
            IEnumerable<string> itemGenres = item.Genres ?? [];
            if (item is Movie)
            {
                movies++;
            }
            else if (item is Episode ep)
            {
                episodes++;
                var s = ep.SeriesId.Equals(Guid.Empty) ? null : SeriesOf(ep, shown);
                if (s is not null)
                {
                    itemGenres = s.Genres ?? [];
                    series[s.Id] = series.TryGetValue(s.Id, out var count) ? (count.Name, count.Episodes + 1) : (s.Name, 1);
                }
            }

            foreach (var g in itemGenres)
            {
                genres[g] = genres.GetValueOrDefault(g) + 1;
            }
        }

        if (movies + episodes == 0)
        {
            return;
        }

        content.Stats = new WatchStats
        {
            Title = title,
            Movies = movies,
            Episodes = episodes,
            Series = series.Count,
            Hours = ticks / (double)TimeSpan.TicksPerHour,
            TopGenres = genres.OrderByDescending(g => g.Value).Take(3).Select(g => g.Key).ToList(),
            TopSeries = series.Values.OrderByDescending(s => s.Episodes).Take(3).ToList(),
        };
    }

    // ------------------------------------------------------------------ //
    // Anniversaries: films that turn a round number of years before the next email
    // ------------------------------------------------------------------ //

    private void AddAnniversaries(User user, PluginConfiguration cfg, NewsletterContent content, Guid[] libs, HashSet<Guid> notWanted)
    {
        var t = content.Texts;
        var today = DateTime.Now.Date;
        var nextSend = Schedule.NextSend(DateTime.Now, cfg).Date;
        var end = nextSend > today ? nextSend : today.AddDays(1);
        var shown = content.Picks.Concat(content.Themed).Select(p => p.Item.Id).ToHashSet();
        var shownSagas = cfg.OnePerSaga
            ? content.Picks.Concat(content.Themed).Select(p => SagaKey(p.Item)).OfType<string>().ToHashSet()
            : [];

        var found = new List<(BaseItem Item, int Years, DateTime Date)>();
        foreach (var years in RoundYears)
        {
            var from = today.AddYears(-years);
            var to = end.AddYears(-years);
            var films = _library.GetItemList(new InternalItemsQuery(user)
            {
                IncludeItemTypes = [BaseItemKind.Movie],
                Recursive = true,
                IsVirtualItem = false,
                AncestorIds = libs,
                MinPremiereDate = DateTime.SpecifyKind(from, DateTimeKind.Utc),
                MaxPremiereDate = DateTime.SpecifyKind(to.AddTicks(-1), DateTimeKind.Utc),
                Limit = 50,
                DtoOptions = WithIds,
            });
            foreach (var film in films)
            {
                if (film.PremiereDate is { } date && !shown.Contains(film.Id) && !notWanted.Contains(film.Id))
                {
                    found.Add((film, years, date.Date));
                }
            }
        }

        content.Anniversaries = found
            .DistinctBy(f => SameTitle.Key(f.Item))
            .Where(f => !cfg.OnePerSaga || SagaKey(f.Item) is not { } k || !shownSagas.Contains(k))
            .DistinctBy(f => cfg.OnePerSaga ? SagaKey(f.Item) ?? f.Item.Id.ToString("N") : f.Item.Id.ToString("N"))
            .OrderByDescending(f => f.Item.CommunityRating ?? 0)
            .Take(Math.Max(1, cfg.AnniversaryCount))
            .OrderBy(f => f.Date.Month * 100 + f.Date.Day)
            .Select(f =>
            {
                var p = new Pick { Item = f.Item };
                var when = $"{f.Date.Day} {t.Months[f.Date.Month - 1]} {f.Date.Year}";
                p.Reasons.Add(string.Format(CultureInfo.InvariantCulture, t.AnniversaryPill, f.Years, when));
                return p;
            })
            .ToList();
    }
}
