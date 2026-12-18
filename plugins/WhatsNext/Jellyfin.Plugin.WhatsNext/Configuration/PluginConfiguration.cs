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

/// <summary>A recipient: a Jellyfin user and the address their email goes to.</summary>
public class Recipient
{
    /// <summary>Gets or sets the Jellyfin user id.</summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>Gets or sets the email address (several can be separated by commas).</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether this user receives the email.</summary>
    public bool Enabled { get; set; }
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

    /// <summary>Gets or sets the SMTP server.</summary>
    public string SmtpHost { get; set; } = string.Empty;

    /// <summary>Gets or sets the SMTP port (587 with STARTTLS; 465 is not supported).</summary>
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

    /// <summary>Gets or sets how many titles to recommend.</summary>
    public int Recommendations { get; set; } = 6;

    /// <summary>
    /// Gets or sets a value indicating whether to leave out films of a saga the user has already started
    /// (sequels, prequels…), as found in the TMDB collection Jellyfin downloads with the metadata.
    /// </summary>
    public bool SkipKnownSagas { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether to add a themed section when a holiday (Christmas, Halloween…)
    /// or a film day (Star Wars Day…) comes before the next email.
    /// </summary>
    public bool SeasonalPicks { get; set; } = true;

    /// <summary>Gets or sets how many weeks must pass before a title can be recommended again.</summary>
    public int AvoidRepeatWeeks { get; set; } = 8;

    /// <summary>Gets or sets the recipients.</summary>
    public Recipient[] Recipients { get; set; } = [];
}
