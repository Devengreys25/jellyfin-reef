using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.HealthCheck.Data;
using Jellyfin.Plugin.HealthCheck.Models;
using Jellyfin.Plugin.HealthCheck.Notifications;
using Jellyfin.Plugin.HealthCheck.Scanning;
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

    /// <summary>Initializes a new instance of the <see cref="HealthCheckController"/> class.</summary>
    /// <param name="store">Database.</param>
    /// <param name="walker">Library walker.</param>
    /// <param name="webhook">Webhook notifier.</param>
    public HealthCheckController(HealthStore store, LibraryWalker walker, WebhookNotifier webhook)
    {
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
