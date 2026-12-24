using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SeriesRadar.Configuration;
using Jellyfin.Plugin.SeriesRadar.Data;
using Microsoft.Extensions.Logging;
using Reef.Shared;

namespace Jellyfin.Plugin.SeriesRadar.Radar;

/// <summary>Something new about a followed series.</summary>
/// <param name="Kind">episode, season (announced, or with a new date) or ended.</param>
/// <param name="Name">The series.</param>
/// <param name="Season">Season.</param>
/// <param name="Episode">Episode, or 0.</param>
/// <param name="Title">Episode title.</param>
/// <param name="Date">When it came out or comes out.</param>
/// <param name="Network">Channel or service.</param>
public sealed record NewsItem(string Kind, string Name, int Season, int Episode, string Title, DateTime? Date, string Network);

/// <summary>What the notifications have already told of a series.</summary>
public sealed class ToldNews
{
    /// <summary>Gets or sets the episodes out in the last months ("2-7").</summary>
    public List<string> Out { get; set; } = new();

    /// <summary>Gets or sets the season announced, or 0.</summary>
    public int Season { get; set; }

    /// <summary>Gets or sets its date.</summary>
    public DateTime? Premiere { get; set; }

    /// <summary>Gets or sets a value indicating whether it was told that the series ended.</summary>
    public bool Ended { get; set; }

    /// <summary>Whether another says the same.</summary>
    /// <param name="other">The other.</param>
    /// <returns>True if so.</returns>
    public bool Same(ToldNews? other) => other is not null && Season == other.Season && Premiere == other.Premiere && Ended == other.Ended && Out.SequenceEqual(other.Out);
}

/// <summary>
/// Tells what changed after an update: episodes just out that you don't have, seasons announced or dated, series that
/// ended. One message for each update, on Telegram, Discord or ntfy; what couldn't be sent goes with the next one.
/// </summary>
public class RadarNews
{
    private const string Waiting = "news_waiting";
    private const int MostWaiting = 200;

    // Longer than an episode can stay "new" (120 days in the settings).
    private const int Memory = 130;
    private readonly IHttpClientFactory _http;
    private readonly RadarStore _store;
    private readonly ILogger<RadarNews> _logger;

    /// <summary>Initializes a new instance of the <see cref="RadarNews"/> class.</summary>
    /// <param name="http">HTTP clients.</param>
    /// <param name="store">The store.</param>
    /// <param name="logger">Logger.</param>
    public RadarNews(IHttpClientFactory http, RadarStore store, ILogger<RadarNews> logger)
    {
        _http = http;
        _store = store;
        _logger = logger;
    }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    /// <summary>Whether there is somewhere to send news to.</summary>
    /// <param name="c">Settings.</param>
    /// <returns>True if so.</returns>
    public static bool On(PluginConfiguration c) => Channels(c).Count > 0;

    /// <summary>What there is to tell of a series now.</summary>
    /// <param name="a">The analysis.</param>
    /// <returns>The state to remember.</returns>
    public static ToldNews Snapshot(Analysis a)
    {
        var now = DateTime.UtcNow;
        return new ToldNews
        {
            Out = (a.Show?.Episodes ?? new()).Where(e => e.Number is not null && e.Airs <= now && e.Airs > now.AddDays(-Memory)).Select(e => Key(e.Season, e.Number!.Value)).Distinct().Order(StringComparer.Ordinal).ToList(),
            Season = a.UpcomingSeason ?? 0,
            Premiere = a.UpcomingPremiere,
            Ended = a.Ended,
        };
    }

    /// <summary>
    /// What is new for a series since what was last told. Nothing the first time: everything would be news. It doesn't
    /// look at the analysis before this one, which is redone also when the library or the settings change.
    /// </summary>
    /// <param name="name">The series.</param>
    /// <param name="network">Channel or service.</param>
    /// <param name="a">The analysis.</param>
    /// <param name="c">What to tell.</param>
    /// <returns>The news.</returns>
    public static List<NewsItem> Changes(string name, string network, Analysis a, PluginConfiguration c)
    {
        var news = new List<NewsItem>();
        if (a.Told is not { } told)
        {
            return news;
        }

        if (c.NotifyEpisodes)
        {
            news.AddRange(a.New.Where(e => !told.Out.Contains(Key(e.Season, e.Number))).Select(e => new NewsItem("episode", name, e.Season, e.Number, e.Name, e.Airs, network)));
        }

        if (c.NotifySeasons && a.UpcomingSeason is int season && (season > told.Season || (season == told.Season && a.UpcomingPremiere is { } date && told.Premiere?.Date != date.Date)))
        {
            news.Add(new NewsItem("season", name, season, 0, string.Empty, a.UpcomingPremiere, network));
        }

        if (c.NotifyEnded && a.Ended && !told.Ended)
        {
            news.Add(new NewsItem("ended", name, 0, 0, string.Empty, null, network));
        }

        return news;
    }

    /// <summary>Sends the news of an update, with what was left from the last one.</summary>
    /// <param name="news">The news.</param>
    /// <returns>A task.</returns>
    public async Task SendAsync(List<NewsItem> news)
    {
        var c = Config;
        if (!On(c))
        {
            _store.SetMeta(Waiting, string.Empty);
            return;
        }

        // Each channel has its own list of what is still to say: one that doesn't work gets it later, and the others
        // don't hear the same things again meanwhile.
        var left = Left();
        var still = new Dictionary<string, List<NewsItem>>(StringComparer.Ordinal);
        foreach (var channel in Channels(c))
        {
            var mine = (left.TryGetValue(channel.Name, out var old) ? old : []).Concat(news).ToList();
            if (mine.Count > 0 && await SendOneAsync(channel, Title(c), Text(mine, c, DateTime.Now)).ConfigureAwait(false) is not null)
            {
                still[channel.Name] = mine.TakeLast(MostWaiting).ToList();
            }
        }

        _store.SetMeta(Waiting, still.Count == 0 ? string.Empty : JsonSerializer.Serialize(still));
    }

    /// <summary>Sends a test message.</summary>
    /// <param name="c">The channels, as they are on the page now.</param>
    /// <returns>What went wrong on each channel; empty when all is well.</returns>
    public async Task<List<string>> TestAsync(PluginConfiguration c)
    {
        var failed = new List<string>();
        foreach (var channel in Channels(c))
        {
            if (await SendOneAsync(channel, Title(c), Italian(c) ? "Messaggio di prova: le notifiche di Series Radar arrivano qui." : "Test message: Series Radar's notifications arrive here.").ConfigureAwait(false) is { } problem)
            {
                failed.Add(problem);
            }
        }

        return failed;
    }

    private static string Key(int season, int episode) => season.ToString(CultureInfo.InvariantCulture) + "-" + episode.ToString(CultureInfo.InvariantCulture);

    private Dictionary<string, List<NewsItem>> Left()
    {
        try
        {
            return _store.GetMeta(Waiting) is { Length: > 0 } json ? JsonSerializer.Deserialize<Dictionary<string, List<NewsItem>>>(json) ?? [] : [];
        }
        catch (JsonException)
        {
            // 1.0.10 kept a single list for every channel.
            return [];
        }
    }

    private static bool Italian(PluginConfiguration c) => c.Language == "it" || (c.Language != "en" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "it");

    private static string Title(PluginConfiguration c) => Italian(c) ? "Series Radar: novità sulle tue serie" : "Series Radar: news about your series";

    /// <summary>The message.</summary>
    /// <param name="news">The news.</param>
    /// <param name="c">Settings (language).</param>
    /// <param name="today">Today, on the server.</param>
    /// <returns>Plain text.</returns>
    public static string Text(IReadOnlyList<NewsItem> news, PluginConfiguration c, DateTime today)
    {
        var it = Italian(c);
        var culture = CultureInfo.GetCultureInfo(it ? "it-IT" : "en-GB");
        string Day(DateTime d)
        {
            var day = d.ToLocalTime().Date;
            return day.ToString(day.Year == today.Year ? "d MMMM" : "d MMMM yyyy", culture);
        }

        static string Code(NewsItem n) => "S" + n.Season.ToString("00", CultureInfo.InvariantCulture) + "E" + n.Episode.ToString("00", CultureInfo.InvariantCulture);
        string On(NewsItem n) => n.Network.Length == 0 ? string.Empty : " (" + n.Network + ")";
        var sb = new StringBuilder();
        void Part(string title, IEnumerable<string> lines)
        {
            var list = lines.ToList();
            if (list.Count == 0)
            {
                return;
            }

            sb.Append(sb.Length > 0 ? "\n\n" : string.Empty).Append(title);
            foreach (var line in list.Take(20))
            {
                sb.Append("\n• ").Append(line);
            }

            if (list.Count > 20)
            {
                sb.Append('\n').Append(it ? $"…e altri {list.Count - 20}" : $"…and {list.Count - 20} more");
            }
        }

        // Several episodes of a series on one line: "S02E01–S02E08".
        Part(it ? "Appena usciti:" : "Just out:", news.Where(n => n.Kind == "episode").GroupBy(n => n.Name, StringComparer.Ordinal).Select(g =>
        {
            var e = g.DistinctBy(n => (n.Season, n.Episode)).OrderBy(n => n.Season).ThenBy(n => n.Episode).ToList();
            var what = e.Count == 1 ? Code(e[0]) + (e[0].Title.Length > 0 ? " «" + e[0].Title + "»" : string.Empty) : Code(e[0]) + "–" + Code(e[^1]) + (it ? $", {e.Count} episodi" : $", {e.Count} episodes");
            return g.Key + ": " + what + (e[^1].Date is { } d ? ", " + Day(d) : string.Empty) + On(e[^1]);
        }));
        Part(it ? "Nuove stagioni:" : "New seasons:", news.Where(n => n.Kind == "season").GroupBy(n => (n.Name, n.Season)).Select(g => g.Last()).Select(n =>
            n.Name + (it ? ": stagione " : ": season ") + n.Season.ToString(CultureInfo.InvariantCulture)
            + (n.Date is { } d ? (it ? ", dal " : ", from ") + Day(d) : it ? ", annunciata, data da definire" : ", announced, date to be set") + On(n)));
        Part(it ? "Serie concluse:" : "Series that ended:", news.Where(n => n.Kind == "ended").Select(n => n.Name).Distinct());
        return sb.ToString();
    }

    private static List<Channel> Channels(PluginConfiguration c) => Channel.From(c.TelegramBotToken, c.TelegramChatId, c.DiscordWebhook, c.NtfyServer, c.NtfyTopic, c.NtfyToken);

    // What went wrong, or null.
    private async Task<string?> SendOneAsync(Channel channel, string title, string text)
    {
        var problem = await channel.TryAsync(_http, title, text).ConfigureAwait(false);
        if (problem is not null)
        {
            _logger.LogWarning("Series Radar: notification not sent: {Reason}", problem);
        }

        return problem;
    }
}
