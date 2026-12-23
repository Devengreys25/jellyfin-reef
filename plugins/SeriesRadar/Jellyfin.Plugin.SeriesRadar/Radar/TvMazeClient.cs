using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SeriesRadar.Radar;

/// <summary>A show as TVmaze describes it.</summary>
public sealed class TvShow
{
    /// <summary>Gets or sets the TVmaze id.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the status (Running, Ended, To Be Determined, In Development...).</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Gets or sets the first-air date.</summary>
    public DateTime? Premiered { get; set; }

    /// <summary>Gets or sets the network or streaming service.</summary>
    public string Network { get; set; } = string.Empty;

    /// <summary>Gets or sets the TVmaze page.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>Gets or sets "web" for a streaming service, "tv" for a TV channel.</summary>
    public string NetworkKind { get; set; } = string.Empty;

    /// <summary>Gets or sets the channel's country code (empty for worldwide streaming).</summary>
    public string Country { get; set; } = string.Empty;

    /// <summary>Gets or sets the episodes.</summary>
    public List<TvEpisode> Episodes { get; set; } = new();

    /// <summary>Gets or sets the seasons.</summary>
    public List<TvSeason> Seasons { get; set; } = new();
}

/// <summary>An episode as TVmaze describes it.</summary>
public sealed class TvEpisode
{
    /// <summary>Gets or sets the season.</summary>
    public int Season { get; set; }

    /// <summary>Gets or sets the number (null for specials).</summary>
    public int? Number { get; set; }

    /// <summary>Gets or sets the title.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets when it airs (UTC), if known.</summary>
    public DateTime? Airs { get; set; }

    /// <summary>Gets or sets TVmaze's type (regular, significant_special, insignificant_special).</summary>
    public string Type { get; set; } = "regular";
}

/// <summary>A season as TVmaze describes it.</summary>
public sealed class TvSeason
{
    /// <summary>Gets or sets the number.</summary>
    public int Number { get; set; }

    /// <summary>Gets or sets the premiere date, if known.</summary>
    public DateTime? Premiere { get; set; }

    /// <summary>Gets or sets the number of episodes announced, if known.</summary>
    public int? EpisodeOrder { get; set; }
}

/// <summary>A possible match for a series.</summary>
/// <param name="Id">TVmaze id.</param>
/// <param name="Name">Name.</param>
/// <param name="Year">First-air year.</param>
/// <param name="Network">Network.</param>
/// <param name="Url">TVmaze page.</param>
public sealed record TvCandidate(int Id, string Name, int? Year, string Network, string Url);

/// <summary>
/// Talks to the public TVmaze API (no key; data under CC BY-SA 4.0, credited on the page).
/// It goes slowly on purpose: TVmaze allows about 20 calls every 10 seconds.
/// </summary>
public class TvMazeClient
{
    private const string Base = "https://api.tvmaze.com";
    private static readonly TimeSpan Gap = TimeSpan.FromMilliseconds(600);
    private readonly IHttpClientFactory _http;
    private readonly ILogger<TvMazeClient> _logger;
    private readonly SemaphoreSlim _one = new(1, 1);
    private DateTime _last = DateTime.MinValue;

    /// <summary>Gets or sets how many questions in a row got no answer at all.</summary>
    public int Unanswered { get; set; }

    /// <summary>Initializes a new instance of the <see cref="TvMazeClient"/> class.</summary>
    /// <param name="http">HTTP client factory.</param>
    /// <param name="logger">Logger.</param>
    public TvMazeClient(IHttpClientFactory http, ILogger<TvMazeClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    /// <summary>Finds a show by TheTVDB or IMDb id.</summary>
    /// <param name="tvdb">TheTVDB id.</param>
    /// <param name="imdb">IMDb id.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>The TVmaze id, or null.</returns>
    public async Task<int?> LookupAsync(string? tvdb, string? imdb, CancellationToken cancellationToken)
    {
        foreach (var (key, value) in new[] { ("thetvdb", tvdb), ("imdb", imdb) })
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            using var doc = await GetAsync("/lookup/shows?" + key + "=" + Uri.EscapeDataString(value.Trim()), cancellationToken).ConfigureAwait(false);
            if (doc is not null && doc.RootElement.TryGetProperty("id", out var id))
            {
                return id.GetInt32();
            }
        }

        return null;
    }

    /// <summary>Searches shows by name.</summary>
    /// <param name="name">The name.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>Candidates, best first.</returns>
    public async Task<List<TvCandidate>> SearchAsync(string name, CancellationToken cancellationToken)
    {
        var list = new List<TvCandidate>();
        using var doc = await GetAsync("/search/shows?q=" + Uri.EscapeDataString(name), cancellationToken).ConfigureAwait(false);
        if (doc is null || doc.RootElement.ValueKind != JsonValueKind.Array)
        {
            return list;
        }

        foreach (var hit in doc.RootElement.EnumerateArray())
        {
            if (hit.TryGetProperty("show", out var show))
            {
                var s = ParseShow(show);
                list.Add(new TvCandidate(s.Id, s.Name, s.Premiered?.Year, s.Network, s.Url));
            }
        }

        return list;
    }

    /// <summary>Gets a show with all its episodes and seasons.</summary>
    /// <param name="id">TVmaze id.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>The show, or null if TVmaze doesn't have it.</returns>
    public async Task<TvShow?> ShowAsync(int id, CancellationToken cancellationToken)
    {
        TvShow show;
        using (var doc = await GetAsync("/shows/" + id.ToString(CultureInfo.InvariantCulture) + "?embed=episodes", cancellationToken).ConfigureAwait(false))
        {
            if (doc is null)
            {
                return null;
            }

            show = ParseShow(doc.RootElement);
            if (doc.RootElement.TryGetProperty("_embedded", out var emb) && emb.TryGetProperty("episodes", out var eps))
            {
                foreach (var e in eps.EnumerateArray())
                {
                    show.Episodes.Add(new TvEpisode
                    {
                        Season = e.TryGetProperty("season", out var sn) && sn.ValueKind == JsonValueKind.Number ? sn.GetInt32() : 0,
                        Number = e.TryGetProperty("number", out var n) && n.ValueKind == JsonValueKind.Number ? n.GetInt32() : null,
                        Name = Str(e, "name"),
                        Airs = Stamp(e),
                        Type = string.IsNullOrEmpty(Str(e, "type")) ? "regular" : Str(e, "type")
                    });
                }
            }
        }

        using (var doc = await GetAsync("/shows/" + id.ToString(CultureInfo.InvariantCulture) + "/seasons", cancellationToken).ConfigureAwait(false))
        {
            if (doc is not null && doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var s in doc.RootElement.EnumerateArray())
                {
                    show.Seasons.Add(new TvSeason
                    {
                        Number = s.TryGetProperty("number", out var n) && n.ValueKind == JsonValueKind.Number ? n.GetInt32() : 0,
                        Premiere = Date(Str(s, "premiereDate")),
                        EpisodeOrder = s.TryGetProperty("episodeOrder", out var o) && o.ValueKind == JsonValueKind.Number ? o.GetInt32() : null
                    });
                }
            }
        }

        return show;
    }

    private static TvShow ParseShow(JsonElement s)
    {
        string network = string.Empty, kind = string.Empty, country = string.Empty;
        foreach (var key in new[] { "webChannel", "network" })
        {
            if (s.TryGetProperty(key, out var n) && n.ValueKind == JsonValueKind.Object)
            {
                network = Str(n, "name");
                kind = key == "webChannel" ? "web" : "tv";
                if (n.TryGetProperty("country", out var c) && c.ValueKind == JsonValueKind.Object)
                {
                    country = Str(c, "code");
                }

                break;
            }
        }

        return new TvShow
        {
            Id = s.TryGetProperty("id", out var id) ? id.GetInt32() : 0,
            Name = Str(s, "name"),
            Status = Str(s, "status"),
            Premiered = Date(Str(s, "premiered")),
            Network = network,
            NetworkKind = kind,
            Country = country,
            Url = Str(s, "url")
        };
    }

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : string.Empty;

    private static DateTime? Date(string s) =>
        DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d) ? d : null;

    private static DateTime? Stamp(JsonElement e)
    {
        var stamp = Str(e, "airstamp");
        if (DateTimeOffset.TryParse(stamp, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
        {
            return dto.UtcDateTime;
        }

        return Date(Str(e, "airdate"));
    }

    private async Task<JsonDocument?> GetAsync(string path, CancellationToken cancellationToken)
    {
        await _one.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            for (var attempt = 0; attempt < 4; attempt++)
            {
                var wait = _last + Gap - DateTime.UtcNow;
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, cancellationToken).ConfigureAwait(false);
                }

                _last = DateTime.UtcNow;
                var client = _http.CreateClient("SeriesRadar");
                client.Timeout = TimeSpan.FromSeconds(30);
                using var request = new HttpRequestMessage(HttpMethod.Get, Base + path);
                request.Headers.UserAgent.ParseAdd("Jellyfin-SeriesRadar/1.0 (+https://github.com/Devengreys25/jellyfin-reef/tree/main/plugins/SeriesRadar)");
                Unanswered++;
                using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
                Unanswered = 0;
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return null;
                }

                if ((int)response.StatusCode == 429)
                {
                    _logger.LogInformation("Series Radar: TVmaze asks to slow down, waiting");
                    await Task.Delay(TimeSpan.FromSeconds(10 * (attempt + 1)), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                response.EnsureSuccessStatusCode();
                var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                return await JsonDocument.ParseAsync(stream, default, cancellationToken).ConfigureAwait(false);
            }

            throw new HttpRequestException("TVmaze kept answering 429");
        }
        finally
        {
            _one.Release();
        }
    }
}
