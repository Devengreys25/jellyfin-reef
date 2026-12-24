using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Plugin.PopcornMatch.Configuration;
using Jellyfin.Plugin.PopcornMatch.Models;
using Jellyfin.Plugin.PopcornMatch.Services;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.Session;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.PopcornMatch.Controllers;

/// <summary>
/// The Popcorn Match API, used by the swipe interface.
/// </summary>
[ApiController]
[Route("PopcornMatch")]
[Authorize]
public class PopcornMatchController : ControllerBase
{
    private const string UserIdClaim = "Jellyfin-UserId";

    // Sent by each phone or browser tab, so one Jellyfin profile can be used by several people.
    private const string ClientHeader = "X-PopcornMatch-Client";

    private readonly SessionStore _store;
    private readonly CardBuilder _cards;
    private readonly WatchLaterService _watchLater;
    private readonly CollectionService _collections;
    private readonly IUserManager _userManager;
    private readonly ISessionManager _sessionManager;
    private readonly ILogger<PopcornMatchController> _logger;

    /// <summary>Initializes a new instance of the <see cref="PopcornMatchController"/> class.</summary>
    /// <param name="store">Sessions.</param>
    /// <param name="cards">Deck builder.</param>
    /// <param name="watchLater">Watch later playlists.</param>
    /// <param name="userManager">Users.</param>
    /// <param name="sessionManager">Devices.</param>
    /// <param name="logger">Logger.</param>
    public PopcornMatchController(
        SessionStore store,
        CardBuilder cards,
        WatchLaterService watchLater,
        CollectionService collections,
        IUserManager userManager,
        ISessionManager sessionManager,
        ILogger<PopcornMatchController> logger)
    {
        _store = store;
        _cards = cards;
        _watchLater = watchLater;
        _collections = collections;
        _userManager = userManager;
        _sessionManager = sessionManager;
        _logger = logger;
    }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    /// <summary>The web script. Public, because it loads before sign-in.</summary>
    /// <returns>JavaScript.</returns>
    [HttpGet("client.js")]
    [AllowAnonymous]
    public ActionResult GetClientScript() => Resource("client.js", "application/javascript");

    /// <summary>The web styles.</summary>
    /// <returns>CSS.</returns>
    [HttpGet("client.css")]
    [AllowAnonymous]
    public ActionResult GetClientStyles() => Resource("client.css", "text/css");

    /// <summary>The QR decoder, loaded only when someone scans.</summary>
    /// <returns>JavaScript.</returns>
    [HttpGet("jsqr.js")]
    [AllowAnonymous]
    public ActionResult GetQrDecoder() => Resource("jsqr.js", "application/javascript");

    /// <summary>Settings the interface needs.</summary>
    /// <returns>The settings.</returns>
    [HttpGet("Config")]
    public ActionResult<ClientConfigDto> GetClientConfig()
    {
        var c = Config;
        return new ClientConfigDto
        {
            Language = c.Language,
            EnableGuests = c.EnableGuests,
            EnableSoloMode = c.EnableSoloMode,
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

    /// <summary>Genres in the caller's library.</summary>
    /// <param name="itemType">"Movie" or "Series".</param>
    /// <returns>Genres.</returns>
    [HttpGet("Genres")]
    public ActionResult<List<string>> GetGenres([FromQuery] string itemType = "Movie")
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        return _cards.GetGenres(user, itemType);
    }

    /// <summary>The group sessions in progress on this server, to join with one tap.</summary>
    /// <returns>The list.</returns>
    [HttpGet("Sessions")]
    public ActionResult<List<OpenSessionDto>> OpenSessions()
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        var admin = user.HasPermission(PermissionKind.IsAdministrator);
        var list = _store.Open(Pid(), user.Id, admin, Config.ListOpenSessions);
        if (!Config.ListOpenSessions)
        {
            // Groups hidden: still list the ones this user can close.
            list = list.Where(s => s.Solo || s.CanClose).ToList();
        }

        return list;
    }

    /// <summary>Closes a session in progress (its host's user, or an administrator).</summary>
    /// <param name="code">The code.</param>
    /// <returns>No content.</returns>
    [HttpPost("Sessions/{code}/Close")]
    public ActionResult CloseSession([FromRoute] string code)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        if (!_store.CloseByUser(code, user.Id, user.HasPermission(PermissionKind.IsAdministrator)))
        {
            return StatusCode(StatusCodes.Status403Forbidden, "not_allowed");
        }

        _logger.LogInformation("Popcorn Match: session {Code} closed from the start screen", code);
        return NoContent();
    }

    /// <summary>The past evenings of the caller, with their matches.</summary>
    /// <returns>The evenings, the latest first.</returns>
    [HttpGet("Evenings")]
    public ActionResult<List<EveningDto>> Evenings()
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        return _cards.Evenings(user, EveningLog.Of(user.Id).Where(e => !_store.InProgress(e.Id)).Take(30));
    }

    /// <summary>Takes a past evening off the caller's list.</summary>
    /// <param name="id">The evening.</param>
    /// <returns>No content.</returns>
    [HttpDelete("Evenings/{id}")]
    public ActionResult ForgetEvening([FromRoute] Guid id)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        return EveningLog.Forget(user.Id, id) ? NoContent() : NotFound();
    }

    /// <summary>Starts a session.</summary>
    /// <param name="request">Filters and mode.</param>
    /// <returns>The state.</returns>
    [HttpPost("Sessions")]
    public ActionResult<SessionStateDto> CreateSession([FromBody] CreateSessionRequest request)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        var solo = string.Equals(request.Mode, "solo", StringComparison.OrdinalIgnoreCase);
        if (solo && !Config.EnableSoloMode)
        {
            return BadRequest("solo_disabled");
        }

        var deck = _cards.BuildDeck(user, request, Config.DeckSize, refused: EveningLog.Refused(new[] { user.Id }, Config.SkipRefusedDays));
        if (deck.Count == 0)
        {
            return NotFound("empty_deck");
        }

        var session = _store.Create(Pid(), user.Id, NameFor(user, request.Name), solo, request, deck);
        return session.GetState(Pid(), 0)!;
    }

    /// <summary>Joins a session with its code.</summary>
    /// <param name="code">The code.</param>
    /// <returns>The state.</returns>
    [HttpPost("Sessions/{code}/Join")]
    public ActionResult<SessionStateDto> Join([FromRoute] string code, [FromQuery] string? name = null)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        var session = _store.Get(code);
        if (session is null)
        {
            return NotFound("no_session");
        }

        if (!session.HasParticipant(Pid()))
        {
            // The deck was dealt with the host's permissions: what this person can't see in Jellyfin goes out of play,
            // and titles everyone can see take its place. The same for what they have already watched, when the session
            // is only for titles nobody has seen; the matches made so far stay.
            var hidden = HiddenFrom(session, user);
            var kept = hidden.Count;
            if (session.Filters.UnwatchedOnly)
            {
                hidden = hidden.Concat(_cards.WatchedBy(user, session.Filters, session.NotMatched())).ToHashSet();
            }

            if (!session.AddParticipant(Pid(), user.Id, NameFor(user, name), Config.SuperLikesPerSession, hidden))
            {
                return BadRequest("solo_session");
            }

            var needed = hidden.Count == 0 ? 0 : Math.Min(hidden.Count, Config.DeckSize - session.InPlayCount());
            if (needed > 0)
            {
                session.AddCards(Pid(), _cards.BuildDeck(user, session.Filters, needed, session.DeckIds(), Others(session, user), RefusedLately(session)), refill: true);
            }

            if (hidden.Count > 0)
            {
                session.TitlesChanged(Pid(), kept > 0 ? "in" : "seen");
            }
        }

        return session.GetState(Pid(), 0)!;
    }

    /// <summary>The session, plus events newer than <paramref name="since"/>.</summary>
    /// <param name="code">The code.</param>
    /// <param name="since">Last event seen.</param>
    /// <returns>The state.</returns>
    [HttpGet("Sessions/{code}")]
    public ActionResult<SessionStateDto> GetState([FromRoute] string code, [FromQuery] long since = 0)
    {
        var state = _store.Get(code)?.GetState(Pid(), since);
        if (state is null)
        {
            return NotFound("no_session");
        }

        return state;
    }

    /// <summary>The cards of the session.</summary>
    /// <param name="code">The code.</param>
    /// <param name="lang">Language, for the playlist name.</param>
    /// <returns>Cards.</returns>
    [HttpGet("Sessions/{code}/Deck")]
    public ActionResult<List<DeckCardDto>> GetDeck([FromRoute] string code, [FromQuery] string lang = "en")
    {
        var userId = CurrentUserId();
        var session = _store.Get(code);
        if (session is null || !session.HasParticipant(Pid()))
        {
            return NotFound("no_session");
        }

        var saved = _watchLater.GetSaved(userId, NormalizeLang(lang));
        return session.GetDeck(Pid(), saved)!;
    }

    /// <summary>Votes on a card.</summary>
    /// <param name="code">The code.</param>
    /// <param name="request">The vote.</param>
    /// <returns>The result.</returns>
    [HttpPost("Sessions/{code}/Vote")]
    public ActionResult<VoteResultDto> Vote([FromRoute] string code, [FromBody] VoteRequest request)
    {
        var kind = request.Kind?.ToLowerInvariant() switch
        {
            "nope" => VoteKind.Nope,
            "super" => VoteKind.Super,
            _ => VoteKind.Like
        };

        var result = _store.Get(code)?.Vote(Pid(), request.ItemId, kind, request.Message);
        if (result is null)
        {
            return BadRequest("vote_refused");
        }

        return result;
    }

    /// <summary>Starts the team wheel of fortune with the matches.</summary>
    /// <param name="code">The code.</param>
    /// <returns>The wheel.</returns>
    [HttpPost("Sessions/{code}/Wheel")]
    public ActionResult<WheelDto> StartWheel([FromRoute] string code)
    {
        var wheel = _store.Get(code)?.StartWheel(Pid());
        if (wheel is null)
        {
            return BadRequest("wheel_refused");
        }

        return wheel;
    }

    /// <summary>Gives the wheel your push.</summary>
    /// <param name="code">The code.</param>
    /// <param name="request">Wheel and strength.</param>
    /// <returns>The wheel.</returns>
    [HttpPost("Sessions/{code}/Wheel/Push")]
    public ActionResult<WheelDto> PushWheel([FromRoute] string code, [FromBody] WheelPushRequest request)
    {
        var wheel = _store.Get(code)?.PushWheel(Pid(), request.Id, request.Power);
        if (wheel is null)
        {
            return BadRequest("wheel_refused");
        }

        return wheel;
    }

    /// <summary>Spins now with the pushes so far (who started it, or the host).</summary>
    /// <param name="code">The code.</param>
    /// <returns>The wheel.</returns>
    [HttpPost("Sessions/{code}/Wheel/Spin")]
    public ActionResult<WheelDto> SpinWheel([FromRoute] string code)
    {
        var wheel = _store.Get(code)?.SpinWheelNow(Pid());
        if (wheel is null)
        {
            return BadRequest("wheel_refused");
        }

        return wheel;
    }

    /// <summary>Puts the wheel away after it has spun.</summary>
    /// <param name="code">The code.</param>
    /// <returns>No content.</returns>
    [HttpPost("Sessions/{code}/Wheel/Close")]
    public ActionResult CloseWheel([FromRoute] string code)
    {
        _store.Get(code)?.CloseWheel(Pid());
        return NoContent();
    }

    /// <summary>Starts a head-to-head tournament between the matches.</summary>
    /// <param name="code">The code.</param>
    /// <returns>The tournament.</returns>
    [HttpPost("Sessions/{code}/Tourney")]
    public ActionResult<TourneyDto> StartTourney([FromRoute] string code)
    {
        var tourney = _store.Get(code)?.StartTourney(Pid());
        if (tourney is null)
        {
            return BadRequest("tourney_refused");
        }

        return tourney;
    }

    /// <summary>Votes in the current duel.</summary>
    /// <param name="code">The code.</param>
    /// <param name="request">Tournament, duel and side.</param>
    /// <returns>The tournament.</returns>
    [HttpPost("Sessions/{code}/Tourney/Vote")]
    public ActionResult<TourneyDto> VoteTourney([FromRoute] string code, [FromBody] TourneyVoteRequest request)
    {
        var tourney = _store.Get(code)?.VoteTourney(Pid(), request.Id, request.Duel, request.Side);
        if (tourney is null)
        {
            return BadRequest("tourney_refused");
        }

        return tourney;
    }

    /// <summary>Decides the current duel now (who started it, or the host).</summary>
    /// <param name="code">The code.</param>
    /// <returns>The tournament.</returns>
    [HttpPost("Sessions/{code}/Tourney/Next")]
    public ActionResult<TourneyDto> NextDuel([FromRoute] string code)
    {
        var tourney = _store.Get(code)?.NextDuel(Pid());
        if (tourney is null)
        {
            return BadRequest("tourney_refused");
        }

        return tourney;
    }

    /// <summary>Puts the tournament away once it has a champion.</summary>
    /// <param name="code">The code.</param>
    /// <returns>No content.</returns>
    [HttpPost("Sessions/{code}/Tourney/Close")]
    public ActionResult CloseTourney([FromRoute] string code)
    {
        _store.Get(code)?.CloseTourney(Pid());
        return NoContent();
    }

    /// <summary>The big-screen view of a group session, for a TV (read only).</summary>
    /// <param name="code">The code.</param>
    /// <returns>The board.</returns>
    [HttpGet("Sessions/{code}/Board")]
    public ActionResult<BoardDto> Board([FromRoute] string code)
    {
        var session = _store.Get(code);
        if (session is null || session.Solo)
        {
            return NotFound("no_session");
        }

        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        return session.Board(HiddenFrom(session, user));
    }

    /// <summary>Tells the room that the caller is looking through the matches.</summary>
    /// <param name="code">The code.</param>
    /// <returns>No content.</returns>
    [HttpPost("Sessions/{code}/Looking")]
    public ActionResult LookingAtMatches([FromRoute] string code)
    {
        var session = _store.Get(code);
        if (session is null || !session.LookingAtMatches(Pid()))
        {
            return NotFound("no_session");
        }

        return NoContent();
    }

    /// <summary>Sends a heartbroken face to whoever turned down your super like.</summary>
    /// <param name="code">The code.</param>
    /// <param name="request">The title.</param>
    /// <returns>How many people got it.</returns>
    [HttpPost("Sessions/{code}/Sad")]
    public ActionResult<int> Sad([FromRoute] string code, [FromBody] SadRequest request)
    {
        var sent = _store.Get(code)?.SendSad(Pid(), request.ItemId);
        if (sent is null)
        {
            return NotFound();
        }

        return sent.Value;
    }

    /// <summary>Takes back the last vote.</summary>
    /// <param name="code">The code.</param>
    /// <returns>The card to show again.</returns>
    [HttpPost("Sessions/{code}/Undo")]
    public ActionResult<UndoResultDto> Undo([FromRoute] string code)
    {
        var result = _store.Get(code)?.Undo(Pid());
        if (result is null)
        {
            return BadRequest("nothing_to_undo");
        }

        return result;
    }

    /// <summary>Draws more titles with the same filters and adds them for everyone.</summary>
    /// <param name="code">The code.</param>
    /// <returns>How many titles were added.</returns>
    [HttpPost("Sessions/{code}/More")]
    public ActionResult<int> MoreCards([FromRoute] string code)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        var session = _store.Get(code);
        if (session is null || !session.HasParticipant(Pid()))
        {
            return NotFound("no_session");
        }

        var cards = _cards.BuildDeck(user, session.Filters, Config.DeckSize, session.DeckIds(), Others(session, user), RefusedLately(session));
        if (cards.Count == 0)
        {
            return NotFound("no_more");
        }

        return session.AddCards(Pid(), cards);
    }

    /// <summary>Starts the deck again for the caller.</summary>
    /// <param name="code">The code.</param>
    /// <returns>The state.</returns>
    [HttpPost("Sessions/{code}/Reset")]
    public ActionResult<SessionStateDto> Reset([FromRoute] string code)
    {
        var session = _store.Get(code);
        if (session is null || !session.Reset(Pid(), Config.SuperLikesPerSession))
        {
            return NotFound("no_session");
        }

        return session.GetState(Pid(), long.MaxValue)!;
    }

    /// <summary>Titles some of the group liked, for when there is no match.</summary>
    /// <param name="code">The code.</param>
    /// <returns>The list.</returns>
    [HttpGet("Sessions/{code}/Near")]
    public ActionResult<List<NearMatchDto>> NearMatches([FromRoute] string code)
    {
        var list = _store.Get(code)?.NearMatches(Pid());
        if (list is null)
        {
            return NotFound("no_session");
        }

        return list;
    }

    /// <summary>Chooses one title from the list or the matches.</summary>
    /// <param name="code">The code.</param>
    /// <returns>The card.</returns>
    [HttpGet("Sessions/{code}/Pick")]
    public ActionResult<CardDto> Pick([FromRoute] string code)
    {
        var session = _store.Get(code);
        if (session is null || !session.HasParticipant(Pid()))
        {
            return NotFound("no_session");
        }

        var card = session.Pick();
        if (card is null)
        {
            return NotFound("empty_list");
        }

        return card;
    }

    /// <summary>Ends a session for everyone. Only its creator can do this.</summary>
    /// <param name="code">The code.</param>
    /// <returns>No content.</returns>
    [HttpPost("Sessions/{code}/End")]
    public ActionResult End([FromRoute] string code)
    {
        var session = _store.Get(code);
        if (session is null)
        {
            return NoContent();
        }

        if (session.HostId != Pid())
        {
            return StatusCode(StatusCodes.Status403Forbidden, "not_host");
        }

        _store.Remove(session.Code);
        return NoContent();
    }

    /// <summary>
    /// After the caller has created a SyncPlay group (with Jellyfin's own SyncPlay API and their own
    /// permissions), invites the others in the session to join it.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="request">Group and title.</param>
    /// <returns>How many were invited.</returns>
    [HttpPost("Sessions/{code}/SyncPlay")]
    public ActionResult<int> InviteSyncPlay([FromRoute] string code, [FromBody] SyncPlayInviteRequest request)
    {
        var sent = _store.Get(code)?.InviteSyncPlay(Pid(), request.ItemId, request.GroupId);
        if (sent is null)
        {
            return BadRequest("syncplay_refused");
        }

        return sent.Value;
    }

    /// <summary>The collections the caller can add the matches to.</summary>
    /// <returns>Whether they may, and the list.</returns>
    [HttpGet("Collections")]
    public ActionResult<CollectionListDto> GetCollections()
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        var can = CollectionService.CanManage(user);
        return new CollectionListDto { CanManage = can, Collections = can ? _collections.List(user) : new List<CollectionDto>() };
    }

    /// <summary>Puts all the matches of the session (or the solo picks) into a collection.</summary>
    /// <param name="code">The code.</param>
    /// <param name="request">Existing collection or new name.</param>
    /// <returns>The collection.</returns>
    [HttpPost("Sessions/{code}/Collection")]
    public async Task<ActionResult<CollectionDto>> AddToCollection([FromRoute] string code, [FromBody] AddToCollectionRequest request)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        if (!CollectionService.CanManage(user))
        {
            return StatusCode(StatusCodes.Status403Forbidden, "no_collection_permission");
        }

        var state = _store.Get(code)?.GetState(Pid(), long.MaxValue);
        if (state is null)
        {
            return NotFound("no_session");
        }

        if (state.Matches.Count == 0)
        {
            return BadRequest("no_matches");
        }

        var result = await _collections.Add(user, state.Matches, request.CollectionId, request.Name).ConfigureAwait(false);
        if (result is null)
        {
            return BadRequest("collection_refused");
        }

        return result;
    }

    /// <summary>Opens (or renews for 60 minutes) the guest invite. Host only.</summary>
    /// <param name="code">The code.</param>
    /// <returns>The invite token.</returns>
    [HttpPost("Sessions/{code}/Guests/Open")]
    public ActionResult<GuestInviteDto> OpenGuests([FromRoute] string code)
    {
        var session = _store.Get(code);
        if (session is null)
        {
            return NotFound("no_session");
        }

        if (!Config.EnableGuests)
        {
            return StatusCode(StatusCodes.Status403Forbidden, "guests_off");
        }

        var invite = _store.OpenGuests(session, Pid());
        if (invite is null)
        {
            return StatusCode(StatusCodes.Status403Forbidden, "not_host");
        }

        _logger.LogInformation("Popcorn Match: guest invite opened for session {Code}", session.Code);
        return invite;
    }

    /// <summary>Closes the guest invite. Host only.</summary>
    /// <param name="code">The code.</param>
    /// <returns>No content.</returns>
    [HttpPost("Sessions/{code}/Guests/Close")]
    public ActionResult CloseGuests([FromRoute] string code)
    {
        var session = _store.Get(code);
        if (session is null || !_store.CloseGuests(session, Pid()))
        {
            return StatusCode(StatusCodes.Status403Forbidden, "not_host");
        }

        return NoContent();
    }

    /// <summary>Lets a waiting guest in, or not. Host only.</summary>
    /// <param name="code">The code.</param>
    /// <param name="requestId">The request.</param>
    /// <param name="accept">True to let them in.</param>
    /// <returns>No content.</returns>
    [HttpPost("Sessions/{code}/Guests/{requestId}")]
    public ActionResult DecideGuest([FromRoute] string code, [FromRoute] string requestId, [FromQuery] bool accept)
    {
        var session = _store.Get(code);
        if (session is null || !Config.EnableGuests
            || !session.DecideGuest(Pid(), requestId, accept, Math.Clamp(Config.MaxGuestsPerSession, 1, 10)))
        {
            return BadRequest("guest_refused");
        }

        _logger.LogInformation("Popcorn Match: guest {Decision} in session {Code}", accept ? "let in" : "turned away", session.Code);
        return NoContent();
    }

    /// <summary>Sends a guest away. Host only.</summary>
    /// <param name="code">The code.</param>
    /// <param name="name">The guest's name.</param>
    /// <returns>No content.</returns>
    [HttpPost("Sessions/{code}/Guests/Remove")]
    public ActionResult RemoveGuest([FromRoute] string code, [FromQuery] string name)
    {
        var session = _store.Get(code);
        if (session is null || !session.RemoveGuest(Pid(), name ?? string.Empty))
        {
            return BadRequest("guest_refused");
        }

        return NoContent();
    }

    /// <summary>Leaves a session.</summary>
    /// <param name="code">The code.</param>
    /// <returns>No content.</returns>
    [HttpPost("Sessions/{code}/Leave")]
    public ActionResult Leave([FromRoute] string code)
    {
        var session = _store.Get(code);
        if (session is not null && session.RemoveParticipant(Pid()))
        {
            _store.Remove(session.Code);
        }

        return NoContent();
    }

    /// <summary>Adds a title to the caller's watch later playlist, or removes it.</summary>
    /// <param name="itemId">Item.</param>
    /// <param name="lang">Language, for the playlist name.</param>
    /// <returns>Whether it is now saved.</returns>
    [HttpPost("WatchLater/{itemId}")]
    public async Task<ActionResult<bool>> ToggleWatchLater([FromRoute] Guid itemId, [FromQuery] string lang = "en")
    {
        try
        {
            return await _watchLater.Toggle(CurrentUserId(), itemId, NormalizeLang(lang)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Popcorn Match: watch later failed");
            return StatusCode(StatusCodes.Status500InternalServerError, "watch_later_failed");
        }
    }

    /// <summary>The caller's other devices that can be told to play.</summary>
    /// <param name="deviceId">The phone's own device id, left out of the list.</param>
    /// <returns>Devices.</returns>
    [HttpGet("Devices")]
    public ActionResult<List<DeviceDto>> GetDevices([FromQuery] string? deviceId = null)
    {
        var userId = CurrentUserId();
        return _sessionManager.Sessions
            .Where(s => s.UserId == userId && s.SupportsRemoteControl && s.DeviceId != deviceId)
            .Select(s => new DeviceDto { SessionId = s.Id, Name = s.DeviceName, Client = s.Client })
            .ToList();
    }

    /// <summary>Starts a title on one of the caller's devices.</summary>
    /// <param name="request">What and where.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>No content.</returns>
    [HttpPost("Play")]
    public async Task<ActionResult> PlayOnDevice([FromBody] PlayOnDeviceRequest request, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        var target = _sessionManager.Sessions.FirstOrDefault(s => s.Id == request.TargetSessionId && s.UserId == userId);
        if (target is null)
        {
            return NotFound("no_device");
        }

        var controlling = _sessionManager.Sessions.FirstOrDefault(s => s.UserId == userId && s.DeviceId == request.DeviceId) ?? target;

        await _sessionManager.SendPlayCommand(
            controlling.Id,
            target.Id,
            new PlayRequest
            {
                ItemIds = new[] { request.ItemId },
                PlayCommand = PlayCommand.PlayNow,
                ControllingUserId = userId
            },
            cancellationToken).ConfigureAwait(false);

        return NoContent();
    }

    private static string NormalizeLang(string? lang) => lang is not null && lang.StartsWith("it", StringComparison.OrdinalIgnoreCase) ? "it" : "en";

    private static List<string> Lines(string? text) =>
        (text ?? string.Empty)
            .Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0)
            .Take(20)
            .ToList();

    private ActionResult Resource(string name, string contentType)
    {
        var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream(typeof(Plugin).Namespace + ".Web." + name);
        if (stream is null)
        {
            return NotFound();
        }

        Response.Headers["Cache-Control"] = "no-cache";
        return File(stream, contentType + "; charset=utf-8");
    }

    /// <summary>Who is calling: the Jellyfin user plus the phone or tab they use.</summary>
    private string Pid()
    {
        var client = Request.Headers[ClientHeader].ToString();
        var clean = new string((client ?? string.Empty).Where(ch => char.IsAsciiLetterOrDigit(ch) || ch == '-').Take(40).ToArray());
        return CurrentUserId().ToString("N") + ":" + clean;
    }

    private static string NameFor(Jellyfin.Database.Implementations.Entities.User user, string? requested)
    {
        var name = (requested ?? string.Empty).Trim();
        return name.Length > 0 ? name : user.Username;
    }

    private Guid CurrentUserId()
    {
        var value = User.FindFirst(UserIdClaim)?.Value;
        return Guid.TryParse(value, out var id) ? id : Guid.Empty;
    }

    private HashSet<Guid> HiddenFrom(SwipeSession session, Jellyfin.Database.Implementations.Entities.User user) =>
        session.HiddenFrom(user.Id, titles => _cards.HiddenFrom(user, session.Filters, titles));

    private static HashSet<Guid> RefusedLately(SwipeSession session) => EveningLog.Refused(session.UserIds(), Config.SkipRefusedDays);

    private List<Jellyfin.Database.Implementations.Entities.User> Others(SwipeSession session, Jellyfin.Database.Implementations.Entities.User user)
    {
        var list = new List<Jellyfin.Database.Implementations.Entities.User>();
        foreach (var id in session.UserIds())
        {
            if (!id.Equals(user.Id) && _userManager.GetUserById(id) is { } other)
            {
                list.Add(other);
            }
        }

        return list;
    }

    private Jellyfin.Database.Implementations.Entities.User? CurrentUser()
    {
        var id = CurrentUserId();
        return id == Guid.Empty ? null : _userManager.GetUserById(id);
    }
}
