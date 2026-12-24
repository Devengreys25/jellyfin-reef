using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.PopcornMatch.Models;

/// <summary>Body of POST PopcornMatch/Sessions.</summary>
public class CreateSessionRequest
{
    /// <summary>Gets or sets "group" or "solo".</summary>
    public string Mode { get; set; } = "group";

    /// <summary>Gets or sets "Movie" or "Series".</summary>
    public string ItemType { get; set; } = "Movie";

    /// <summary>Gets or sets the genres to keep. Empty = all.</summary>
    public List<string> Genres { get; set; } = new();

    /// <summary>Gets or sets the maximum runtime in minutes. Null or 0 = any.</summary>
    public int? MaxRuntimeMinutes { get; set; }

    /// <summary>Gets or sets a value indicating whether to keep only unwatched titles.</summary>
    public bool UnwatchedOnly { get; set; } = true;

    /// <summary>Gets or sets the name to show in the session. Empty = the Jellyfin user name.</summary>
    public string? Name { get; set; }
}

/// <summary>Body of POST PopcornMatch/Sessions/{code}/Vote.</summary>
public class VoteRequest
{
    /// <summary>Gets or sets the item voted on.</summary>
    public Guid ItemId { get; set; }

    /// <summary>Gets or sets "like", "nope" or "super".</summary>
    public string Kind { get; set; } = "like";

    /// <summary>Gets or sets the optional provocation sent with a super like.</summary>
    public string? Message { get; set; }
}

/// <summary>Body of POST PopcornMatch/Sessions/{code}/Sad.</summary>
public class SadRequest
{
    /// <summary>Gets or sets the title whose super like was turned down.</summary>
    public Guid ItemId { get; set; }
}

/// <summary>Body of POST PopcornMatch/Play.</summary>
public class PlayOnDeviceRequest
{
    /// <summary>Gets or sets the item to play.</summary>
    public Guid ItemId { get; set; }

    /// <summary>Gets or sets the session (device) that should play it.</summary>
    public string TargetSessionId { get; set; } = string.Empty;

    /// <summary>Gets or sets the device id of the phone sending the command.</summary>
    public string? DeviceId { get; set; }
}

/// <summary>One title as shown on a card.</summary>
public class CardDto
{
    /// <summary>Gets or sets the item id.</summary>
    public Guid Id { get; set; }

    /// <summary>Gets or sets the title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets the release year.</summary>
    public int? Year { get; set; }

    /// <summary>Gets or sets the runtime in minutes.</summary>
    public int? RuntimeMinutes { get; set; }

    /// <summary>Gets or sets the genres.</summary>
    public List<string> Genres { get; set; } = new();

    /// <summary>Gets or sets the community rating.</summary>
    public float? Rating { get; set; }

    /// <summary>Gets or sets the critic score (Rotten Tomatoes, 0–100) when the metadata has one.</summary>
    public float? CriticRating { get; set; }

    /// <summary>Gets or sets the parental rating.</summary>
    public string? OfficialRating { get; set; }

    /// <summary>Gets or sets the tagline.</summary>
    public string? Tagline { get; set; }

    /// <summary>Gets or sets the plot.</summary>
    public string? Overview { get; set; }

    /// <summary>Gets or sets the directors.</summary>
    public List<string> Directors { get; set; } = new();

    /// <summary>Gets or sets the main cast.</summary>
    public List<string> Cast { get; set; } = new();

    /// <summary>Gets or sets audio language codes.</summary>
    public List<string> AudioLanguages { get; set; } = new();

    /// <summary>Gets or sets subtitle language codes.</summary>
    public List<string> SubtitleLanguages { get; set; } = new();

    /// <summary>Gets or sets a quality label such as "4K HDR".</summary>
    public string? Quality { get; set; }
}

/// <summary>A super like someone else gave to a card.</summary>
public class SuperFromDto
{
    /// <summary>Gets or sets who sent it.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the provocation, if any.</summary>
    public string? Message { get; set; }
}

/// <summary>A card plus how the session sees it right now.</summary>
public class DeckCardDto
{
    /// <summary>Gets or sets the card.</summary>
    public CardDto Card { get; set; } = new();

    /// <summary>Gets or sets the caller's vote: null, "like", "nope" or "super".</summary>
    public string? MyVote { get; set; }

    /// <summary>Gets or sets the super likes others gave this card.</summary>
    public List<SuperFromDto> SuperFrom { get; set; } = new();

    /// <summary>Gets or sets a value indicating whether it is a match (or, solo, on the list).</summary>
    public bool Matched { get; set; }

    /// <summary>Gets or sets a value indicating whether it is in the caller's watch later playlist.</summary>
    public bool Saved { get; set; }
}

/// <summary>A title some (not all) of the group liked.</summary>
public class NearMatchDto
{
    /// <summary>Gets or sets the card.</summary>
    public CardDto Card { get; set; } = new();

    /// <summary>Gets or sets who liked it.</summary>
    public List<string> LikedBy { get; set; } = new();

    /// <summary>Gets or sets who gave it a super like.</summary>
    public List<string> SuperBy { get; set; } = new();

    /// <summary>Gets or sets how many people are in the session.</summary>
    public int Of { get; set; }

    /// <summary>Gets or sets a value indicating whether the caller liked it.</summary>
    public bool Mine { get; set; }

    /// <summary>Gets or sets who still has to like it for a match.</summary>
    public List<string> Missing { get; set; } = new();
}

/// <summary>Someone in the session.</summary>
public class ParticipantDto
{
    /// <summary>Gets or sets the user id.</summary>
    public Guid UserId { get; set; }

    /// <summary>Gets or sets the display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the number of likes (null when hidden).</summary>
    public int? Likes { get; set; }

    /// <summary>Gets or sets how many cards they voted on.</summary>
    public int Voted { get; set; }

    /// <summary>Gets or sets a value indicating whether this is the caller.</summary>
    public bool IsMe { get; set; }

    /// <summary>Gets or sets a value indicating whether they created the session.</summary>
    public bool IsHost { get; set; }

    /// <summary>Gets or sets a value indicating whether this is a guest without an account.</summary>
    public bool IsGuest { get; set; }
}

/// <summary>Something that happened, for the polling client.</summary>
public class SwipeEventDto
{
    /// <summary>Gets or sets the sequence number.</summary>
    public long Seq { get; set; }

    /// <summary>Gets or sets "match", "super", "heartbreak", "joined" or "left".</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Gets or sets the item, if any.</summary>
    public Guid? ItemId { get; set; }

    /// <summary>Gets or sets the item title, if any.</summary>
    public string? Title { get; set; }

    /// <summary>Gets or sets who caused it.</summary>
    public string? From { get; set; }

    /// <summary>Gets or sets an attached message.</summary>
    public string? Message { get; set; }
}

/// <summary>The session as seen by the caller.</summary>
public class SessionStateDto
{
    /// <summary>Gets or sets the join code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets "group" or "solo".</summary>
    public string Mode { get; set; } = "group";

    /// <summary>Gets or sets a short description of the filters.</summary>
    public CreateSessionRequest Filters { get; set; } = new();

    /// <summary>Gets or sets the people in the session.</summary>
    public List<ParticipantDto> Participants { get; set; } = new();

    /// <summary>Gets or sets the matched item ids (solo: the caller's list).</summary>
    public List<Guid> Matches { get; set; } = new();

    /// <summary>Gets or sets the number of cards.</summary>
    public int DeckSize { get; set; }

    /// <summary>Gets or sets the caller's remaining super likes.</summary>
    public int SuperLikesLeft { get; set; }

    /// <summary>Gets or sets how many swipes the caller can still undo.</summary>
    public int UndoLeft { get; set; }

    /// <summary>Gets or sets new events since the "since" parameter.</summary>
    public List<SwipeEventDto> Events { get; set; } = new();

    /// <summary>Gets or sets the last event sequence number.</summary>
    public long LastSeq { get; set; }

    /// <summary>Gets or sets the wheel of fortune, while one is on.</summary>
    public WheelDto? Wheel { get; set; }

    /// <summary>Gets or sets the head-to-head tournament, while one is on.</summary>
    public TourneyDto? Tourney { get; set; }

    /// <summary>Gets or sets a value indicating whether guests can ask to join (host only).</summary>
    public bool GuestsOpen { get; set; }

    /// <summary>Gets or sets when the guest invite stops working (host only).</summary>
    public DateTime? GuestsUntil { get; set; }

    /// <summary>Gets or sets the guests waiting for the host's answer (host only).</summary>
    public List<GuestRequestDto> PendingGuests { get; set; } = new();
}

/// <summary>The team wheel of fortune: everyone pushes, the server decides where it stops.</summary>
public class WheelDto
{
    /// <summary>Gets or sets the wheel id (a new one each time).</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the titles on the wheel, in order.</summary>
    public List<CardDto> Items { get; set; } = new();

    /// <summary>Gets or sets who has pushed, with their strength (0-100).</summary>
    public Dictionary<string, int> Pushes { get; set; } = new();

    /// <summary>Gets or sets who still has to push.</summary>
    public List<string> Waiting { get; set; } = new();

    /// <summary>Gets or sets the index of the winner once it has spun, otherwise -1.</summary>
    public int Winner { get; set; } = -1;

    /// <summary>Gets or sets how many full turns it makes.</summary>
    public int Turns { get; set; }

    /// <summary>Gets or sets who started it.</summary>
    public string StartedBy { get; set; } = string.Empty;
}

/// <summary>Head-to-head tournament between the matches: everyone votes each duel.</summary>
public class TourneyDto
{
    /// <summary>Gets or sets the tournament id.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the number of the current duel (goes up by one each time).</summary>
    public int Duel { get; set; }

    /// <summary>Gets or sets how many titles are still in this round (2 = final).</summary>
    public int InRound { get; set; }

    /// <summary>Gets or sets how many titles entered the tournament.</summary>
    public int Entered { get; set; }

    /// <summary>Gets or sets how many matches there were (more than 16: only 16 enter).</summary>
    public int OfMatches { get; set; }

    /// <summary>Gets or sets the left title of the current duel.</summary>
    public CardDto? Left { get; set; }

    /// <summary>Gets or sets the right title of the current duel.</summary>
    public CardDto? Right { get; set; }

    /// <summary>Gets or sets who has voted this duel.</summary>
    public List<string> Voted { get; set; } = new();

    /// <summary>Gets or sets who still has to vote.</summary>
    public List<string> Waiting { get; set; } = new();

    /// <summary>Gets or sets the caller's vote in this duel: 0 left, 1 right, -1 none.</summary>
    public int MyVote { get; set; } = -1;

    /// <summary>Gets or sets the duel just decided.</summary>
    public DuelResultDto? Last { get; set; }

    /// <summary>Gets or sets the winner of the tournament, once decided.</summary>
    public CardDto? Champion { get; set; }

    /// <summary>Gets or sets who started it.</summary>
    public string StartedBy { get; set; } = string.Empty;
}

/// <summary>How a duel ended.</summary>
public class DuelResultDto
{
    /// <summary>Gets or sets the duel number.</summary>
    public int Duel { get; set; }

    /// <summary>Gets or sets the winning title.</summary>
    public CardDto? Winner { get; set; }

    /// <summary>Gets or sets the losing title.</summary>
    public CardDto? Loser { get; set; }

    /// <summary>Gets or sets the winner's votes.</summary>
    public int For { get; set; }

    /// <summary>Gets or sets the loser's votes.</summary>
    public int Against { get; set; }

    /// <summary>Gets or sets a value indicating whether it was a tie settled by luck.</summary>
    public bool Tie { get; set; }
}

/// <summary>Body of POST PopcornMatch/Sessions/{code}/Tourney/Vote.</summary>
public class TourneyVoteRequest
{
    /// <summary>Gets or sets the tournament id.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the duel number.</summary>
    public int Duel { get; set; }

    /// <summary>Gets or sets the side: 0 left, 1 right.</summary>
    public int Side { get; set; }
}

/// <summary>The big-screen view of a session (read only, for a TV).</summary>
public class BoardDto
{
    /// <summary>Gets or sets the code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the host's name.</summary>
    public string Host { get; set; } = string.Empty;

    /// <summary>Gets or sets the filters.</summary>
    public CreateSessionRequest? Filters { get; set; }

    /// <summary>Gets or sets the number of titles in the deck.</summary>
    public int DeckSize { get; set; }

    /// <summary>Gets or sets the people (likes of the current deck, votes).</summary>
    public List<ParticipantDto> Participants { get; set; } = new();

    /// <summary>Gets or sets the matches, newest last.</summary>
    public List<CardDto> Matches { get; set; } = new();

    /// <summary>Gets or sets the wheel, if one is on.</summary>
    public WheelDto? Wheel { get; set; }

    /// <summary>Gets or sets a value indicating whether everyone has finished the deck.</summary>
    public bool AllDone { get; set; }

    /// <summary>Gets or sets the tournament, if one is on.</summary>
    public TourneyDto? Tourney { get; set; }
}

/// <summary>Body of POST PopcornMatch/Sessions/{code}/Wheel/Push.</summary>
public class WheelPushRequest
{
    /// <summary>Gets or sets the wheel id.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the strength, 0 to 100.</summary>
    public int Power { get; set; }
}

/// <summary>A group session in progress, as listed on the start screen.</summary>
public class OpenSessionDto
{
    /// <summary>Gets or sets the code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the host's name.</summary>
    public string Host { get; set; } = string.Empty;

    /// <summary>Gets or sets the names of the people in it.</summary>
    public List<string> Names { get; set; } = new();

    /// <summary>Gets or sets "Movie" or "Series".</summary>
    public string? ItemType { get; set; }

    /// <summary>Gets or sets the maximum length, if any.</summary>
    public int? MaxRuntimeMinutes { get; set; }

    /// <summary>Gets or sets a value indicating whether the caller (this phone) is already in it.</summary>
    public bool InIt { get; set; }

    /// <summary>Gets or sets a value indicating whether it is a solo session (listed only to close it).</summary>
    public bool Solo { get; set; }

    /// <summary>Gets or sets a value indicating whether the caller may close it (same user as the host, or an administrator).</summary>
    public bool CanClose { get; set; }
}

/// <summary>Body of POST PopcornMatch/Sessions/{code}/SyncPlay.</summary>
public class SyncPlayInviteRequest
{
    /// <summary>Gets or sets the SyncPlay group the caller created.</summary>
    public Guid GroupId { get; set; }

    /// <summary>Gets or sets the matched title to watch.</summary>
    public Guid ItemId { get; set; }
}

/// <summary>A Jellyfin collection.</summary>
public class CollectionDto
{
    /// <summary>Gets or sets the id.</summary>
    public Guid Id { get; set; }

    /// <summary>Gets or sets the name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets how many titles were just added.</summary>
    public int Added { get; set; }
}

/// <summary>Answer to GET PopcornMatch/Collections.</summary>
public class CollectionListDto
{
    /// <summary>Gets or sets a value indicating whether the caller may manage collections.</summary>
    public bool CanManage { get; set; }

    /// <summary>Gets or sets the collections.</summary>
    public List<CollectionDto> Collections { get; set; } = new();
}

/// <summary>Body of POST PopcornMatch/Sessions/{code}/Collection.</summary>
public class AddToCollectionRequest
{
    /// <summary>Gets or sets an existing collection, or null to create one.</summary>
    public Guid? CollectionId { get; set; }

    /// <summary>Gets or sets the name of the new collection.</summary>
    public string? Name { get; set; }
}

/// <summary>A guest asking to join.</summary>
public class GuestRequestDto
{
    /// <summary>Gets or sets the request id.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the name the guest typed.</summary>
    public string Name { get; set; } = string.Empty;
}

/// <summary>Answer to POST PopcornMatch/Sessions/{code}/Guests/Open.</summary>
public class GuestInviteDto
{
    /// <summary>Gets or sets the invite token. It goes after # in the link, so it never reaches server logs.</summary>
    public string Invite { get; set; } = string.Empty;

    /// <summary>Gets or sets when it stops working.</summary>
    public DateTime Until { get; set; }
}

/// <summary>Body of POST PopcornMatch/Guest/Join.</summary>
public class GuestJoinRequest
{
    /// <summary>Gets or sets the invite token from the link.</summary>
    public string? Invite { get; set; }

    /// <summary>Gets or sets the guest's name.</summary>
    public string? Name { get; set; }
}

/// <summary>Answer to POST PopcornMatch/Guest/Join.</summary>
public class GuestJoinResultDto
{
    /// <summary>Gets or sets the guest's secret, sent back in the X-PopcornMatch-Guest header.</summary>
    public string Secret { get; set; } = string.Empty;

    /// <summary>Gets or sets the host's name.</summary>
    public string Host { get; set; } = string.Empty;
}

/// <summary>Answer to GET PopcornMatch/Guest/State.</summary>
public class GuestStateDto
{
    /// <summary>Gets or sets "waiting", "in", "refused", "removed" or "ended".</summary>
    public string Status { get; set; } = "ended";

    /// <summary>Gets or sets the host's name.</summary>
    public string? Host { get; set; }

    /// <summary>Gets or sets the session, once the guest is in.</summary>
    public SessionStateDto? State { get; set; }
}

/// <summary>Answer to a vote.</summary>
public class VoteResultDto
{
    /// <summary>Gets or sets a value indicating whether this vote created a new match.</summary>
    public bool NewMatch { get; set; }

    /// <summary>Gets or sets a value indicating whether someone already turned down the super like.</summary>
    public string? AlreadyRejectedBy { get; set; }

    /// <summary>Gets or sets the caller's remaining super likes.</summary>
    public int SuperLikesLeft { get; set; }

    /// <summary>Gets or sets how many swipes the caller can still undo.</summary>
    public int UndoLeft { get; set; }
}

/// <summary>Answer to an undo.</summary>
public class UndoResultDto
{
    /// <summary>Gets or sets the item to show again.</summary>
    public Guid ItemId { get; set; }

    /// <summary>Gets or sets how many swipes the caller can still undo.</summary>
    public int UndoLeft { get; set; }

    /// <summary>Gets or sets the caller's remaining super likes.</summary>
    public int SuperLikesLeft { get; set; }
}

/// <summary>A device that can be told to play.</summary>
public class DeviceDto
{
    /// <summary>Gets or sets the session id.</summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>Gets or sets the device name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the client app name.</summary>
    public string Client { get; set; } = string.Empty;
}

/// <summary>Settings the web client needs.</summary>
public class ClientConfigDto
{
    /// <summary>Gets or sets a value indicating whether hosts may invite guests without an account.</summary>
    public bool EnableGuests { get; set; }

    /// <summary>Gets or sets "auto", "it" or "en".</summary>
    public string Language { get; set; } = "auto";

    /// <summary>Gets or sets a value indicating whether solo mode is on.</summary>
    public bool EnableSoloMode { get; set; }

    /// <summary>Gets or sets a value indicating whether super likes are on.</summary>
    public bool EnableSuperLike { get; set; }

    /// <summary>Gets or sets super likes per session.</summary>
    public int SuperLikesPerSession { get; set; }

    /// <summary>Gets or sets the undo limit.</summary>
    public int MaxUndo { get; set; }

    /// <summary>Gets or sets a value indicating whether like counts of others are shown.</summary>
    public bool ShowOthersLikeCount { get; set; }

    /// <summary>Gets or sets the preselected maximum runtime.</summary>
    public int DefaultMaxRuntimeMinutes { get; set; }

    /// <summary>Gets or sets a value indicating whether the critic score is shown.</summary>
    public bool ShowCriticRating { get; set; }

    /// <summary>Gets or sets the polling interval in seconds.</summary>
    public int PollSeconds { get; set; }

    /// <summary>Gets or sets custom provocations by language ("it", "en").</summary>
    public Dictionary<string, List<string>> Provocations { get; set; } = new();

    /// <summary>Gets or sets custom heartbreak lines by language ("it", "en").</summary>
    public Dictionary<string, List<string>> Heartbreak { get; set; } = new();
}

/// <summary>A past evening with its matches.</summary>
public class EveningDto
{
    /// <summary>Gets or sets its id.</summary>
    public Guid Id { get; set; }

    /// <summary>Gets or sets when it started (UTC).</summary>
    public DateTime At { get; set; }

    /// <summary>Gets or sets "Movie" or "Series".</summary>
    public string ItemType { get; set; } = "Movie";

    /// <summary>Gets or sets who was there.</summary>
    public List<string> Names { get; set; } = new();

    /// <summary>Gets or sets the titles everyone liked.</summary>
    public List<EveningTitleDto> Titles { get; set; } = new();
}

/// <summary>A title of a past evening.</summary>
public class EveningTitleDto
{
    /// <summary>Gets or sets the Jellyfin id.</summary>
    public Guid Id { get; set; }

    /// <summary>Gets or sets the title.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets the year.</summary>
    public int? Year { get; set; }

    /// <summary>Gets or sets a value indicating whether the caller has watched it since.</summary>
    public bool Watched { get; set; }
}
