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

/// <summary>Results for the settings page. Administrators only.</summary>
[ApiController]
[Route("HealthCheck")]
[Authorize(Policy = "RequiresElevation")]
public class HealthCheckController : ControllerBase
{
    private readonly HealthStore _store;
    private readonly LibraryWalker _walker;
    private readonly WebhookNotifier _webhook;
    private readonly ScanCoordinator _scans;
    private readonly ITaskManager _tasks;
    private readonly LanguageFixer _fixer;

    /// <summary>Initializes a new instance of the <see cref="HealthCheckController"/> class.</summary>
    /// <param name="store">Database.</param>
    /// <param name="walker">Library walker.</param>
    /// <param name="webhook">Webhook notifier.</param>
    /// <param name="scans">Scan coordinator.</param>
    /// <param name="tasks">Jellyfin's scheduled tasks.</param>
    /// <param name="fixer">Language fixer.</param>
    public HealthCheckController(HealthStore store, LibraryWalker walker, WebhookNotifier webhook, ScanCoordinator scans, ITaskManager tasks, LanguageFixer fixer)
    {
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
            Counts = _store.Counts(),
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
            Live = live is null ? null : new { live.Mode, live.Total, live.Done, live.Found, live.Current, live.Started }
        };
    }

    /// <summary>Starts a scan now, through Jellyfin's scheduled tasks (so it also shows there).</summary>
    /// <param name="mode">quick or deep.</param>
    /// <returns>No content.</returns>
    [HttpPost("Scan/{mode}")]
    public ActionResult StartScan([FromRoute] string mode)
    {
        if (string.Equals(mode, "quick", StringComparison.OrdinalIgnoreCase))
        {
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
        return await _fixer.ApplyAsync(id, request?.Languages ?? new Dictionary<int, string>(), HttpContext.RequestAborted).ConfigureAwait(false);
    }

    /// <summary>Ignores a problem (or brings it back).</summary>
    /// <param name="id">The problem.</param>
    /// <param name="ignored">True to ignore.</param>
    /// <returns>No content.</returns>
    [HttpPost("Issues/{id}/Ignore")]
    public ActionResult Ignore([FromRoute] long id, [FromQuery] bool ignored = true)
    {
        if (!_store.SetIgnored(id, ignored))
        {
            return NotFound();
        }

        return NoContent();
    }

    /// <summary>Sends a test message to the webhook.</summary>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>Whether it worked.</returns>
    [HttpPost("Webhook/Test")]
    public async Task<ActionResult<bool>> TestWebhook(CancellationToken cancellationToken)
    {
        try
        {
            return await _webhook.SendAsync("test", Array.Empty<Issue>(), 0, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception)
        {
            return false;
        }
    }
}

/// <summary>Languages chosen on the page.</summary>
public class LanguageRequest
{
    /// <summary>Gets or sets the stream index to ISO 639-2 code (for example "ita").</summary>
    public Dictionary<int, string> Languages { get; set; } = new();
}
