using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using Jellyfin.Plugin.PopcornMatch.Configuration;
using Jellyfin.Plugin.PopcornMatch.Models;

namespace Jellyfin.Plugin.PopcornMatch.Services;

/// <summary>Kinds of vote.</summary>
public enum VoteKind
{
    /// <summary>Not for me.</summary>
    Nope,

    /// <summary>I'd watch it.</summary>
    Like,

    /// <summary>I really want this one.</summary>
    Super
}

/// <summary>
/// Keeps the running sessions in memory. Sessions are short-lived (one evening),
/// so nothing is written to disk; a server restart simply ends them.
/// </summary>
public class SessionStore
{
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly ConcurrentDictionary<string, SwipeSession> _sessions = new(StringComparer.OrdinalIgnoreCase);

    // Guests: hash of an invite or of a guest secret -> session code. Tokens themselves are never kept.
    private readonly ConcurrentDictionary<string, string> _invites = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, string> _guests = new(StringComparer.Ordinal);

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    /// <summary>Creates a session and makes the caller its host.</summary>
    /// <param name="hostId">Host participant id (user and device).</param>
    /// <param name="hostUserId">Host Jellyfin user.</param>
    /// <param name="hostName">Host display name.</param>
    /// <param name="solo">True for a solo session.</param>
    /// <param name="filters">The filters used.</param>
    /// <param name="cards">The deck, already shuffled.</param>
    /// <returns>The new session.</returns>
    public SwipeSession Create(string hostId, Guid hostUserId, string hostName, bool solo, CreateSessionRequest filters, IReadOnlyList<CardDto> cards)
    {
        Cleanup();
        var session = new SwipeSession(NewCode(), hostId, solo, filters, cards);
        session.AddParticipant(hostId, hostUserId, hostName, Config.SuperLikesPerSession);
        _sessions[session.Code] = session;
        return session;
    }

    /// <summary>Finds a session by code.</summary>
    /// <param name="code">The code.</param>
    /// <returns>The session, or null.</returns>
    public SwipeSession? Get(string code)
    {
        Cleanup();
        if (_sessions.TryGetValue(code.Trim(), out var s))
        {
            s.Touch();
            return s;
        }

        return null;
    }

    /// <summary>Whether an evening is still going on.</summary>
    /// <param name="id">The evening's id.</param>
    /// <returns>True if so.</returns>
    public bool InProgress(Guid id)
    {
        Cleanup();
        return _sessions.Values.Any(s => s.Id == id);
    }

    /// <summary>Removes a session.</summary>
    /// <param name="code">The code.</param>
    public void Remove(string code)
    {
        _sessions.TryRemove(code, out _);
        DropGuestLinks();
    }

    /// <summary>
    /// The sessions in progress, most recent first: every group session, plus the caller's own
    /// solo sessions (so they can be closed).
    /// </summary>
    /// <param name="pid">Caller.</param>
    /// <param name="userId">Caller's Jellyfin user.</param>
    /// <param name="isAdmin">Whether the caller is an administrator.</param>
    /// <param name="includeGroups">Whether to list group sessions too.</param>
    /// <returns>Up to 20 sessions.</returns>
    public List<OpenSessionDto> Open(string pid, Guid userId, bool isAdmin, bool includeGroups)
    {
        Cleanup();
        return _sessions.Values
            .Where(s => s.Solo ? s.HostUserId() == userId : includeGroups)
            .OrderByDescending(s => s.LastActivity)
            .Take(20)
            .Select(s =>
            {
                var dto = s.Summary(pid);
                dto.Solo = s.Solo;
                dto.CanClose = isAdmin || s.HostUserId() == userId;
                return dto;
            })
            .ToList();
    }

    /// <summary>Closes a session for good, if the caller is its host's user or an administrator.</summary>
    /// <param name="code">The code.</param>
    /// <param name="userId">Caller's Jellyfin user.</param>
    /// <param name="isAdmin">Whether the caller is an administrator.</param>
    /// <returns>False if not found or not allowed.</returns>
    public bool CloseByUser(string code, Guid userId, bool isAdmin)
    {
        if (!_sessions.TryGetValue(code, out var s) || !(isAdmin || s.HostUserId() == userId))
        {
            return false;
        }

        Remove(code);
        return true;
    }

    /// <summary>Opens (or renews) the guest invite of a session. Host only.</summary>
    /// <param name="session">The session.</param>
    /// <param name="pid">Caller.</param>
    /// <returns>The invite, or null if not allowed.</returns>
    public GuestInviteDto? OpenGuests(SwipeSession session, string pid)
    {
        if (!Config.EnableGuests)
        {
            return null;
        }

        var token = GuestGate.NewToken();
        var hash = GuestGate.Hash(token)!;
        var until = session.OpenGuests(pid, hash, TimeSpan.FromMinutes(60), out var oldHash);
        if (until is null)
        {
            return null;
        }

        if (oldHash is not null)
        {
            _invites.TryRemove(oldHash, out _);
        }

        _invites[hash] = session.Code;
        return new GuestInviteDto { Invite = token, Until = until.Value };
    }

    /// <summary>Closes the guest invite. Guests already in stay.</summary>
    /// <param name="session">The session.</param>
    /// <param name="pid">Caller.</param>
    /// <returns>False if not the host.</returns>
    public bool CloseGuests(SwipeSession session, string pid)
    {
        var old = session.CloseGuests(pid);
        if (old is null)
        {
            return false;
        }

        if (old.Length > 0)
        {
            _invites.TryRemove(old, out _);
        }

        return true;
    }

    /// <summary>A guest asks to join with an invite. Every failure looks the same from outside.</summary>
    /// <param name="invite">Invite token.</param>
    /// <param name="name">Guest name.</param>
    /// <returns>The guest's secret and the host's name, or null.</returns>
    public GuestJoinResultDto? RequestGuest(string? invite, string? name)
    {
        Cleanup();
        var hash = GuestGate.Hash(invite);
        var clean = GuestGate.CleanName(name);
        if (hash is null || clean is null || !Config.EnableGuests
            || !_invites.TryGetValue(hash, out var code) || !_sessions.TryGetValue(code, out var session))
        {
            return null;
        }

        var secret = GuestGate.NewToken();
        var secretHash = GuestGate.Hash(secret)!;
        var host = session.RequestGuest(hash, secretHash, clean, Math.Clamp(Config.MaxGuestsPerSession, 1, 10));
        if (host is null)
        {
            return null;
        }

        _guests[secretHash] = session.Code;
        return new GuestJoinResultDto { Secret = secret, Host = host };
    }

    /// <summary>Finds the session of a guest from the secret they sent.</summary>
    /// <param name="secret">The secret.</param>
    /// <param name="pid">The guest's participant id.</param>
    /// <returns>The session, or null.</returns>
    public SwipeSession? FindGuest(string? secret, out string pid)
    {
        pid = string.Empty;
        var hash = GuestGate.Hash(secret);
        if (hash is null || !_guests.TryGetValue(hash, out var code))
        {
            return null;
        }

        pid = SwipeSession.GuestPid(hash);
        return Get(code);
    }

    /// <summary>Checks a guest secret, also for sessions that are over.</summary>
    /// <param name="secret">The secret.</param>
    /// <returns>True if the secret was ever handed out and is still remembered.</returns>
    public bool KnowsGuest(string? secret)
    {
        var hash = GuestGate.Hash(secret);
        return hash is not null && _guests.ContainsKey(hash);
    }

    /// <summary>Forgets a guest (they left or were sent away).</summary>
    /// <param name="secret">The secret.</param>
    public void ForgetGuest(string? secret)
    {
        var hash = GuestGate.Hash(secret);
        if (hash is not null)
        {
            _guests.TryRemove(hash, out _);
        }
    }

    private void DropGuestLinks()
    {
        foreach (var pair in _invites)
        {
            if (!_sessions.TryGetValue(pair.Value, out var s) || !s.InviteIs(pair.Key))
            {
                _invites.TryRemove(pair.Key, out _);
            }
        }

        // Guests of a finished session are remembered for a while, so they can be told it ended.
        foreach (var pair in _guests)
        {
            if (!_sessions.ContainsKey(pair.Value) && _guests.Count > 200)
            {
                _guests.TryRemove(pair.Key, out _);
            }
        }
    }

    private void Cleanup()
    {
        var limit = TimeSpan.FromMinutes(Math.Max(10, Config.SessionTimeoutMinutes));
        foreach (var pair in _sessions)
        {
            if (DateTime.UtcNow - pair.Value.LastActivity > limit)
            {
                _sessions.TryRemove(pair.Key, out _);
            }
        }

        DropGuestLinks();
    }

    private string NewCode()
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var chars = new char[4];
            for (var i = 0; i < chars.Length; i++)
            {
                chars[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];
            }

            var code = new string(chars);
            if (!_sessions.ContainsKey(code))
            {
                return code;
            }
        }

        return Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
    }
}

/// <summary>One evening of swiping.</summary>
public class SwipeSession
{
    private readonly object _lock = new();
    private readonly Dictionary<string, Participant> _participants = new(StringComparer.Ordinal);
    private readonly List<Guid> _matches = new();
    private readonly Dictionary<Guid, CardDto> _cards;
    private readonly Dictionary<string, PendingGuest> _pending = new(StringComparer.Ordinal);
    private readonly HashSet<string> _refused = new(StringComparer.Ordinal);
    private readonly HashSet<string> _removed = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTime> _lastLooking = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, (int Deck, HashSet<Guid> Hidden)> _hidden = new();

    // Each "more titles" starts a new round (deck). Cards of the first deck are round 0.
    private readonly Dictionary<Guid, int> _cardRound = new();
    private int _round;
    private int _allDoneRound = -1;
    private Wheel? _wheel;
    private int _wheelSeq;
    private Tourney? _tourney;
    private int _tourneySeq;
    private string? _inviteHash;
    private DateTime _inviteUntil;
    private long _seq;

    /// <summary>Initializes a new instance of the <see cref="SwipeSession"/> class.</summary>
    /// <param name="code">Join code.</param>
    /// <param name="hostId">Host user.</param>
    /// <param name="solo">Solo mode.</param>
    /// <param name="filters">Filters.</param>
    /// <param name="cards">Deck.</param>
    public SwipeSession(string code, string hostId, bool solo, CreateSessionRequest filters, IReadOnlyList<CardDto> cards)
    {
        Code = code;
        HostId = hostId;
        Solo = solo;
        Filters = filters;
        Deck = cards.Select(c => c.Id).ToList();
        _cards = cards.ToDictionary(c => c.Id);
        LastActivity = DateTime.UtcNow;
    }

    /// <summary>Gets the join code.</summary>
    public string Code { get; }

    /// <summary>Gets what identifies this evening for good: codes come back.</summary>
    public Guid Id { get; } = Guid.NewGuid();

    /// <summary>Gets the host.</summary>
    public string HostId { get; }

    /// <summary>Gets a value indicating whether this is a solo session.</summary>
    public bool Solo { get; }

    /// <summary>Gets the filters.</summary>
    public CreateSessionRequest Filters { get; }

    /// <summary>Gets the deck order, the same for everyone.</summary>
    public List<Guid> Deck { get; }

    /// <summary>Gets a copy of the ids already in the deck.</summary>
    /// <returns>The ids.</returns>
    public HashSet<Guid> DeckIds()
    {
        lock (_lock)
        {
            return new HashSet<Guid>(Deck);
        }
    }

    /// <summary>The titles that aren't a match.</summary>
    /// <returns>The ids.</returns>
    public List<Guid> NotMatched()
    {
        lock (_lock)
        {
            return Deck.Where(id => !_matches.Contains(id)).ToList();
        }
    }

    // Who has been here tonight, also if they left before the end.
    private readonly List<(string Name, Guid User)> _people = new();
    private readonly DateTime _started = DateTime.UtcNow;

    private void Remember()
    {
        if (Solo || !Config.KeepEvenings)
        {
            return;
        }

        EveningLog.Keep(new EveningLog.Evening
        {
            Id = Id,
            At = _started,
            ItemType = Filters.ItemType,
            Names = _people.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            Users = _people.Select(p => p.User).Where(u => !u.Equals(Guid.Empty)).Distinct().ToList(),
            Matches = _matches.ToList(),
        });
    }

    private List<Guid> Accounts() => _participants.Values.Select(p => p.UserId).Where(u => !u.Equals(Guid.Empty)).Distinct().ToList();

    /// <summary>Adds more titles at the end of the deck, for everyone.</summary>
    /// <param name="pid">Who asked.</param>
    /// <param name="cards">New cards.</param>
    /// <param name="refill">These titles only replace those that went out of play: same round, no announcement.</param>
    /// <returns>How many were added.</returns>
    public int AddCards(string pid, IEnumerable<CardDto> cards, bool refill = false)
    {
        lock (_lock)
        {
            var added = 0;
            var round = refill ? _round : _round + 1;
            foreach (var card in cards)
            {
                if (_cards.ContainsKey(card.Id))
                {
                    continue;
                }

                _cards[card.Id] = card;
                _cardRound[card.Id] = round;
                Deck.Add(card.Id);
                added++;
            }

            if (refill)
            {
                return added;
            }

            if (added > 0)
            {
                // A new deck: like counts start again and everyone gets their super likes back.
                _round = round;
                foreach (var p in _participants.Values)
                {
                    p.SuperLikesLeft = Math.Max(p.SuperLikesLeft, Math.Max(0, Config.SuperLikesPerSession));
                }
            }

            if (added > 0 && _participants.TryGetValue(pid, out var me))
            {
                foreach (var other in _participants.Values.Where(p => p.Id != pid))
                {
                    AddEvent(other, "deck", null, me.Name, added.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
            }

            return added;
        }
    }

    /// <summary>Gets the last time anyone used the session.</summary>
    public DateTime LastActivity { get; private set; }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    private static int MaxUndo => Math.Clamp(Config.MaxUndo, 0, 10);

    /// <summary>Marks the session as used.</summary>
    public void Touch() => LastActivity = DateTime.UtcNow;

    /// <summary>Gets a card by id.</summary>
    /// <param name="id">Item id.</param>
    /// <returns>The card, or null.</returns>
    public CardDto? GetCard(Guid id) => _cards.TryGetValue(id, out var c) ? c : null;

    /// <summary>Checks whether a user is in the session.</summary>
    /// <param name="pid">User.</param>
    /// <returns>True if so.</returns>
    public bool HasParticipant(string pid)
    {
        lock (_lock)
        {
            return _participants.ContainsKey(pid);
        }
    }

    /// <summary>Adds someone (no-op if already in).</summary>
    /// <param name="pid">Participant id (user and device).</param>
    /// <param name="userId">Jellyfin user.</param>
    /// <param name="name">Display name.</param>
    /// <param name="superLikes">Super likes to give.</param>
    /// <param name="hidden">Titles of the deck this person can't see in Jellyfin.</param>
    /// <returns>False if the session is solo and owned by someone else.</returns>
    public bool AddParticipant(string pid, Guid userId, string name, int superLikes, IReadOnlyCollection<Guid>? hidden = null)
    {
        lock (_lock)
        {
            if (_participants.ContainsKey(pid))
            {
                return true;
            }

            if (Solo && _participants.Count > 0)
            {
                return false;
            }

            AddLocked(pid, userId, name, superLikes, false);
            if (hidden is { Count: > 0 } && _participants.TryGetValue(pid, out var me))
            {
                me.Hidden.UnionWith(hidden);
                if (_wheel is not null && !_wheel.Items.All(InPlay))
                {
                    _wheel = null;
                }

                if (_tourney is not null && !_tourney.Current.Concat(_tourney.Next).All(InPlay))
                {
                    _tourney = null;
                }
            }

            return true;
        }
    }

    /// <summary>Tells the others that the titles in play changed because this person came in.</summary>
    /// <param name="pid">Who came in.</param>
    /// <param name="why">in: titles they can't see in Jellyfin; seen: titles they have already watched.</param>
    public void TitlesChanged(string pid, string why)
    {
        lock (_lock)
        {
            if (_participants.TryGetValue(pid, out var me))
            {
                foreach (var other in _participants.Values.Where(p => p.Id != pid))
                {
                    AddEvent(other, "titles", null, me.Name, why);
                }
            }
        }
    }

    /// <summary>The participant id of a guest, from the hash of their secret.</summary>
    /// <param name="secretHash">Hash of the secret.</param>
    /// <returns>The id.</returns>
    public static string GuestPid(string secretHash) => "guest:" + secretHash;

    /// <summary>Checks whether this is the current, unexpired invite.</summary>
    /// <param name="inviteHash">Hash of the invite.</param>
    /// <returns>True if so.</returns>
    public bool InviteIs(string inviteHash)
    {
        lock (_lock)
        {
            return _inviteHash is not null && DateTime.UtcNow < _inviteUntil
                && CryptographicOperations.FixedTimeEquals(
                    System.Text.Encoding.ASCII.GetBytes(_inviteHash),
                    System.Text.Encoding.ASCII.GetBytes(inviteHash));
        }
    }

    /// <summary>Opens or renews the guest invite. Host only, group sessions only.</summary>
    /// <param name="pid">Caller.</param>
    /// <param name="inviteHash">Hash of the new invite.</param>
    /// <param name="ttl">How long it works.</param>
    /// <param name="oldHash">The invite it replaces, if any.</param>
    /// <returns>When it stops working, or null if not allowed.</returns>
    public DateTime? OpenGuests(string pid, string inviteHash, TimeSpan ttl, out string? oldHash)
    {
        lock (_lock)
        {
            oldHash = null;
            if (Solo || pid != HostId)
            {
                return null;
            }

            oldHash = _inviteHash;
            _inviteHash = inviteHash;
            _inviteUntil = DateTime.UtcNow + ttl;
            return _inviteUntil;
        }
    }

    /// <summary>Closes the guest invite and turns away anyone still waiting. Host only.</summary>
    /// <param name="pid">Caller.</param>
    /// <returns>The old invite hash ("" if none), or null if not the host.</returns>
    public string? CloseGuests(string pid)
    {
        lock (_lock)
        {
            if (pid != HostId)
            {
                return null;
            }

            var old = _inviteHash ?? string.Empty;
            _inviteHash = null;
            foreach (var p in _pending.Values)
            {
                _refused.Add(GuestPid(p.SecretHash));
            }

            _pending.Clear();
            return old;
        }
    }

    /// <summary>Records a guest's request to join; the host decides.</summary>
    /// <param name="inviteHash">Hash of the invite used.</param>
    /// <param name="secretHash">Hash of the guest's secret.</param>
    /// <param name="name">Guest name, already cleaned.</param>
    /// <param name="maxGuests">Most guests allowed.</param>
    /// <returns>The host's name, or null if refused.</returns>
    public string? RequestGuest(string inviteHash, string secretHash, string name, int maxGuests)
    {
        lock (_lock)
        {
            if (Solo || _inviteHash is null || DateTime.UtcNow >= _inviteUntil || _inviteHash != inviteHash)
            {
                return null;
            }

            var guests = _participants.Values.Count(p => p.IsGuest);
            if (guests + _pending.Count >= maxGuests || _pending.Count >= 5
                || !_participants.TryGetValue(HostId, out var host))
            {
                return null;
            }

            var id = GuestGate.NewToken()[..16];
            _pending[id] = new PendingGuest(secretHash, name);
            AddEvent(host, "guest", null, name, id);
            return host.Name;
        }
    }

    /// <summary>The host lets a guest in, or not.</summary>
    /// <param name="pid">Caller (must be the host).</param>
    /// <param name="requestId">The request.</param>
    /// <param name="accept">True to let them in.</param>
    /// <param name="maxGuests">Most guests allowed.</param>
    /// <returns>False if not allowed or unknown.</returns>
    public bool DecideGuest(string pid, string requestId, bool accept, int maxGuests)
    {
        lock (_lock)
        {
            if (pid != HostId || !_pending.Remove(requestId, out var req))
            {
                return false;
            }

            var gpid = GuestPid(req.SecretHash);
            if (!accept || _participants.Values.Count(p => p.IsGuest) >= maxGuests)
            {
                _refused.Add(gpid);
                return accept ? false : true;
            }

            AddLocked(gpid, Guid.Empty, req.Name, Config.SuperLikesPerSession, true);
            return true;
        }
    }

    /// <summary>The host sends a guest away.</summary>
    /// <param name="pid">Caller (must be the host).</param>
    /// <param name="name">The guest's name.</param>
    /// <returns>False if not allowed or not a guest.</returns>
    public bool RemoveGuest(string pid, string name)
    {
        lock (_lock)
        {
            if (pid != HostId)
            {
                return false;
            }

            var guest = _participants.Values.FirstOrDefault(p => p.IsGuest && string.Equals(p.Name, name, StringComparison.Ordinal));
            if (guest is null)
            {
                return false;
            }

            _participants.Remove(guest.Id);
            _removed.Add(guest.Id);
            Left(guest);

            return true;
        }
    }

    /// <summary>Where a guest stands: "in", "waiting", "refused" or "removed".</summary>
    /// <param name="gpid">The guest's participant id.</param>
    /// <returns>The status.</returns>
    public string GuestStatus(string gpid)
    {
        lock (_lock)
        {
            if (_participants.ContainsKey(gpid))
            {
                return "in";
            }

            if (_pending.Values.Any(p => GuestPid(p.SecretHash) == gpid))
            {
                return "waiting";
            }

            return _removed.Contains(gpid) ? "removed" : "refused";
        }
    }

    /// <summary>Tells the others that the caller is looking through the matches (at most once a minute).</summary>
    /// <param name="pid">Caller.</param>
    /// <returns>False if not in the session.</returns>
    public bool LookingAtMatches(string pid)
    {
        lock (_lock)
        {
            if (Solo || !_participants.TryGetValue(pid, out var me))
            {
                return false;
            }

            var now = DateTime.UtcNow;
            if (_lastLooking.TryGetValue(pid, out var last) && now - last < TimeSpan.FromMinutes(1))
            {
                return true;
            }

            _lastLooking[pid] = now;
            foreach (var p in _participants.Values.Where(p => p.Id != pid))
            {
                AddEvent(p, "looking", null, me.Name, Shown().Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            return true;
        }
    }

    /// <summary>Tells the others (with an account) that the caller started a SyncPlay group for a match.</summary>
    /// <param name="pid">Caller.</param>
    /// <param name="itemId">A matched title.</param>
    /// <param name="groupId">The SyncPlay group.</param>
    /// <returns>How many were told, or null if not allowed.</returns>
    public int? InviteSyncPlay(string pid, Guid itemId, Guid groupId)
    {
        lock (_lock)
        {
            if (Solo || groupId == Guid.Empty || !_participants.TryGetValue(pid, out var me) || me.IsGuest
                || !_matches.Contains(itemId) || !InPlay(itemId))
            {
                return null;
            }

            var to = _participants.Values.Where(p => p.Id != pid && !p.IsGuest).ToList();
            foreach (var p in to)
            {
                AddEvent(p, "syncplay", itemId, me.Name, groupId.ToString("D"));
            }

            return to.Count;
        }
    }

    /// <summary>Drops a guest's request if they give up while waiting.</summary>
    /// <param name="gpid">The guest's participant id.</param>
    public void CancelGuest(string gpid)
    {
        lock (_lock)
        {
            foreach (var key in _pending.Where(p => GuestPid(p.Value.SecretHash) == gpid).Select(p => p.Key).ToList())
            {
                _pending.Remove(key);
            }
        }
    }

    // Titles someone in the session can't see in Jellyfin (parental control, a library that isn't theirs) are out of play
    // for everybody as long as that person is in: they never read about a film they shouldn't see, and nobody else
    // swipes on one that can't be watched together. The titles come back when they leave.
    private bool InPlay(Guid id) => !_participants.Values.Any(p => p.Hidden.Contains(id));

    private List<Guid> Playing() => Deck.Where(InPlay).ToList();

    private List<Guid> Shown() => _matches.Where(InPlay).ToList();

    /// <summary>The Jellyfin users in the session (guests have none).</summary>
    /// <returns>Their ids.</returns>
    public List<Guid> UserIds()
    {
        lock (_lock)
        {
            return _participants.Values.Where(p => !p.UserId.Equals(Guid.Empty)).Select(p => p.UserId).Distinct().ToList();
        }
    }

    /// <summary>How many titles are in play.</summary>
    /// <returns>The number.</returns>
    public int InPlayCount()
    {
        lock (_lock)
        {
            return Playing().Count;
        }
    }

    /// <summary>The titles of the session a user can't see in Jellyfin, worked out once for each deck.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="find">Finds them among these titles.</param>
    /// <returns>The titles to keep from them.</returns>
    public HashSet<Guid> HiddenFrom(Guid userId, Func<ISet<Guid>, HashSet<Guid>> find)
    {
        var deck = DeckIds();
        lock (_lock)
        {
            if (_hidden.TryGetValue(userId, out var known) && known.Deck == deck.Count)
            {
                return known.Hidden;
            }
        }

        var hidden = find(deck);
        lock (_lock)
        {
            _hidden[userId] = (deck.Count, hidden);
        }

        return hidden;
    }

    private int RoundOf(Guid itemId) => _cardRound.TryGetValue(itemId, out var r) ? r : 0;

    private bool EveryoneDone()
    {
        var deck = Playing();
        return deck.Count > 0 && _participants.Values.All(p => deck.All(id => p.Votes.ContainsKey(id)));
    }

    /// <summary>Starts the team wheel of fortune with the matches (at least 2, at most 40).</summary>
    /// <param name="pid">Caller.</param>
    /// <returns>The wheel, or null if not possible.</returns>
    public WheelDto? StartWheel(string pid)
    {
        lock (_lock)
        {
            var matches = Shown();
            if (Solo || !_participants.TryGetValue(pid, out var me) || matches.Count < 2)
            {
                return null;
            }

            if (_wheel is not null && _wheel.Winner < 0)
            {
                return WheelState(); // one is already waiting for pushes
            }

            _wheel = new Wheel(++_wheelSeq, matches.TakeLast(40).ToList(), me.Name);
            foreach (var p in _participants.Values.Where(p => p.Id != pid))
            {
                AddEvent(p, "wheel", null, me.Name, _wheel.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            return WheelState();
        }
    }

    /// <summary>Someone gives the wheel their push. When everyone has pushed, it spins.</summary>
    /// <param name="pid">Caller.</param>
    /// <param name="wheelId">Which wheel.</param>
    /// <param name="power">Strength, 0 to 100.</param>
    /// <returns>The wheel, or null if not possible.</returns>
    public WheelDto? PushWheel(string pid, int wheelId, int power)
    {
        lock (_lock)
        {
            if (_wheel is null || _wheel.Id != wheelId || _wheel.Winner >= 0 || !_participants.ContainsKey(pid))
            {
                return null;
            }

            _wheel.Pushes[pid] = Math.Clamp(power, 0, 100);
            if (_participants.Keys.All(k => _wheel.Pushes.ContainsKey(k)))
            {
                SpinLocked();
            }

            return WheelState();
        }
    }

    /// <summary>Spins now with the pushes given so far (whoever started it, or the host).</summary>
    /// <param name="pid">Caller.</param>
    /// <returns>The wheel, or null if not possible.</returns>
    public WheelDto? SpinWheelNow(string pid)
    {
        lock (_lock)
        {
            if (_wheel is null || _wheel.Winner >= 0 || _wheel.Pushes.Count == 0
                || !_participants.TryGetValue(pid, out var me) || !(pid == HostId || me.Name == _wheel.StartedBy))
            {
                return null;
            }

            SpinLocked();
            return WheelState();
        }
    }

    /// <summary>Closes the wheel for everyone.</summary>
    /// <param name="pid">Caller.</param>
    public void CloseWheel(string pid)
    {
        lock (_lock)
        {
            if (_participants.ContainsKey(pid) && _wheel is { Winner: >= 0 } && DateTime.UtcNow - _wheel.Ended > Farewell)
            {
                _wheel = null;
            }
        }
    }

    private void SpinLocked()
    {
        // Everyone's push counts, plus a pinch of server luck nobody controls.
        var w = _wheel!;
        long mix = System.Security.Cryptography.RandomNumberGenerator.GetInt32(1, 1000);
        foreach (var push in w.Pushes.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            mix = (mix * 31) + push.Value + 7;
        }

        w.Winner = (int)(Math.Abs(mix) % w.Items.Count);
        w.Ended = DateTime.UtcNow;
        w.Turns = 4 + (int)Math.Round(w.Pushes.Values.Average() / 25.0);
        foreach (var p in _participants.Values)
        {
            AddEvent(p, "wheelspin", w.Items[w.Winner], w.StartedBy, w.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    // The first phone to see the result used to put it away at once, before the others (and the TV) had asked again.
    private static readonly TimeSpan Farewell = TimeSpan.FromSeconds(45);

    private WheelDto? WheelState()
    {
        if (_wheel is { Winner: >= 0 } && DateTime.UtcNow - _wheel.Ended > Farewell)
        {
            _wheel = null;
        }

        if (_wheel is null)
        {
            return null;
        }

        return new WheelDto
        {
            Id = _wheel.Id,
            Items = _wheel.Items.Where(_cards.ContainsKey).Select(id => _cards[id]).ToList(),
            Pushes = _wheel.Pushes.Where(p => _participants.ContainsKey(p.Key)).ToDictionary(p => _participants[p.Key].Name, p => p.Value),
            Waiting = _participants.Values.Where(p => !_wheel.Pushes.ContainsKey(p.Id)).Select(p => p.Name).ToList(),
            Winner = _wheel.Winner,
            Turns = _wheel.Turns,
            StartedBy = _wheel.StartedBy
        };
    }

    /// <summary>Starts a head-to-head tournament between the matches (at least 2, at most 16).</summary>
    /// <param name="pid">Caller.</param>
    /// <returns>The tournament, or null if not possible.</returns>
    public TourneyDto? StartTourney(string pid)
    {
        lock (_lock)
        {
            var matches = Shown();
            if (Solo || !_participants.TryGetValue(pid, out var me) || matches.Count < 2)
            {
                return null;
            }

            if (_tourney is not null && _tourney.Champion is null)
            {
                return TourneyState(pid); // one is already on
            }

            // At most 16 enter: the ones with the most super likes, ties by draw. Then random
            // seeding, so nobody can arrange the bracket.
            var pool = matches
                .Select(id => new { Id = id, Supers = _participants.Values.Count(p => p.Votes.TryGetValue(id, out var v) && v.Kind == VoteKind.Super), Luck = System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MaxValue) })
                .OrderByDescending(x => x.Supers)
                .ThenBy(x => x.Luck)
                .Take(16)
                .Select(x => x.Id)
                .OrderBy(_ => System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MaxValue))
                .ToList();
            _tourney = new Tourney(++_tourneySeq, pool, me.Name) { OfMatches = matches.Count };
            foreach (var p in _participants.Values.Where(p => p.Id != pid))
            {
                AddEvent(p, "tourney", null, me.Name, _tourney.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            return TourneyState(pid);
        }
    }

    /// <summary>A vote in the current duel. When everyone has voted, the duel is decided.</summary>
    /// <param name="pid">Caller.</param>
    /// <param name="id">Tournament.</param>
    /// <param name="duel">Duel number.</param>
    /// <param name="side">0 left, 1 right.</param>
    /// <returns>The tournament, or null if not possible.</returns>
    public TourneyDto? VoteTourney(string pid, int id, int duel, int side)
    {
        lock (_lock)
        {
            var t = _tourney;
            if (t is null || t.Id != id || t.Champion is not null || t.Duel != duel || (side != 0 && side != 1)
                || !_participants.ContainsKey(pid))
            {
                return null;
            }

            t.Votes[pid] = side;
            if (_participants.Keys.All(k => t.Votes.ContainsKey(k)))
            {
                DecideDuel();
            }

            return TourneyState(pid);
        }
    }

    /// <summary>Decides the duel now with the votes so far (who started it, or the host).</summary>
    /// <param name="pid">Caller.</param>
    /// <returns>The tournament, or null if not possible.</returns>
    public TourneyDto? NextDuel(string pid)
    {
        lock (_lock)
        {
            var t = _tourney;
            if (t is null || t.Champion is not null || t.Votes.Count == 0
                || !_participants.TryGetValue(pid, out var me) || !(pid == HostId || me.Name == t.StartedBy))
            {
                return null;
            }

            DecideDuel();
            return TourneyState(pid);
        }
    }

    /// <summary>Puts the tournament away once it has a champion.</summary>
    /// <param name="pid">Caller.</param>
    public void CloseTourney(string pid)
    {
        lock (_lock)
        {
            if (_participants.ContainsKey(pid) && _tourney is { Champion: not null } && DateTime.UtcNow - _tourney.Ended > Farewell)
            {
                _tourney = null;
            }
        }
    }

    private void DecideDuel()
    {
        var t = _tourney!;
        var left = t.Current[t.Pos];
        var right = t.Current[t.Pos + 1];
        var l = t.Votes.Count(v => v.Value == 0 && _participants.ContainsKey(v.Key));
        var r = t.Votes.Count(v => v.Value == 1 && _participants.ContainsKey(v.Key));
        var tie = l == r;
        var leftWins = tie ? System.Security.Cryptography.RandomNumberGenerator.GetInt32(2) == 0 : l > r;
        var winner = leftWins ? left : right;
        t.Last = new DuelOutcome(t.Duel, winner, leftWins ? right : left, Math.Max(l, r), Math.Min(l, r), tie);
        t.Next.Add(winner);
        t.Pos += 2;
        t.Votes.Clear();
        t.Duel++;

        // End of the round: an odd one out goes through, then the winners face each other.
        if (t.Pos >= t.Current.Count - 1)
        {
            if (t.Pos == t.Current.Count - 1)
            {
                t.Next.Add(t.Current[t.Pos]);
            }

            if (t.Next.Count == 1)
            {
                t.Champion = t.Next[0];
                t.Ended = DateTime.UtcNow;
            }
            else
            {
                t.Current = t.Next;
                t.Next = new List<Guid>();
                t.Pos = 0;
            }
        }

        var type = t.Champion is null ? "duel" : "champion";
        foreach (var p in _participants.Values)
        {
            AddEvent(p, type, t.Champion ?? winner, t.StartedBy, t.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    private TourneyDto? TourneyState(string? pid)
    {
        if (_tourney is { Champion: not null } && DateTime.UtcNow - _tourney.Ended > Farewell)
        {
            _tourney = null;
        }

        var t = _tourney;
        if (t is null)
        {
            return null;
        }

        CardDto? Card(Guid id) => _cards.TryGetValue(id, out var c) ? c : null;
        var live = t.Champion is null;
        return new TourneyDto
        {
            Id = t.Id,
            Duel = t.Duel,
            InRound = live ? t.Current.Count : 1,
            Entered = t.Entered,
            OfMatches = t.OfMatches,
            Left = live ? Card(t.Current[t.Pos]) : null,
            Right = live ? Card(t.Current[t.Pos + 1]) : null,
            Voted = _participants.Values.Where(p => t.Votes.ContainsKey(p.Id)).Select(p => p.Name).ToList(),
            Waiting = live ? _participants.Values.Where(p => !t.Votes.ContainsKey(p.Id)).Select(p => p.Name).ToList() : new List<string>(),
            MyVote = pid is not null && t.Votes.TryGetValue(pid, out var mine) ? mine : -1,
            Last = t.Last is null ? null : new DuelResultDto
            {
                Duel = t.Last.Duel,
                Winner = Card(t.Last.Winner),
                Loser = Card(t.Last.Loser),
                For = t.Last.For,
                Against = t.Last.Against,
                Tie = t.Last.Tie
            },
            Champion = t.Champion is Guid c ? Card(c) : null,
            StartedBy = t.StartedBy
        };
    }

    /// <summary>The read-only big-screen view (for a TV). Any signed-in user of the server may watch.</summary>
    /// <param name="hidden">Titles the user who is watching can't see in Jellyfin.</param>
    /// <returns>The board.</returns>
    public BoardDto Board(ISet<Guid> hidden)
    {
        lock (_lock)
        {
            var wheel = WheelState();
            var tourney = TourneyState(null);
            var showLikes = Config.ShowOthersLikeCount;
            return new BoardDto
            {
                Code = Code,
                Host = _participants.TryGetValue(HostId, out var h) ? h.Name : string.Empty,
                Filters = Filters,
                DeckSize = Playing().Count,
                Participants = _participants.Values.Select(p => new ParticipantDto
                {
                    Name = p.Name,
                    IsHost = p.Id == HostId,
                    IsGuest = p.IsGuest,
                    Voted = p.Votes.Keys.Count(InPlay),
                    Likes = showLikes ? p.Votes.Count(v => v.Value.Kind != VoteKind.Nope && RoundOf(v.Key) == _round && InPlay(v.Key)) : null
                }).ToList(),
                Matches = Shown().Where(id => _cards.ContainsKey(id) && !hidden.Contains(id)).Select(id => _cards[id]).ToList(),
                Wheel = wheel is not null && wheel.Items.Any(c => hidden.Contains(c.Id)) ? null : wheel,
                Tourney = tourney is not null && new[] { tourney.Left, tourney.Right, tourney.Champion, tourney.Last?.Winner, tourney.Last?.Loser }.Any(c => c is not null && hidden.Contains(c.Id)) ? null : tourney,
                AllDone = !Solo && _participants.Count > 1 && EveryoneDone()
            };
        }
    }

    /// <summary>The Jellyfin user of the host.</summary>
    /// <returns>The user id, or empty.</returns>
    public Guid HostUserId()
    {
        lock (_lock)
        {
            return _participants.TryGetValue(HostId, out var h) ? h.UserId : Guid.Empty;
        }
    }

    /// <summary>A short description for the list of sessions in progress.</summary>
    /// <param name="pid">Caller.</param>
    /// <returns>The summary.</returns>
    public OpenSessionDto Summary(string pid)
    {
        lock (_lock)
        {
            return new OpenSessionDto
            {
                Code = Code,
                Host = _participants.TryGetValue(HostId, out var h) ? h.Name : string.Empty,
                Names = _participants.Values.Select(p => p.Name).ToList(),
                ItemType = Filters.ItemType,
                MaxRuntimeMinutes = Filters.MaxRuntimeMinutes,
                InIt = _participants.ContainsKey(pid)
            };
        }
    }

    /// <summary>The host's name.</summary>
    /// <returns>The name.</returns>
    public string HostName()
    {
        lock (_lock)
        {
            return _participants.TryGetValue(HostId, out var h) ? h.Name : string.Empty;
        }
    }

    // After someone has left: tell the others, and stop waiting for them.
    private void Left(Participant gone)
    {
        foreach (var other in _participants.Values)
        {
            AddEvent(other, "left", null, gone.Name, null);
            if (gone.Hidden.Count > 0)
            {
                AddEvent(other, "titles", null, gone.Name, "out");
            }
        }

        if (Solo || _participants.Count == 0)
        {
            return;
        }

        // What everyone still here likes is a match now: only the vote of who left was missing.
        if (_participants.Count > 1)
        {
            var had = _matches.Count;
            foreach (var id in Playing().Where(id => !_matches.Contains(id)
                && _participants.Values.All(p => p.Votes.TryGetValue(id, out var v) && v.Kind != VoteKind.Nope)))
            {
                _matches.Add(id);
                foreach (var p in _participants.Values)
                {
                    AddEvent(p, "match", id, gone.Name, null);
                }
            }

            if (_matches.Count > had)
            {
                Remember();
            }
        }

        if (_wheel is { Winner: < 0 } && _wheel.Pushes.Count > 0 && _participants.Keys.All(k => _wheel.Pushes.ContainsKey(k)))
        {
            SpinLocked();
        }

        if (_tourney is { Champion: null } && _tourney.Votes.Count > 0 && _participants.Keys.All(k => _tourney.Votes.ContainsKey(k)))
        {
            DecideDuel();
        }
    }

    private void AddLocked(string pid, Guid userId, string name, int superLikes, bool isGuest)
    {
        // Same Jellyfin profile on several phones: keep the names apart.
        name = string.IsNullOrWhiteSpace(name) ? "?" : name.Trim();
        if (name.Length > 24)
        {
            name = name[..24];
        }

        var unique = name;
        for (var n = 2; _participants.Values.Any(p => string.Equals(p.Name, unique, StringComparison.OrdinalIgnoreCase)); n++)
        {
            unique = name + " " + n;
        }

        _participants[pid] = new Participant(pid, userId, unique, Math.Max(0, superLikes)) { IsGuest = isGuest };
        _people.Add((unique, userId));
        if (_matches.Count > 0)
        {
            Remember();
        }

        foreach (var other in _participants.Values.Where(p => p.Id != pid))
        {
            AddEvent(other, "joined", null, unique, null);
        }
    }

    /// <summary>Removes someone.</summary>
    /// <param name="pid">User.</param>
    /// <returns>True if nobody is left.</returns>
    public bool RemoveParticipant(string pid)
    {
        lock (_lock)
        {
            if (_participants.Remove(pid, out var gone))
            {
                Left(gone);
            }

            return _participants.Count == 0;
        }
    }

    /// <summary>Records a vote and works out matches, super likes and heartbreaks.</summary>
    /// <param name="pid">Voter.</param>
    /// <param name="itemId">Item.</param>
    /// <param name="kind">Kind.</param>
    /// <param name="message">Optional provocation.</param>
    /// <returns>The result, or null if the vote is not allowed.</returns>
    public VoteResultDto? Vote(string pid, Guid itemId, VoteKind kind, string? message)
    {
        lock (_lock)
        {
            if (!_participants.TryGetValue(pid, out var me) || !_cards.ContainsKey(itemId) || !InPlay(itemId))
            {
                return null;
            }

            if (kind == VoteKind.Super && (Solo || !Config.EnableSuperLike))
            {
                kind = VoteKind.Like;
            }

            me.Votes.TryGetValue(itemId, out var previous);
            if (kind == VoteKind.Super && previous?.Kind != VoteKind.Super)
            {
                if (me.SuperLikesLeft <= 0)
                {
                    return null;
                }

                me.SuperLikesLeft--;
            }
            else if (previous?.Kind == VoteKind.Super && kind != VoteKind.Super)
            {
                me.SuperLikesLeft++;
            }

            if (message is not null && message.Length > 200)
            {
                message = message[..200];
            }

            me.Votes[itemId] = new VoteEntry(kind, kind == VoteKind.Super ? message : null);
            if (!me.IsGuest)
            {
                TasteLog.Record(me.UserId, itemId, kind);
            }

            me.History.Remove(itemId);
            me.History.Add(itemId);
            while (me.History.Count > MaxUndo)
            {
                me.History.RemoveAt(0);
            }

            var result = new VoteResultDto();
            var positive = kind != VoteKind.Nope;
            var before = _matches.Contains(itemId);

            if (Solo)
            {
                if (positive && !_matches.Contains(itemId))
                {
                    _matches.Add(itemId);
                }
                else if (!positive)
                {
                    _matches.Remove(itemId);
                }
            }
            else
            {
                var others = _participants.Values.Where(p => p.Id != pid).ToList();

                if (positive && others.Count > 0
                    && others.All(p => p.Votes.TryGetValue(itemId, out var v) && v.Kind != VoteKind.Nope)
                    && !_matches.Contains(itemId))
                {
                    _matches.Add(itemId);
                    result.NewMatch = true;
                    foreach (var other in others)
                    {
                        AddEvent(other, "match", itemId, me.Name, null);
                    }
                }
                else if (!positive)
                {
                    _matches.Remove(itemId);
                }

                if (kind == VoteKind.Super && previous?.Kind != VoteKind.Super)
                {
                    foreach (var other in others)
                    {
                        AddEvent(other, "super", itemId, me.Name, message);
                    }

                    // Someone already said no before the super like arrived.
                    var rejecter = others.FirstOrDefault(p => p.Votes.TryGetValue(itemId, out var v) && v.Kind == VoteKind.Nope);
                    if (rejecter is not null)
                    {
                        result.AlreadyRejectedBy = rejecter.Name;
                    }
                }

                if (!positive)
                {
                    foreach (var fan in others.Where(p => p.Votes.TryGetValue(itemId, out var v) && v.Kind == VoteKind.Super))
                    {
                        AddEvent(fan, "heartbreak", itemId, me.Name, null);
                    }
                }
            }

            if (!Solo && (result.NewMatch || before != _matches.Contains(itemId)))
            {
                Remember();
            }

            if (positive)
            {
                EveningLog.Reconsider(itemId, Accounts());
            }
            else if ((Solo || _participants.Count > 1) && _participants.Values.All(p => p.Votes.TryGetValue(itemId, out var v) && v.Kind == VoteKind.Nope))
            {
                EveningLog.Refuse(itemId, Accounts());
            }

            // The last one to finish the deck: tell everyone (once per deck).
            if (!Solo && _participants.Count > 1 && _allDoneRound != _round && EveryoneDone())
            {
                _allDoneRound = _round;
                foreach (var p in _participants.Values)
                {
                    AddEvent(p, "alldone", null, me.Name, Shown().Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
            }

            result.SuperLikesLeft = me.SuperLikesLeft;
            result.UndoLeft = me.History.Count(InPlay);
            return result;
        }
    }

    /// <summary>Takes back the caller's last vote. Matches already found are kept.</summary>
    /// <param name="pid">User.</param>
    /// <returns>The result, or null if there is nothing to undo.</returns>
    public UndoResultDto? Undo(string pid)
    {
        lock (_lock)
        {
            if (!_participants.TryGetValue(pid, out var me))
            {
                return null;
            }

            var last = me.History.FindLastIndex(InPlay);
            if (last < 0)
            {
                return null;
            }

            var itemId = me.History[last];
            me.History.RemoveAt(last);
            // A super like from an earlier deck is not given back: the new deck already refilled them.
            if (me.Votes.Remove(itemId, out var vote) && vote.Kind == VoteKind.Super && RoundOf(itemId) == _round)
            {
                me.SuperLikesLeft++;
            }

            // Without this vote it is no longer something everyone likes: liked again, it is a match again.
            if (_matches.Remove(itemId))
            {
                Remember();
            }

            if (vote?.Kind == VoteKind.Nope)
            {
                EveningLog.Reconsider(itemId, Accounts());
            }

            if (!me.IsGuest)
            {
                TasteLog.Forget(me.UserId, itemId);
            }

            return new UndoResultDto { ItemId = itemId, UndoLeft = me.History.Count(InPlay), SuperLikesLeft = me.SuperLikesLeft };
        }
    }

    /// <summary>
    /// Starts the deck again for the caller: their votes, undo history and super likes are reset.
    /// Solo: the list is emptied. Group: matches already found are kept.
    /// </summary>
    /// <param name="pid">User.</param>
    /// <param name="superLikes">Super likes to give back.</param>
    /// <returns>False if the caller is not in the session.</returns>
    public bool Reset(string pid, int superLikes)
    {
        lock (_lock)
        {
            if (!_participants.TryGetValue(pid, out var me))
            {
                return false;
            }

            me.Votes.Clear();
            me.History.Clear();
            me.SuperLikesLeft = Math.Max(0, superLikes);
            if (Solo)
            {
                _matches.Clear();
            }

            return true;
        }
    }

    /// <summary>
    /// Titles liked by at least one person but not by everyone, most liked first.
    /// Shown at the end of the deck when there is no match.
    /// </summary>
    /// <param name="pid">Caller.</param>
    /// <returns>The list, or null if the caller is not in the session.</returns>
    public List<NearMatchDto>? NearMatches(string pid)
    {
        lock (_lock)
        {
            if (!_participants.ContainsKey(pid))
            {
                return null;
            }

            var people = _participants.Values.ToList();
            var me = _participants[pid];
            static bool Liked(Participant p, Guid id) => p.Votes.TryGetValue(id, out var v) && v.Kind != VoteKind.Nope;
            return Playing()
                .Where(id => !_matches.Contains(id))
                .Select(id => new NearMatchDto
                {
                    Card = _cards[id],
                    Of = people.Count,
                    LikedBy = people.Where(p => p.Votes.TryGetValue(id, out var v) && v.Kind != VoteKind.Nope).Select(p => p.Name).ToList(),
                    SuperBy = people.Where(p => p.Votes.TryGetValue(id, out var v) && v.Kind == VoteKind.Super).Select(p => p.Name).ToList(),
                    Mine = Liked(me, id),
                    Missing = people.Where(p => !Liked(p, id)).Select(p => p.Name).ToList()
                })
                .Where(n => n.LikedBy.Count > 0)
                .OrderByDescending(n => n.LikedBy.Count)
                .ThenByDescending(n => n.SuperBy.Count)
                .ThenByDescending(n => n.Card.Rating ?? 0)
                .Take(60)
                .ToList();
        }
    }

    /// <summary>Picks a title from the caller's list (solo) or the matches (group).</summary>
    /// <returns>The chosen card, or null.</returns>
    public CardDto? Pick()
    {
        lock (_lock)
        {
            var list = Shown().Select(GetCard).Where(c => c is not null).Cast<CardDto>()
                .OrderByDescending(c => c.Rating ?? 0).ToList();
            if (list.Count == 0)
            {
                return null;
            }

            var strategy = Config.PickStrategy ?? "top3";
            if (string.Equals(strategy, "best", StringComparison.OrdinalIgnoreCase))
            {
                return list[0];
            }

            if (string.Equals(strategy, "random", StringComparison.OrdinalIgnoreCase))
            {
                return list[RandomNumberGenerator.GetInt32(list.Count)];
            }

            // Default: a little surprise, one of the three best rated.
            return list[RandomNumberGenerator.GetInt32(Math.Min(3, list.Count))];
        }
    }

    /// <summary>Builds the state for one participant.</summary>
    /// <param name="pid">Caller.</param>
    /// <param name="since">Last event seen.</param>
    /// <returns>The state, or null if the caller is not in the session.</returns>
    public SessionStateDto? GetState(string pid, long since)
    {
        lock (_lock)
        {
            if (!_participants.TryGetValue(pid, out var me))
            {
                return null;
            }

            var showLikes = Config.ShowOthersLikeCount;
            var isHost = pid == HostId;
            var state = new SessionStateDto
            {
                // A guest never sees the join code or anyone's Jellyfin user id.
                Code = me.IsGuest ? string.Empty : Code,
                Mode = Solo ? "solo" : "group",
                Filters = Filters,
                DeckSize = Playing().Count,
                Matches = Shown(),
                SuperLikesLeft = me.SuperLikesLeft,
                UndoLeft = me.History.Count(InPlay),
                LastSeq = _seq,
                Participants = _participants.Values.Select(p => new ParticipantDto
                {
                    UserId = me.IsGuest ? Guid.Empty : p.UserId,
                    Name = p.Name,
                    IsMe = p.Id == pid,
                    IsHost = p.Id == HostId,
                    IsGuest = p.IsGuest,
                    Voted = p.Votes.Keys.Count(InPlay),
                    Likes = p.Id == pid || showLikes ? p.Votes.Count(v => v.Value.Kind != VoteKind.Nope && RoundOf(v.Key) == _round && InPlay(v.Key)) : null
                }).ToList(),
                Events = me.Events.Where(e => e.Seq > since).ToList(),
                Wheel = WheelState(),
                Tourney = TourneyState(pid),
                GuestsOpen = isHost && _inviteHash is not null && DateTime.UtcNow < _inviteUntil,
                GuestsUntil = isHost && _inviteHash is not null ? _inviteUntil : null,
                PendingGuests = isHost ? _pending.Select(p => new GuestRequestDto { Id = p.Key, Name = p.Value.Name }).ToList() : new List<GuestRequestDto>()
            };

            return state;
        }
    }

    /// <summary>Builds the deck for one participant.</summary>
    /// <param name="pid">Caller.</param>
    /// <param name="saved">Items in the caller's watch later playlist.</param>
    /// <returns>The deck, or null.</returns>
    public List<DeckCardDto>? GetDeck(string pid, ISet<Guid> saved)
    {
        lock (_lock)
        {
            if (!_participants.TryGetValue(pid, out var me))
            {
                return null;
            }

            var others = _participants.Values.Where(p => p.Id != pid).ToList();
            return Playing().Select(id => new DeckCardDto
            {
                Card = _cards[id],
                MyVote = me.Votes.TryGetValue(id, out var v) ? v.Kind.ToString().ToLowerInvariant() : null,
                Matched = _matches.Contains(id),
                Saved = saved.Contains(id),
                SuperFrom = others
                    .Where(p => p.Votes.TryGetValue(id, out var ov) && ov.Kind == VoteKind.Super)
                    .Select(p => new SuperFromDto { Name = p.Name, Message = p.Votes[id].Message })
                    .ToList()
            }).ToList();
        }
    }

    /// <summary>
    /// Sends a heartbroken face to whoever turned down the caller's super like on a title.
    /// </summary>
    /// <param name="pid">Caller.</param>
    /// <param name="itemId">Title.</param>
    /// <returns>How many people got it, or null if the caller is not in the session.</returns>
    public int? SendSad(string pid, Guid itemId)
    {
        lock (_lock)
        {
            if (!_participants.TryGetValue(pid, out var me))
            {
                return null;
            }

            var to = _participants.Values
                .Where(p => p.Id != pid && p.Votes.TryGetValue(itemId, out var v) && v.Kind == VoteKind.Nope)
                .ToList();
            foreach (var p in to)
            {
                AddEvent(p, "sad", itemId, me.Name, null);
            }

            return to.Count;
        }
    }

    private void AddEvent(Participant to, string type, Guid? itemId, string? from, string? message)
    {
        _seq++;
        to.Events.Add(new SwipeEventDto
        {
            Seq = _seq,
            Type = type,
            ItemId = itemId,
            Title = itemId.HasValue && _cards.TryGetValue(itemId.Value, out var c) ? c.Title : null,
            From = from,
            Message = message
        });

        if (to.Events.Count > 200)
        {
            to.Events.RemoveRange(0, to.Events.Count - 200);
        }
    }

    private sealed record VoteEntry(VoteKind Kind, string? Message);

    private sealed record PendingGuest(string SecretHash, string Name);

    private sealed record DuelOutcome(int Duel, Guid Winner, Guid Loser, int For, int Against, bool Tie);

    private sealed class Tourney
    {
        public Tourney(int id, List<Guid> pool, string startedBy)
        {
            Id = id;
            Current = pool;
            Entered = pool.Count;
            StartedBy = startedBy;
        }

        public int Id { get; }

        public int Entered { get; }

        public int OfMatches { get; set; }

        public string StartedBy { get; }

        public List<Guid> Current { get; set; }

        public List<Guid> Next { get; set; } = new();

        public int Pos { get; set; }

        public int Duel { get; set; } = 1;

        public Dictionary<string, int> Votes { get; } = new(StringComparer.Ordinal);

        public DuelOutcome? Last { get; set; }

        public Guid? Champion { get; set; }

        public DateTime Ended { get; set; }
    }

    private sealed class Wheel
    {
        public Wheel(int id, List<Guid> items, string startedBy)
        {
            Id = id;
            Items = items;
            StartedBy = startedBy;
        }

        public int Id { get; }

        public List<Guid> Items { get; }

        public string StartedBy { get; }

        public Dictionary<string, int> Pushes { get; } = new(StringComparer.Ordinal);

        public int Winner { get; set; } = -1;

        public DateTime Ended { get; set; }

        public int Turns { get; set; }
    }

    private sealed class Participant
    {
        public Participant(string id, Guid userId, string name, int superLikes)
        {
            Id = id;
            UserId = userId;
            Name = name;
            SuperLikesLeft = superLikes;
        }

        public string Id { get; }

        public Guid UserId { get; }

        public string Name { get; }

        public int SuperLikesLeft { get; set; }

        public Dictionary<Guid, VoteEntry> Votes { get; } = new();

        public List<Guid> History { get; } = new();

        public List<SwipeEventDto> Events { get; } = new();

        public bool IsGuest { get; init; }

        public HashSet<Guid> Hidden { get; } = new();
    }
}
