using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WhatsNext.Newsletter;

/// <summary>
/// The "smart" recommendations: a taste profile built from everything the user watched, matched against every
/// unwatched title of the chosen libraries.
/// <list type="number">
/// <item>Taste: each watched title counts more if recent, rewatched, a favourite or a series followed for many episodes;
/// a title marked "don't like" or a film dropped early counts against its traits.</item>
/// <item>Traits of a title: genres, keywords, studio, decade, director, writers and main actors. Rare traits weigh more
/// than common ones (TF-IDF), so "Drama" says less than "Cyberpunk".</item>
/// <item>Score of a candidate: how well its traits match the taste, plus what similar viewers on this server watched,
/// Jellyfin's own "similar titles" of the latest views, the rating and how new it is in the library.</item>
/// <item>Variety: the list is re-ranked so it doesn't hold six films of the same kind (maximal marginal relevance).</item>
/// </list>
/// </summary>
public partial class NewsletterService
{
    private const double HalfLifeDays = 120;
    private const double WeightContent = 0.50;
    private const double WeightPeers = 0.15;
    private const double WeightSimilar = 0.15;
    private const double WeightQuality = 0.12;
    private const double WeightFresh = 0.08;

    private sealed class TasteItem
    {
        public required BaseItem Item { get; init; }

        public double Weight { get; set; }

        public DateTime Last { get; set; }

        public bool Watched { get; set; } = true;
    }

    private sealed class Swipe
    {
        public string ItemId { get; set; } = string.Empty;

        public string Kind { get; set; } = string.Empty;

        public DateTime At { get; set; }
    }

    private sealed class Candidate
    {
        public required BaseItem Item { get; init; }

        public HashSet<string> Traits { get; } = [];

        public double Content { get; set; }

        public double Peers { get; set; }

        public double Similar { get; set; }

        public string? SimilarTo { get; set; }

        public double Quality { get; set; }

        public double Fresh { get; set; }

        public double Total { get; set; }

        public bool Swiped { get; set; }

        public string? TopTrait { get; set; }

        public double TopTraitScore { get; set; }

        public List<string> TopGenres { get; } = [];
    }

    private async Task<List<Pick>> SmartRecommendAsync(
        User user,
        int n,
        HashSet<Guid> exclude,
        Guid[] libs,
        bool skipSagas,
        bool useSwipes,
        IReadOnlyDictionary<Guid, Verdict> said,
        Texts t,
        CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var taste = TasteHistory(user, now);
        var liked = useSwipes ? AddSwipes(user, taste, now) : [];
        AddRefusals(taste, said, now);
        if (taste.Count == 0)
        {
            return [];
        }

        // ---- 1. taste profile
        var profile = new Dictionary<string, double>(StringComparer.Ordinal);
        var bestSeed = new Dictionary<string, (string Name, double W)>(StringComparer.Ordinal);
        var roles = new Dictionary<string, PersonKind>(StringComparer.Ordinal);
        var peopleSeeds = taste.Where(x => x.Weight > 0).OrderByDescending(x => x.Weight).Take(150).Select(x => x.Item.Id).ToHashSet();
        foreach (var ti in taste)
        {
            var traits = BaseTraits(ti.Item).ToList();
            if (peopleSeeds.Contains(ti.Item.Id) || ti.Weight < 0)
            {
                foreach (var (key, w, kind) in PeopleTraits(ti.Item))
                {
                    traits.Add((key, w));
                    roles.TryAdd(key, kind);
                }
            }

            foreach (var (key, w) in traits)
            {
                var add = ti.Weight * w;
                profile[key] = profile.GetValueOrDefault(key) + add;
                if (add > 0 && (!bestSeed.TryGetValue(key, out var b) || add > b.W))
                {
                    bestSeed[key] = (ti.Item.Name, add);
                }
            }
        }

        // ---- 2. candidates: unwatched films and series of the chosen libraries
        // Titles liked in Popcorn Match but not watched yet stay candidates: they are good picks
        var seen = taste.Where(x => x.Watched || x.Weight < 0).Select(x => x.Item.Id).ToHashSet();
        var pool = _library.GetItemList(new InternalItemsQuery(user)
        {
            IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Series],
            Recursive = true,
            IsVirtualItem = false,
            AncestorIds = libs,
            DtoOptions = WithIds,
        }).Where(i => !seen.Contains(i.Id) && !exclude.Contains(i.Id)).ToList();
        var poolData = SafeUserDataBatch(pool, user);
        pool = pool.Where(i => i is Series || !(poolData.TryGetValue(i.Id, out var d) && (d.Played || d.PlaybackPositionTicks > 0))).ToList();
        if (pool.Count == 0)
        {
            return [];
        }

        var cands = pool.ToDictionary(i => i.Id, i =>
        {
            var c = new Candidate { Item = i };
            foreach (var (key, _) in BaseTraits(i))
            {
                c.Traits.Add(key);
            }

            return c;
        });

        // People: look up the titles of the people the user likes most, instead of reading the cast of every candidate
        foreach (var key in profile.Where(p => p.Value > 0 && p.Key.StartsWith("p:", StringComparison.Ordinal))
                     .OrderByDescending(p => p.Value).Take(30).Select(p => p.Key))
        {
            ct.ThrowIfCancellationRequested();
            var name = key[2..];
            foreach (var o in _library.GetItemList(new InternalItemsQuery(user)
            {
                IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Series],
                Recursive = true,
                Person = name,
                AncestorIds = libs,
                Limit = 200,
                DtoOptions = new DtoOptions(false),
            }))
            {
                if (cands.TryGetValue(o.Id, out var c))
                {
                    c.Traits.Add(key);
                }
            }
        }

        // ---- 3. content match, with rare traits weighing more
        var df = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var c in cands.Values)
        {
            foreach (var k in c.Traits)
            {
                df[k] = df.GetValueOrDefault(k) + 1;
            }
        }

        var total = cands.Count;
        double Idf(string k) => Math.Log((total + 1.0) / (df.GetValueOrDefault(k) + 1.0)) + 1.0;
        foreach (var c in cands.Values)
        {
            var sum = 0.0;
            var genres = new List<(string Name, double S)>();
            foreach (var k in c.Traits)
            {
                if (!profile.TryGetValue(k, out var p))
                {
                    continue;
                }

                var s = p * Idf(k);
                sum += s;
                if (k.StartsWith("p:", StringComparison.Ordinal) && s > c.TopTraitScore)
                {
                    c.TopTrait = k;
                    c.TopTraitScore = s;
                }
                else if (k.StartsWith("g:", StringComparison.Ordinal) && s > 0)
                {
                    genres.Add((k, s));
                }
            }

            c.Content = sum / Math.Sqrt(1 + c.Traits.Count);
            c.TopTraitScore /= Math.Sqrt(1 + c.Traits.Count);
            c.TopGenres.AddRange(genres.OrderByDescending(g => g.S).Take(2).Select(g => g.Name));
        }

        // ---- 4. viewers with similar taste on this server
        AddPeers(user, taste, cands);

        // ---- 5. Jellyfin's similar titles of the latest views
        foreach (var ti in taste.Where(x => x.Weight > 0).OrderByDescending(x => x.Last).Take(5))
        {
            try
            {
                var similar = await _similar.GetSimilarItemsAsync(
                    ti.Item, [], user, new DtoOptions(false), 12, _library.GetLibraryOptions(ti.Item), ct).ConfigureAwait(false);
                for (var rank = 0; rank < similar.Count; rank++)
                {
                    if (cands.TryGetValue(similar[rank].Id, out var c))
                    {
                        var s = 1.0 - (rank * 0.06);
                        if (s > c.Similar)
                        {
                            c.SimilarTo = ti.Item.Name;
                        }

                        c.Similar += s;
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                _logger.LogDebug("What's Next: similar titles for {Name} not available: {Message}", ti.Item.Name, e.Message);
            }
        }

        // ---- 6. rating and novelty, then the total
        foreach (var c in cands.Values)
        {
            var it = c.Item;
            var ratings = new List<double>();
            if (it.CommunityRating is { } cr && cr > 0)
            {
                ratings.Add(cr / 10.0);
            }

            if (it.CriticRating is { } cc && cc > 0)
            {
                ratings.Add(cc / 100.0);
            }

            c.Quality = ratings.Count > 0 ? ratings.Average() : 0.6;
            var age = (now - it.DateCreated).TotalDays;
            c.Fresh = age < 0 ? 0 : age <= 30 ? 1 : age >= 120 ? 0 : 1 - ((age - 30) / 90);
        }

        static double Max(IEnumerable<double> v) => Math.Max(1e-9, v.DefaultIfEmpty(0).Max());
        var maxC = Max(cands.Values.Select(c => c.Content));
        var maxP = Max(cands.Values.Select(c => c.Peers));
        var maxS = Max(cands.Values.Select(c => c.Similar));
        foreach (var c in cands.Values)
        {
            c.Total = (WeightContent * c.Content / maxC) + (WeightPeers * c.Peers / maxP) + (WeightSimilar * c.Similar / maxS)
                + (WeightQuality * c.Quality) + (WeightFresh * c.Fresh);
            if (liked.Contains(c.Item.Id))
            {
                c.Swiped = true;
                c.Total += 0.25;
            }
        }

        // ---- 7. keep only what the user really hasn't started, then add variety
        var sagaCache = new SagaCache();
        var ranked = new List<Candidate>();
        foreach (var c in cands.Values.OrderByDescending(c => c.Total))
        {
            ct.ThrowIfCancellationRequested();
            if (ranked.Count >= Math.Max(30, n * 6))
            {
                break;
            }

            if (c.Item is Series && IsSeenOrStarted(user, c.Item))
            {
                continue;
            }

            if (skipSagas && InKnownSaga(user, c.Item, sagaCache))
            {
                continue;
            }

            ranked.Add(c);
        }

        var picks = new List<Pick>();
        foreach (var c in Diversify(ranked, n * 4))
        {
            var p = new Pick { Item = c.Item, Score = c.Total };
            p.Reasons.Add(SmartReason(c, maxC, maxP, maxS, bestSeed, roles, t));
            picks.Add(p);
        }

        return picks;
    }

    /// <summary>What the user watched, each title with how much it says about their taste.</summary>
    private List<TasteItem> TasteHistory(User user, DateTime now)
    {
        var items = _library.GetItemList(new InternalItemsQuery(user)
        {
            IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Episode],
            Recursive = true,
            IsVirtualItem = false,
            OrderBy = [(ItemSortBy.DatePlayed, SortOrder.Descending)],
            Limit = 3000,
            DtoOptions = new DtoOptions(false),
        });
        var data = SafeUserDataBatch(items, user);
        double Decay(DateTime when) => Math.Max(0.15, Math.Pow(0.5, Math.Max(0, (now - when).TotalDays) / HalfLifeDays));

        var result = new Dictionary<Guid, TasteItem>();
        var episodes = new Dictionary<Guid, int>();
        var shown = new Dictionary<Guid, BaseItem?>();
        foreach (var item in items)
        {
            var ud = data.TryGetValue(item.Id, out var d) ? d : _userData.GetUserData(user, item);
            if (ud is null)
            {
                continue;
            }

            var last = ud.LastPlayedDate ?? DateTime.MinValue;
            if (item is Movie)
            {
                var runtime = item.RunTimeTicks ?? 0;
                var dropped = !ud.Played && ud.PlaybackPositionTicks > 0 && runtime > 0
                    && ud.PlaybackPositionTicks < runtime * 0.3 && (now - last).TotalDays > 21;
                if (ud.Likes == false || dropped)
                {
                    result[item.Id] = new TasteItem { Item = item, Weight = ud.Likes == false ? -1.0 : -0.4, Last = last };
                    continue;
                }

                if (!ud.Played && ud.PlayCount == 0)
                {
                    continue;
                }

                var w = Decay(last) * (ud.PlayCount > 1 ? 1.3 : 1.0) * (ud.IsFavorite || ud.Likes == true ? 1.6 : 1.0);
                result[item.Id] = new TasteItem { Item = item, Weight = w, Last = last };
            }
            else if (item is Episode ep && !ep.SeriesId.Equals(Guid.Empty) && (ud.Played || ud.PlayCount > 0))
            {
                if (SeriesOf(ep, shown) is not { } series)
                {
                    continue;
                }

                episodes[series.Id] = episodes.GetValueOrDefault(series.Id) + 1;
                if (!result.TryGetValue(series.Id, out var s))
                {
                    result[series.Id] = new TasteItem { Item = series, Last = last };
                }
                else if (last > s.Last)
                {
                    s.Last = last;
                }
            }
        }

        foreach (var (id, count) in episodes)
        {
            if (!result.TryGetValue(id, out var s))
            {
                continue;
            }

            var sd = _userData.GetUserData(user, s.Item);
            if (sd?.Likes == false)
            {
                s.Weight = -1.0;
                continue;
            }

            s.Weight = Decay(s.Last) * Math.Min(4.0, Math.Log2(1 + count)) * (sd?.IsFavorite == true || sd?.Likes == true ? 1.6 : 1.0);
        }

        return result.Values.Where(x => x.Weight != 0).ToList();
    }

    /// <summary>
    /// Adds the titles refused from the email to the taste: what they are made of counts against others like them. The
    /// ones already seen say nothing about whether they were liked, so they are only left out.
    /// </summary>
    private void AddRefusals(List<TasteItem> taste, IReadOnlyDictionary<Guid, Verdict> said, DateTime now)
    {
        var byId = taste.ToDictionary(x => x.Item.Id);
        foreach (var (id, verdict) in said.Where(kv => kv.Value.What == Feedback.No))
        {
            var decay = Math.Max(0.15, Math.Pow(0.5, Math.Max(0, (now - verdict.At).TotalDays) / HalfLifeDays));
            if (byId.TryGetValue(id, out var known))
            {
                known.Weight = known.Watched ? known.Weight * 0.5 : -0.8 * decay;
            }
            else if (_library.GetItemById(id) is Movie or Series)
            {
                taste.Add(new TasteItem { Item = _library.GetItemById(id)!, Watched = false, Last = verdict.At, Weight = -0.8 * decay });
            }
        }
    }

    /// <summary>
    /// Adds the user's swipes in Popcorn Match (when it is installed) to the taste: a like counts as a title enjoyed,
    /// a no as one not wanted. Returns the titles liked and not watched yet.
    /// </summary>
    private HashSet<Guid> AddSwipes(User user, List<TasteItem> taste, DateTime now)
    {
        var liked = new HashSet<Guid>();
        List<Swipe>? swipes;
        try
        {
            System.Reflection.MethodInfo? method = null;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.GetName().Name?.StartsWith("Jellyfin.Plugin.PopcornMatch", StringComparison.Ordinal) == true)
                {
                    method = asm.GetType("Jellyfin.Plugin.PopcornMatch.Services.PopcornMatchBridge", false)?.GetMethod("Swipes", [typeof(string)]);
                    if (method is not null)
                    {
                        break;
                    }
                }
            }

            if (method?.Invoke(null, [user.Id.ToString("N")]) is not string json)
            {
                return liked;
            }

            swipes = System.Text.Json.JsonSerializer.Deserialize<List<Swipe>>(json);
        }
        catch (Exception e) when (e is System.Reflection.TargetInvocationException or System.Text.Json.JsonException or InvalidOperationException)
        {
            _logger.LogDebug("What's Next: Popcorn Match swipes not readable: {Message}", e.Message);
            return liked;
        }

        var byId = taste.ToDictionary(x => x.Item.Id);
        foreach (var s in swipes ?? [])
        {
            if (!Guid.TryParse(s.ItemId, out var id) || _library.GetItemById(id) is not { } item || item is not (Movie or Series))
            {
                continue;
            }

            var nope = s.Kind == "nope";
            var decay = Math.Max(0.15, Math.Pow(0.5, Math.Max(0, (now - s.At).TotalDays) / HalfLifeDays));
            if (byId.TryGetValue(id, out var known))
            {
                // Already watched: the swipe only says how much it was liked
                if (known.Weight > 0)
                {
                    known.Weight *= nope ? 0.5 : s.Kind == "super" ? 1.5 : 1.25;
                }

                continue;
            }

            var ti = new TasteItem { Item = item, Watched = false, Last = s.At, Weight = (nope ? -0.6 : s.Kind == "super" ? 1.2 : 0.8) * decay };
            taste.Add(ti);
            byId[id] = ti;
            if (!nope)
            {
                liked.Add(id);
            }
        }

        return liked;
    }

    /// <summary>The traits read straight from a title (no database lookups), with their weight.</summary>
    private static IEnumerable<(string Key, double W)> BaseTraits(BaseItem it)
    {
        foreach (var g in (it.Genres ?? []).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            yield return ("g:" + g, 1.0);
        }

        foreach (var k in (it.Tags ?? []).Distinct(StringComparer.OrdinalIgnoreCase).Take(15))
        {
            yield return ("k:" + k.ToLowerInvariant(), 0.8);
        }

        foreach (var s in (it.Studios ?? []).Take(2))
        {
            yield return ("s:" + s, 0.5);
        }

        if (it.ProductionYear is { } y && y > 1900)
        {
            yield return ("d:" + (y / 10 * 10).ToString(CultureInfo.InvariantCulture), 0.4);
        }
    }

    /// <summary>Director, writers and main actors of a title.</summary>
    private IEnumerable<(string Key, double W, PersonKind Kind)> PeopleTraits(BaseItem it)
    {
        var people = _library.GetPeople(it);
        foreach (var p in people.Where(p => p.Type == PersonKind.Director).Take(2))
        {
            yield return ("p:" + p.Name, 1.0, PersonKind.Director);
        }

        foreach (var p in people.Where(p => p.Type == PersonKind.Writer).Take(2))
        {
            yield return ("p:" + p.Name, 0.7, PersonKind.Writer);
        }

        foreach (var p in people.Where(p => p.Type == PersonKind.Actor).Take(5))
        {
            yield return ("p:" + p.Name, 0.6, PersonKind.Actor);
        }
    }

    /// <summary>
    /// Viewers with similar taste: the other users of the server, each weighted by how much of what they watched
    /// this user watched too. A candidate scores for each of them who saw it. Names are never shown.
    /// </summary>
    private void AddPeers(User user, List<TasteItem> taste, Dictionary<Guid, Candidate> cands)
    {
        var mine = taste.Where(x => x.Weight > 0).Select(x => x.Item.Id).ToHashSet();
        if (mine.Count < 3)
        {
            return;
        }

        var shown = new Dictionary<Guid, BaseItem?>();
        foreach (var other in _users.GetUsers().Where(u => !u.Id.Equals(user.Id)))
        {
            try
            {
                var theirs = new HashSet<Guid>();
                foreach (var i in _library.GetItemList(new InternalItemsQuery(other)
                {
                    IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Episode],
                    Recursive = true,
                    IsPlayed = true,
                    Limit = 5000,
                    DtoOptions = new DtoOptions(false),
                }))
                {
                    theirs.Add(i is Episode e && !e.SeriesId.Equals(Guid.Empty) && SeriesOf(e, shown) is { } s ? s.Id : i.Id);
                }

                if (theirs.Count < 5)
                {
                    continue;
                }

                var common = mine.Count(theirs.Contains);
                var sim = common / Math.Sqrt((double)mine.Count * theirs.Count);
                if (sim < 0.05)
                {
                    continue;
                }

                foreach (var id in theirs)
                {
                    if (cands.TryGetValue(id, out var c))
                    {
                        c.Peers += sim;
                    }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                _logger.LogDebug("What's Next: viewing of another user not available: {Message}", e.Message);
            }
        }
    }

    /// <summary>Re-ranks for variety: each next title is the best one that is not too alike the ones already chosen.</summary>
    private static List<Candidate> Diversify(List<Candidate> ranked, int n)
    {
        const double Lambda = 0.72;
        var chosen = new List<Candidate>();
        var left = ranked.ToList();
        var top = Math.Max(1e-9, left.Count > 0 ? left.Max(c => c.Total) : 1);
        static double Alike(Candidate a, Candidate b)
        {
            if (SagaKey(a.Item) is { } sa && sa == SagaKey(b.Item))
            {
                return 1;
            }

            var ta = a.Traits.Where(k => k.StartsWith("g:", StringComparison.Ordinal) || k.StartsWith("p:", StringComparison.Ordinal) || k.StartsWith("k:", StringComparison.Ordinal)).ToHashSet();
            var tb = b.Traits.Where(k => k.StartsWith("g:", StringComparison.Ordinal) || k.StartsWith("p:", StringComparison.Ordinal) || k.StartsWith("k:", StringComparison.Ordinal)).ToHashSet();
            if (ta.Count == 0 || tb.Count == 0)
            {
                return 0;
            }

            return ta.Intersect(tb).Count() / (double)ta.Union(tb).Count();
        }

        while (chosen.Count < n && left.Count > 0)
        {
            var best = left
                .Select(c => (c, v: (Lambda * c.Total / top) - ((1 - Lambda) * (chosen.Count == 0 ? 0 : chosen.Max(x => Alike(c, x))))))
                .OrderByDescending(x => x.v)
                .First().c;
            chosen.Add(best);
            left.Remove(best);
        }

        return chosen;
    }

    /// <summary>The one line that says why a title was picked: its strongest reason.</summary>
    private static string SmartReason(
        Candidate c,
        double maxC,
        double maxP,
        double maxS,
        Dictionary<string, (string Name, double W)> bestSeed,
        Dictionary<string, PersonKind> roles,
        Texts t)
    {
        if (c.Swiped)
        {
            return t.ReasonSwiped;
        }

        var options = new List<(double S, string Text)>();
        if (c.SimilarTo is { } like && c.Similar > 0)
        {
            options.Add((WeightSimilar * c.Similar / maxS, string.Format(CultureInfo.InvariantCulture, t.ReasonSimilar, like)));
        }

        if (c.TopTrait is { } person && c.TopTraitScore > 0 && bestSeed.TryGetValue(person, out var seed))
        {
            var name = person[2..];
            var kind = roles.GetValueOrDefault(person, PersonKind.Actor);
            var text = kind switch
            {
                PersonKind.Director => string.Format(CultureInfo.InvariantCulture, t.ReasonDirector, seed.Name, name),
                PersonKind.Writer => string.Format(CultureInfo.InvariantCulture, t.ReasonWriter, seed.Name, name),
                _ => string.Format(CultureInfo.InvariantCulture, t.ReasonActor, seed.Name, name),
            };
            options.Add((WeightContent * c.TopTraitScore / maxC * 1.3, text));
        }

        if (c.TopGenres.Count > 0)
        {
            var g = c.TopGenres.Select(x => x[2..]).ToList();
            var text = g.Count > 1
                ? string.Format(CultureInfo.InvariantCulture, t.ReasonGenres2, g[0], g[1])
                : string.Format(CultureInfo.InvariantCulture, t.ReasonGenres1, g[0]);
            options.Add((WeightContent * c.Content / maxC * 0.6, text));
        }

        if (c.Peers > 0)
        {
            options.Add((WeightPeers * c.Peers / maxP, t.ReasonPeers));
        }

        if (c.Fresh >= 0.7)
        {
            options.Add((WeightFresh * c.Fresh * 1.2, t.ReasonNew));
        }

        return options.Count > 0 && options.Max(o => o.S) > 0.02
            ? options.OrderByDescending(o => o.S).First().Text
            : t.ReasonTopRated;
    }
}
