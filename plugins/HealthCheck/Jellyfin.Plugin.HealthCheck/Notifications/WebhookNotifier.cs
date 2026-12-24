using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.HealthCheck.Configuration;
using Jellyfin.Plugin.HealthCheck.Models;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.HealthCheck.Notifications;

/// <summary>
/// Optional notification after a scan, only when there are new problems at or above the chosen
/// severity. Formats: generic JSON, Discord, or ntfy (plain text).
/// </summary>
public class WebhookNotifier
{
    private readonly IHttpClientFactory _http;
    private readonly ILogger<WebhookNotifier> _logger;

    /// <summary>Initializes a new instance of the <see cref="WebhookNotifier"/> class.</summary>
    /// <param name="http">HTTP client factory.</param>
    /// <param name="logger">Logger.</param>
    public WebhookNotifier(IHttpClientFactory http, ILogger<WebhookNotifier> logger)
    {
        _http = http;
        _logger = logger;
    }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    /// <summary>Sends the notification for a finished scan, if there is something to say.</summary>
    /// <param name="mode">"quick", "deep" or "test".</param>
    /// <param name="fresh">New problems.</param>
    /// <param name="files">Files checked.</param>
    /// <param name="cancellationToken">Cancellation.</param>
    /// <returns>True if something was sent.</returns>
    public async Task<bool> SendAsync(string mode, IReadOnlyList<Issue> fresh, int files, CancellationToken cancellationToken)
    {
        var config = Config;
        var url = (config.WebhookUrl ?? string.Empty).Trim();
        if (url.Length == 0 || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return false;
        }

        var min = Severity.Rank(config.WebhookMinSeverity);
        var report = fresh.Where(i => Severity.Rank(i.Severity) >= min).ToList();
        if (report.Count == 0 && mode != "test")
        {
            return false;
        }

        var it = Italian(config.Language);
        var text = Summary(mode, report, files, it);
        using var client = _http.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(20);
        HttpResponseMessage response;
        switch ((config.WebhookFormat ?? "json").ToLowerInvariant())
        {
            case "discord":
                response = await client.PostAsJsonAsync(uri, new { content = text.Length > 1900 ? text[..1900] + "…" : text }, cancellationToken).ConfigureAwait(false);
                break;
            case "ntfy":
                using (var msg = new HttpRequestMessage(HttpMethod.Post, uri) { Content = new StringContent(text, Encoding.UTF8, "text/plain") })
                {
                    msg.Headers.TryAddWithoutValidation("Title", "Jellyfin Health Check");
                    msg.Headers.TryAddWithoutValidation("Tags", report.Any(i => i.Severity == Severity.Error) ? "rotating_light" : "warning");
                    response = await client.SendAsync(msg, cancellationToken).ConfigureAwait(false);
                }

                break;
            default:
                response = await client.PostAsJsonAsync(
                    uri,
                    new
                    {
                        source = "jellyfin-healthcheck",
                        mode,
                        filesChecked = files,
                        newIssues = report.Select(i => new { i.Severity, i.Kind, Problem = Kind(i.Kind, it), i.Name, i.Library, i.Path, i.SubPath, i.Detail, ItemId = i.ItemId.ToString("N") }),
                        text
                    },
                    cancellationToken).ConfigureAwait(false);
                break;
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Health Check: webhook answered {Status}", (int)response.StatusCode);
                return false;
            }
        }

        return true;
    }

    private static bool Italian(string? language) =>
        language == "it" || (language != "en" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "it");

    private static string Summary(string mode, IReadOnlyList<Issue> report, int files, bool it)
    {
        var sb = new StringBuilder();
        if (mode == "test")
        {
            return it ? "Health Check: messaggio di prova da Jellyfin." : "Health Check: test message from Jellyfin.";
        }

        var errors = report.Count(i => i.Severity == Severity.Error);
        var warnings = report.Count(i => i.Severity == Severity.Warning);
        sb.Append(it
            ? $"Health Check ({(mode == "deep" ? "profondo" : "veloce")}): {report.Count} nuovi problemi su {files} file controllati ({errors} errori, {warnings} avvisi)."
            : $"Health Check ({mode}): {report.Count} new problems in {files} files checked ({errors} errors, {warnings} warnings).");
        foreach (var i in report.OrderByDescending(i => Severity.Rank(i.Severity)).Take(15))
        {
            var detail = Detail(i, it);
            sb.Append("\n• ").Append(i.Name).Append(": ").Append(Kind(i.Kind, it));
            if (detail.Length > 0)
            {
                sb.Append(" (").Append(detail.Length > 120 ? detail[..120] + "…" : detail).Append(')');
            }
        }

        if (report.Count > 15)
        {
            sb.Append('\n').Append(it ? $"…e altri {report.Count - 15}." : $"…and {report.Count - 15} more.");
        }

        return sb.ToString();
    }

    // The problems in plain words, as the page calls them.
    private static readonly Dictionary<string, (string It, string En)> Kinds = new(StringComparer.Ordinal)
    {
        [IssueKind.FileMissing] = ("file mancante", "file missing"),
        [IssueKind.EmptyFile] = ("file vuoto", "empty file"),
        [IssueKind.Unreadable] = ("file illeggibile", "unreadable file"),
        [IssueKind.NoAudio] = ("nessuna traccia audio", "no audio track"),
        [IssueKind.NoLanguage] = ("tracce senza lingua", "tracks without a language"),
        [IssueKind.DurationMismatch] = ("durata diversa dai metadati", "length different from the metadata"),
        [IssueKind.SubtitleUnreadable] = ("sottotitolo illeggibile", "unreadable subtitle"),
        [IssueKind.SubtitleEncoding] = ("sottotitolo non UTF-8", "subtitle not in UTF-8"),
        [IssueKind.SubtitleGarbled] = ("sottotitolo con caratteri strani", "garbled subtitle"),
        [IssueKind.SubtitleFormat] = ("sottotitolo in un formato non valido", "subtitle in the wrong format"),
        [IssueKind.DecodeErrors] = ("file danneggiato", "damaged file"),
        [IssueKind.DeepTimeout] = ("controllo profondo non finito in tempo", "deep check not finished in time"),
        [IssueKind.ProbeTimeout] = ("lettura troppo lenta", "too slow to read"),
        [IssueKind.Duplicate] = ("presente più volte", "there more than once"),
        [IssueKind.MissingEpisodes] = ("episodi mancanti", "missing episodes"),
        [IssueKind.MetadataMissing] = ("metadati mancanti", "missing metadata"),
        [IssueKind.CompatAudio] = ("audio da transcodificare", "audio needs transcoding"),
        [IssueKind.CompatVideo] = ("video da transcodificare", "video needs transcoding"),
        [IssueKind.CompatSubtitle] = ("sottotitoli solo a immagine", "picture subtitles only"),
        [IssueKind.FolderOffline] = ("cartella vuota o non raggiungibile: il disco è collegato?", "folder empty or out of reach: is the disk connected?"),
        [IssueKind.NoSubtitles] = ("senza sottotitoli", "no subtitles"),
    };

    private static readonly Dictionary<string, (string It, string En)> Metadata = new(StringComparer.Ordinal)
    {
        ["poster"] = ("locandina", "poster"), ["overview"] = ("trama", "plot"), ["year"] = ("anno", "year"), ["ids"] = ("non riconosciuto", "not identified"),
    };

    /// <summary>A problem in words.</summary>
    /// <param name="kind">Its code.</param>
    /// <param name="it">In Italian.</param>
    /// <returns>The words.</returns>
    public static string Kind(string kind, bool it) => Kinds.TryGetValue(kind, out var k) ? (it ? k.It : k.En) : kind;

    // The numbers and names worth reading in a message; the tools' own error lines stay on the page.
    private static string Detail(Issue i, bool it) => i.Kind switch
    {
        IssueKind.MetadataMissing => string.Join(", ", i.Detail.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => Metadata.TryGetValue(x, out var m) ? (it ? m.It : m.En) : x)),
        IssueKind.FolderOffline => i.Path + ", " + i.Detail + (it ? " titoli" : " titles"),
        IssueKind.DurationMismatch => it ? i.Detail.Replace("metadata", "metadati", StringComparison.Ordinal) : i.Detail,
        IssueKind.MissingEpisodes or IssueKind.CompatAudio or IssueKind.CompatVideo or IssueKind.CompatSubtitle or IssueKind.NoSubtitles => i.Detail,
        IssueKind.SubtitleUnreadable or IssueKind.SubtitleEncoding or IssueKind.SubtitleGarbled or IssueKind.SubtitleFormat => Path.GetFileName(i.SubPath),
        _ => string.Empty,
    };
}
