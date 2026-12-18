using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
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
using MediaBrowser.Model.Drawing;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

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

    public string? Note { get; set; }

    public List<WatchedTitle> Watched { get; set; } = [];

    public List<Pick> Picks { get; set; } = [];

    /// <summary>Gets or sets the occasion of the themed section, or null when there is none.</summary>
    public string? OccasionId { get; set; }

    /// <summary>Gets or sets the themed titles.</summary>
    public List<Pick> Themed { get; set; } = [];
}

/// <summary>
/// Builds, lays out and sends the email.
/// </summary>
public class NewsletterService
{
    private static readonly SemaphoreSlim HistoryLock = new(1, 1);

    private readonly ILibraryManager _library;
    private readonly IUserDataManager _userData;
    private readonly ISimilarItemsManager _similar;
    private readonly IImageProcessor _images;
    private readonly ILogger<NewsletterService> _logger;

    public NewsletterService(
        ILibraryManager library,
        IUserDataManager userData,
        ISimilarItemsManager similar,
        IImageProcessor images,
        ILogger<NewsletterService> logger)
    {
        _library = library;
        _userData = userData;
        _similar = similar;
        _images = images;
        _logger = logger;
    }

    // ------------------------------------------------------------------ //
    // Public API
    // ------------------------------------------------------------------ //

    /// <summary>Builds the HTML preview (images embedded) without sending or recording anything.</summary>
    public async Task<string> PreviewAsync(User user, PluginConfiguration cfg, CancellationToken ct)
    {
        var content = await BuildAsync(user, cfg, ct).ConfigureAwait(false);
        var posters = new PosterSet(this, inlineData: true);
        return await HtmlRenderer.RenderAsync(content, cfg, posters, ct).ConfigureAwait(false);
    }

    /// <summary>Builds and sends the email to a user, then remembers the recommended titles.</summary>
    public async Task SendAsync(User user, string email, PluginConfiguration cfg, CancellationToken ct, bool recordHistory = true)
    {
        var content = await BuildAsync(user, cfg, ct).ConfigureAwait(false);
        var posters = new PosterSet(this, inlineData: false);
        var html = await HtmlRenderer.RenderAsync(content, cfg, posters, ct).ConfigureAwait(false);
        var text = HtmlRenderer.RenderText(content);

        await SendMailAsync(cfg, content.Texts, email, content.Subject, html, text, posters.Attachments, ct).ConfigureAwait(false);
        _logger.LogInformation("What's Next sent to {Email} ({User}): {Count} titles", email, user.Username, content.Picks.Count);

        if (recordHistory)
        {
            var sent = content.Picks.Concat(content.Themed).Select(p => p.Item.Id);
            await UpdateHistoryAsync(user.Id, sent, cfg.AvoidRepeatWeeks).ConfigureAwait(false);
        }
    }

    // ------------------------------------------------------------------ //
    // Building the content
    // ------------------------------------------------------------------ //

    public async Task<NewsletterContent> BuildAsync(User user, PluginConfiguration cfg, CancellationToken ct)
    {
        var t = Texts.For(cfg.EmailLanguage);
        var now = DateTime.UtcNow;
        var since = Schedule.HistoryStartUtc(now, cfg);
        var labels = t.PeriodLabels(now - since);
        var week = ISOWeek.GetWeekOfYear(now);
        var weekSeed = $"{now.Year}-{week}";

        var content = new NewsletterContent { Texts = t, Heading = labels.Heading };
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

        var exclude = await LoadExcludedAsync(user.Id, cfg.AvoidRepeatWeeks).ConfigureAwait(false);
        var libs = SelectedLibraries(cfg);
        var picks = titles.Count > 0
            ? await RecommendAsync(user, titles, Math.Max(1, cfg.Recommendations), exclude, libs, cfg.SkipKnownSagas, t, ct).ConfigureAwait(false)
            : new List<Pick>();
        if (picks.Count < cfg.Recommendations)
        {
            var have = new HashSet<Guid>(exclude);
            have.UnionWith(picks.Select(p => p.Item.Id));
            have.UnionWith(titles.Select(x => x.Item.Id));
            picks.AddRange(FallbackPicks(user, cfg.Recommendations - picks.Count, have, libs, cfg.SkipKnownSagas, t, StableHash(weekSeed)));
        }

        content.Picks = picks;
        if (cfg.SeasonalPicks)
        {
            AddThemed(user, cfg, content, libs, exclude, StableHash(weekSeed + "theme"));
        }

        content.Range = t.DateRange(since.ToLocalTime(), now.ToLocalTime());
        content.Subject = "🎬 " + labels.Subject + " · " + content.Range;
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
                if (!series.TryGetValue(ep.SeriesId, out var s))
                {
                    var seriesItem = _library.GetItemById(ep.SeriesId);
                    if (seriesItem is null)
                    {
                        continue;
                    }

                    s = new WatchedTitle { Item = seriesItem, Last = last };
                    series[ep.SeriesId] = s;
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
        var sagaCache = new Dictionary<string, bool>();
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
                    it, [], user, new DtoOptions(false), 12, _library.GetLibraryOptions(it), ct).ConfigureAwait(false);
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
                    DtoOptions = new DtoOptions(false),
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
            .Take(n)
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
            return _library.GetCount(new InternalItemsQuery(user)
            {
                AncestorIds = [item.Id],
                IncludeItemTypes = [BaseItemKind.Episode],
                Recursive = true,
                IsPlayed = true,
                Limit = 1,
                DtoOptions = new DtoOptions(false),
            }) > 0;
        }

        return item.IsPlayed(user, null!);
    }

    /// <summary>
    /// Adds up to three titles for a holiday or film day that comes before the next email.
    /// Unseen titles come first; seen ones are offered as a rewatch, as themed films often are.
    /// Titles recommended in the last weeks are used only when there is nothing else.
    /// </summary>
    private void AddThemed(User user, PluginConfiguration cfg, NewsletterContent content, Guid[] libs, HashSet<Guid> recent, int seed)
    {
        var today = DateTime.Now;
        var occasion = Occasions.Upcoming(today, Schedule.NextSend(today, cfg));
        if (occasion is null || !content.Texts.Occasions.TryGetValue(occasion.Id, out var text))
        {
            return;
        }

        var query = new InternalItemsQuery(user)
        {
            IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Series],
            Recursive = true,
            IsVirtualItem = false,
            AncestorIds = libs,
            Limit = 300,
            DtoOptions = new DtoOptions(false),
        };
        if (occasion.Tags.Length > 0)
        {
            query.Tags = occasion.Tags;
        }
        else
        {
            var ids = new Dictionary<string, string[]>();
            if (occasion.TmdbCollections.Length > 0)
            {
                ids[nameof(MetadataProvider.TmdbCollection)] = occasion.TmdbCollections;
            }

            if (occasion.TmdbMovies.Length > 0)
            {
                ids[nameof(MetadataProvider.Tmdb)] = occasion.TmdbMovies;
            }

            query.IncludeItemTypes = [BaseItemKind.Movie];
            query.HasAnyProviderIds = ids;
        }

        var inPicks = content.Picks.Select(p => p.Item.Id).ToHashSet();
        var rnd = new Random(seed);
        var chosen = _library.GetItemList(query)
            .Where(i => !inPicks.Contains(i.Id))
            .Select(i => (Item: i, Seen: IsSeenOrStarted(user, i), Recent: recent.Contains(i.Id), Order: rnd.Next()))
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

        content.OccasionId = occasion.Id;
        foreach (var (item, seen, _, _) in chosen)
        {
            var p = new Pick { Item = item };
            p.Reasons.Add(seen ? content.Texts.Rewatch : text.Pill);
            content.Themed.Add(p);
        }

        _logger.LogInformation("What's Next: themed section \"{Occasion}\" with {Count} titles", occasion.Id, chosen.Count);
    }

    /// <summary>
    /// True if the film belongs to a saga (its TMDB collection, e.g. all the "Harry Potter" films) of which
    /// the user has already watched another film: a sequel or prequel of something seen is no discovery.
    /// Collections made by hand in Jellyfin are not used, as they are often themes ("Christmas") rather than sagas.
    /// </summary>
    private bool InKnownSaga(User user, BaseItem item, Dictionary<string, bool> cache)
    {
        if (item is not Movie
            || !item.TryGetProviderId(MetadataProvider.TmdbCollection, out var saga)
            || string.IsNullOrWhiteSpace(saga))
        {
            return false;
        }

        if (!cache.TryGetValue(saga, out var known))
        {
            known = _library.GetCount(new InternalItemsQuery(user)
            {
                IncludeItemTypes = [BaseItemKind.Movie],
                Recursive = true,
                IsPlayed = true,
                HasAnyProviderId = new Dictionary<string, string> { [nameof(MetadataProvider.TmdbCollection)] = saga },
                Limit = 1,
                DtoOptions = new DtoOptions(false),
            }) > 0;
            cache[saga] = known;
        }

        return known;
    }

    private IEnumerable<Pick> FallbackPicks(User user, int n, HashSet<Guid> exclude, Guid[] libs, bool skipSagas, Texts t, int seed)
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
            DtoOptions = new DtoOptions(false),
        }).Where(i => !exclude.Contains(i.Id) && !IsSeenOrStarted(user, i)).ToList();
        if (skipSagas)
        {
            var sagaCache = new Dictionary<string, bool>();
            pool = pool.Where(i => !InKnownSaga(user, i, sagaCache)).ToList();
        }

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

    internal async Task<(byte[] Data, string Mime)?> GetPosterAsync(BaseItem item, int width)
    {
        var info = item.GetImageInfo(ImageType.Primary, 0);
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
        string html,
        string text,
        IReadOnlyDictionary<string, (byte[] Data, string Mime)> images,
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

        msg.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(text, Encoding.UTF8, MediaTypeNames.Text.Plain));
        var htmlView = AlternateView.CreateAlternateViewFromString(html, Encoding.UTF8, MediaTypeNames.Text.Html);
        foreach (var (cid, img) in images)
        {
            var res = new LinkedResource(new MemoryStream(img.Data), img.Mime) { ContentId = cid };
            htmlView.LinkedResources.Add(res);
        }

        msg.AlternateViews.Add(htmlView);

        using var client = new SmtpClient(cfg.SmtpHost, cfg.SmtpPort) { EnableSsl = cfg.SmtpUseTls };
        if (!string.IsNullOrEmpty(cfg.SmtpUser))
        {
            client.Credentials = new NetworkCredential(cfg.SmtpUser, cfg.SmtpPassword);
        }

        await client.SendMailAsync(msg, ct).ConfigureAwait(false);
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

    private static async Task<HashSet<Guid>> LoadExcludedAsync(Guid userId, int weeks)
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

            return mine.Where(kv => kv.Value >= cutoff && Guid.TryParse(kv.Key, out _))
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

            await File.WriteAllTextAsync(HistoryPath(), JsonSerializer.Serialize(all)).ConfigureAwait(false);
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

/// <summary>
/// Collects the posters: as data: URIs for the preview, or as inline attachments (cid:) for the email.
/// </summary>
public sealed class PosterSet
{
    private readonly NewsletterService _service;
    private readonly bool _inlineData;
    private readonly Dictionary<string, (byte[] Data, string Mime)?> _store = new();

    internal PosterSet(NewsletterService service, bool inlineData)
    {
        _service = service;
        _inlineData = inlineData;
    }

    public IReadOnlyDictionary<string, (byte[] Data, string Mime)> Attachments =>
        _store.Where(kv => kv.Value.HasValue).ToDictionary(kv => kv.Key, kv => kv.Value!.Value);

    public async Task<string?> SrcAsync(BaseItem item, int width)
    {
        var key = $"p{item.Id:N}w{width}";
        if (!_store.TryGetValue(key, out var got))
        {
            got = await _service.GetPosterAsync(item, width).ConfigureAwait(false);
            _store[key] = got;
        }

        if (got is not { } img)
        {
            return null;
        }

        return _inlineData ? $"data:{img.Mime};base64,{Convert.ToBase64String(img.Data)}" : $"cid:{key}";
    }
}
