using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SeriesRadar.Configuration;
using Jellyfin.Plugin.SeriesRadar.Data;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SeriesRadar.Radar;

/// <summary>The outcome of a request.</summary>
/// <param name="Ok">Whether it went through.</param>
/// <param name="Code">A short code the page turns into text: sent, none_missing, not_in_sonarr, no_tvdb, no_tmdb, not_set, error.</param>
/// <param name="Count">How many episodes (Sonarr) or seasons (Jellyseerr) were requested.</param>
/// <param name="Detail">Details for errors.</param>
public sealed record RequestResult(bool Ok, string Code, int Count = 0, string Detail = "");

/// <summary>Asks Sonarr or Jellyseerr for the episodes you're missing.</summary>
public class RequestService
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private readonly IHttpClientFactory _http;
    private readonly RadarStore _store;
    private readonly SeriesReader _reader;
    private readonly ILogger<RequestService> _logger;

    /// <summary>Initializes a new instance of the <see cref="RequestService"/> class.</summary>
    /// <param name="http">HTTP clients.</param>
    /// <param name="store">The store.</param>
    /// <param name="reader">Reads Jellyfin's series.</param>
    /// <param name="logger">Logger.</param>
    public RequestService(IHttpClientFactory http, RadarStore store, SeriesReader reader, ILogger<RequestService> logger)
    {
        _http = http;
        _store = store;
        _reader = reader;
        _logger = logger;
    }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    /// <summary>Gets where requests go, or "none".</summary>
    public static string Target
    {
        get
        {
            var c = Config;
            return c.RequestTarget switch
            {
                "sonarr" when !string.IsNullOrWhiteSpace(c.SonarrUrl) && !string.IsNullOrWhiteSpace(c.SonarrApiKey) => "sonarr",
                "jellyseerr" when !string.IsNullOrWhiteSpace(c.JellyseerrUrl) && !string.IsNullOrWhiteSpace(c.JellyseerrApiKey) => "jellyseerr",
                _ => "none",
            };
        }
    }

    /// <summary>Requests the missing episodes of a series: all, one season, or one episode.</summary>
    /// <param name="seriesId">Jellyfin series id.</param>
    /// <param name="season">Only this season (null: all).</param>
    /// <param name="episode">Only this episode of the season (null: all missing ones).</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The outcome.</returns>
    public async Task<RequestResult> RequestAsync(string seriesId, int? season, int? episode, CancellationToken ct)
    {
        var target = Target;
        if (target == "none")
        {
            return new RequestResult(false, "not_set");
        }

        var missing = Missing(seriesId, season, episode);
        if (missing.Count == 0)
        {
            return new RequestResult(false, "none_missing");
        }

        try
        {
            return target == "sonarr" ? await SonarrAsync(seriesId, missing, ct).ConfigureAwait(false) : await JellyseerrAsync(seriesId, missing, ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            _logger.LogWarning("Series Radar: request to {Target} failed: {Message}", target, e.Message);
            return new RequestResult(false, "error", 0, e.Message);
        }
    }

    /// <summary>Checks the address and key.</summary>
    /// <param name="target">sonarr or jellyseerr.</param>
    /// <param name="url">Address.</param>
    /// <param name="key">API key.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The outcome, with the version or the error.</returns>
    public async Task<RequestResult> TestAsync(string target, string url, string key, CancellationToken ct)
    {
        try
        {
            using var client = Client(url, key);
            var path = target == "sonarr" ? "api/v3/system/status" : "api/v1/auth/me";
            using var res = await client.GetAsync(path, ct).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode)
            {
                return new RequestResult(false, "error", 0, ((int)res.StatusCode).ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + res.ReasonPhrase);
            }

            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
            var version = doc.RootElement.TryGetProperty("version", out var v) ? v.GetString() ?? string.Empty : string.Empty;
            var who = doc.RootElement.TryGetProperty("displayName", out var n) ? n.GetString() ?? string.Empty : string.Empty;
            return new RequestResult(true, "ok", 0, target == "sonarr" ? "Sonarr " + version : who);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or UriFormatException or InvalidOperationException)
        {
            return new RequestResult(false, "error", 0, e.Message);
        }
    }

    /// <summary>The (season, episode) you're missing, from the last analysis.</summary>
    private List<(int Season, int Episode)> Missing(string seriesId, int? season, int? episode)
    {
        var s = _store.Get(seriesId);
        if (s is null || string.IsNullOrEmpty(s.Analysis))
        {
            return [];
        }

        var a = JsonSerializer.Deserialize<Analysis>(s.Analysis);
        if (a is null)
        {
            return [];
        }

        return a.Grid
            .Where(g => season is null || g.N == season)
            .SelectMany(g => g.Eps.Where(e => (e.S == "missing" || e.S == "new") && (episode is null || e.E == episode)).Select(e => (g.N, e.E)))
            .ToList();
    }

    private HttpClient Client(string url, string key)
    {
        var client = _http.CreateClient("SeriesRadarRequests");
        client.BaseAddress = new Uri(url.Trim().TrimEnd('/') + "/");
        client.Timeout = TimeSpan.FromSeconds(20);
        client.DefaultRequestHeaders.Add("X-Api-Key", key.Trim());
        return client;
    }

    private sealed class SonarrSeries
    {
        public int Id { get; set; }
    }

    private sealed class SonarrEpisode
    {
        public int Id { get; set; }

        public int SeasonNumber { get; set; }

        public int EpisodeNumber { get; set; }

        public bool HasFile { get; set; }
    }

    private async Task<RequestResult> SonarrAsync(string seriesId, List<(int Season, int Episode)> missing, CancellationToken ct)
    {
        var tvdb = _reader.Ids(seriesId).Tvdb;
        if (string.IsNullOrEmpty(tvdb))
        {
            return new RequestResult(false, "no_tvdb");
        }

        var c = Config;
        using var client = Client(c.SonarrUrl, c.SonarrApiKey);
        var series = await client.GetFromJsonAsync<List<SonarrSeries>>("api/v3/series?tvdbId=" + Uri.EscapeDataString(tvdb), Json, ct).ConfigureAwait(false);
        if (series is null || series.Count == 0)
        {
            return new RequestResult(false, "not_in_sonarr");
        }

        var eps = await client.GetFromJsonAsync<List<SonarrEpisode>>("api/v3/episode?seriesId=" + series[0].Id, Json, ct).ConfigureAwait(false) ?? [];
        var want = missing.ToHashSet();
        var ids = eps.Where(e => !e.HasFile && want.Contains((e.SeasonNumber, e.EpisodeNumber))).Select(e => e.Id).ToList();
        if (ids.Count == 0)
        {
            return new RequestResult(false, "none_missing");
        }

        using (var monitor = await client.PutAsJsonAsync("api/v3/episode/monitor", new { episodeIds = ids, monitored = true }, ct).ConfigureAwait(false))
        {
            monitor.EnsureSuccessStatusCode();
        }

        using (var search = await client.PostAsJsonAsync("api/v3/command", new { name = "EpisodeSearch", episodeIds = ids }, ct).ConfigureAwait(false))
        {
            search.EnsureSuccessStatusCode();
        }

        return new RequestResult(true, "sent", ids.Count);
    }

    private async Task<RequestResult> JellyseerrAsync(string seriesId, List<(int Season, int Episode)> missing, CancellationToken ct)
    {
        var ids = _reader.AllIds(seriesId);
        if (!ids.TryGetValue("Tmdb", out var tmdbText) || !int.TryParse(tmdbText, out var tmdb))
        {
            return new RequestResult(false, "no_tmdb");
        }

        // Jellyseerr asks for whole seasons
        var seasons = missing.Select(m => m.Season).Where(n => n > 0).Distinct().OrderBy(n => n).ToList();
        if (seasons.Count == 0)
        {
            return new RequestResult(false, "none_missing");
        }

        var c = Config;
        using var client = Client(c.JellyseerrUrl, c.JellyseerrApiKey);
        using var res = await client.PostAsJsonAsync("api/v1/request", new { mediaType = "tv", mediaId = tmdb, seasons }, ct).ConfigureAwait(false);
        if (!res.IsSuccessStatusCode)
        {
            var body = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            return new RequestResult(false, "error", 0, ((int)res.StatusCode).ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + (body.Length > 200 ? body[..200] : body));
        }

        return new RequestResult(true, "sent", seasons.Count);
    }
}
