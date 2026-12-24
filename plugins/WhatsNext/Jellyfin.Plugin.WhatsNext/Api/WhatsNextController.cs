using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Mime;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.WhatsNext.Configuration;
using Jellyfin.Plugin.WhatsNext.Newsletter;
using MediaBrowser.Common.Api;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WhatsNext.Api;

/// <summary>
/// Preview, test send and status for the settings page (administrators only), and the unsubscribe pages
/// opened from the emails (no sign-in: they check the signature in the link instead).
/// </summary>
[ApiController]
[Authorize(Policy = Policies.RequiresElevation)]
[Route("WhatsNext")]
public class WhatsNextController : ControllerBase
{
    private readonly NewsletterService _service;
    private readonly IUserManager _users;
    private readonly ILibraryManager _library;
    private readonly ILogger<WhatsNextController> _logger;

    public WhatsNextController(NewsletterService service, IUserManager users, ILibraryManager library, ILogger<WhatsNextController> logger)
    {
        _library = library;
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
            SeriesRadar = NewsletterService.RadarAvailable,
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

    /// <summary>
    /// Sends the picks to a recipient right away on all their channels, to test the settings (the page saves
    /// them first). An email address in the query replaces the saved one. Doesn't count as a send.
    /// </summary>
    [HttpPost("Send/{userId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Send([FromRoute] Guid userId, [FromQuery] string? email, CancellationToken ct)
    {
        var user = _users.GetUserById(userId);
        var cfg = Plugin.Instance?.Configuration;
        if (user is null || cfg is null)
        {
            return NotFound();
        }

        var saved = cfg.Recipients.FirstOrDefault(x => Guid.TryParse(x.UserId, out var id) && id.Equals(userId));
        var r = new Recipient
        {
            UserId = userId.ToString("N"),
            Enabled = true,
            Email = string.IsNullOrWhiteSpace(email) ? saved?.Email ?? string.Empty : email,
            TelegramChatId = saved?.TelegramChatId ?? string.Empty,
            DiscordWebhook = saved?.DiscordWebhook ?? string.Empty,
            NtfyTopic = saved?.NtfyTopic ?? string.Empty,
        };
        if (!NewsletterService.HasChannel(r, cfg))
        {
            return BadRequest(Texts.For(cfg.EmailLanguage).ErrNoChannel);
        }

        try
        {
            var result = await _service.SendAsync(user, r, cfg, ct, test: true).ConfigureAwait(false);
            return Ok(new { result.Sent, result.Failed });
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            _logger.LogError(e, "What's Next: test send failed");
            return BadRequest(e.GetBaseException().Message);
        }
    }

    /// <summary>
    /// The page the unsubscribe link in the email opens. It only asks for confirmation: some mail systems open
    /// links by themselves to check them, and that must not unsubscribe anyone.
    /// </summary>
    [HttpGet("Unsubscribe")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult UnsubscribePage([FromQuery] string? user, [FromQuery] string? token)
    {
        var cfg = Plugin.Instance?.Configuration;
        var t = Texts.For(cfg?.EmailLanguage);
        if (!Guid.TryParse(user, out var userId) || _users.GetUserById(userId) is not { } u || !NewsletterService.CheckUnsubscribeToken(userId, token))
        {
            return Page(t, t.UnsubPageTitle, t.UnsubInvalid, null);
        }

        var form = $"<form method=\"post\"><button type=\"submit\" style=\"background:#7b5bd6;color:#fff;border:0;border-radius:8px;padding:10px 18px;font-size:15px;cursor:pointer;\">{WebUtility.HtmlEncode(t.UnsubButton)}</button></form>";
        return Page(t, t.UnsubPageTitle, string.Format(CultureInfo.InvariantCulture, t.UnsubConfirm, u.Username), form);
    }

    /// <summary>Unsubscribes: from the confirmation page, or with one click from the mail client (RFC 8058).</summary>
    [HttpPost("Unsubscribe")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult> Unsubscribe([FromQuery] string? user, [FromQuery] string? token, CancellationToken ct)
    {
        var cfg = Plugin.Instance?.Configuration;
        var t = Texts.For(cfg?.EmailLanguage);
        if (!Guid.TryParse(user, out var userId) || _users.GetUserById(userId) is not { } u || !NewsletterService.CheckUnsubscribeToken(userId, token))
        {
            return Page(t, t.UnsubPageTitle, t.UnsubInvalid, null);
        }

        await _service.UnsubscribeAsync(u, ct).ConfigureAwait(false);
        return Page(t, t.UnsubPageTitle, string.Format(CultureInfo.InvariantCulture, t.UnsubDone, u.Username), null);
    }

    /// <summary>
    /// The page of the "Not interested" and "Already seen" links. Like the other one it only asks: some mail systems
    /// open links by themselves to check them.
    /// </summary>
    [HttpGet("Feedback")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult FeedbackPage([FromQuery] string? user, [FromQuery] string? item, [FromQuery] string? what, [FromQuery] string? token)
    {
        var t = Texts.For(Plugin.Instance?.Configuration.EmailLanguage);
        if (Title(user, item, token) is not { } film || what is not (Feedback.No or Feedback.Seen))
        {
            return Page(t, "What's Next", t.UnsubInvalid, null);
        }

        return Page(t, what == Feedback.No ? t.FeedNo : t.FeedSeen, string.Format(CultureInfo.InvariantCulture, what == Feedback.No ? t.FeedNoAsk : t.FeedSeenAsk, film.Item.Name), Button(t.FeedConfirm, film, what));
    }

    /// <summary>Notes what was said about a title, or takes it back.</summary>
    [HttpPost("Feedback")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult GiveFeedback([FromQuery] string? user, [FromQuery] string? item, [FromQuery] string? what, [FromQuery] string? token)
    {
        var t = Texts.For(Plugin.Instance?.Configuration.EmailLanguage);
        if (Title(user, item, token) is not { } film || what is not (Feedback.No or Feedback.Seen or "undo"))
        {
            return Page(t, "What's Next", t.UnsubInvalid, null);
        }

        Feedback.Set(film.User, film.Item.Id, what);
        return what == "undo"
            ? Page(t, "What's Next", string.Format(CultureInfo.InvariantCulture, t.FeedUndone, film.Item.Name), null)
            : Page(t, what == Feedback.No ? t.FeedNo : t.FeedSeen, string.Format(CultureInfo.InvariantCulture, t.FeedDone, film.Item.Name), Button(t.FeedUndo, film, "undo"));
    }

    private (Guid User, BaseItem Item)? Title(string? user, string? item, string? token) =>
        Guid.TryParse(user, out var u) && Guid.TryParse(item, out var i) && Feedback.Check(u, i, token)
        && _users.GetUserById(u) is not null && _library.GetItemById(i) is { } found ? (u, found) : null;

    // Everything in the address is made here, from what was checked.
    private static string Button(string label, (Guid User, BaseItem Item) film, string what) =>
        $"<form method=\"post\" action=\"Feedback?user={film.User:N}&amp;item={film.Item.Id:N}&amp;what={what}&amp;token={Feedback.Token(film.User, film.Item.Id)}\"><button type=\"submit\" style=\"background:#7b5bd6;color:#fff;border:0;border-radius:8px;padding:10px 18px;font-size:15px;cursor:pointer;\">{WebUtility.HtmlEncode(label)}</button></form>";

    private ContentResult Page(Texts t, string title, string message, string? extra)
    {
        var html = $"""
<!DOCTYPE html><html lang="{t.Lang}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>{WebUtility.HtmlEncode(title)}</title></head>
<body style="margin:0;background:#f3f1f7;font-family:-apple-system,Segoe UI,Roboto,Helvetica,Arial,sans-serif;color:#1f1d2b;">
<div style="max-width:480px;margin:60px auto;background:#fff;border-radius:14px;padding:28px;text-align:center;">
<div style="font-size:12px;letter-spacing:2px;text-transform:uppercase;color:#7b5bd6;">What's Next</div>
<h1 style="font-family:Georgia,serif;font-size:24px;margin:10px 0 16px;">{WebUtility.HtmlEncode(title)}</h1>
<p style="font-size:16px;line-height:1.5;">{WebUtility.HtmlEncode(message)}</p>
{extra}
</div></body></html>
""";
        return Content(html, MediaTypeNames.Text.Html);
    }
}
