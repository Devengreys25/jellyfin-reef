using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Plugin.WhatsNext.Configuration;
using MediaBrowser.Controller.Drawing;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Playlists;
using MediaBrowser.Controller.TV;
using MediaBrowser.Model.Drawing;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Querying;
using Microsoft.Extensions.Logging;
using Reef.Shared;

namespace Jellyfin.Plugin.WhatsNext.Newsletter;

/// <summary>A title watched during the period.</summary>
public sealed class WatchedTitle
{
    public required BaseItem Item { get; init; }

    public DateTime Last { get; set; }

    public int Episodes { get; set; }
}

/// <summary>A recommended title.</summary>
public sealed class Pick
{
    public required BaseItem Item { get; init; }

    public double Score { get; set; }

    public List<string> Reasons { get; } = [];
}

/// <summary>What goes into one email.</summary>
public sealed class NewsletterContent
{
    public required Texts Texts { get; init; }

    public string Subject { get; set; } = string.Empty;

    public string Range { get; set; } = string.Empty;

    public string Heading { get; set; } = string.Empty;

    /// <summary>Gets or sets the user's name, for the {name} placeholder.</summary>
    public string UserName { get; set; } = string.Empty;

    public string? Note { get; set; }

    public List<WatchedTitle> Watched { get; set; } = [];

    public List<Pick> Picks { get; set; } = [];

    /// <summary>Gets or sets the title of the themed section (holiday, film day or custom occasion).</summary>
    public string? ThemeTitle { get; set; }

    /// <summary>Gets or sets the line under the themed section's title.</summary>
    public string? ThemeIntro { get; set; }

    /// <summary>Gets or sets the themed titles.</summary>
    public List<Pick> Themed { get; set; } = [];

    /// <summary>Gets or sets the films and series left halfway.</summary>
    public List<ContinueTitle> Continue { get; set; } = [];

    /// <summary>Gets or sets "Your series": new episodes and coming seasons, from Series Radar.</summary>
    public List<ContinueTitle> Radar { get; set; } = [];

    /// <summary>Gets or sets the address of the unsubscribe page for this recipient, or null when there is none.</summary>
    public string? UnsubscribeUrl { get; set; }

    /// <summary>Gets or sets what makes the "Not interested" and "Already seen" links of a title (null = no links).</summary>
    public Func<Guid, string, string?>? FeedbackUrl { get; set; }

    /// <summary>Gets or sets the "in numbers" summary, or null.</summary>
    public WatchStats? Stats { get; set; }

    /// <summary>Gets or sets the films that turn a round number of years before the next email.</summary>
    public List<Pick> Anniversaries { get; set; } = [];
}

/// <summary>
/// Builds, lays out and sends the email.
/// </summary>
public partial class NewsletterService
{
    private static readonly SemaphoreSlim HistoryLock = new(1, 1);

    private readonly ILibraryManager _library;
    private readonly IUserDataManager _userData;
    private readonly ISimilarItemsManager _similar;
    private readonly IImageProcessor _images;
    private readonly ITVSeriesManager _tv;
    private readonly IPlaylistManager _playlists;
    private readonly IHttpClientFactory _http;
    private readonly IUserManager _users;
    private readonly ILogger<NewsletterService> _logger;

    public NewsletterService(
        ILibraryManager library,
        IUserDataManager userData,
        ISimilarItemsManager similar,
        IImageProcessor images,
        ITVSeriesManager tv,
        IPlaylistManager playlists,
        IHttpClientFactory http,
        IUserManager users,
        ILogger<NewsletterService> logger)
    {
        _library = library;
        _userData = userData;
        _similar = similar;
        _images = images;
        _tv = tv;
        _playlists = playlists;
        _http = http;
        _users = users;
        _logger = logger;
    }

    // ------------------------------------------------------------------ //
    // Public API
    // ------------------------------------------------------------------ //

    /// <summary>Builds the HTML preview (images embedded) without sending or recording anything.</summary>
    public async Task<string> PreviewAsync(User user, PluginConfiguration cfg, CancellationToken ct)
    {
        var content = await BuildAsync(user, cfg, ct).ConfigureAwait(false);
        content.UnsubscribeUrl = UnsubscribeUrl(cfg, user.Id);
        content.FeedbackUrl = (item, what) => Feedback.Url(cfg, user.Id, item, what);
        var posters = PosterSet.For(this, cfg, preview: true);
        return await HtmlRenderer.RenderAsync(content, cfg, posters, ct).ConfigureAwait(false);
    }

    // ------------------------------------------------------------------ //
    // Building the content
    // ------------------------------------------------------------------ //

    /// <summary>Chooses what goes in the email of a user.</summary>
    /// <param name="user">The person.</param>
    /// <param name="cfg">Settings.</param>
    /// <param name="ct">Cancellation.</param>
    /// <param name="forget">Titles suggested from this time on don't count as already suggested (another try of the same send).</param>
    /// <returns>The content.</returns>
    public async Task<NewsletterContent> BuildAsync(User user, PluginConfiguration cfg, CancellationToken ct, DateTime? forget = null)
    {
        var t = Texts.For(cfg.EmailLanguage);
        var now = DateTime.UtcNow;
        var since = Schedule.HistoryStartUtc(now, cfg);
        var labels = t.PeriodLabels(now - since);
        var week = ISOWeek.GetWeekOfYear(now);
        var weekSeed = $"{now.Year}-{week}";

        var content = new NewsletterContent { Texts = t, Heading = labels.Heading, UserName = user.Username };
        var titles = GetWatched(user, since);
        _logger.LogInformation("What's Next: {User} watched {Count} titles since {Since}", user.Username, titles.Count, since.ToLocalTime());
        if (titles.Count == 0)
        {
            titles = GetWatched(user, since.AddDays(-30));
            if (titles.Count > 0)
            {
                content.Note = labels.NoWatchNote + t.NoWatchSuffix;
            }
        }
        else
        {
            content.Watched = titles;
        }

        var exclude = await LoadExcludedAsync(user.Id, cfg.AvoidRepeatWeeks, forget).ConfigureAwait(false);
        var said = Feedback.Of(user.Id);
        exclude.UnionWith(said.Keys);
        var libs = SelectedLibraries(cfg);
        exclude.UnionWith(OtherCopies(user, libs, exclude));
        List<Pick> picks;
        if (cfg.Engine == RecommendationEngine.Smart)
        {
            picks = await SmartRecommendAsync(user, Math.Max(1, cfg.Recommendations), exclude, libs, cfg.SkipKnownSagas, cfg.UsePopcornMatch, said, t, ct).ConfigureAwait(false);
        }
        else
        {
            picks = titles.Count > 0
                ? await RecommendAsync(user, titles, Math.Max(1, cfg.Recommendations), exclude, libs, cfg.SkipKnownSagas, t, ct).ConfigureAwait(false)
                : new List<Pick>();
        }
        if (cfg.OnePerSaga)
        {
            picks = OnePerSagaPicks(picks);
        }

        picks = picks.Take(Math.Max(1, cfg.Recommendations)).ToList();
        if (picks.Count < cfg.Recommendations)
        {
            var have = new HashSet<Guid>(exclude);
            have.UnionWith(picks.Select(p => p.Item.Id));
            have.UnionWith(titles.Select(x => x.Item.Id));
            var used = cfg.OnePerSaga ? picks.Select(p => SagaKey(p.Item)).OfType<string>().ToHashSet() : [];
            picks.AddRange(FallbackPicks(user, cfg.Recommendations - picks.Count, have, libs, cfg.SkipKnownSagas, used, t, StableHash(weekSeed)));
        }

        content.Picks = picks;
        if (cfg.SeasonalPicks)
        {
            AddThemed(user, cfg, content, libs, exclude, said, StableHash(weekSeed + "theme"));
        }

        if (cfg.ContinueWatching)
        {
            AddContinue(user, cfg, content);
        }

        if (cfg.RadarSection)
        {
            AddRadar(user, cfg, content, since);
        }

        if (content.Continue.Count > 0)
        {
            var started = content.Continue.Select(x => x.Item.Id).ToHashSet();
            content.Picks = content.Picks.Where(p => !started.Contains(p.Item.Id)).ToList();
            content.Themed = content.Themed.Where(p => !started.Contains(p.Item.Id)).ToList();
        }

        AddStats(user, cfg, content, since, Schedule.LastEmailUtc(now, cfg), now);

        if (cfg.Anniversaries)
        {
            AddAnniversaries(user, cfg, content, libs, said.Where(kv => kv.Value.What == Feedback.No).Select(kv => kv.Key).ToHashSet());
        }

        content.Range = t.DateRange(since.ToLocalTime(), now.ToLocalTime());
        content.Subject = string.IsNullOrWhiteSpace(cfg.CustomSubject)
            ? labels.Subject + " · " + content.Range
            : EmailLayout.Fill(cfg.CustomSubject, content);
        if (!string.IsNullOrWhiteSpace(cfg.CustomHeading))
        {
            content.Heading = EmailLayout.Fill(cfg.CustomHeading, content);
        }
        return content;
    }

    private List<WatchedTitle> GetWatched(User user, DateTime since)
    {
        var query = new InternalItemsQuery(user)
        {
            IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Episode],
            Recursive = true,
            IsVirtualItem = false,
            OrderBy = [(ItemSortBy.DatePlayed, SortOrder.Descending)],
            Limit = 400,
            DtoOptions = new DtoOptions(false),
        };

        var items = _library.GetItemList(query);
        var data = SafeUserDataBatch(items, user);

        var movies = new List<WatchedTitle>();
        var series = new Dictionary<Guid, WatchedTitle>();
        var shown = new Dictionary<Guid, BaseItem?>();
        foreach (var item in items)
        {
            var ud = data.TryGetValue(item.Id, out var d) ? d : _userData.GetUserData(user, item);
            if (ud?.LastPlayedDate is not { } last || last < since)
            {
                continue;
            }

            if (item is Movie)
            {
                movies.Add(new WatchedTitle { Item = item, Last = last });
            }
            else if (item is Episode ep && !ep.SeriesId.Equals(Guid.Empty))
            {
                if (SeriesOf(ep, shown) is not { } seriesItem)
                {
                    continue;
                }

                if (!series.TryGetValue(seriesItem.Id, out var s))
                {
                    s = new WatchedTitle { Item = seriesItem, Last = last };
                    series[seriesItem.Id] = s;
                }

                s.Episodes++;
                if (last > s.Last)
                {
                    s.Last = last;
                }
            }
        }

        return movies.Concat(series.Values).OrderByDescending(x => x.Last).ToList();
    }

    // Without asking, Jellyfin leaves out the ids of TMDB and the others, and with them which saga a film belongs to.
    private static DtoOptions WithIds => new(false) { Fields = [ItemFields.ProviderIds] };

    /// <summary>
    /// A film or series that is in two libraries (HD and 4K) is two titles for Jellyfin. Suggested lately, refused or
    /// watched in one, it isn't suggested from the other either; and never twice in the same email.
    /// </summary>
    private HashSet<Guid> OtherCopies(User user, Guid[] libs, IReadOnlySet<Guid> known)
    {
        var others = new HashSet<Guid>();
        foreach (var copies in _library.GetItemList(new InternalItemsQuery(user)
        {
            IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Series],
            Recursive = true,
            IsVirtualItem = false,
            DtoOptions = WithIds,
        }).GroupBy(SameTitle.Key).Where(g => g.Skip(1).Any()))
        {
            var keep = copies.Any(c => known.Contains(c.Id) || IsSeenOrStarted(user, c)) ? null
                : libs.Length == 0 ? copies.First()
                : copies.FirstOrDefault(c => _library.GetCollectionFolders(c).Any(f => libs.Contains(f.Id)));
            others.UnionWith(copies.Where(c => c.Id != keep?.Id).Select(c => c.Id));
        }

        return others;
    }

    /// <summary>The series of an episode, as Jellyfin shows it: one, whatever folder or disk the season is in.</summary>
    private BaseItem? SeriesOf(Episode ep, Dictionary<Guid, BaseItem?> found)
    {
        if (!found.TryGetValue(ep.SeriesId, out var series))
        {
            series = _library.GetItemById(ep.SeriesId) is { } s ? WholeSeries.Shown(_library, s) : null;
            found[ep.SeriesId] = series;
        }

        return series;
    }

    private Dictionary<Guid, UserItemData> SafeUserDataBatch(IReadOnlyList<BaseItem> items, User user)
    {
        try
        {
            return _userData.GetUserDataBatch(items, user);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            _logger.LogDebug(e, "GetUserDataBatch failed, falling back to single lookups");
            return new Dictionary<Guid, UserItemData>();
        }
    }

    /// <summary>The libraries chosen in the settings that still exist. Empty = all.</summary>
    private Guid[] SelectedLibraries(PluginConfiguration cfg)
    {
        var ids = (cfg.LibraryIds ?? [])
            .Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty)
            .Where(g => !g.Equals(Guid.Empty) && _library.GetItemById(g) is not null)
            .Distinct()
            .ToArray();
        if (cfg.LibraryIds is { Length: > 0 } && ids.Length == 0)
        {
            _logger.LogWarning("What's Next: the chosen libraries no longer exist, using all libraries");
        }

        return ids;
    }

    private async Task<List<Pick>> RecommendAsync(
        User user,
        List<WatchedTitle> seeds,
        int n,
        HashSet<Guid> exclude,
        Guid[] libs,
        bool skipSagas,
        Texts t,
        CancellationToken ct)
    {
        var seedIds = seeds.Select(s => s.Item.Id).ToHashSet();
        var cands = new Dictionary<Guid, Pick>();
        var playedCache = new Dictionary<Guid, bool>();
        var sagaCache = new SagaCache();
        var libSet = libs.ToHashSet();
        var inLibsCache = new Dictionary<Guid, bool>();

        // True if the title is in one of the chosen libraries (or none was chosen).
        bool InLibraries(BaseItem it)
        {
            if (libSet.Count == 0)
            {
                return true;
            }

            if (!inLibsCache.TryGetValue(it.Id, out var ok))
            {
                ok = _library.GetCollectionFolders(it).Any(f => libSet.Contains(f.Id));
                inLibsCache[it.Id] = ok;
            }

            return ok;
        }

        void Add(BaseItem it, double pts, string reason)
        {
            if (seedIds.Contains(it.Id) || exclude.Contains(it.Id) || it is not (Movie or Series) || !InLibraries(it))
            {
                return;
            }

            if (!playedCache.TryGetValue(it.Id, out var played))
            {
                played = IsSeenOrStarted(user, it);
                playedCache[it.Id] = played;
            }

            if (played || (skipSagas && InKnownSaga(user, it, sagaCache)))
            {
                return;
            }

            if (!cands.TryGetValue(it.Id, out var c))
            {
                c = new Pick { Item = it };
                cands[it.Id] = c;
            }

            c.Score += pts;
            if (!c.Reasons.Contains(reason))
            {
                c.Reasons.Add(reason);
            }
        }

        foreach (var s in seeds.Take(8))
        {
            ct.ThrowIfCancellationRequested();
            var it = s.Item;
            try
            {
                var similar = await _similar.GetSimilarItemsAsync(
                    it, [], user, WithIds, 12, _library.GetLibraryOptions(it), ct).ConfigureAwait(false);
                for (var rank = 0; rank < similar.Count; rank++)
                {
                    Add(similar[rank], Math.Max(1.2, 3.0 - (rank * 0.15)), string.Format(CultureInfo.InvariantCulture, t.ReasonSimilar, it.Name));
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                _logger.LogWarning("What's Next: similar titles for {Name} not available: {Message}", it.Name, e.Message);
            }

            var people = _library.GetPeople(it);
            var credits = people.Where(p => p.Type == PersonKind.Director).Take(2).Select(p => (p, 2.5, true))
                .Concat(people.Where(p => p.Type == PersonKind.Actor).Take(4).Select(p => (p, 1.2, false)));
            foreach (var (person, pts, isDirector) in credits)
            {
                if (string.IsNullOrWhiteSpace(person.Name))
                {
                    continue;
                }

                var others = _library.GetItemList(new InternalItemsQuery(user)
                {
                    IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Series],
                    Recursive = true,
                    Person = person.Name,
                    PersonTypes = [isDirector ? nameof(PersonKind.Director) : nameof(PersonKind.Actor)],
                    AncestorIds = libs,
                    Limit = 30,
                    DtoOptions = WithIds,
                });
                var reason = string.Format(CultureInfo.InvariantCulture, isDirector ? t.ReasonDirector : t.ReasonActor, it.Name, person.Name);
                foreach (var o in others)
                {
                    Add(o, pts, reason);
                }
            }
        }

        return cands.Values
            .OrderByDescending(c => c.Score)
            .ThenByDescending(c => c.Item.CommunityRating ?? 0)
            .Take(n * 4)
            .ToList();
    }

    /// <summary>
    /// True if the user has already watched the title. For a series one watched episode is enough:
    /// Jellyfin only counts a series as watched when every episode is, so a half-watched series would be recommended.
    /// </summary>
    private bool IsSeenOrStarted(User user, BaseItem item)
    {
        if (item is Series)
        {
            var folders = WholeSeries.Ids(_library, item);
            int Episodes(bool resumable) => _library.GetCount(new InternalItemsQuery(user)
            {
                AncestorIds = folders,
                IncludeItemTypes = [BaseItemKind.Episode],
                Recursive = true,
                IsPlayed = resumable ? null : true,
                IsResumable = resumable ? true : null,
                Limit = 1,
                DtoOptions = new DtoOptions(false),
            });
            return Episodes(false) > 0 || Episodes(true) > 0;
        }

        // A film left halfway is not a discovery either: it belongs in "Pick up where you left off"
        return item.IsPlayed(user, null!) || (_userData.GetUserData(user, item)?.PlaybackPositionTicks ?? 0) > 0;
    }

    /// <summary>
    /// The saga a title belongs to, to keep one film per saga in an email: its TMDB collection, or for films without
    /// one the name its title shares with the rest of the saga. Null when it is not known to be part of a saga.
    /// </summary>
    internal static string? SagaKey(BaseItem item)
    {
        if (item is not Movie)
        {
            return null;
        }

        if (item.TryGetProviderId(MetadataProvider.TmdbCollection, out var saga) && !string.IsNullOrWhiteSpace(saga))
        {
            return "tmdb:" + saga;
        }

        return TitleStem(item.Name) is { } stem ? "title:" + stem : null;
    }

    /// <summary>
    /// Keeps one title per saga, in the place of the best-ranked one. The film kept is the first of the saga among
    /// the candidates (e.g. "Paddington" rather than "Paddington 2"), where someone new to the saga should start.
    /// </summary>
    internal static List<Pick> OnePerSagaPicks(IEnumerable<Pick> ranked)
    {
        var list = ranked.ToList();
        var bySaga = list
            .Where(p => SagaKey(p.Item) is not null)
            .GroupBy(p => SagaKey(p.Item)!)
            .ToDictionary(g => g.Key, g => g.OrderBy(p => p.Item.ProductionYear ?? int.MaxValue).ThenBy(p => p.Item.PremiereDate ?? DateTime.MaxValue).First());
        var seen = new HashSet<string>();
        var result = new List<Pick>();
        foreach (var p in list)
        {
            if (SagaKey(p.Item) is not { } key)
            {
                result.Add(p);
            }
            else if (seen.Add(key))
            {
                result.Add(bySaga[key]);
            }
        }

        return result;
    }

    /// <summary>What the saga check has already looked up during one email.</summary>
    private sealed class SagaCache
    {
        public Dictionary<string, bool> Tmdb { get; } = new();

        public HashSet<string>? PlayedStems { get; set; }
    }

    /// <summary>
    /// True if the film belongs to a saga of which the user has already watched another film: a sequel or
    /// prequel of something seen is no discovery. The saga is the TMDB collection in the metadata (e.g. all the
    /// "Harry Potter" films); when that is missing, as often for anime, films whose titles share the same name
    /// before the part number ("… Parte 1", "…: Parte 3") count as one saga.
    /// Collections made by hand in Jellyfin are not used, as they are often themes ("Christmas") rather than sagas.
    /// </summary>
    private bool InKnownSaga(User user, BaseItem item, SagaCache cache)
    {
        if (item is not Movie)
        {
            return false;
        }

        if (item.TryGetProviderId(MetadataProvider.TmdbCollection, out var saga) && !string.IsNullOrWhiteSpace(saga))
        {
            if (!cache.Tmdb.TryGetValue(saga, out var known))
            {
                // Seen or started: a film left halfway counts too
                int Count(bool resumable) => _library.GetCount(new InternalItemsQuery(user)
                {
                    IncludeItemTypes = [BaseItemKind.Movie],
                    Recursive = true,
                    IsPlayed = resumable ? null : true,
                    IsResumable = resumable ? true : null,
                    HasAnyProviderId = new Dictionary<string, string> { [nameof(MetadataProvider.TmdbCollection)] = saga },
                    Limit = 1,
                    DtoOptions = new DtoOptions(false),
                });
                known = Count(false) > 0 || Count(true) > 0;
                cache.Tmdb[saga] = known;
            }

            if (known)
            {
                return true;
            }
        }

        if (TitleStem(item.Name) is not { } stem)
        {
            return false;
        }

        cache.PlayedStems ??= _library.GetItemList(new InternalItemsQuery(user)
            {
                IncludeItemTypes = [BaseItemKind.Movie],
                Recursive = true,
                IsPlayed = true,
                Limit = 10000,
                DtoOptions = new DtoOptions(false),
            })
            .Concat(_library.GetItemList(new InternalItemsQuery(user)
            {
                IncludeItemTypes = [BaseItemKind.Movie],
                Recursive = true,
                IsResumable = true,
                Limit = 2000,
                DtoOptions = new DtoOptions(false),
            }))
            .Select(m => TitleStem(m.Name))
            .OfType<string>()
            .ToHashSet();
        return cache.PlayedStems.Contains(stem);
    }

    private static readonly string[] TitleCuts = [":", " - ", " – ", " — ", "("];
    private static readonly HashSet<string> PartWords = ["parte", "part", "capitolo", "chapter", "episodio", "episode", "vol", "volume", "atto", "act"];
    private static readonly HashSet<string> RomanNumbers = ["i", "ii", "iii", "iv", "v", "vi", "vii", "viii", "ix", "x"];

    /// <summary>
    /// The name a film shares with the rest of its saga: the title before a subtitle or part number, e.g.
    /// "Puella Magi Madoka Magica Parte 1: L'inizio" → "puella magi madoka magica"; "Cars 2" → "cars".
    /// Null when too short to be safe ("Up", "It").
    /// </summary>
    internal static string? TitleStem(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var s = name.ToLowerInvariant();
        foreach (var cut in TitleCuts)
        {
            var i = s.IndexOf(cut, StringComparison.Ordinal);
            if (i > 0)
            {
                s = s[..i];
            }
        }

        var words = new List<string>();
        foreach (var w in new string(s.Select(ch => char.IsLetterOrDigit(ch) || ch == '\'' ? ch : ' ').ToArray())
                     .Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (PartWords.Contains(w))
            {
                break;
            }

            words.Add(w);
        }

        while (words.Count > 0 && (words[^1].All(char.IsDigit) || RomanNumbers.Contains(words[^1])))
        {
            words.RemoveAt(words.Count - 1);
        }

        var stem = string.Join(' ', words);
        return stem.Length >= 4 ? stem : null;
    }

    private IEnumerable<Pick> FallbackPicks(User user, int n, HashSet<Guid> exclude, Guid[] libs, bool skipSagas, HashSet<string> usedSagas, Texts t, int seed)
    {
        if (n <= 0)
        {
            return [];
        }

        var pool = _library.GetItemList(new InternalItemsQuery(user)
        {
            IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Series],
            Recursive = true,
            IsPlayed = false,
            AncestorIds = libs,
            OrderBy = [(ItemSortBy.CommunityRating, SortOrder.Descending)],
            Limit = 40,
            DtoOptions = WithIds,
        }).Where(i => !exclude.Contains(i.Id) && !IsSeenOrStarted(user, i)).ToList();
        if (skipSagas)
        {
            var sagaCache = new SagaCache();
            pool = pool.Where(i => !InKnownSaga(user, i, sagaCache)).ToList();
        }

        // At most one film per saga, and none from a saga already in the email
        pool = pool
            .Where(i => SagaKey(i) is not { } k || !usedSagas.Contains(k))
            .GroupBy(i => SagaKey(i) ?? i.Id.ToString("N"))
            .Select(g => g.OrderBy(i => i.ProductionYear ?? int.MaxValue).First())
            .ToList();

        var rnd = new Random(seed);
        return pool.OrderBy(_ => rnd.Next()).Take(n).Select(i =>
        {
            var p = new Pick { Item = i };
            p.Reasons.Add(t.ReasonTopRated);
            return p;
        }).ToList();
    }

    // ------------------------------------------------------------------ //
    // Posters
    // ------------------------------------------------------------------ //

    internal async Task<(byte[] Data, string Mime)?> GetPosterAsync(BaseItem item, int width, ImageType type = ImageType.Primary)
    {
        var info = item.GetImageInfo(type, 0);
        if (info is null || !info.IsLocalFile)
        {
            return null;
        }

        try
        {
            var (path, mime, _) = await _images.ProcessImage(new ImageProcessingOptions
            {
                Item = item,
                ItemId = item.Id,
                Image = info,
                ImageIndex = 0,
                MaxWidth = width,
                Quality = 85,
                SupportedOutputFormats = [ImageFormat.Jpg],
            }).ConfigureAwait(false);
            return (await File.ReadAllBytesAsync(path).ConfigureAwait(false), mime ?? "image/jpeg");
        }
        catch (Exception e)
        {
            _logger.LogDebug(e, "Resizing the poster failed for {Name}", item.Name);
        }

        try
        {
            var fi = new FileInfo(info.Path);
            if (fi.Exists && fi.Length < 1_500_000)
            {
                var ext = fi.Extension.TrimStart('.').ToLowerInvariant();
                var mime = ext switch { "png" => "image/png", "webp" => "image/webp", _ => "image/jpeg" };
                return (await File.ReadAllBytesAsync(fi.FullName).ConfigureAwait(false), mime);
            }
        }
        catch (IOException)
        {
        }

        return null;
    }

    // ------------------------------------------------------------------ //
    // Email
    // ------------------------------------------------------------------ //

    private static async Task SendMailAsync(
        PluginConfiguration cfg,
        Texts t,
        string to,
        string subject,
        string? html,
        string text,
        IReadOnlyDictionary<string, (byte[] Data, string Mime, string Name)> images,
        string? unsubscribeUrl,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(cfg.SmtpHost))
        {
            throw new InvalidOperationException(t.ErrNoSmtp);
        }

        var fromAddr = string.IsNullOrWhiteSpace(cfg.FromAddress) ? cfg.SmtpUser : cfg.FromAddress;
        using var msg = new MailMessage
        {
            From = new MailAddress(fromAddr, string.IsNullOrWhiteSpace(cfg.FromName) ? null : cfg.FromName, Encoding.UTF8),
            Subject = subject,
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8,
        };
        foreach (var addr in to.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            msg.To.Add(addr);
        }

        // Lets Gmail, Outlook and others show their own "Unsubscribe" button, which works with one click (RFC 8058).
        if (!string.IsNullOrEmpty(unsubscribeUrl))
        {
            msg.Headers.Add("List-Unsubscribe", "<" + unsubscribeUrl + ">");
            msg.Headers.Add("List-Unsubscribe-Post", "List-Unsubscribe=One-Click");
        }

        msg.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(text, Encoding.UTF8, MediaTypeNames.Text.Plain));
        if (html is not null)
        {
            var htmlView = AlternateView.CreateAlternateViewFromString(html, Encoding.UTF8, MediaTypeNames.Text.Html);
            foreach (var (cid, img) in images)
            {
                var res = new LinkedResource(new MemoryStream(img.Data), img.Mime) { ContentId = cid };
                res.ContentType.Name = img.Name; // shown instead of "noname" by mail apps that list inline images
                htmlView.LinkedResources.Add(res);
            }

            msg.AlternateViews.Add(htmlView);
        }

        // SmtpClient has no time limit of its own here: a server that goes silent would keep the task running for good.
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromMinutes(5));
        try
        {
            if (cfg.SmtpPort == ImplicitTlsMail.Port)
            {
                await ImplicitTlsMail.SendAsync(cfg.SmtpHost.Trim(), cfg.SmtpPort, cfg.SmtpUser, cfg.SmtpPassword, msg, Storage.Folder, limit.Token).ConfigureAwait(false);
                return;
            }

            using var client = new SmtpClient(cfg.SmtpHost, cfg.SmtpPort) { EnableSsl = cfg.SmtpUseTls };
            if (!string.IsNullOrEmpty(cfg.SmtpUser))
            {
                client.Credentials = new NetworkCredential(cfg.SmtpUser, cfg.SmtpPassword);
            }

            await client.SendMailAsync(msg, limit.Token).ConfigureAwait(false);
        }
        catch (Exception) when (limit.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            throw new TimeoutException(t.ErrSmtpTimeout);
        }
    }

    // ------------------------------------------------------------------ //
    // History of recommendations (so the same titles don't come back)
    // ------------------------------------------------------------------ //

    private static string HistoryPath() => Storage.File("history.json");

    private static async Task<Dictionary<string, Dictionary<string, DateTime>>> ReadHistoryAsync()
    {
        var path = HistoryPath();
        if (!File.Exists(path))
        {
            return new Dictionary<string, Dictionary<string, DateTime>>();
        }

        try
        {
            var json = await File.ReadAllTextAsync(path).ConfigureAwait(false);
            return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, DateTime>>>(json) ?? new Dictionary<string, Dictionary<string, DateTime>>();
        }
        catch (JsonException)
        {
            return new Dictionary<string, Dictionary<string, DateTime>>();
        }
    }

    private static async Task<HashSet<Guid>> LoadExcludedAsync(Guid userId, int weeks, DateTime? forget)
    {
        await HistoryLock.WaitAsync().ConfigureAwait(false);
        try
        {
            var all = await ReadHistoryAsync().ConfigureAwait(false);
            var cutoff = DateTime.UtcNow.AddDays(-7 * weeks);
            if (!all.TryGetValue(userId.ToString("N"), out var mine))
            {
                return [];
            }

            return mine.Where(kv => kv.Value >= cutoff && (forget is null || kv.Value < forget) && Guid.TryParse(kv.Key, out _))
                .Select(kv => Guid.Parse(kv.Key)).ToHashSet();
        }
        finally
        {
            HistoryLock.Release();
        }
    }

    private static async Task UpdateHistoryAsync(Guid userId, IEnumerable<Guid> itemIds, int weeks)
    {
        await HistoryLock.WaitAsync().ConfigureAwait(false);
        try
        {
            var all = await ReadHistoryAsync().ConfigureAwait(false);
            var key = userId.ToString("N");
            if (!all.TryGetValue(key, out var mine))
            {
                mine = new Dictionary<string, DateTime>();
                all[key] = mine;
            }

            var cutoff = DateTime.UtcNow.AddDays(-7 * weeks);
            foreach (var old in mine.Where(kv => kv.Value < cutoff).Select(kv => kv.Key).ToList())
            {
                mine.Remove(old);
            }

            foreach (var id in itemIds)
            {
                mine[id.ToString("N")] = DateTime.UtcNow;
            }

            Storage.Write("history.json", JsonSerializer.Serialize(all));
        }
        finally
        {
            HistoryLock.Release();
        }
    }

    // ------------------------------------------------------------------ //
    // Helpers
    // ------------------------------------------------------------------ //

    internal static int StableHash(string s)
    {
        unchecked
        {
            var h = (int)2166136261;
            foreach (var c in s)
            {
                h = (h ^ c) * 16777619;
            }

            return h;
        }
    }
}

/// <summary>How a poster set puts images in the email.</summary>
public enum PosterMode
{
    /// <summary>data: URIs, for the preview in the browser.</summary>
    Data,

    /// <summary>Inline attachments (cid:), named after the title.</summary>
    Attached,

    /// <summary>Links to the Jellyfin server's image address: no attachments.</summary>
    Linked,

    /// <summary>No images.</summary>
    None,
}

/// <summary>
/// Collects the posters of an email: as links to the server, as attachments named after the title,
/// as data: URIs for the preview, or none at all.
/// </summary>
public sealed class PosterSet
{
    private readonly NewsletterService _service;
    private readonly PosterMode _mode;
    private readonly bool _preview;
    private readonly string _baseUrl;
    private readonly Dictionary<string, (byte[] Data, string Mime, string Name)?> _store = new();

    internal PosterSet(NewsletterService service, PosterMode mode, string? publicUrl, bool preview = false)
    {
        _service = service;
        _mode = mode;
        _preview = preview;
        _baseUrl = (publicUrl ?? string.Empty).Trim().TrimEnd('/');
    }

    /// <summary>The mode the settings ask for: links need the public address, the preview always embeds.</summary>
    internal static PosterSet For(NewsletterService service, PluginConfiguration cfg, bool preview)
    {
        var hasUrl = !string.IsNullOrWhiteSpace(cfg.PublicUrl);
        var mode = cfg.Images switch
        {
            ImageMode.None => PosterMode.None,
            _ when preview => PosterMode.Data,
            ImageMode.Linked when hasUrl => PosterMode.Linked,
            ImageMode.Auto when hasUrl => PosterMode.Linked,
            _ => PosterMode.Attached,
        };
        return new PosterSet(service, mode, cfg.PublicUrl, preview);
    }

    public bool Enabled => _mode != PosterMode.None;

    public IReadOnlyDictionary<string, (byte[] Data, string Mime, string Name)> Attachments =>
        _store.Where(kv => kv.Value.HasValue).ToDictionary(kv => kv.Key, kv => kv.Value!.Value);

    public Task<string?> SrcAsync(BaseItem item, int width) => ImageSrcAsync(item, width, ImageType.Primary);

    /// <summary>The wide background picture of a title, for the top of the email. Shown even when posters are off.</summary>
    public Task<string?> BackdropSrcAsync(BaseItem item, int width) => ImageSrcAsync(item, width, ImageType.Backdrop);

    private async Task<string?> ImageSrcAsync(BaseItem item, int width, ImageType type)
    {
        var mode = _mode == PosterMode.None && type == ImageType.Backdrop
            ? (_preview ? PosterMode.Data : _baseUrl.Length > 0 ? PosterMode.Linked : PosterMode.Attached)
            : _mode;
        switch (mode)
        {
            case PosterMode.None:
                return null;
            case PosterMode.Linked:
                return item.GetImageInfo(type, 0) is null
                    ? null
                    : $"{_baseUrl}/Items/{item.Id:N}/Images/{type}?maxWidth={width * 2}&quality=80";
        }

        var key = $"{(type == ImageType.Backdrop ? "b" : "p")}{item.Id:N}w{width}";
        if (!_store.TryGetValue(key, out var got))
        {
            var img = await _service.GetPosterAsync(item, width * (type == ImageType.Backdrop ? 2 : 1), type).ConfigureAwait(false);
            var title = type == ImageType.Backdrop ? $"{item.Name} - background" : item.Name;
            got = img is { } i ? (i.Data, i.Mime, FileName(title, i.Mime)) : null;
            _store[key] = got;
        }

        if (got is not { } image)
        {
            return null;
        }

        return mode == PosterMode.Data ? $"data:{image.Mime};base64,{Convert.ToBase64String(image.Data)}" : $"cid:{key}";
    }

    /// <summary>A file name for an attached poster: the title, without characters files can't have.</summary>
    private static string FileName(string? title, string mime)
    {
        var bad = Path.GetInvalidFileNameChars();
        var name = new string((title ?? "poster").Where(c => !bad.Contains(c)).ToArray()).Trim();
        if (name.Length == 0)
        {
            name = "poster";
        }

        if (name.Length > 60)
        {
            name = name[..60].Trim();
        }

        return name + (mime == "image/png" ? ".png" : mime == "image/webp" ? ".webp" : ".jpg");
    }
}
