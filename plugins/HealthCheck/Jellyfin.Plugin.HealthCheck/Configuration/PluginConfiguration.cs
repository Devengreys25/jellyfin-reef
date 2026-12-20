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
    public int FfprobeTimeoutSeconds { get; set; } = 30;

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

    /// <summary>Gets or sets the webhook address (empty = off).</summary>
    public string WebhookUrl { get; set; } = string.Empty;

    /// <summary>Gets or sets the webhook format: "json", "discord" or "ntfy".</summary>
    public string WebhookFormat { get; set; } = "json";

    /// <summary>Gets or sets the lowest severity that triggers the webhook: "error", "warning" or "info".</summary>
    public string WebhookMinSeverity { get; set; } = "warning";
}
