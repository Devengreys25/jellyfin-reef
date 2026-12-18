using System;
using System.Net.Mime;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.WhatsNext.Newsletter;
using MediaBrowser.Common.Api;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WhatsNext.Api;

/// <summary>
/// Preview and test send, used by the settings page. Administrators only.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.RequiresElevation)]
[Route("WhatsNext")]
public class WhatsNextController : ControllerBase
{
    private readonly NewsletterService _service;
    private readonly IUserManager _users;
    private readonly ILogger<WhatsNextController> _logger;

    public WhatsNextController(NewsletterService service, IUserManager users, ILogger<WhatsNextController> logger)
    {
        _service = service;
        _users = users;
        _logger = logger;
    }

    /// <summary>When the emails were last sent on schedule, and whether a scheduled one has not gone out yet.</summary>
    [HttpGet("Status")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult Status()
    {
        var cfg = Plugin.Instance?.Configuration;
        if (cfg is null)
        {
            return NotFound();
        }

        var st = SendState.Load();
        var now = DateTime.Now;
        return Ok(new
        {
            LastSentUtc = st.LastSentUtc,
            Overdue = SendScheduler.IsDue(cfg, st, DateTime.UtcNow, now),
            NextUtc = Schedule.NextSend(now, cfg).ToUniversalTime(),
        });
    }

    /// <summary>Returns the HTML preview of the email for a user (sends nothing).</summary>
    [HttpGet("Preview/{userId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Preview([FromRoute] Guid userId, CancellationToken ct)
    {
        var user = _users.GetUserById(userId);
        var cfg = Plugin.Instance?.Configuration;
        if (user is null || cfg is null)
        {
            return NotFound();
        }

        var html = await _service.PreviewAsync(user, cfg, ct).ConfigureAwait(false);
        return Content(html, MediaTypeNames.Text.Html);
    }

    /// <summary>Sends the email to an address right away, to test the settings.</summary>
    [HttpPost("Send/{userId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Send([FromRoute] Guid userId, [FromQuery] string email, CancellationToken ct)
    {
        var user = _users.GetUserById(userId);
        var cfg = Plugin.Instance?.Configuration;
        if (user is null || cfg is null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            return BadRequest(Texts.For(cfg.EmailLanguage).ErrNoEmail);
        }

        try
        {
            await _service.SendAsync(user, email, cfg, ct, recordHistory: false).ConfigureAwait(false);
            return NoContent();
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            _logger.LogError(e, "What's Next: test send failed");
            return BadRequest(e.GetBaseException().Message);
        }
    }
}
