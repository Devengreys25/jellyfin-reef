using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.PopcornMatch.Configuration;

/// <summary>
/// Settings the server admin can change from the plugin page.
/// </summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Gets or sets the interface language: "auto", "it" or "en".</summary>
    public string Language { get; set; } = "auto";

    /// <summary>
    /// Gets or sets a value indicating whether the Popcorn Match button is added to Jellyfin's
    /// interface. Turning it off removes the script from every device, including the phone apps.
    /// </summary>
    public bool EnableInterface { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether signed-in users see the group sessions in progress
    /// on this server and can join with one tap, without QR or code.
    /// </summary>
    public bool ListOpenSessions { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether hosts may invite guests without a Jellyfin account.
    /// Off by default. Guests can only swipe in the session they were let into.
    /// </summary>
    public bool EnableGuests { get; set; }

    /// <summary>Gets or sets the most guests one session can have (1 to 10).</summary>
    public int MaxGuestsPerSession { get; set; } = 4;

    /// <summary>Gets or sets a value indicating whether solo mode is offered.</summary>
    public bool EnableSoloMode { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether each user's swipes are remembered as taste for other plugins (What's Next). Guests never are.</summary>
    public bool RememberTaste { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether the matches of a finished evening can be found again by who was there.</summary>
    public bool KeepEvenings { get; set; } = true;

    /// <summary>Gets or sets for how many days a title that everybody refused isn't dealt again (0 = it can come back at once).</summary>
    public int SkipRefusedDays { get; set; } = 30;

    /// <summary>Gets or sets a value indicating whether the super like is offered.</summary>
    public bool EnableSuperLike { get; set; } = true;

    /// <summary>Gets or sets how many super likes each person gets per session.</summary>
    public int SuperLikesPerSession { get; set; } = 1;

    /// <summary>Gets or sets how many swipes can be undone in a row (1–10).</summary>
    public int MaxUndo { get; set; } = 3;

    /// <summary>Gets or sets a value indicating whether people see how many likes the others gave.</summary>
    public bool ShowOthersLikeCount { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether the Rotten Tomatoes score is shown on cards.</summary>
    public bool ShowCriticRating { get; set; } = true;

    /// <summary>Gets or sets how "Pick one for me" chooses: "best", "top3" or "random".</summary>
    public string PickStrategy { get; set; } = "top3";

    /// <summary>Gets or sets how often phones check for news, in seconds (1–10).</summary>
    public int PollSeconds { get; set; } = 3;

    /// <summary>Gets or sets how many titles go into one deck.</summary>
    public int DeckSize { get; set; } = 40;

    /// <summary>Gets or sets the preselected maximum runtime in minutes (0 = any).</summary>
    public int DefaultMaxRuntimeMinutes { get; set; } = 150;

    /// <summary>Gets or sets after how many idle minutes a session is removed.</summary>
    public int SessionTimeoutMinutes { get; set; } = 240;

    /// <summary>Gets or sets the name of each user's "watch later" playlist. Empty = by language.</summary>
    public string WatchLaterPlaylistName { get; set; } = string.Empty;

    /// <summary>Gets or sets extra Italian provocations, one per line. Empty = built-in ones.</summary>
    public string ProvocationsIt { get; set; } = string.Empty;

    /// <summary>Gets or sets extra English provocations, one per line. Empty = built-in ones.</summary>
    public string ProvocationsEn { get; set; } = string.Empty;

    /// <summary>Gets or sets extra Italian heartbreak lines, one per line. Empty = built-in ones.</summary>
    public string HeartbreakIt { get; set; } = string.Empty;

    /// <summary>Gets or sets extra English heartbreak lines, one per line. Empty = built-in ones.</summary>
    public string HeartbreakEn { get; set; } = string.Empty;
}
