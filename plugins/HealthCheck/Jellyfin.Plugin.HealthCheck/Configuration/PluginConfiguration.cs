using System;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.HealthCheck.Configuration;

/// <summary>Settings of Health Check.</summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Gets or sets the page language: "auto", "it" or "en".</summary>
    public string Language { get; set; } = "auto";

    /// <summary>Gets or sets the libraries to skip (their ids, "N" format).</summary>
    public string[] ExcludedLibraries { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets a value indicating whether the quick scan runs ffprobe on new or changed files.</summary>
    public bool QuickUseFfprobe { get; set; } = true;

    /// <summary>Gets or sets the ffprobe time limit per file, in seconds.</summary>
    public int FfprobeTimeoutSeconds { get; set; } = 120;

    /// <summary>Gets or sets how far (in %) the real length may differ from the metadata before it is reported.</summary>
    public int DurationTolerancePercent { get; set; } = 10;

    /// <summary>Gets or sets the minimum difference (in seconds) before a length mismatch is reported.</summary>
    public int DurationToleranceSeconds { get; set; } = 120;

    /// <summary>Gets or sets a value indicating whether tracks without a language are reported.</summary>
    public bool ReportMissingLanguage { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether external subtitles are checked.</summary>
    public bool CheckExternalSubtitles { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether the deep scan only checks new or changed files.</summary>
    public bool DeepOnlyNewOrChanged { get; set; } = true;

    /// <summary>Gets or sets the most files the deep scan checks per run (0 = no limit).</summary>
    public int DeepMaxFilesPerRun { get; set; } = 50;

    /// <summary>Gets or sets the most hours one deep run may take (0 = no limit).</summary>
    public int DeepMaxHours { get; set; } = 6;

    /// <summary>Gets or sets the time limit per file for the deep scan, in minutes.</summary>
    public int DeepTimeoutMinutes { get; set; } = 240;

    /// <summary>Gets or sets the address of a generic webhook, for automations (empty = off).</summary>
    public string WebhookUrl { get; set; } = string.Empty;

    /// <summary>Gets or sets the webhook's format: "json"; "discord" and "ntfy" are from before 1.0.16, when there was no field of their own.</summary>
    public string WebhookFormat { get; set; } = "json";

    /// <summary>Gets or sets the token of the Telegram bot that sends the notifications.</summary>
    public string TelegramBotToken { get; set; } = string.Empty;

    /// <summary>Gets or sets the Telegram chat that gets them.</summary>
    public string TelegramChatId { get; set; } = string.Empty;

    /// <summary>Gets or sets the Discord webhook.</summary>
    public string DiscordWebhook { get; set; } = string.Empty;

    /// <summary>Gets or sets the ntfy server. Empty = ntfy.sh.</summary>
    public string NtfyServer { get; set; } = string.Empty;

    /// <summary>Gets or sets the ntfy topic.</summary>
    public string NtfyTopic { get; set; } = string.Empty;

    /// <summary>Gets or sets the ntfy access token, if the topic is protected.</summary>
    public string NtfyToken { get; set; } = string.Empty;

    /// <summary>Gets or sets the lowest severity that triggers the webhook: "error", "warning" or "info".</summary>
    public string WebhookMinSeverity { get; set; } = "warning";

    /// <summary>Gets or sets how often the quick scan runs by itself: daily, weekly (Sunday), monthly (first Sunday) or never.</summary>
    public string QuickFrequency { get; set; } = "daily";

    /// <summary>Gets or sets the hour (0-23, server time) of the scheduled quick scan.</summary>
    public int QuickHour { get; set; } = 3;

    /// <summary>Gets or sets the schedule last written into Jellyfin's scheduled tasks (so a trigger changed by hand there is kept until the setting changes).</summary>
    public string AppliedSchedule { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether to report files most devices can't play directly.</summary>
    public bool CheckCompatibility { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to look for duplicates.</summary>
    public bool CheckDuplicates { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to look for missing episodes.</summary>
    public bool CheckMissingEpisodes { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether to look for missing metadata (poster, plot, year, identification).</summary>
    public bool CheckMetadata { get; set; } = true;

    /// <summary>Gets or sets the languages every film and episode should have subtitles in (codes). Empty = not checked.</summary>
    public string[] WantedSubtitles { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets a value indicating whether titles whose audio is already in a wanted language can do without its subtitles.</summary>
    public bool SubtitlesOnlyIfForeign { get; set; }

    /// <summary>Gets or sets a value indicating whether the deep scan waits while someone is watching.</summary>
    public bool PauseWhilePlaying { get; set; } = true;

    /// <summary>Gets or sets the profiles (user ids) that may use Health Check besides administrators.</summary>
    public string[] AllowedUserIds { get; set; } = System.Array.Empty<string>();

    /// <summary>Gets or sets the kinds of problem fixed by themselves after each quick scan (only the safe fixes).</summary>
    public string[] AutoFixKinds { get; set; } = System.Array.Empty<string>();

    /// <summary>Gets or sets the language given to the only audio track of a file when it has none ("" = never guess).</summary>
    public string DefaultAudioLanguage { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether to keep the original (name.hc-backup) when a file is rewritten.</summary>
    public bool FixKeepBackup { get; set; } = true;

    /// <summary>Gets or sets the encoding of subtitles that aren't UTF-8: "auto", "windows-1252", "windows-1250", "windows-1251", "iso-8859-15"...</summary>
    public string SubtitleFallbackEncoding { get; set; } = "auto";
}
