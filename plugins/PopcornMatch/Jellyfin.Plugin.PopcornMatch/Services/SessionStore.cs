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

    /// <summary>Removes a session.</summary>
    /// <param name="code">The code.</param>
    public void Remove(string code) => _sessions.TryRemove(code, out _);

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

    /// <summary>Adds more titles at the end of the deck, for everyone.</summary>
    /// <param name="pid">Who asked.</param>
    /// <param name="cards">New cards.</param>
    /// <returns>How many were added.</returns>
    public int AddCards(string pid, IEnumerable<CardDto> cards)
    {
        lock (_lock)
        {
            var added = 0;
            foreach (var card in cards)
            {
                if (_cards.ContainsKey(card.Id))
                {
                    continue;
                }

                _cards[card.Id] = card;
                Deck.Add(card.Id);
                added++;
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
    /// <returns>False if the session is solo and owned by someone else.</returns>
    public bool AddParticipant(string pid, Guid userId, string name, int superLikes)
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

            _participants[pid] = new Participant(pid, userId, unique, Math.Max(0, superLikes));
            foreach (var other in _participants.Values.Where(p => p.Id != pid))
            {
                AddEvent(other, "joined", null, unique, null);
            }

            return true;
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
                foreach (var other in _participants.Values)
                {
                    AddEvent(other, "left", null, gone.Name, null);
                }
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
            if (!_participants.TryGetValue(pid, out var me) || !_cards.ContainsKey(itemId))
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
            me.History.Remove(itemId);
            me.History.Add(itemId);
            while (me.History.Count > MaxUndo)
            {
                me.History.RemoveAt(0);
            }

            var result = new VoteResultDto();
            var positive = kind != VoteKind.Nope;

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

            result.SuperLikesLeft = me.SuperLikesLeft;
            result.UndoLeft = me.History.Count;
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
            if (!_participants.TryGetValue(pid, out var me) || me.History.Count == 0)
            {
                return null;
            }

            var itemId = me.History[^1];
            me.History.RemoveAt(me.History.Count - 1);
            if (me.Votes.Remove(itemId, out var vote) && vote.Kind == VoteKind.Super)
            {
                me.SuperLikesLeft++;
            }

            return new UndoResultDto { ItemId = itemId, UndoLeft = me.History.Count, SuperLikesLeft = me.SuperLikesLeft };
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
            return Deck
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
            var list = _matches.Select(GetCard).Where(c => c is not null).Cast<CardDto>()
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
            var state = new SessionStateDto
            {
                Code = Code,
                Mode = Solo ? "solo" : "group",
                Filters = Filters,
                DeckSize = Deck.Count,
                Matches = _matches.ToList(),
                SuperLikesLeft = me.SuperLikesLeft,
                UndoLeft = me.History.Count,
                LastSeq = _seq,
                Participants = _participants.Values.Select(p => new ParticipantDto
                {
                    UserId = p.UserId,
                    Name = p.Name,
                    IsMe = p.Id == pid,
                    IsHost = p.Id == HostId,
                    Voted = p.Votes.Count,
                    Likes = p.Id == pid || showLikes ? p.Votes.Values.Count(v => v.Kind != VoteKind.Nope) : null
                }).ToList(),
                Events = me.Events.Where(e => e.Seq > since).ToList()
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
            return Deck.Select(id => new DeckCardDto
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
    }
}
