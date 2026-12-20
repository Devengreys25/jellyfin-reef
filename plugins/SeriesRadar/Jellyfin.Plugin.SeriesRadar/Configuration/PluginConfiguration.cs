using System;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.SeriesRadar.Configuration;

/// <summary>Series Radar settings.</summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Gets or sets the page language: auto, it or en.</summary>
    public string Language { get; set; } = "auto";

    /// <summary>Gets or sets the libraries not to look at (ids, "N" format).</summary>
    public string[] ExcludedLibraries { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets which series are followed: "all" (except those ignored) or "chosen" (only those you turn on).</summary>
    public string FollowMode { get; set; } = "all";

    /// <summary>Gets or sets how often the update runs by itself: daily, weekly (Sunday), monthly (first Sunday) or never.</summary>
    public string Frequency { get; set; } = "daily";

    /// <summary>Gets or sets the hour (0-23, server time) of the scheduled update.</summary>
    public int Hour { get; set; } = 6;

    /// <summary>Gets or sets the schedule last written into Jellyfin's scheduled tasks.</summary>
    public string AppliedSchedule { get; set; } = string.Empty;

    /// <summary>Gets or sets how many days to wait before checking an ended series again.</summary>
    public int EndedRefreshDays { get; set; } = 30;

    /// <summary>Gets or sets for how many days an aired episode counts as "new".</summary>
    public int NewDays { get; set; } = 14;

    /// <summary>Gets or sets how many days ahead the calendar shows episodes.</summary>
    public int CalendarDays { get; set; } = 60;

    /// <summary>Gets or sets a value indicating whether ended series you have complete are hidden.</summary>
    public bool HideEndedComplete { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether specials (season 0) count.</summary>
    public bool IncludeSpecials { get; set; }

    /// <summary>Gets or sets a value indicating whether a Follow button appears on series pages in Jellyfin (needs File Transformation).</summary>
    public bool ShowFollowButton { get; set; } = true;

    /// <summary>Gets or sets the secret in the calendar subscription address (.ics).</summary>
    public string IcsToken { get; set; } = string.Empty;

    /// <summary>Gets or sets the profiles (user ids) that may use Series Radar besides administrators.</summary>
    public string[] AllowedUserIds { get; set; } = Array.Empty<string>();
}
