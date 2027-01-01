using System;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.WhatsNext.Configuration;

/// <summary>How often the email is sent.</summary>
public enum SendFrequency
{
    /// <summary>Every week, on the chosen day.</summary>
    Weekly,

    /// <summary>Twice a month: the 1st and 3rd chosen weekday of the month (e.g. 1st and 3rd Friday).</summary>
    TwiceMonthly,

    /// <summary>Once a month: the 1st chosen weekday of the month (e.g. 1st Friday).</summary>
    Monthly,
}

/// <summary>How often the "in numbers" summary is added to the email.</summary>
public enum StatsFrequency
{
    /// <summary>Never.</summary>
    Off,

    /// <summary>In every email, for the period it covers.</summary>
    EveryEmail,

    /// <summary>In the first email of each month, for the month before.</summary>
    Monthly,
}

/// <summary>How the titles to recommend are chosen.</summary>
public enum RecommendationEngine
{
    /// <summary>A taste profile from everything watched, matched against every unwatched title, with variety.</summary>
    Smart,

    /// <summary>Jellyfin's similar titles and the same director or actors of the latest views.</summary>
    Classic,
}

/// <summary>How each title is laid out in the email.</summary>
public enum EmailStyle
{
    /// <summary>Cards with a large poster, details and plot.</summary>
    Cards,

    /// <summary>A compact list: small poster and one or two lines.</summary>
    List,
}

/// <summary>The colours of the email.</summary>
public enum EmailTheme
{
    /// <summary>Light, or dark when the phone or computer is in dark mode (where the mail app supports it).</summary>
    Auto,

    Light,

    Dark,
}

/// <summary>What is behind the text at the top of the email.</summary>
public enum HeaderBackground
{
    /// <summary>A shade of the main colour.</summary>
    Accent,

    /// <summary>One colour.</summary>
    Solid,

    /// <summary>A shade from one colour to another.</summary>
    Gradient,

    /// <summary>The wide background picture of the first title recommended, from Jellyfin.</summary>
    Backdrop,

    /// <summary>A picture from a web address.</summary>
    Image,
}

/// <summary>The colour of the text at the top of the email.</summary>
public enum HeaderTextColour
{
    /// <summary>White.</summary>
    White,

    /// <summary>Black.</summary>
    Black,

    /// <summary>A colour of your choice.</summary>
    Custom,
}

/// <summary>How the posters get into the email.</summary>
public enum ImageMode
{
    /// <summary>From the server when a public address is set (no attachments), otherwise attached.</summary>
    Auto,

    /// <summary>Loaded from the Jellyfin server through its public address: no attachments.</summary>
    Linked,

    /// <summary>Sent inside the email (some mail apps show them as attachments).</summary>
    Attached,

    /// <summary>No posters.</summary>
    None,
}

/// <summary>Where the titles of a custom occasion come from.</summary>
public enum OccasionSource
{
    /// <summary>A Jellyfin collection.</summary>
    Collection,

    /// <summary>A genre.</summary>
    Genre,

    /// <summary>A tag (TMDB keyword).</summary>
    Tag,
}

/// <summary>An occasion created in the settings: a name, a window of days and where its titles come from.</summary>
public class CustomOccasion
{
    /// <summary>Gets or sets the name, used as the section title.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the occasion is used.</summary>
    public bool Enabled { get; set; } = true;

    public int FromMonth { get; set; } = 1;

    public int FromDay { get; set; } = 1;

    public int ToMonth { get; set; } = 1;

    public int ToDay { get; set; } = 1;

    /// <summary>Gets or sets where the titles come from.</summary>
    public OccasionSource Source { get; set; } = OccasionSource.Collection;

    /// <summary>Gets or sets the collection id, the genre name or the tag.</summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>Gets or sets an optional line shown under the title.</summary>
    public string Intro { get; set; } = string.Empty;
}

/// <summary>A recipient: a Jellyfin user and the address their email goes to.</summary>
public class Recipient
{
    /// <summary>Gets or sets the Jellyfin user id.</summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>Gets or sets the email address (several can be separated by commas).</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether this user receives the email.</summary>
    public bool Enabled { get; set; }

    /// <summary>Gets or sets the Telegram chat id the picks are sent to (empty = none).</summary>
    public string TelegramChatId { get; set; } = string.Empty;

    /// <summary>Gets or sets the Discord webhook URL the picks are sent to (empty = none).</summary>
    public string DiscordWebhook { get; set; } = string.Empty;

    /// <summary>Gets or sets the ntfy topic the picks are sent to (empty = none).</summary>
    public string NtfyTopic { get; set; } = string.Empty;

    /// <summary>Gets or sets when the user unsubscribed with the link in the email (UTC), or null.</summary>
    public DateTime? UnsubscribedUtc { get; set; }
}

/// <summary>Plugin settings.</summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Gets or sets the language of the emails: "en" or "it".</summary>
    public string EmailLanguage { get; set; } = "en";

    /// <summary>Gets or sets how often the email is sent.</summary>
    public SendFrequency Frequency { get; set; } = SendFrequency.Weekly;

    /// <summary>Gets or sets the day of the week on which it is sent.</summary>
    public DayOfWeek SendDay { get; set; } = DayOfWeek.Friday;

    /// <summary>Gets or sets the hour (0–23, server time) at which it is sent.</summary>
    public int SendHour { get; set; } = 9;

    /// <summary>Gets or sets the ids of the libraries recommendations are taken from. Empty = all libraries.</summary>
    public string[] LibraryIds { get; set; } = [];

    // --- Appearance (email and, where it applies, the other channels)

    /// <summary>Gets or sets how titles are laid out.</summary>
    public EmailStyle Style { get; set; } = EmailStyle.Cards;

    /// <summary>Gets or sets the colours.</summary>
    public EmailTheme Theme { get; set; } = EmailTheme.Auto;

    /// <summary>Gets or sets the main colour, as #rrggbb.</summary>
    public string AccentColor { get; set; } = "#7b5bd6";

    /// <summary>Gets or sets how the posters get into the email.</summary>
    public ImageMode Images { get; set; } = ImageMode.Auto;

    /// <summary>Gets or sets a value indicating whether to show year, type, genres and length.</summary>
    public bool ShowFacts { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to show the rating.</summary>
    public bool ShowRating { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to show why a title was picked.</summary>
    public bool ShowReason { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to show the tagline.</summary>
    public bool ShowTagline { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to show the plot.</summary>
    public bool ShowOverview { get; set; } = true;

    /// <summary>Gets or sets the longest plot, in characters.</summary>
    public int OverviewLength { get; set; } = 260;

    /// <summary>Gets or sets a value indicating whether to show the "Open in Jellyfin" button (needs the public address).</summary>
    public bool ShowButton { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to show the "What you watched" section.</summary>
    public bool ShowWatched { get; set; } = true;

    /// <summary>Gets or sets how many watched titles to list.</summary>
    public int WatchedCount { get; set; } = 8;

    /// <summary>Gets or sets the subject. Empty = the default one. Placeholders: {name}, {range}, {count}.</summary>
    public string CustomSubject { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the small line above the title is shown.</summary>
    public bool ShowKicker { get; set; } = true;

    /// <summary>Gets or sets the small line above the title. Empty = "Your Jellyfin picks".</summary>
    public string CustomKicker { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the dates are shown under the title.</summary>
    public bool ShowRange { get; set; } = true;

    /// <summary>Gets or sets what is behind the text at the top.</summary>
    public HeaderBackground HeaderBackground { get; set; } = HeaderBackground.Accent;

    /// <summary>Gets or sets the colour of a one-colour top, or the first colour of a shade.</summary>
    public string HeaderColor1 { get; set; } = "#7b5bd6";

    /// <summary>Gets or sets the second colour of a shade.</summary>
    public string HeaderColor2 { get; set; } = "#1f1a3a";

    /// <summary>Gets or sets the web address of the picture at the top (https).</summary>
    public string HeaderImageUrl { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether a picture at the top is darkened so the text stays readable.</summary>
    public bool HeaderShade { get; set; } = true;

    /// <summary>Gets or sets the colour of the text at the top.</summary>
    public HeaderTextColour HeaderText { get; set; } = HeaderTextColour.White;

    /// <summary>Gets or sets the custom colour of the text at the top.</summary>
    public string HeaderTextColor { get; set; } = "#ffffff";

    /// <summary>Gets or sets a value indicating whether the text at the top is centred.</summary>
    public bool HeaderCentered { get; set; }

    /// <summary>Gets or sets the title at the top. Empty = the default one. Same placeholders.</summary>
    public string CustomHeading { get; set; } = string.Empty;

    /// <summary>Gets or sets a line under the title, e.g. "Hi {name}!". Empty = none.</summary>
    public string Greeting { get; set; } = string.Empty;

    /// <summary>Gets or sets a line at the bottom. Empty = none.</summary>
    public string CustomFooter { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the order of the sections: watched, stats, continue, picks, themed, anniversaries.
    /// Missing ones are added in the default order.
    /// </summary>
    public string[] SectionOrder { get; set; } = [];

    /// <summary>Gets or sets the SMTP server.</summary>
    public string SmtpHost { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether each title has the "Not interested" and "Already seen" links (they need the public address).</summary>
    public bool FeedbackLinks { get; set; } = true;

    /// <summary>Gets or sets the SMTP port (587 with STARTTLS, or 465, encrypted from the start).</summary>
    public int SmtpPort { get; set; } = 587;

    /// <summary>Gets or sets a value indicating whether to use STARTTLS.</summary>
    public bool SmtpUseTls { get; set; } = true;

    /// <summary>Gets or sets the SMTP user name.</summary>
    public string SmtpUser { get; set; } = string.Empty;

    /// <summary>Gets or sets the SMTP password.</summary>
    public string SmtpPassword { get; set; } = string.Empty;

    /// <summary>Gets or sets the sender address. Empty = the SMTP user.</summary>
    public string FromAddress { get; set; } = string.Empty;

    /// <summary>Gets or sets the sender name.</summary>
    public string FromName { get; set; } = "Jellyfin";

    /// <summary>Gets or sets the public address of the server, used for the "Open in Jellyfin" button.</summary>
    public string PublicUrl { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the period runs from the previous send (otherwise <see cref="DaysBack"/>).</summary>
    public bool AutoHistory { get; set; } = true;

    /// <summary>Gets or sets the number of days of history, when <see cref="AutoHistory"/> is off.</summary>
    public int DaysBack { get; set; } = 7;

    /// <summary>Gets or sets how the titles to recommend are chosen.</summary>
    public RecommendationEngine Engine { get; set; } = RecommendationEngine.Smart;

    /// <summary>Gets or sets a value indicating whether the smart picks also use the swipes made in Popcorn Match (when it is installed).</summary>
    public bool UsePopcornMatch { get; set; } = true;

    /// <summary>Gets or sets how many titles to recommend.</summary>
    public int Recommendations { get; set; } = 6;

    /// <summary>
    /// Gets or sets a value indicating whether to leave out films of a saga the user has already started
    /// (sequels, prequels…), as found in the TMDB collection Jellyfin downloads with the metadata.
    /// </summary>
    public bool SkipKnownSagas { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether an email holds at most one film per saga (e.g. "Paddington" but not
    /// also "Paddington 2"). For a saga not started yet, the first film is the one kept.
    /// </summary>
    public bool OnePerSaga { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether to add a themed section when a holiday (Christmas, Halloween…)
    /// or a film day (Star Wars Day…) comes before the next email.
    /// </summary>
    public bool SeasonalPicks { get; set; } = true;

    /// <summary>Gets or sets the ids of the built-in occasions that are switched off.</summary>
    public string[] DisabledOccasions { get; set; } = [];

    /// <summary>Gets or sets the occasions created in the settings.</summary>
    public CustomOccasion[] CustomOccasions { get; set; } = [];

    /// <summary>Gets or sets a value indicating whether to add the "to finish" section (films and series left halfway).</summary>
    public bool ContinueWatching { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to add "Your series" from Series Radar (when it is installed).</summary>
    public bool RadarSection { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether "Your series" only holds series the user watches (or marked favourite).</summary>
    public bool RadarOnlyWatched { get; set; } = true;

    /// <summary>Gets or sets how many days ahead "Your series" looks.</summary>
    public int RadarDays { get; set; } = 30;

    /// <summary>Gets or sets how many series "Your series" shows at most.</summary>
    public int RadarCount { get; set; } = 6;

    /// <summary>Gets or sets how many titles the "to finish" section shows.</summary>
    public int ContinueCount { get; set; } = 4;

    /// <summary>Gets or sets after how many days without watching a title counts as left halfway.</summary>
    public int ContinueIdleDays { get; set; } = 3;

    /// <summary>Gets or sets how often the "in numbers" summary is added.</summary>
    public StatsFrequency Stats { get; set; } = StatsFrequency.Monthly;

    /// <summary>Gets or sets a value indicating whether the first email of January has a summary of the year before.</summary>
    public bool YearInReview { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to add films that turn a round number of years before the next email.</summary>
    public bool Anniversaries { get; set; } = true;

    /// <summary>Gets or sets how many anniversaries to show.</summary>
    public int AnniversaryCount { get; set; } = 3;

    /// <summary>Gets or sets how many weeks must pass before a title can be recommended again.</summary>
    public int AvoidRepeatWeeks { get; set; } = 8;

    /// <summary>Gets or sets a value indicating whether each user's playlist is filled with their picks at every send.
    /// Off until asked for: Jellyfin shows playlists as one more library. Who already has settings saved keeps the value they have.</summary>
    public bool UpdatePlaylist { get; set; }

    /// <summary>Gets or sets the name of the playlist. Empty = a name in the email language.</summary>
    public string PlaylistName { get; set; } = string.Empty;

    /// <summary>Gets or sets the address told when someone unsubscribes. Empty = the sender address.</summary>
    public string AdminEmail { get; set; } = string.Empty;

    /// <summary>Gets or sets the secret that signs the unsubscribe links. Made by the plugin; changing it voids old links.</summary>
    public string UnsubscribeSecret { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the picks can also be sent on Telegram.</summary>
    public bool TelegramEnabled { get; set; }

    /// <summary>Gets or sets the token of the Telegram bot that sends the messages.</summary>
    public string TelegramBotToken { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the picks can also be sent to Discord webhooks.</summary>
    public bool DiscordEnabled { get; set; }

    /// <summary>Gets or sets a value indicating whether the picks can also be sent to ntfy topics.</summary>
    public bool NtfyEnabled { get; set; }

    /// <summary>Gets or sets the ntfy server.</summary>
    public string NtfyServer { get; set; } = "https://ntfy.sh";

    /// <summary>Gets or sets the ntfy access token, for protected topics (optional).</summary>
    public string NtfyToken { get; set; } = string.Empty;

    /// <summary>Gets or sets the recipients.</summary>
    public Recipient[] Recipients { get; set; } = [];
}
