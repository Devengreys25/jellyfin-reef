using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using Jellyfin.Plugin.WhatsNext.Configuration;
using MediaBrowser.Common.Net;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Playlists;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WhatsNext.Newsletter;

/// <summary>What happened when a recipient was sent their picks: the channels that worked and those that failed.</summary>
public sealed class DeliveryResult
{
    public List<string> Sent { get; } = [];

    public List<string> Failed { get; } = [];
}

/// <summary>Sending: email, Telegram, Discord and ntfy; the playlist; unsubscribing.</summary>
public partial class NewsletterService
{
    private static readonly SemaphoreSlim PlaylistLock = new(1, 1);

    /// <summary>True if the recipient has at least one channel that is switched on.</summary>
    public static bool HasChannel(Recipient r, PluginConfiguration cfg) =>
        !string.IsNullOrWhiteSpace(r.Email)
        || (cfg.TelegramEnabled && !string.IsNullOrWhiteSpace(r.TelegramChatId))
        || (cfg.DiscordEnabled && !string.IsNullOrWhiteSpace(r.DiscordWebhook))
        || (cfg.NtfyEnabled && !string.IsNullOrWhiteSpace(r.NtfyTopic));

    /// <summary>
    /// Builds the picks for a user and sends them on each of the recipient's channels. Unless it is a test,
    /// it then remembers the titles and fills the user's playlist. Fails only if no channel worked.
    /// </summary>
    public async Task<DeliveryResult> SendAsync(User user, Recipient r, PluginConfiguration cfg, CancellationToken ct, bool test = false)
    {
        var content = await BuildAsync(user, cfg, ct).ConfigureAwait(false);
        var t = content.Texts;
        var result = new DeliveryResult();

        async Task Try(string channel, Func<Task> send)
        {
            try
            {
                await send().ConfigureAwait(false);
                result.Sent.Add(channel);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                _logger.LogError(e, "What's Next: sending to {User} by {Channel} failed", user.Username, channel);
                result.Failed.Add(channel + ": " + e.GetBaseException().Message);
            }
        }

        if (!string.IsNullOrWhiteSpace(r.Email))
        {
            await Try("Email", async () =>
            {
                content.UnsubscribeUrl = UnsubscribeUrl(cfg, user.Id);
                var posters = new PosterSet(this, inlineData: false);
                var html = await HtmlRenderer.RenderAsync(content, cfg, posters, ct).ConfigureAwait(false);
                var text = HtmlRenderer.RenderText(content);
                await SendMailAsync(cfg, t, r.Email, content.Subject, html, text, posters.Attachments, content.UnsubscribeUrl, ct).ConfigureAwait(false);
            }).ConfigureAwait(false);
        }

        if (cfg.TelegramEnabled && !string.IsNullOrWhiteSpace(r.TelegramChatId))
        {
            await Try("Telegram", () => SendTelegramAsync(cfg, r.TelegramChatId.Trim(), content, ct)).ConfigureAwait(false);
        }

        if (cfg.DiscordEnabled && !string.IsNullOrWhiteSpace(r.DiscordWebhook))
        {
            await Try("Discord", () => SendDiscordAsync(cfg, r.DiscordWebhook.Trim(), content, ct)).ConfigureAwait(false);
        }

        if (cfg.NtfyEnabled && !string.IsNullOrWhiteSpace(r.NtfyTopic))
        {
            await Try("ntfy", () => SendNtfyAsync(cfg, r.NtfyTopic.Trim(), content, ct)).ConfigureAwait(false);
        }

        if (result.Sent.Count == 0)
        {
            throw new InvalidOperationException(
                result.Failed.Count > 0 ? string.Join(" · ", result.Failed) : t.ErrNoChannel);
        }

        _logger.LogInformation(
            "What's Next sent to {User} ({Channels}): {Count} titles",
            user.Username,
            string.Join(", ", result.Sent),
            content.Picks.Count);

        if (!test)
        {
            var sent = content.Picks.Concat(content.Themed).Select(p => p.Item.Id);
            await UpdateHistoryAsync(user.Id, sent, cfg.AvoidRepeatWeeks).ConfigureAwait(false);
            if (cfg.UpdatePlaylist)
            {
                await UpdatePlaylistAsync(user, cfg, content).ConfigureAwait(false);
            }
        }

        return result;
    }

    // ------------------------------------------------------------------ //
    // Playlist
    // ------------------------------------------------------------------ //

    /// <summary>
    /// Fills the user's playlist with the titles just recommended (replacing the previous ones), creating it if
    /// needed. A series goes in as its first unwatched episode, so the playlist starts where to start.
    /// </summary>
    private async Task UpdatePlaylistAsync(User user, PluginConfiguration cfg, NewsletterContent content)
    {
        try
        {
            var ids = new List<Guid>();
            foreach (var p in content.Picks.Concat(content.Themed))
            {
                if (p.Item is Series series)
                {
                    var first = _library.GetItemList(new InternalItemsQuery(user)
                    {
                        AncestorIds = [series.Id],
                        IncludeItemTypes = [BaseItemKind.Episode],
                        Recursive = true,
                        IsVirtualItem = false,
                        IsPlayed = false,
                        OrderBy = [(ItemSortBy.ParentIndexNumber, SortOrder.Ascending), (ItemSortBy.IndexNumber, SortOrder.Ascending)],
                        Limit = 1,
                        DtoOptions = new DtoOptions(false),
                    }).FirstOrDefault();
                    if (first is not null)
                    {
                        ids.Add(first.Id);
                    }
                }
                else
                {
                    ids.Add(p.Item.Id);
                }
            }

            var name = string.IsNullOrWhiteSpace(cfg.PlaylistName) ? content.Texts.PlaylistName : cfg.PlaylistName.Trim();

            await PlaylistLock.WaitAsync().ConfigureAwait(false);
            try
            {
                var path = Storage.File("playlists.json");
                var known = ReadJson<Dictionary<string, string>>(path) ?? new Dictionary<string, string>();
                var key = user.Id.ToString("N");
                Guid? playlistId = known.TryGetValue(key, out var saved) && Guid.TryParse(saved, out var g)
                    && _playlists.GetPlaylists(user.Id).Any(pl => pl.Id.Equals(g))
                    ? g
                    : null;

                if (playlistId is { } id)
                {
                    await _playlists.UpdatePlaylist(new PlaylistUpdateRequest
                    {
                        Id = id,
                        UserId = user.Id,
                        Name = name,
                        Ids = ids,
                    }).ConfigureAwait(false);
                }
                else
                {
                    var created = await _playlists.CreatePlaylist(new PlaylistCreationRequest
                    {
                        Name = name,
                        ItemIdList = ids,
                        UserId = user.Id,
                        MediaType = MediaType.Video,
                        Public = false,
                    }).ConfigureAwait(false);
                    known[key] = created.Id;
                    File.WriteAllText(path, JsonSerializer.Serialize(known));
                }
            }
            finally
            {
                PlaylistLock.Release();
            }
        }
        catch (Exception e)
        {
            // The playlist is a bonus: a failure must not count as a failed send.
            _logger.LogWarning(e, "What's Next: could not update the playlist of {User}", user.Username);
        }
    }

    private static T? ReadJson<T>(string path)
        where T : class
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path)) : null;
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            return null;
        }
    }

    // ------------------------------------------------------------------ //
    // Unsubscribing
    // ------------------------------------------------------------------ //

    /// <summary>The address of the unsubscribe page for a user, or null without a public address.</summary>
    public static string? UnsubscribeUrl(PluginConfiguration cfg, Guid userId)
    {
        if (string.IsNullOrWhiteSpace(cfg.PublicUrl))
        {
            return null;
        }

        return $"{cfg.PublicUrl.TrimEnd('/')}/WhatsNext/Unsubscribe?user={userId:N}&token={UnsubscribeToken(userId)}";
    }

    /// <summary>The signature that proves an unsubscribe link was made by this server for this user.</summary>
    public static string UnsubscribeToken(Guid userId)
    {
        var plugin = Plugin.Instance ?? throw new InvalidOperationException("Plugin not loaded");
        var cfg = plugin.Configuration;
        if (string.IsNullOrEmpty(cfg.UnsubscribeSecret))
        {
            cfg.UnsubscribeSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            plugin.SaveConfiguration();
        }

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(cfg.UnsubscribeSecret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(userId.ToString("N")))).ToLowerInvariant()[..32];
    }

    /// <summary>True if the token belongs to this user.</summary>
    public static bool CheckUnsubscribeToken(Guid userId, string? token) =>
        !string.IsNullOrEmpty(token)
        && CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(UnsubscribeToken(userId)),
            Encoding.ASCII.GetBytes(token.ToLowerInvariant()));

    /// <summary>
    /// Takes a user off the recipients (their channels are kept, so they can be switched back on) and tells
    /// the administrator by email. Returns false if the user was not a recipient.
    /// </summary>
    public async Task<bool> UnsubscribeAsync(User user, CancellationToken ct)
    {
        var plugin = Plugin.Instance;
        var r = plugin?.Configuration.Recipients.FirstOrDefault(x => Guid.TryParse(x.UserId, out var id) && id.Equals(user.Id));
        if (plugin is null || r is null)
        {
            return false;
        }

        if (r.Enabled)
        {
            r.Enabled = false;
            r.UnsubscribedUtc = DateTime.UtcNow;
            plugin.SaveConfiguration();
            _logger.LogInformation("What's Next: {User} unsubscribed", user.Username);

            var cfg = plugin.Configuration;
            var admin = new[] { cfg.AdminEmail, cfg.FromAddress, cfg.SmtpUser }.FirstOrDefault(a => !string.IsNullOrWhiteSpace(a));
            if (admin is not null && !string.IsNullOrWhiteSpace(cfg.SmtpHost))
            {
                var t = Texts.For(cfg.EmailLanguage);
                var when = DateTime.Now.ToString("g", CultureInfo.GetCultureInfo(t.Lang));
                try
                {
                    await SendMailAsync(
                        cfg,
                        t,
                        admin,
                        string.Format(CultureInfo.InvariantCulture, t.AdminUnsubSubject, user.Username),
                        null,
                        string.Format(CultureInfo.InvariantCulture, t.AdminUnsubBody, user.Username, r.Email, when),
                        new Dictionary<string, (byte[] Data, string Mime)>(),
                        null,
                        ct).ConfigureAwait(false);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    _logger.LogWarning(e, "What's Next: could not tell the administrator about the unsubscription");
                }
            }
        }

        return true;
    }

    // ------------------------------------------------------------------ //
    // Telegram, Discord, ntfy
    // ------------------------------------------------------------------ //

    /// <summary>The titles that go in chat messages: recommendations first, then the themed ones.</summary>
    private static IEnumerable<(Pick Pick, string? Section)> ChatPicks(NewsletterContent c) =>
        c.Picks.Select(p => (p, (string?)null)).Concat(c.Themed.Select(p => (p, c.ThemeTitle)));

    private static string Line(BaseItem item, NewsletterContent c, Func<string, string> bold)
    {
        var year = item.ProductionYear is { } y ? $" ({y})" : string.Empty;
        return bold(item.Name) + year;
    }

    private async Task SendTelegramAsync(PluginConfiguration cfg, string chatId, NewsletterContent c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(cfg.TelegramBotToken))
        {
            throw new InvalidOperationException(c.Texts.ErrNoTelegramToken);
        }

        static string H(string? s) => System.Net.WebUtility.HtmlEncode(s ?? string.Empty);
        var t = c.Texts;
        var sb = new StringBuilder();
        sb.Append("<b>").Append(H(c.Subject)).Append("</b>\n");
        if (c.Continue.Count > 0)
        {
            sb.Append("\n<b>").Append(H(t.ContinueTitle)).Append("</b>\n");
            foreach (var x in c.Continue)
            {
                sb.Append("• ").Append(H(x.Item.Name)).Append(" — ").Append(H(x.Detail)).Append('\n');
            }
        }

        sb.Append("\n<b>").Append(H(t.PicksTitle)).Append("</b>\n");
        string? section = null;
        foreach (var (p, s) in ChatPicks(c))
        {
            // Telegram takes up to 4096 characters: stop before, never in the middle of a tag.
            if (sb.Length > 3600)
            {
                break;
            }

            if (s is not null && s != section)
            {
                section = s;
                sb.Append("\n<b>").Append(H(s)).Append("</b>\n");
            }

            var link = JellyfinUrl(cfg, p.Item);
            var title = Line(p.Item, c, n => link is null ? "<b>" + H(n) + "</b>" : $"<a href=\"{H(link)}\"><b>{H(n)}</b></a>");
            sb.Append("• ").Append(title).Append("\n   <i>").Append(H(p.Reasons.FirstOrDefault())).Append("</i>\n");
        }

        var text = sb.ToString();
        var client = _http.CreateClient(NamedClient.Default);
        var url = $"https://api.telegram.org/bot{cfg.TelegramBotToken.Trim()}/sendMessage";
        using var resp = await client.PostAsJsonAsync(
            url,
            new { chat_id = chatId, text, parse_mode = "HTML", disable_web_page_preview = true },
            ct).ConfigureAwait(false);
        await EnsureOkAsync(resp, "Telegram", ct).ConfigureAwait(false);
    }

    private async Task SendDiscordAsync(PluginConfiguration cfg, string webhook, NewsletterContent c, CancellationToken ct)
    {
        var t = c.Texts;
        var lines = new StringBuilder("**" + c.Subject + "**");
        if (c.Continue.Count > 0)
        {
            lines.Append("\n\n**").Append(t.ContinueTitle).Append("**");
            foreach (var x in c.Continue)
            {
                lines.Append("\n• ").Append(x.Item.Name).Append(" — ").Append(x.Detail);
            }
        }

        // One card ("embed") per title, at most 10, each with its poster attached.
        using var form = new MultipartFormDataContent();
        var embeds = new List<object>();
        var n = 0;
        foreach (var (p, s) in ChatPicks(c).Take(10))
        {
            var facts = HtmlRenderer.Facts(p.Item, t);
            var poster = await GetPosterAsync(p.Item, 300).ConfigureAwait(false);
            string? thumb = null;
            if (poster is { } img)
            {
                var file = $"poster{n}.jpg";
                var part = new ByteArrayContent(img.Data);
                part.Headers.ContentType = new MediaTypeHeaderValue(img.Mime);
                form.Add(part, $"files[{n}]", file);
                thumb = "attachment://" + file;
            }

            embeds.Add(new
            {
                title = p.Item.Name,
                url = JellyfinUrl(cfg, p.Item),
                description = (p.Reasons.FirstOrDefault() ?? string.Empty) + (string.IsNullOrEmpty(facts) ? string.Empty : "\n" + facts),
                color = 0x7b5bd6,
                footer = s is null ? null : new { text = s },
                thumbnail = thumb is null ? null : new { url = thumb },
            });
            n++;
        }

        var content = lines.ToString();
        var payload = JsonSerializer.Serialize(
            new { content = content.Length > 1900 ? content[..1900] : content, embeds },
            new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull });
        form.Add(new StringContent(payload, Encoding.UTF8, "application/json"), "payload_json");

        var client = _http.CreateClient(NamedClient.Default);
        using var resp = await client.PostAsync(webhook, form, ct).ConfigureAwait(false);
        await EnsureOkAsync(resp, "Discord", ct).ConfigureAwait(false);
    }

    private async Task SendNtfyAsync(PluginConfiguration cfg, string topic, NewsletterContent c, CancellationToken ct)
    {
        var t = c.Texts;
        var sb = new StringBuilder();
        if (c.Continue.Count > 0)
        {
            sb.Append("**").Append(t.ContinueTitle).Append("**\n");
            foreach (var x in c.Continue)
            {
                sb.Append("- ").Append(x.Item.Name).Append(" — ").Append(x.Detail).Append('\n');
            }

            sb.Append('\n');
        }

        sb.Append("**").Append(t.PicksTitle).Append("**\n");
        string? section = null;
        foreach (var (p, s) in ChatPicks(c))
        {
            if (s is not null && s != section)
            {
                section = s;
                sb.Append("\n**").Append(s).Append("**\n");
            }

            sb.Append("- ").Append(Line(p.Item, c, x => "**" + x + "**")).Append(" — ").Append(p.Reasons.FirstOrDefault()).Append('\n');
        }

        var server = string.IsNullOrWhiteSpace(cfg.NtfyServer) ? "https://ntfy.sh" : cfg.NtfyServer.Trim().TrimEnd('/');
        var body = new Dictionary<string, object>
        {
            ["topic"] = topic,
            ["title"] = c.Subject,
            ["message"] = sb.ToString(),
            ["markdown"] = true,
            ["tags"] = new[] { "clapper" },
        };
        if (!string.IsNullOrWhiteSpace(cfg.PublicUrl))
        {
            body["click"] = cfg.PublicUrl.TrimEnd('/') + "/web/";
        }

        using var req = new HttpRequestMessage(HttpMethod.Post, server) { Content = JsonContent.Create(body) };
        if (!string.IsNullOrWhiteSpace(cfg.NtfyToken))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", cfg.NtfyToken.Trim());
        }

        var client = _http.CreateClient(NamedClient.Default);
        using var resp = await client.SendAsync(req, ct).ConfigureAwait(false);
        await EnsureOkAsync(resp, "ntfy", ct).ConfigureAwait(false);
    }

    private static string? JellyfinUrl(PluginConfiguration cfg, BaseItem item) =>
        string.IsNullOrWhiteSpace(cfg.PublicUrl) ? null : $"{cfg.PublicUrl.TrimEnd('/')}/web/#/details?id={item.Id:N}";

    /// <summary>Turns an error reply into an exception with the service's own message (shortened).</summary>
    private static async Task EnsureOkAsync(HttpResponseMessage resp, string service, CancellationToken ct)
    {
        if (resp.IsSuccessStatusCode)
        {
            return;
        }

        var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (body.Length > 300)
        {
            body = body[..300];
        }

        throw new HttpRequestException($"{service} {(int)resp.StatusCode}: {body}");
    }
}
