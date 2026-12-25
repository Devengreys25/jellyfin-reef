using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Jellyfin.Plugin.SeriesRadar.Data;
using Jellyfin.Plugin.SeriesRadar.Radar;
using Jellyfin.Plugin.SeriesRadar.Tasks;
using MediaBrowser.Model.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.SeriesRadar.Api;

/// <summary>The Series Radar page: administrators and the profiles they enabled.</summary>
[ApiController]
[Route("SeriesRadar")]
[Authorize]
[RadarAccess]
public class SeriesRadarController : ControllerBase
{
    private readonly RadarStore _store;
    private readonly RadarService _radar;
    private readonly SeriesReader _reader;
    private readonly ITaskManager _tasks;
    private readonly RequestService _requests;
    private readonly RadarNews _news;

    /// <summary>Initializes a new instance of the <see cref="SeriesRadarController"/> class.</summary>
    /// <param name="store">Database.</param>
    /// <param name="radar">The radar.</param>
    /// <param name="reader">Library reader.</param>
    /// <param name="tasks">Scheduled tasks.</param>
    /// <param name="requests">Requests to Sonarr or Jellyseerr.</param>
    /// <param name="news">Notifications.</param>
    public SeriesRadarController(RadarStore store, RadarService radar, SeriesReader reader, ITaskManager tasks, RequestService requests, RadarNews news)
    {
        _news = news;
        _requests = requests;
        _store = store;
        _radar = radar;
        _reader = reader;
        _tasks = tasks;
    }

    /// <summary>Every series with its state (no season grid).</summary>
    /// <returns>The series.</returns>
    [HttpGet("Series")]
    public ActionResult<object> Series()
    {
        var visible = RadarAccessAttribute.Visible(HttpContext);
        return _store.All().Where(s => visible is null || visible.Contains(s.SeriesId)).Select(s => View(s, false)).ToList();
    }

    /// <summary>One series with its season grid.</summary>
    /// <param name="id">Series id.</param>
    /// <returns>The series.</returns>
    [HttpGet("Series/{id}")]
    public ActionResult<object> One([FromRoute] string id)
    {
        var s = _store.Get(id);
        if (s is null)
        {
            return NotFound();
        }

        return View(s, true);
    }

    /// <summary>Episodes and seasons of the followed series in a time window: recent ones (with whether you have them) and coming ones.</summary>
    /// <param name="days">How many days ahead (0 = the setting).</param>
    /// <param name="past">How many days back (0 = none).</param>
    /// <returns>Events, by date.</returns>
    [HttpGet("Calendar")]
    public ActionResult<object> Calendar([FromQuery] int days = 0, [FromQuery] int past = 0)
    {
        var visible = RadarAccessAttribute.Visible(HttpContext);
        return Events(days, past).Where(e => visible is null || visible.Contains(e.SeriesId)).Select(e => (object)new
        {
            e.Date, e.SeriesId, e.Name, e.Season, e.Episode, e.Title, e.Kind, e.State, e.Network, e.NetworkKind
        }).ToList();
    }

    /// <summary>The address for subscribing to the calendar from a phone or computer.</summary>
    /// <returns>The path with its secret.</returns>
    [HttpGet("Ics")]
    public ActionResult<object> IcsInfo()
    {
        var plugin = Plugin.Instance!;
        if (string.IsNullOrEmpty(plugin.Configuration.IcsToken))
        {
            plugin.Configuration.IcsToken = Guid.NewGuid().ToString("N");
            plugin.SaveConfiguration();
        }

        return new { Path = "SeriesRadar/Calendar/" + RadarAccessAttribute.CalendarToken(HttpContext, plugin.Configuration.IcsToken) + "/seriesradar.ics" };
    }

    /// <summary>Makes a new secret: the old subscription address stops working.</summary>
    /// <returns>The new path.</returns>
    [HttpPost("Ics/Reset")]
    [RadarAdmin]
    public ActionResult<object> IcsReset()
    {
        var plugin = Plugin.Instance!;
        plugin.Configuration.IcsToken = Guid.NewGuid().ToString("N");
        plugin.SaveConfiguration();
        return IcsInfo();
    }

    /// <summary>The calendar as an .ics file, for calendar apps (they can't sign in, so the address carries a secret).</summary>
    /// <param name="token">The secret.</param>
    /// <returns>iCalendar.</returns>
    [HttpGet("Calendar/{token}/seriesradar.ics")]
    [AllowAnonymous]
    [RadarOpen]
    public ActionResult Ics([FromRoute] string token)
    {
        if (!RadarAccessAttribute.Calendar(HttpContext, token, Plugin.Instance?.Configuration.IcsToken ?? string.Empty, out var visible))
        {
            return NotFound();
        }

        var sb = new System.Text.StringBuilder();
        void Line(string text)
        {
            // Fold long lines as iCalendar wants: at most 75 bytes each, never in the middle of a character.
            var bytes = 0;
            foreach (var rune in text.EnumerateRunes())
            {
                if (bytes + rune.Utf8SequenceLength > 74)
                {
                    sb.Append("\r\n ");
                    bytes = 1;
                }

                sb.Append(rune.ToString());
                bytes += rune.Utf8SequenceLength;
            }

            text = string.Empty;

            sb.Append(text).Append("\r\n");
        }

        static string Esc(string v) => v.Replace("\\", "\\\\", StringComparison.Ordinal).Replace(";", "\\;", StringComparison.Ordinal).Replace(",", "\\,", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal);
        var stamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'", System.Globalization.CultureInfo.InvariantCulture);
        Line("BEGIN:VCALENDAR");
        Line("VERSION:2.0");
        Line("PRODID:-//Series Radar//Jellyfin//EN");
        Line("CALSCALE:GREGORIAN");
        Line("X-WR-CALNAME:Series Radar");
        Line("REFRESH-INTERVAL;VALUE=DURATION:PT6H");
        foreach (var e in Events(365, 30).Where(e => e.Date is not null && (visible is null || visible.Contains(e.SeriesId))))
        {
            var d = e.Date!.Value;
            var what = e.Kind == "season" ? "S" + e.Season.ToString("00", System.Globalization.CultureInfo.InvariantCulture) : "S" + e.Season.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + "E" + e.Episode.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
            var summary = e.Name + " " + what + (string.IsNullOrEmpty(e.Title) ? string.Empty : " \u00ab" + e.Title + "\u00bb") + (string.IsNullOrEmpty(e.Network) ? string.Empty : " (" + e.Network + ")");
            Line("BEGIN:VEVENT");
            Line("UID:seriesradar-" + e.SeriesId + "-" + what + "@jellyfin");
            Line("DTSTAMP:" + stamp);
            if (e.Kind == "season")
            {
                Line("DTSTART;VALUE=DATE:" + d.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture));
            }
            else
            {
                Line("DTSTART:" + d.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'", System.Globalization.CultureInfo.InvariantCulture));
                Line("DURATION:PT1H");
            }

            Line("SUMMARY:" + Esc(summary));
            Line("END:VEVENT");
        }

        Line("END:VCALENDAR");
        return Content(sb.ToString(), "text/calendar; charset=utf-8");
    }

    private List<CalEvent> Events(int days, int past) => RadarEvents.Build(_store, days, past);

    /// <summary>Totals, last update and libraries.</summary>
    /// <returns>The summary.</returns>
    [HttpGet("Summary")]
    public ActionResult<object> Summary()
    {
        var worker = _tasks.ScheduledTasks.FirstOrDefault(w => w.ScheduledTask.Key == "SeriesRadarRefresh");
        var live = _radar.Live;
        return new
        {
            LastRun = _store.GetMeta("last_run"),
            Running = live is not null || worker?.State == TaskState.Running,
            Live = live is null ? null : new { live.Total, live.Done, live.Current },
            Libraries = _reader.Libraries().Select(p => new { Id = p.Key, Name = p.Value })
        };
    }

    /// <summary>Starts the update now.</summary>
    /// <returns>Accepted.</returns>
    [HttpPost("Refresh")]
    public ActionResult Refresh()
    {
        _radar.MarkManual();
        _tasks.QueueIfNotRunning<RefreshTask>();
        return Accepted();
    }

    /// <summary>Stops the update.</summary>
    /// <returns>No content.</returns>
    [HttpPost("Refresh/Stop")]
    public ActionResult Stop()
    {
        _tasks.CancelIfRunning<RefreshTask>();
        return NoContent();
    }

    /// <summary>Updates one series now.</summary>
    /// <param name="id">Series id.</param>
    /// <returns>The series, 404, or 409 while the full update runs.</returns>
    [HttpPost("Series/{id}/Refresh")]
    public async Task<ActionResult<object>> RefreshOne([FromRoute] string id)
    {
        var error = await _radar.UpdateOneAsync(id, HttpContext.RequestAborted).ConfigureAwait(false);
        return error switch
        {
            "busy" => Conflict(),
            "not_found" => NotFound(),
            _ => View(_store.Get(id)!, true)
        };
    }

    /// <summary>Sets whether and how a series is followed.</summary>
    /// <param name="id">Series id.</param>
    /// <param name="request">Follow settings.</param>
    /// <returns>The series.</returns>
    [HttpPost("Series/{id}/Follow")]
    public async Task<ActionResult<object>> Follow([FromRoute] string id, [FromBody] FollowRequest request)
    {
        var s = _store.Get(id);
        if (s is null)
        {
            return NotFound();
        }

        var was = RadarService.Followed(s);
        _store.SetFollow(id, request.Follow, request.FromSeason ?? s.FromSeason, request.SeasonsOnly ?? s.SeasonsOnly);
        s = _store.Get(id)!;
        if (RadarService.Followed(s) && (!was || string.IsNullOrEmpty(s.Analysis)))
        {
            await _radar.UpdateOneAsync(id, HttpContext.RequestAborted).ConfigureAwait(false); // just turned on: look now
        }
        else
        {
            _radar.Reanalyse(id);
        }

        return View(_store.Get(id)!, true);
    }

    /// <summary>Possible TVmaze matches for a series.</summary>
    /// <param name="id">Series id.</param>
    /// <param name="q">Text to search, or empty for the series name.</param>
    /// <returns>Candidates.</returns>
    [HttpGet("Series/{id}/Candidates")]
    public async Task<ActionResult<object>> Candidates([FromRoute] string id, [FromQuery] string? q)
    {
        return await _radar.CandidatesAsync(id, q, HttpContext.RequestAborted).ConfigureAwait(false);
    }

    /// <summary>Links a series to a TVmaze show by hand.</summary>
    /// <param name="id">Series id.</param>
    /// <param name="request">The TVmaze id, or null to unlink.</param>
    /// <returns>The series.</returns>
    [HttpPost("Series/{id}/Link")]
    public async Task<ActionResult<object>> Link([FromRoute] string id, [FromBody] LinkRequest request)
    {
        var error = await _radar.LinkAsync(id, request.TvmazeId, HttpContext.RequestAborted).ConfigureAwait(false);
        return error switch
        {
            "busy" => Conflict(),
            "not_found" => NotFound(),
            _ => View(_store.Get(id)!, true)
        };
    }

    /// <summary>Whether the caller may use Series Radar (for the menu entry).</summary>
    /// <returns>Allowed and admin flags.</returns>
    [HttpGet("Me")]
    [RadarOpen]
    public ActionResult<object> Me()
    {
        RadarAccessAttribute.Who(HttpContext, out var admin, out var allowed);
        var target = RequestService.Target;
        var canRequest = allowed && target != "none" && (admin || (Plugin.Instance?.Configuration.RequestsForAll ?? false));
        return new { Allowed = allowed, Admin = admin, Language = Plugin.Instance?.Configuration.Language ?? "auto", RequestTarget = canRequest ? target : "none" };
    }

    /// <summary>Body of a request for missing episodes.</summary>
    public sealed class RequestBody
    {
        /// <summary>Gets or sets the season (null: every season).</summary>
        public int? Season { get; set; }

        /// <summary>Gets or sets the episode (null: every missing one of the season).</summary>
        public int? Episode { get; set; }
    }

    /// <summary>Asks Sonarr or Jellyseerr for the missing episodes of a series.</summary>
    /// <param name="id">Series id.</param>
    /// <param name="body">What to request.</param>
    /// <returns>The outcome.</returns>
    [HttpPost("Series/{id}/Request")]
    public async Task<ActionResult<object>> RequestMissing([FromRoute] string id, [FromBody] RequestBody? body)
    {
        RadarAccessAttribute.Who(HttpContext, out var admin, out _);
        if (!admin && !(Plugin.Instance?.Configuration.RequestsForAll ?? false))
        {
            return Forbid();
        }

        return await _requests.RequestAsync(id, body?.Season, body?.Episode, HttpContext.RequestAborted).ConfigureAwait(false);
    }

    /// <summary>Body of a connection test.</summary>
    public sealed class TestBody
    {
        /// <summary>Gets or sets sonarr or jellyseerr.</summary>
        public string Target { get; set; } = string.Empty;

        /// <summary>Gets or sets the address.</summary>
        public string Url { get; set; } = string.Empty;

        /// <summary>Gets or sets the API key (empty: the saved one).</summary>
        public string Key { get; set; } = string.Empty;
    }

    /// <summary>Checks the Sonarr or Jellyseerr address and key.</summary>
    /// <param name="body">What to check.</param>
    /// <returns>The outcome.</returns>
    [HttpPost("Request/Test")]
    [RadarAdmin]
    public async Task<ActionResult<object>> RequestTest([FromBody] TestBody body)
    {
        var c = Plugin.Instance?.Configuration ?? new Configuration.PluginConfiguration();
        var key = string.IsNullOrWhiteSpace(body.Key) ? (body.Target == "sonarr" ? c.SonarrApiKey : c.JellyseerrApiKey) : body.Key;
        return await _requests.TestAsync(body.Target, body.Url, key, HttpContext.RequestAborted).ConfigureAwait(false);
    }

    /// <summary>Sends a test notification to the channels on the page, saved or not.</summary>
    /// <param name="channels">The channels.</param>
    /// <returns>Whether it went, and what went wrong.</returns>
    [HttpPost("Notify/Test")]
    [RadarAdmin]
    public async Task<ActionResult<object>> NotifyTest([FromBody] NotifyTestRequest channels)
    {
        var c = new Configuration.PluginConfiguration
        {
            Language = channels.Language ?? "auto",
            TelegramBotToken = channels.TelegramBotToken ?? string.Empty,
            TelegramChatId = channels.TelegramChatId ?? string.Empty,
            DiscordWebhook = channels.DiscordWebhook ?? string.Empty,
            NtfyServer = channels.NtfyServer ?? string.Empty,
            NtfyTopic = channels.NtfyTopic ?? string.Empty,
            NtfyToken = channels.NtfyToken ?? string.Empty,
        };
        if (!RadarNews.On(c))
        {
            return new { Ok = false, Message = "not_set" };
        }

        var failed = await _news.TestAsync(c).ConfigureAwait(false);
        return new { Ok = failed.Count == 0, Message = string.Join(" \u00b7 ", failed) };
    }

    /// <summary>The settings the page needs, for profiles that can't read the plugin settings.</summary>
    /// <returns>A subset of the settings.</returns>
    [HttpGet("ViewConfig")]
    public ActionResult<object> ViewConfig()
    {
        var c = Plugin.Instance?.Configuration ?? new Configuration.PluginConfiguration();
        return new { c.Language, c.ExcludedLibraries, c.FollowMode, c.NewDays, c.CalendarDays, c.HideEndedComplete };
    }

    /// <summary>The page for profiles that can't open the dashboard.</summary>
    /// <returns>HTML.</returns>
    [HttpGet("Page")]
    [AllowAnonymous]
    [RadarOpen]
    public ActionResult Page()
    {
        var shell = ReadResource("Web.page.html");
        var config = ReadResource("Configuration.configPage.html");
        if (shell is null || config is null)
        {
            return NotFound();
        }

        var start = config.IndexOf("<div id=\"SeriesRadarPage\"", StringComparison.Ordinal);
        var end = config.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        var body = start >= 0 && end > start ? config.Substring(start, end - start) : string.Empty;
        Response.Headers["Cache-Control"] = "no-cache";
        Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
        return Content(shell.Replace("<!--SR_BODY-->", body, StringComparison.Ordinal), "text/html; charset=utf-8");
    }

    /// <summary>The script that adds Series Radar to the side menu of the profiles allowed to use it.</summary>
    /// <returns>JavaScript.</returns>
    [HttpGet("client.js")]
    [AllowAnonymous]
    [RadarOpen]
    public ActionResult ClientScript()
    {
        var js = ReadResource("Web.client.js");
        if (js is null)
        {
            return NotFound();
        }

        Response.Headers["Cache-Control"] = "no-cache";
        return Content(js, "application/javascript; charset=utf-8");
    }

    private static string? ReadResource(string name)
    {
        using var stream = typeof(Plugin).Assembly.GetManifestResourceStream(typeof(Plugin).Namespace + "." + name);
        if (stream is null)
        {
            return null;
        }

        using var reader = new System.IO.StreamReader(stream);
        return reader.ReadToEnd();
    }

    private object View(SeriesRecord s, bool grid)
    {
        Analysis? a = null;
        if (!string.IsNullOrEmpty(s.Analysis))
        {
            try
            {
                a = JsonSerializer.Deserialize<Analysis>(s.Analysis);
            }
            catch (JsonException)
            {
            }
        }

        List<object>? candidates = null;
        if (s.Match == "ambiguous")
        {
            try
            {
                candidates = JsonSerializer.Deserialize<List<TvCandidate>>(s.Candidates)?.Cast<object>().ToList();
            }
            catch (JsonException)
            {
            }
        }

        return new
        {
            s.SeriesId,
            s.Name,
            Overview = _reader.Overview(s.SeriesId),
            s.Path,
            s.Library,
            s.LibraryId,
            s.Year,
            s.TvmazeId,
            Match = s.Match == RadarService.Unlinked ? "none" : s.Match,
            Candidates = candidates,
            s.Follow,
            Followed = RadarService.Followed(s),
            s.FromSeason,
            s.SeasonsOnly,
            s.Status,
            s.Network,
            NetworkKind = a?.Show?.NetworkKind,
            Country = a?.Show?.Country,
            s.Url,
            s.CheckedAt,
            s.Error,
            Missing = a?.Missing,
            MissingCount = a?.MissingCount ?? 0,
            New = a?.New,
            Next = a?.Next,
            UpcomingSeason = a?.UpcomingSeason,
            UpcomingPremiere = a?.UpcomingPremiere,
            Ended = a?.Ended ?? false,
            Owned = a?.Owned ?? 0,
            Aired = a?.Aired ?? 0,
            Analysed = a is not null,
            Straight = a?.Straight ?? false,
            OddNumbers = a?.OddNumbers ?? 0,
            Grid = grid ? a?.Grid : null
        };
    }
}

/// <summary>How a series is followed.</summary>
public class FollowRequest
{
    /// <summary>Gets or sets 1 = follow, 0 = ignore, null = as the follow mode says.</summary>
    public int? Follow { get; set; }

    /// <summary>Gets or sets the first season that matters.</summary>
    public int? FromSeason { get; set; }

    /// <summary>Gets or sets a value indicating whether only new seasons matter.</summary>
    public bool? SeasonsOnly { get; set; }
}

/// <summary>The channels to try a notification on.</summary>
public class NotifyTestRequest
{
    /// <summary>Gets or sets the language of the page.</summary>
    public string? Language { get; set; }

    /// <summary>Gets or sets the Telegram bot token.</summary>
    public string? TelegramBotToken { get; set; }

    /// <summary>Gets or sets the Telegram chat.</summary>
    public string? TelegramChatId { get; set; }

    /// <summary>Gets or sets the Discord webhook.</summary>
    public string? DiscordWebhook { get; set; }

    /// <summary>Gets or sets the ntfy server.</summary>
    public string? NtfyServer { get; set; }

    /// <summary>Gets or sets the ntfy topic.</summary>
    public string? NtfyTopic { get; set; }

    /// <summary>Gets or sets the ntfy token.</summary>
    public string? NtfyToken { get; set; }
}

/// <summary>A TVmaze show to link.</summary>
public class LinkRequest
{
    /// <summary>Gets or sets the TVmaze id, or null to unlink.</summary>
    public int? TvmazeId { get; set; }
}
