using System;
using System.Collections.Generic;
using System.Reflection;
using Jellyfin.Plugin.PopcornMatch.Configuration;
using Jellyfin.Plugin.PopcornMatch.Models;
using Jellyfin.Plugin.PopcornMatch.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.PopcornMatch.Controllers;

/// <summary>
/// The only part of Popcorn Match open to people without a Jellyfin account.
/// It is off unless an administrator turns guests on. A guest can ask to join one session with
/// the invite the host shows, and once the host lets them in they can only swipe in that session:
/// no library, no playback, no lists, nothing else of Jellyfin. Every call is checked against the
/// guest's secret, and anonymous calls are rate limited.
/// </summary>
[ApiController]
[Route("PopcornMatch/Guest")]
[AllowAnonymous]
public class GuestController : ControllerBase
{
    private readonly SessionStore _store;
    private readonly ILogger<GuestController> _logger;

    /// <summary>Initializes a new instance of the <see cref="GuestController"/> class.</summary>
    /// <param name="store">Sessions.</param>
    /// <param name="logger">Logger.</param>
    public GuestController(SessionStore store, ILogger<GuestController> logger)
    {
        _store = store;
        _logger = logger;
    }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    /// <summary>The guest page. It holds no data: everything comes after the host says yes.</summary>
    /// <returns>HTML.</returns>
    [HttpGet("")]
    public ActionResult Page()
    {
        Harden();
        if (!Config.EnableGuests)
        {
            return NotFound();
        }

        // The page loads its files by relative path: keep the address without a trailing slash.
        if (Request.Path.Value?.EndsWith('/') == true)
        {
            return Redirect("../Guest");
        }

        Response.Headers["Content-Security-Policy"] =
            "default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; connect-src 'self'; " +
            "font-src 'self' data:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
        var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream(typeof(Plugin).Namespace + ".Web.guest.html");
        if (stream is null)
        {
            return NotFound();
        }

        return File(stream, "text/html; charset=utf-8");
    }

    /// <summary>The settings a guest's screen needs (language, super likes...).</summary>
    /// <returns>The settings.</returns>
    [HttpGet("Config")]
    public ActionResult<ClientConfigDto> GetConfig()
    {
        Harden();
        var c = Config;
        if (!c.EnableGuests)
        {
            return NotFound();
        }

        return new ClientConfigDto
        {
            Language = c.Language,
            EnableGuests = true,
            EnableSoloMode = false,
            EnableSuperLike = c.EnableSuperLike,
            SuperLikesPerSession = c.SuperLikesPerSession,
            MaxUndo = Math.Clamp(c.MaxUndo, 0, 10),
            ShowOthersLikeCount = c.ShowOthersLikeCount,
            DefaultMaxRuntimeMinutes = c.DefaultMaxRuntimeMinutes,
            ShowCriticRating = c.ShowCriticRating,
            PollSeconds = Math.Clamp(c.PollSeconds, 1, 10),
            Provocations = new Dictionary<string, List<string>>
            {
                ["it"] = Lines(c.ProvocationsIt),
                ["en"] = Lines(c.ProvocationsEn)
            },
            Heartbreak = new Dictionary<string, List<string>>
            {
                ["it"] = Lines(c.HeartbreakIt),
                ["en"] = Lines(c.HeartbreakEn)
            }
        };
    }

    /// <summary>Asks to join with the invite from the host's QR. The host must say yes.</summary>
    /// <param name="request">Invite and name.</param>
    /// <returns>The guest's secret.</returns>
    [HttpPost("Join")]
    [RequestSizeLimit(2048)]
    public ActionResult<GuestJoinResultDto> Join([FromBody] GuestJoinRequest request)
    {
        Harden();
        if (!Config.EnableGuests)
        {
            return NotFound();
        }

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "?";
        if (!GuestGate.Allow("join:" + ip, 6, TimeSpan.FromMinutes(10))
            || !GuestGate.Allow("join:all", 60, TimeSpan.FromMinutes(10)))
        {
            _logger.LogWarning("Popcorn Match: too many guest join attempts from {Address}", ip);
            return StatusCode(StatusCodes.Status429TooManyRequests, "too_many");
        }

        var result = _store.RequestGuest(request?.Invite, request?.Name);
        if (result is null)
        {
            // Same answer whatever went wrong: wrong invite, expired, full, session over.
            return NotFound("invalid_invite");
        }

        _logger.LogInformation("Popcorn Match: a guest asked to join from {Address}", ip);
        return result;
    }

    /// <summary>The guest's session, once let in; otherwise where they stand.</summary>
    /// <param name="since">Last event seen.</param>
    /// <returns>The state.</returns>
    [HttpGet("State")]
    public ActionResult<GuestStateDto> GetState([FromQuery] long since = 0)
    {
        if (!Check(out var session, out var pid, out var fail))
        {
            if (fail == "ended")
            {
                return new GuestStateDto { Status = "ended" };
            }

            return Failure(fail);
        }

        var status = session!.GuestStatus(pid);
        var answer = new GuestStateDto { Status = status, Host = session.HostName() };
        if (status == "in")
        {
            answer.State = session.GetState(pid, since);
        }
        else if (status != "waiting")
        {
            _store.ForgetGuest(Secret());
        }

        return answer;
    }

    /// <summary>The cards of the session.</summary>
    /// <returns>Cards.</returns>
    [HttpGet("Deck")]
    public ActionResult<List<DeckCardDto>> GetDeck()
    {
        if (!Check(out var session, out var pid, out var fail))
        {
            return Failure(fail);
        }

        var deck = session!.GetDeck(pid, new HashSet<Guid>());
        if (deck is null)
        {
            return Failure("not_in");
        }

        return deck;
    }

    /// <summary>Votes on a card of the session.</summary>
    /// <param name="request">The vote.</param>
    /// <returns>The result.</returns>
    [HttpPost("Vote")]
    [RequestSizeLimit(2048)]
    public ActionResult<VoteResultDto> Vote([FromBody] VoteRequest request)
    {
        if (!Check(out var session, out var pid, out var fail))
        {
            return Failure(fail);
        }

        var kind = request.Kind?.ToLowerInvariant() switch
        {
            "nope" => VoteKind.Nope,
            "super" => VoteKind.Super,
            _ => VoteKind.Like
        };

        var result = session!.Vote(pid, request.ItemId, kind, request.Message);
        if (result is null)
        {
            return BadRequest("vote_refused");
        }

        return result;
    }

    /// <summary>Takes back the last vote.</summary>
    /// <returns>The card to show again.</returns>
    [HttpPost("Undo")]
    public ActionResult<UndoResultDto> Undo()
    {
        if (!Check(out var session, out var pid, out var fail))
        {
            return Failure(fail);
        }

        var result = session!.Undo(pid);
        if (result is null)
        {
            return BadRequest("nothing_to_undo");
        }

        return result;
    }

    /// <summary>Titles liked by some but not all.</summary>
    /// <returns>The list.</returns>
    [HttpGet("Near")]
    public ActionResult<List<NearMatchDto>> NearMatches()
    {
        if (!Check(out var session, out var pid, out var fail))
        {
            return Failure(fail);
        }

        var list = session!.NearMatches(pid);
        if (list is null)
        {
            return Failure("not_in");
        }

        return list;
    }

    /// <summary>Sends a heartbroken face to whoever turned down the guest's super like.</summary>
    /// <param name="request">The title.</param>
    /// <returns>How many people got it.</returns>
    [HttpPost("Sad")]
    [RequestSizeLimit(1024)]
    public ActionResult<int> Sad([FromBody] SadRequest request)
    {
        if (!Check(out var session, out var pid, out var fail))
        {
            return Failure(fail);
        }

        var sent = session!.SendSad(pid, request.ItemId);
        if (sent is null)
        {
            return Failure("not_in");
        }

        return sent.Value;
    }

    /// <summary>The guest's vote in the current duel of the tournament.</summary>
    /// <param name="request">Tournament, duel and side.</param>
    /// <returns>The tournament.</returns>
    [HttpPost("TourneyVote")]
    [RequestSizeLimit(512)]
    public ActionResult<TourneyDto> TourneyVote([FromBody] TourneyVoteRequest request)
    {
        if (!Check(out var session, out var pid, out var fail))
        {
            return Failure(fail);
        }

        var tourney = session!.VoteTourney(pid, request.Id, request.Duel, request.Side);
        if (tourney is null)
        {
            return BadRequest("tourney_refused");
        }

        return tourney;
    }

    /// <summary>Gives the wheel the guest's push.</summary>
    /// <param name="request">Wheel and strength.</param>
    /// <returns>The wheel.</returns>
    [HttpPost("WheelPush")]
    [RequestSizeLimit(512)]
    public ActionResult<WheelDto> WheelPush([FromBody] WheelPushRequest request)
    {
        if (!Check(out var session, out var pid, out var fail))
        {
            return Failure(fail);
        }

        var wheel = session!.PushWheel(pid, request.Id, request.Power);
        if (wheel is null)
        {
            return BadRequest("wheel_refused");
        }

        return wheel;
    }

    /// <summary>Tells the room that the guest is looking through the matches.</summary>
    /// <returns>No content.</returns>
    [HttpPost("Looking")]
    public ActionResult Looking()
    {
        if (!Check(out var session, out var pid, out var fail))
        {
            return Failure(fail);
        }

        session!.LookingAtMatches(pid);
        return NoContent();
    }

    /// <summary>Leaves the session. The secret stops working.</summary>
    /// <returns>No content.</returns>
    [HttpPost("Leave")]
    public ActionResult Leave()
    {
        Harden();
        var session = _store.FindGuest(Secret(), out var pid);
        if (session is not null)
        {
            session.CancelGuest(pid);
            if (session.RemoveParticipant(pid))
            {
                _store.Remove(session.Code);
            }
        }

        _store.ForgetGuest(Secret());
        return NoContent();
    }

    private static List<string> Lines(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? new List<string>()
            : new List<string>(text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private string Secret() => Request.Headers[GuestGate.Header].ToString();

    // Every guest call: guests on, a known secret, a live session, and a sane request rate.
    private bool Check(out SwipeSession? session, out string pid, out string fail)
    {
        Harden();
        session = null;
        pid = string.Empty;
        fail = "unknown_guest";
        if (!Config.EnableGuests)
        {
            fail = "guests_off";
            return false;
        }

        var secret = Secret();
        session = _store.FindGuest(secret, out pid);
        if (session is null)
        {
            fail = _store.KnowsGuest(secret) ? "ended" : "unknown_guest";
            return false;
        }

        if (!GuestGate.Allow("g:" + pid, 240, TimeSpan.FromMinutes(1)))
        {
            fail = "too_many";
            return false;
        }

        return true;
    }

    private ActionResult Failure(string fail) => fail switch
    {
        "too_many" => StatusCode(StatusCodes.Status429TooManyRequests, fail),
        "guests_off" => NotFound(),
        "ended" => NotFound("no_session"),
        _ => StatusCode(StatusCodes.Status403Forbidden, fail)
    };

    private void Harden()
    {
        Response.Headers["Cache-Control"] = "no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers["X-Frame-Options"] = "DENY";
    }
}
