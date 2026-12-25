using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.Scribe.Configuration;
using Jellyfin.Plugin.Scribe.Engines;
using Jellyfin.Plugin.Scribe.Text;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Logging;
using Reef.Shared;

namespace Jellyfin.Plugin.Scribe.Dossier;

/// <summary>The glossary of a film or series: found by Scribe, plus what you added or removed.</summary>
public sealed class Glossary
{
    /// <summary>Gets or sets the key (film or series id).</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Gets or sets the title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets the plot.</summary>
    public string Plot { get; set; } = string.Empty;

    /// <summary>Gets or sets the terms found by Scribe.</summary>
    public List<string> Found { get; set; } = new();

    /// <summary>Gets or sets where they come from.</summary>
    public List<string> Sources { get; set; } = new();

    /// <summary>Gets or sets the terms you added.</summary>
    public List<string> Added { get; set; } = new();

    /// <summary>Gets or sets the terms you removed.</summary>
    public List<string> Removed { get; set; } = new();

    /// <summary>Gets or sets the words and names you put right by hand, to write right from now on.</summary>
    public List<WordFix> Fixes { get; set; } = new();

    /// <summary>Gets or sets when it was searched.</summary>
    public DateTime Updated { get; set; }

    /// <summary>Gets or sets how it was searched: an older way of looking for names is worth looking again.</summary>
    public int Way { get; set; }

    /// <summary>Gets or sets the language it was searched in: a dubbed film has other names than its original.</summary>
    public string Language { get; set; } = string.Empty;

    /// <summary>Gets the terms in use.</summary>
    /// <returns>The terms.</returns>
    public List<string> Terms() => Found.Concat(Added).Where(t => !Removed.Contains(t, StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
}

/// <summary>What Scribe knows before listening: title, plot, names (the "dossier").</summary>
/// <param name="Glossary">The glossary of the film or series.</param>
/// <param name="EpisodeTerms">Names of this episode only (guest characters).</param>
/// <param name="Plot">The plot of this film or episode.</param>
public sealed record Dossier(Glossary Glossary, List<string> EpisodeTerms, string Plot)
{
    /// <summary>Gets every term for this title.</summary>
    public List<string> AllTerms => Glossary.Terms().Concat(EpisodeTerms).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>A short text that steers the speech engine towards the right spelling of names.</summary>
    /// <returns>The prompt.</returns>
    public string Prompt() => PlotNames.Prompt(Glossary.Title, Glossary.Added.Concat(AllTerms).Distinct(StringComparer.OrdinalIgnoreCase));
}

/// <summary>Builds the dossier: Jellyfin's metadata, then TVmaze, Wikipedia (in the language of the audio) and TMDB.</summary>
public sealed class DossierBuilder
{
    private static readonly Regex Html = new("<[^>]+>", RegexOptions.Compiled);

    // How names are looked for: a glossary found by an older way is looked for again.
    private const int CurrentWay = 4;

    // A film that goes on with a story: the names of this many films before it.
    private const int FilmsBefore = 3;

    private readonly ILibraryManager _library;
    private readonly IHttpClientFactory _http;
    private readonly EngineSetup _setup;
    private readonly ILogger<DossierBuilder> _logger;

    // A source that didn't answer in the search going on: what was found is not all there is.
    private bool _unanswered;

    /// <summary>Initializes a new instance of the <see cref="DossierBuilder"/> class.</summary>
    /// <param name="library">Library.</param>
    /// <param name="http">HTTP clients.</param>
    /// <param name="setup">Scribe's folders.</param>
    /// <param name="logger">Logger.</param>
    public DossierBuilder(ILibraryManager library, IHttpClientFactory http, EngineSetup setup, ILogger<DossierBuilder> logger)
    {
        _library = library;
        _http = http;
        _setup = setup;
        _logger = logger;
    }

    private string GlossaryFolder => Path.Combine(_setup.Root, "glossary");

    /// <summary>The film or series a title's glossary belongs to.</summary>
    /// <param name="item">Film or episode.</param>
    /// <returns>The owner.</returns>
    public static BaseItem Owner(BaseItem item) => WholeSeries.Shown(BaseItem.LibraryManager, item is Episode ep && ep.Series is { } s ? s : item);

    /// <summary>Reads a saved glossary.</summary>
    /// <param name="key">Film or series id.</param>
    /// <returns>The glossary, or null.</returns>
    public Glossary? Load(string key)
    {
        var path = Path.Combine(GlossaryFolder, Safe(key) + ".json");
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<Glossary>(File.ReadAllText(path)) : null;
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Saves a glossary.</summary>
    /// <param name="g">The glossary.</param>
    public void Save(Glossary g)
    {
        Directory.CreateDirectory(GlossaryFolder);
        var path = Path.Combine(GlossaryFolder, Safe(g.Key) + ".json");
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(g, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(path + ".tmp", path, true);
    }

    /// <summary>Builds (or reuses) the dossier of a film or episode.</summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="language">The language of the audio, for Wikipedia (ISO 639-1).</param>
    /// <param name="c">Settings.</param>
    /// <param name="refresh">Search again even if the glossary is recent.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The dossier.</returns>
    public async Task<Dossier> BuildAsync(BaseItem item, string language, PluginConfiguration c, bool refresh, CancellationToken ct)
    {
        var owner = Owner(item);
        var key = owner.Id.ToString("N");
        var g = Load(key) ?? new Glossary { Key = key };
        g.Title = owner.Name ?? string.Empty;
        var fresh = !refresh && g.Way == CurrentWay && g.Language == language && g.Updated > DateTime.UtcNow.AddDays(-30) && g.Found.Count > 0;
        var episodeTerms = new List<string>();
        var plot = item.Overview ?? string.Empty;
        if (!fresh)
        {
            var found = new List<string>();
            var sources = new List<string> { "Jellyfin" };
            var before = new List<string>();
            _unanswered = false;
            found.AddRange(PlotNames.Spoken(Characters(owner), language));
            g.Plot = Clip(owner.Overview ?? string.Empty, 600);
            found.AddRange(PlotNames.Find(g.Plot, 1));

            if (c.UseTvMaze && owner is Series series)
            {
                var tv = await Safe(() => TvMazeCastAsync(series, ct), "TVmaze").ConfigureAwait(false);
                if (tv.Count > 0)
                {
                    found.AddRange(PlotNames.Spoken(tv, language));
                    sources.Add("TVmaze");
                }
            }

            if (c.UseWikipedia)
            {
                var wiki = await Safe(() => WikipediaAsync(owner, language, ct), "Wikipedia").ConfigureAwait(false);
                if (wiki.Count > 0)
                {
                    found.AddRange(wiki);
                    sources.Add("Wikipedia (" + language + ")");
                }

                if (owner is not Series)
                {
                    // Who and what was named in the films before is named again, often without being in the new plot.
                    before = await Safe(() => BeforeAsync(owner, language, ct), "Wikipedia, films before").ConfigureAwait(false);
                    if (before.Count > 0)
                    {
                        sources.Add("Wikipedia (" + language + ", " + (language == "it" ? "film precedenti" : "films before") + ")");
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(c.TmdbKey))
            {
                var tmdb = await Safe(() => TmdbCastAsync(owner, c.TmdbKey, ct), "TMDB").ConfigureAwait(false);
                if (tmdb.Count > 0)
                {
                    found.AddRange(PlotNames.Spoken(tmdb, language));
                    sources.Add("TMDB");
                }
            }

            ct.ThrowIfCancellationRequested();
            var whole = !_unanswered;
            if (!whole && g.Way == CurrentWay && g.Language == language)
            {
                // No internet, or a site down: what was found before is still good.
                found.AddRange(g.Found);
                sources = sources.Concat(g.Sources).Distinct().ToList();
            }

            // The people who made it have their names in the article too, but nobody says them.
            var people = _library.GetPeople(owner).Select(p => p.Name).Where(n => !string.IsNullOrWhiteSpace(n)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var roles = _library.GetPeople(owner).Select(p => p.Role ?? string.Empty).ToList();
            g.Found = Tidy(found).Where(t => !t.Contains(' ', StringComparison.Ordinal) || roles.Any(r => r.Contains(t, StringComparison.OrdinalIgnoreCase)) || !people.Any(n => n.Contains(t, StringComparison.OrdinalIgnoreCase)))
                .Concat(Tidy(before)).Distinct(StringComparer.OrdinalIgnoreCase).Take(140).ToList();
            g.Sources = sources;
            g.Updated = whole ? DateTime.UtcNow : DateTime.UtcNow.AddDays(-30).AddHours(1); // looked for again soon
            g.Way = CurrentWay;
            g.Language = language;
            Save(g);
        }

        if (item is Episode)
        {
            episodeTerms.AddRange(PlotNames.Spoken(Characters(item), language));
            episodeTerms.AddRange(PlotNames.Find(plot, 1));
            if (c.UseTvMaze && item is Episode e && e.Series is { } s)
            {
                episodeTerms.AddRange(PlotNames.Spoken(await Safe(() => TvMazeEpisodeAsync(s, e, ct), "TVmaze").ConfigureAwait(false), language));
            }
        }

        return new Dossier(g, Tidy(episodeTerms).ToList(), Clip(string.IsNullOrWhiteSpace(plot) ? g.Plot : plot, 600));
    }

    private IEnumerable<string> Characters(BaseItem item)
    {
        foreach (var p in _library.GetPeople(item).Where(p => p.Type == PersonKind.Actor || p.Type == PersonKind.GuestStar).Take(40))
        {
            foreach (var t in Names(p.Role))
            {
                yield return t;
            }
        }
    }

    // "Daenerys Targaryen / Dany (voice)" -> "Daenerys Targaryen", "Daenerys", "Targaryen", "Dany".
    private static IEnumerable<string> Names(string? role)
    {
        if (string.IsNullOrWhiteSpace(role))
        {
            yield break;
        }

        var clean = Regex.Replace(role, @"\([^)]*\)", " ");
        foreach (var part in clean.Split(['/', ',', ';', '&'], StringSplitOptions.RemoveEmptyEntries))
        {
            var name = part.Trim().Trim('"', '\'');
            if (name.Length < 3 || name.Split(' ').Length > 4 || name.Equals("Himself", StringComparison.OrdinalIgnoreCase) || name.Equals("Herself", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Self", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Se stess", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            yield return name;
            foreach (var w in name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length >= 4 && char.IsUpper(w[0])))
            {
                yield return w;
            }
        }
    }

    private static IEnumerable<string> Tidy(IEnumerable<string> terms) => terms
        .Select(t => Regex.Replace(t ?? string.Empty, @"\s+", " ").Trim())
        .Where(t => t.Length >= 3 && t.Length <= 40)
        .GroupBy(t => t, StringComparer.OrdinalIgnoreCase)
        .OrderByDescending(gr => gr.Count())
        .Select(gr => gr.First());

    private async Task<List<string>> TvMazeCastAsync(Series series, CancellationToken ct)
    {
        var id = await TvMazeIdAsync(series, ct).ConfigureAwait(false);
        if (id is null)
        {
            return [];
        }

        using var doc = await GetJsonAsync("https://api.tvmaze.com/shows/" + id + "/cast", ct).ConfigureAwait(false);
        return doc.RootElement.EnumerateArray()
            .Select(x => x.TryGetProperty("character", out var ch) && ch.TryGetProperty("name", out var n) ? n.GetString() : null)
            .SelectMany(Names).ToList();
    }

    private async Task<List<string>> TvMazeEpisodeAsync(Series series, Episode ep, CancellationToken ct)
    {
        var id = await TvMazeIdAsync(series, ct).ConfigureAwait(false);
        if (id is null || ep.ParentIndexNumber is not int s || ep.IndexNumber is not int n)
        {
            return [];
        }

        using var e = await GetJsonAsync("https://api.tvmaze.com/shows/" + id + "/episodebynumber?season=" + s + "&number=" + n, ct).ConfigureAwait(false);
        var list = new List<string>();
        if (e.RootElement.TryGetProperty("summary", out var sum) && sum.GetString() is { } html)
        {
            list.AddRange(PlotNames.Find(Html.Replace(html, " "), 1));
        }

        if (e.RootElement.TryGetProperty("id", out var eid))
        {
            using var guests = await GetJsonAsync("https://api.tvmaze.com/episodes/" + eid.GetInt32() + "/guestcast", ct).ConfigureAwait(false);
            list.AddRange(guests.RootElement.EnumerateArray().Select(x => x.TryGetProperty("character", out var ch) && ch.TryGetProperty("name", out var nm) ? nm.GetString() : null).SelectMany(Names));
        }

        return list;
    }

    private async Task<int?> TvMazeIdAsync(Series series, CancellationToken ct)
    {
        var ids = series.ProviderIds ?? new Dictionary<string, string>();
        foreach (var (prov, param) in new[] { ("Tvdb", "thetvdb"), ("Imdb", "imdb") })
        {
            if (ids.TryGetValue(prov, out var v) && !string.IsNullOrWhiteSpace(v))
            {
                try
                {
                    using var doc = await GetJsonAsync("https://api.tvmaze.com/lookup/shows?" + param + "=" + Uri.EscapeDataString(v), ct).ConfigureAwait(false);
                    return doc.RootElement.GetProperty("id").GetInt32();
                }
                catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException)
                {
                }
            }
        }

        try
        {
            using var doc = await GetJsonAsync("https://api.tvmaze.com/singlesearch/shows?q=" + Uri.EscapeDataString(series.Name ?? string.Empty), ct).ConfigureAwait(false);
            return doc.RootElement.GetProperty("id").GetInt32();
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    // Wikipedia in the language of the audio: for dubbed films it has the dubbed names (Silente, not Dumbledore).
    private async Task<List<string>> WikipediaAsync(BaseItem owner, string language, CancellationToken ct)
    {
        var lang = string.IsNullOrEmpty(language) ? "en" : language;
        var site = "https://" + lang + ".wikipedia.org/w/api.php?action=query&format=json&";

        // The very page of this title, by its IMDb or TMDB id; a search by name only when Wikidata doesn't have it.
        var title = await PageTitleAsync(owner, lang, ct).ConfigureAwait(false);
        if (string.IsNullOrEmpty(title))
        {
            var kind = owner is Series ? (lang == "it" ? "serie televisiva" : "TV series") : "film";
            var query = (owner.Name ?? string.Empty) + " " + (owner.ProductionYear?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty) + " " + kind;
            using var search = await GetJsonAsync(site + "list=search&srlimit=1&srsearch=" + Uri.EscapeDataString(query), ct).ConfigureAwait(false);
            var hits = search.RootElement.GetProperty("query").GetProperty("search");
            if (hits.GetArrayLength() == 0)
            {
                return [];
            }

            title = hits[0].GetProperty("title").GetString() ?? string.Empty;
        }

        return PlotNames.FromArticle(await ArticleAsync(lang, title, ct).ConfigureAwait(false)).Take(80).ToList();
    }

    // The whole article: asked for a number of characters, Wikipedia gives at most 1200, not even the plot.
    private async Task<string> ArticleAsync(string lang, string title, CancellationToken ct)
    {
        using var page = await GetJsonAsync("https://" + lang + ".wikipedia.org/w/api.php?action=query&format=json&prop=extracts&explaintext=1&redirects=1&titles=" + Uri.EscapeDataString(title), ct).ConfigureAwait(false);
        var text = string.Empty;
        foreach (var p in page.RootElement.GetProperty("query").GetProperty("pages").EnumerateObject())
        {
            text = p.Value.TryGetProperty("extract", out var ex) ? ex.GetString() ?? string.Empty : string.Empty;
        }

        return Clip(text, 200_000);
    }

    /// <summary>Names from the films this one follows (Wikidata's "follows"), the nearest first: characters, and what their plots name more than once.</summary>
    private async Task<List<string>> BeforeAsync(BaseItem owner, string language, CancellationToken ct)
    {
        var lang = string.IsNullOrEmpty(language) ? "en" : language;
        var names = new List<string>();
        var seen = await EntitiesAsync(owner, ct).ConfigureAwait(false);
        var film = seen.FirstOrDefault();
        for (var i = 0; i < FilmsBefore && film is not null; i++)
        {
            film = (await ClaimsAsync(film, "P155", ct, "P179").ConfigureAwait(false)).FirstOrDefault(f => !seen.Contains(f));
            if (film is null)
            {
                break;
            }

            seen.Add(film);
            if (await PageOfAsync(film, lang, ct).ConfigureAwait(false) is { Length: > 0 } title)
            {
                names.AddRange(PlotNames.FromArticle(await ArticleAsync(lang, title, ct).ConfigureAwait(false), 2).Take(40));
            }
        }

        return names;
    }

    private async Task<string?> PageOfAsync(string id, string lang, CancellationToken ct)
    {
        using var doc = await GetJsonAsync("https://www.wikidata.org/w/api.php?action=wbgetentities&format=json&props=sitelinks&sitefilter=" + lang + "wiki&ids=" + id, ct).ConfigureAwait(false);
        return doc.RootElement.TryGetProperty("entities", out var all) && all.TryGetProperty(id, out var e)
            && e.TryGetProperty("sitelinks", out var links) && links.ValueKind == JsonValueKind.Object && links.TryGetProperty(lang + "wiki", out var link)
            ? link.GetProperty("title").GetString() : null;
    }

    private async Task<string?> PageTitleAsync(BaseItem owner, string lang, CancellationToken ct)
    {
        try
        {
            foreach (var id in await EntitiesAsync(owner, ct).ConfigureAwait(false))
            {
                if (await PageOfAsync(id, lang, ct).ConfigureAwait(false) is { Length: > 0 } page)
                {
                    return page;
                }
            }
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            _logger.LogDebug("Scribe: page not found through Wikidata: {Message}", e.Message);
        }

        return null;
    }

    /// <summary>What Wikidata calls a title ("Q…"), by its IMDb id, then its TMDB id.</summary>
    private async Task<List<string>> EntitiesAsync(BaseItem owner, CancellationToken ct)
    {
        var ids = owner.ProviderIds ?? new Dictionary<string, string>();
        var queries = new List<string>();
        if (ids.TryGetValue("Imdb", out var imdb) && Regex.IsMatch(imdb ?? string.Empty, "^tt[0-9]+$"))
        {
            queries.Add("haswbstatement:P345=" + imdb);
        }

        if (ids.TryGetValue("Tmdb", out var tmdb) && Regex.IsMatch(tmdb ?? string.Empty, "^[0-9]+$"))
        {
            queries.Add("haswbstatement:" + (owner is Series ? "P4983=" : "P4947=") + tmdb);
        }

        var found = new List<string>();
        foreach (var q in queries)
        {
            using var hitsDoc = await GetJsonAsync("https://www.wikidata.org/w/api.php?action=query&format=json&list=search&srlimit=1&srsearch=" + Uri.EscapeDataString(q), ct).ConfigureAwait(false);
            var hits = hitsDoc.RootElement.GetProperty("query").GetProperty("search");
            if (hits.GetArrayLength() > 0 && hits[0].GetProperty("title").GetString() is { } id && Regex.IsMatch(id, "^Q[0-9]+$") && !found.Contains(id))
            {
                found.Add(id);
            }
        }

        return found;
    }

    private async Task<List<string>> TmdbCastAsync(BaseItem owner, string key, CancellationToken ct)
    {
        if (owner.ProviderIds is null || !owner.ProviderIds.TryGetValue("Tmdb", out var id) || string.IsNullOrWhiteSpace(id))
        {
            return [];
        }

        var url = owner is Series
            ? "https://api.themoviedb.org/3/tv/" + id + "/aggregate_credits?api_key=" + Uri.EscapeDataString(key.Trim())
            : "https://api.themoviedb.org/3/movie/" + id + "/credits?api_key=" + Uri.EscapeDataString(key.Trim());
        using var doc = await GetJsonAsync(url, ct).ConfigureAwait(false);
        var list = new List<string>();
        foreach (var p in doc.RootElement.GetProperty("cast").EnumerateArray().Take(60))
        {
            if (p.TryGetProperty("character", out var ch))
            {
                list.AddRange(Names(ch.GetString()));
            }
            else if (p.TryGetProperty("roles", out var roles))
            {
                list.AddRange(roles.EnumerateArray().SelectMany(r => Names(r.TryGetProperty("character", out var c2) ? c2.GetString() : null)));
            }
        }

        return list;
    }

    /// <summary>
    /// The language a film or series was shot in, from Wikidata ("original language of film or TV show"), found by
    /// its IMDb or TMDB id. No account or key; null when Wikidata doesn't know or can't be reached.
    /// </summary>
    /// <param name="item">Film or episode.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>ISO 639-1 code, or null.</returns>
    public async Task<string?> OriginalLanguageAsync(BaseItem item, CancellationToken ct)
    {
        var owner = item is Episode ep && ep.Series is { } series ? series : item;
        try
        {
            foreach (var qid in await EntitiesAsync(owner, ct).ConfigureAwait(false))
            {
                var langId = (await ClaimsAsync(qid, "P364", ct).ConfigureAwait(false)).FirstOrDefault();
                if (langId is null)
                {
                    continue;
                }

                var code = (await ClaimsAsync(langId, "P218", ct).ConfigureAwait(false)).FirstOrDefault();
                if (!string.IsNullOrEmpty(code))
                {
                    return code;
                }
            }
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or TaskCanceledException)
        {
            _logger.LogDebug("Scribe: original language not found on Wikidata: {Message}", e.Message);
        }

        return null;
    }

    private async Task<List<string>> ClaimsAsync(string? entity, string property, CancellationToken ct, string? within = null)
    {
        var list = new List<string>();
        if (string.IsNullOrEmpty(entity) || !Regex.IsMatch(entity, "^Q[0-9]+$"))
        {
            return list;
        }

        using var doc = await GetJsonAsync("https://www.wikidata.org/wiki/Special:EntityData/" + entity + ".json", ct).ConfigureAwait(false);
        if (!doc.RootElement.GetProperty("entities").TryGetProperty(entity, out var e) || !e.TryGetProperty("claims", out var claims))
        {
            return list;
        }

        void Add(JsonElement snak)
        {
            if (snak.TryGetProperty("datavalue", out var dv) && dv.TryGetProperty("value", out var value)
                && (value.ValueKind == JsonValueKind.String ? value.GetString() : value.ValueKind == JsonValueKind.Object && value.TryGetProperty("id", out var id) ? id.GetString() : null) is { Length: > 0 } text)
            {
                list.Add(text);
            }
        }

        if (claims.TryGetProperty(property, out var values))
        {
            foreach (var v in values.EnumerateArray())
            {
                if (v.TryGetProperty("mainsnak", out var snak))
                {
                    Add(snak);
                }
            }
        }

        // Said beside another fact: "part of the Dune films, follows Dune".
        if (within is not null && claims.TryGetProperty(within, out var facts))
        {
            foreach (var fact in facts.EnumerateArray())
            {
                if (fact.TryGetProperty("qualifiers", out var q) && q.TryGetProperty(property, out var beside))
                {
                    foreach (var snak in beside.EnumerateArray())
                    {
                        Add(snak);
                    }
                }
            }
        }

        return list;
    }

    private async Task<JsonDocument> GetJsonAsync(string url, CancellationToken ct)
    {
        using var client = _http.CreateClient("Scribe");
        client.Timeout = TimeSpan.FromSeconds(20);
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.UserAgent.ParseAdd("Jellyfin-Scribe/1.0 (+https://github.com/Devengreys25/jellyfin-reef)");
        using var res = await client.SendAsync(req, ct).ConfigureAwait(false);
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
    }

    private async Task<List<string>> Safe(Func<Task<List<string>>> f, string source)
    {
        try
        {
            return await f().ConfigureAwait(false);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or TaskCanceledException)
        {
            _logger.LogDebug("Scribe: {Source} not available: {Message}", source, e.Message);

            // "Not found" or "wrong key" is an answer; no answer at all, or "later", is not.
            _unanswered |= e is not HttpRequestException { StatusCode: >= System.Net.HttpStatusCode.BadRequest and < System.Net.HttpStatusCode.InternalServerError and not System.Net.HttpStatusCode.RequestTimeout and not System.Net.HttpStatusCode.TooManyRequests };
            return [];
        }
    }

    private static string Clip(string s, int n) => s.Length > n ? s[..n] : s;

    private static string Safe(string key) => new string(key.Where(char.IsLetterOrDigit).ToArray());
}
