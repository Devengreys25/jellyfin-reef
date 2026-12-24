using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.HealthCheck.Data;
using Jellyfin.Plugin.HealthCheck.Models;
using Jellyfin.Plugin.HealthCheck.Notifications;
using Jellyfin.Plugin.HealthCheck.Scanning;
using Jellyfin.Plugin.HealthCheck.Tasks;
using MediaBrowser.Model.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.HealthCheck.Api;

/// <summary>Results and actions for the Health Check page: administrators and the profiles they enabled.</summary>
[ApiController]
[Route("HealthCheck")]
[Authorize]
[HealthCheckAccess]
public class HealthCheckController : ControllerBase
{
    private readonly HealthStore _store;
    private readonly LibraryWalker _walker;
    private readonly WebhookNotifier _webhook;
    private readonly ScanCoordinator _scans;
    private readonly ITaskManager _tasks;
    private readonly LanguageFixer _fixer;
    private readonly JobRunner _jobs;

    /// <summary>Initializes a new instance of the <see cref="HealthCheckController"/> class.</summary>
    /// <param name="store">Database.</param>
    /// <param name="walker">Library walker.</param>
    /// <param name="webhook">Webhook notifier.</param>
    /// <param name="scans">Scan coordinator.</param>
    /// <param name="tasks">Jellyfin's scheduled tasks.</param>
    /// <param name="fixer">Language fixer.</param>
    /// <param name="jobs">Single checks and fixes.</param>
    public HealthCheckController(HealthStore store, LibraryWalker walker, WebhookNotifier webhook, ScanCoordinator scans, ITaskManager tasks, LanguageFixer fixer, JobRunner jobs)
    {
        _jobs = jobs;
        _fixer = fixer;
        _scans = scans;
        _tasks = tasks;
        _store = store;
        _walker = walker;
        _webhook = webhook;
    }

    /// <summary>The problems found, worst first.</summary>
    /// <param name="severity">error, warning or info.</param>
    /// <param name="library">Library id.</param>
    /// <param name="kind">Problem kind.</param>
    /// <param name="ignored">Include ignored ones.</param>
    /// <param name="limit">At most this many.</param>
    /// <returns>The list.</returns>
    [HttpGet("Issues")]
    public ActionResult<List<Issue>> Issues([FromQuery] string? severity, [FromQuery] string? library, [FromQuery] string? kind, [FromQuery] bool ignored = false, [FromQuery] int limit = 2000)
    {
        return _store.ListIssues(severity, library, kind, ignored, limit);
    }

    /// <summary>Totals, last runs and libraries.</summary>
    /// <returns>The summary.</returns>
    [HttpGet("Summary")]
    public ActionResult<object> Summary()
    {
        return new
        {
            Counts = _store.Counts(Plugin.Instance?.Configuration.ExcludedLibraries ?? Array.Empty<string>()),
            Quick = _store.LastRun("quick"),
            Deep = _store.LastRun("deep"),
            LibrariesWithIssues = _store.LibrariesWithIssues().Select(p => new { Id = p.Key, Name = p.Value }),
            Libraries = _walker.Libraries().Select(p => new { Id = p.Key, Name = p.Value })
        };
    }

    /// <summary>Whether a scan is running or waiting, and how far it is.</summary>
    /// <returns>The status.</returns>
    [HttpGet("Status")]
    public ActionResult<object> Status()
    {
        var live = _scans.Live;
        return new
        {
            Quick = TaskStatus("HealthCheckQuick"),
            Deep = TaskStatus("HealthCheckDeep"),
            Live = live is null ? null : new { live.Mode, live.Total, live.Done, live.Found, live.Current, live.Started, live.Waiting, live.Worked }
        };
    }

    /// <summary>Starts a scan now, through Jellyfin's scheduled tasks (so it also shows there).</summary>
    /// <param name="mode">quick or deep.</param>
    /// <returns>No content.</returns>
    [HttpPost("Scan/{mode}")]
    public ActionResult StartScan([FromRoute] string mode)
    {
        if (_jobs.FixRunning)
        {
            return Conflict(); // let the fixes end first
        }

        if (string.Equals(mode, "quick", StringComparison.OrdinalIgnoreCase))
        {
            _scans.MarkManualQuick();
            _tasks.QueueIfNotRunning<QuickScanTask>();
        }
        else if (string.Equals(mode, "deep", StringComparison.OrdinalIgnoreCase))
        {
            _tasks.QueueIfNotRunning<DeepScanTask>();
        }
        else
        {
            return BadRequest();
        }

        return NoContent();
    }

    /// <summary>Forgets every check and every count, so the scans start again from zero.</summary>
    /// <param name="keepIgnored">Keep the problems marked as ignored.</param>
    /// <returns>No content, or 409 while a scan is running.</returns>
    [HttpPost("Reset")]
    [HealthCheckAdmin]
    public ActionResult Reset([FromQuery] bool keepIgnored = true)
    {
        var running = _tasks.ScheduledTasks.Any(w => (w.ScheduledTask.Key == "HealthCheckQuick" || w.ScheduledTask.Key == "HealthCheckDeep") && w.State != TaskState.Idle);
        if (running || !_scans.Reset(keepIgnored))
        {
            return Conflict();
        }

        return NoContent();
    }

    /// <summary>Stops a running scan; what was checked so far is kept.</summary>
    /// <param name="mode">quick or deep.</param>
    /// <returns>No content.</returns>
    [HttpPost("Scan/{mode}/Stop")]
    public ActionResult StopScan([FromRoute] string mode)
    {
        if (string.Equals(mode, "quick", StringComparison.OrdinalIgnoreCase))
        {
            _tasks.CancelIfRunning<QuickScanTask>();
        }
        else if (string.Equals(mode, "deep", StringComparison.OrdinalIgnoreCase))
        {
            _tasks.CancelIfRunning<DeepScanTask>();
        }
        else
        {
            return BadRequest();
        }

        return NoContent();
    }

    private string TaskStatus(string key)
    {
        var worker = _tasks.ScheduledTasks.FirstOrDefault(w => w.ScheduledTask.Key == key);
        if (worker is null)
        {
            return "missing";
        }

        return worker.State switch
        {
            TaskState.Running => "running",
            TaskState.Cancelling => "stopping",
            _ => "idle"
        };
    }

    /// <summary>The tracks without a language for a problem, and how they would be fixed.</summary>
    /// <param name="id">The problem.</param>
    /// <returns>The plan.</returns>
    [HttpGet("Issues/{id}/Tracks")]
    public ActionResult<FixPlan> Tracks([FromRoute] long id)
    {
        var plan = _fixer.Describe(id);
        if (plan is null)
        {
            return NotFound();
        }

        return plan;
    }

    /// <summary>Sets the language of tracks that have none.</summary>
    /// <param name="id">The problem.</param>
    /// <param name="request">Stream index to ISO 639-2 code.</param>
    /// <returns>What happened.</returns>
    [HttpPost("Issues/{id}/Language")]
    public async Task<ActionResult<FixResult>> SetLanguage([FromRoute] long id, [FromBody] LanguageRequest request)
    {
        using var held = _scans.TryHold();
        if (held is null)
        {
            return new FixResult(false, _jobs.FixRunning ? "busy" : "scan_running", null, 0);
        }

        return await _fixer.ApplyAsync(id, request?.Languages ?? new Dictionary<int, string>(), HttpContext.RequestAborted).ConfigureAwait(false);
    }

    /// <summary>Whether the caller may use Health Check (for the menu entry).</summary>
    /// <returns>Allowed and admin flags.</returns>
    [HttpGet("Me")]
    [HealthCheckOpen]
    public ActionResult<object> Me()
    {
        HealthCheckAccessAttribute.Who(HttpContext, out var admin, out var allowed);
        return new { Allowed = allowed, Admin = admin, Language = Plugin.Instance?.Configuration.Language ?? "auto" };
    }

    /// <summary>The settings the page needs, for profiles that can't read the plugin settings.</summary>
    /// <returns>A subset of the settings.</returns>
    [HttpGet("ViewConfig")]
    public ActionResult<object> ViewConfig()
    {
        var c = Plugin.Instance?.Configuration ?? new Configuration.PluginConfiguration();
        return new { c.Language, c.ExcludedLibraries, c.FixKeepBackup, c.AutoFixKinds, c.DefaultAudioLanguage, c.FfprobeTimeoutSeconds };
    }

    /// <summary>The Health Check page for profiles that can't open the dashboard. It signs in with the web app's own session.</summary>
    /// <returns>HTML.</returns>
    [HttpGet("Page")]
    [AllowAnonymous]
    [HealthCheckOpen]
    public ActionResult Page()
    {
        var shell = ReadResource("Web.page.html");
        var config = ReadResource("Configuration.configPage.html");
        if (shell is null || config is null)
        {
            return NotFound();
        }

        var start = config.IndexOf("<div id=\"HealthCheckConfigPage\"", StringComparison.Ordinal);
        var end = config.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        var body = start >= 0 && end > start ? config.Substring(start, end - start) : string.Empty;
        Response.Headers["Cache-Control"] = "no-cache";
        Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
        return Content(shell.Replace("<!--HC_BODY-->", body, StringComparison.Ordinal), "text/html; charset=utf-8");
    }

    /// <summary>The script that adds Health Check to the side menu of the profiles allowed to use it.</summary>
    /// <returns>JavaScript.</returns>
    [HttpGet("client.js")]
    [AllowAnonymous]
    [HealthCheckOpen]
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

    /// <summary>Video titles matching a text, for the single check.</summary>
    /// <param name="q">What to look for.</param>
    /// <returns>Up to 20 titles.</returns>
    [HttpGet("Search")]
    public ActionResult<object> Search([FromQuery] string? q)
    {
        if (string.IsNullOrWhiteSpace(q) || q.Trim().Length < 2)
        {
            return Array.Empty<object>();
        }

        return _walker.Search(q.Trim(), 20).Select(i => new { Id = i.Id, Name = QuickChecker.Title(i), Path = i.Path }).ToList();
    }

    /// <summary>Checks one title now, in the background.</summary>
    /// <param name="itemId">The title.</param>
    /// <param name="deep">Also decode the whole file.</param>
    /// <param name="probeMinutes">ffprobe time limit in minutes (0 = the settings' one).</param>
    /// <returns>Accepted, 404 or 409 when another job is running.</returns>
    [HttpPost("Check/{itemId}")]
    public ActionResult Check([FromRoute] Guid itemId, [FromQuery] bool deep = false, [FromQuery] int probeMinutes = 0)
    {
        return JobAnswer(_jobs.StartCheck(itemId, deep, probeMinutes));
    }

    /// <summary>Tries to fix problems, then checks the files again, in the background.</summary>
    /// <param name="request">Which problems and how.</param>
    /// <returns>Accepted, or 409 when another job is running.</returns>
    [HttpPost("Fix")]
    public ActionResult Fix([FromBody] FixRequest request)
    {
        return JobAnswer(_jobs.StartFix(request?.Ids ?? new List<long>(), request?.Rewrite ?? false, request?.ProbeMinutes ?? 0));
    }

    /// <summary>The current or last single check / fix job.</summary>
    /// <returns>The job, or no content.</returns>
    [HttpGet("Job")]
    public ActionResult<JobStatus> Job()
    {
        var job = _jobs.Snapshot();
        if (job is null)
        {
            return NoContent();
        }

        return job;
    }

    /// <summary>Stops the running single check / fix job.</summary>
    /// <returns>No content.</returns>
    [HttpPost("Job/Cancel")]
    public ActionResult CancelJob()
    {
        _jobs.Cancel();
        return NoContent();
    }

    private ActionResult JobAnswer(string? error) => error switch
    {
        null => Accepted(),
        "busy" => Conflict(),
        "scan_running" => StatusCode(423),
        "not_found" => NotFound(),
        _ => BadRequest()
    };

    /// <summary>Puts problems on the to-do list or takes them off, with an optional note.</summary>
    /// <param name="request">Which problems, on or off, and the note.</param>
    /// <returns>How many changed.</returns>
    [HttpPost("Todo")]
    public ActionResult<int> Todo([FromBody] TodoRequest request)
    {
        if (request?.Ids is null || request.Ids.Count == 0)
        {
            return BadRequest();
        }

        return _store.SetTodo(request.Ids.Distinct().Take(10000), request.Todo, request.Note);
    }

    /// <summary>Ignores problems, or brings them back.</summary>
    /// <param name="request">Which problems, and whether to ignore them.</param>
    /// <returns>How many changed.</returns>
    [HttpPost("Ignore")]
    public ActionResult<int> IgnoreMany([FromBody] IgnoreRequest request)
    {
        if (request?.Ids is null || request.Ids.Count == 0)
        {
            return BadRequest();
        }

        return _store.SetIgnored(request.Ids.Distinct().Take(10000), request.Ignored);
    }

    /// <summary>Ignores a problem (or brings it back).</summary>
    /// <param name="id">The problem.</param>
    /// <param name="ignored">True to ignore.</param>
    /// <returns>No content.</returns>
    [HttpPost("Issues/{id}/Ignore")]
    public ActionResult Ignore([FromRoute] long id, [FromQuery] bool ignored = true)
    {
        if (_store.SetIgnored([id], ignored) == 0)
        {
            return NotFound();
        }

        return NoContent();
    }

    /// <summary>Sends a test message to the channels on the page, saved or not.</summary>
    /// <param name="channels">The channels; null for the saved ones.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>Whether it went, and what went wrong.</returns>
    [HttpPost("Webhook/Test")]
    [HealthCheckAdmin]
    public async Task<ActionResult<object>> TestWebhook([FromBody] NotifyTestRequest channels, CancellationToken cancellationToken)
    {
        var failed = await _webhook.TestAsync(
            new Configuration.PluginConfiguration
            {
                Language = channels.Language ?? "auto",
                TelegramBotToken = channels.TelegramBotToken ?? string.Empty,
                TelegramChatId = channels.TelegramChatId ?? string.Empty,
                DiscordWebhook = channels.DiscordWebhook ?? string.Empty,
                NtfyServer = channels.NtfyServer ?? string.Empty,
                NtfyTopic = channels.NtfyTopic ?? string.Empty,
                NtfyToken = channels.NtfyToken ?? string.Empty,
                WebhookUrl = channels.WebhookUrl ?? string.Empty,
                WebhookFormat = channels.WebhookFormat ?? "json",
            },
            cancellationToken).ConfigureAwait(false);
        return new { Ok = failed is { Count: 0 }, Message = failed is null ? "not_set" : string.Join(" \u00b7 ", failed) };
    }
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

    /// <summary>Gets or sets the generic webhook.</summary>
    public string? WebhookUrl { get; set; }

    /// <summary>Gets or sets its format.</summary>
    public string? WebhookFormat { get; set; }
}

/// <summary>Languages chosen on the page.</summary>
public class LanguageRequest
{
    /// <summary>Gets or sets the stream index to ISO 639-2 code (for example "ita").</summary>
    public Dictionary<int, string> Languages { get; set; } = new();
}

/// <summary>Problems to fix.</summary>
public class FixRequest
{
    /// <summary>Gets or sets the problems.</summary>
    public List<long> Ids { get; set; } = new();

    /// <summary>Gets or sets a value indicating whether whole video files may be rewritten (remux).</summary>
    public bool Rewrite { get; set; }

    /// <summary>Gets or sets the new ffprobe time limit in minutes for ffprobe timeouts (0 = up to 6 hours).</summary>
    public int ProbeMinutes { get; set; }
}

/// <summary>Problems to ignore, or to bring back.</summary>
public class IgnoreRequest
{
    /// <summary>Gets or sets the problems.</summary>
    public List<long> Ids { get; set; } = new();

    /// <summary>Gets or sets a value indicating whether they are ignored (true) or brought back (false).</summary>
    public bool Ignored { get; set; } = true;
}

/// <summary>Problems to put on or take off the to-do list.</summary>
public class TodoRequest
{
    /// <summary>Gets or sets the problems.</summary>
    public List<long> Ids { get; set; } = new();

    /// <summary>Gets or sets a value indicating whether they go on the list (true) or off it (false).</summary>
    public bool Todo { get; set; } = true;

    /// <summary>Gets or sets the note, or null to keep the current one.</summary>
    public string? Note { get; set; }
}
