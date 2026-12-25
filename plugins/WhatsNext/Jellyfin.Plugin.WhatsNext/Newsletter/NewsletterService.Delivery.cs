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
using Reef.Shared;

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
    /// it then remembers the titles and fills the user's playlist. Fails only if no channel worked, now or earlier.
    /// </summary>
    /// <param name="user">The person.</param>
    /// <param name="r">Their channels.</param>
    /// <param name="cfg">Settings.</param>
    /// <param name="ct">Cancellation.</param>
    /// <param name="test">A test: nothing is remembered.</param>
    /// <param name="already">The channels that already got it on an earlier try.</param>
    /// <param name="since">When that try started: the titles it suggested are suggested again.</param>
    public async Task<DeliveryResult> SendAsync(User user, Recipient r, PluginConfiguration cfg, CancellationToken ct, bool test = false, IReadOnlySet<string>? already = null, DateTime? since = null)
    {
        var again = already is { Count: > 0 };
        var content = await BuildAsync(user, cfg, ct, again ? since : null).ConfigureAwait(false);
        var t = content.Texts;
        var result = new DeliveryResult();

        async Task Try(string channel, Func<Task> send)
        {
            if (already?.Contains(channel) == true)
            {
                return;
            }

            try
            {
                await send().ConfigureAwait(false);
                result.Sent.Add(channel);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                // A service that doesn't answer in time counts as a failure of its channel (it comes as a cancellation).
                _logger.LogError(e, "What's Next: sending to {User} by {Channel} failed", user.Username, channel);
                result.Failed.Add(channel + ": " + e.GetBaseException().Message);
            }
        }

        if (!string.IsNullOrWhiteSpace(r.Email))
        {
            await Try("Email", async () =>
            {
                content.UnsubscribeUrl = UnsubscribeUrl(cfg, user.Id);
                content.FeedbackUrl = (item, what) => Feedback.Url(cfg, user.Id, item, what);
                var posters = PosterSet.For(this, cfg, preview: false);
                var html = await HtmlRenderer.RenderAsync(content, cfg, posters, ct).ConfigureAwait(false);
                var text = HtmlRenderer.RenderText(content, cfg);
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

        if (result.Sent.Count == 0 && !again)
        {
            throw new InvalidOperationException(
                result.Failed.Count > 0 ? string.Join(" · ", result.Failed) : t.ErrNoChannel);
        }

        _logger.LogInformation(
            "What's Next sent to {User} ({Channels}): {Count} titles",
            user.Username,
            string.Join(", ", result.Sent),
            content.Picks.Count);

        if (!test && result.Sent.Count > 0)
        {
            var sent = content.Picks.Concat(content.Themed).Select(p => p.Item.Id);
            await UpdateHistoryAsync(user.Id, sent, cfg.AvoidRepeatWeeks).ConfigureAwait(false);
            if (cfg.UpdatePlaylist && !again)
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
                    // Not a special: they are season 0, and would come before the first episode.
                    var first = _library.GetItemList(new InternalItemsQuery(user)
                    {
                        ParentIndexNumberNotEquals = 0,
                        AncestorIds = WholeSeries.Ids(_library, series),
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
                    Storage.Write("playlists.json", JsonSerializer.Serialize(known));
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

    /// <summary>
    /// Forgets who was deleted from Jellyfin: their addresses among the recipients, what was suggested to them, what they
    /// said about it.
    /// </summary>
    /// <param name="users">The users of the server.</param>
    public static void KeepOnly(IReadOnlySet<Guid> users)
    {
        Feedback.KeepOnly(users);
        HistoryLock.Wait();
        try
        {
            var all = ReadJson<Dictionary<string, Dictionary<string, DateTime>>>(HistoryPath());
            if (all is not null && Storage.DropOthers(all, users))
            {
                Storage.Write("history.json", JsonSerializer.Serialize(all));
            }
        }
        finally
        {
            HistoryLock.Release();
        }

        PlaylistLock.Wait();
        try
        {
            var known = ReadJson<Dictionary<string, string>>(Storage.File("playlists.json"));
            if (known is not null && Storage.DropOthers(known, users))
            {
                Storage.Write("playlists.json", JsonSerializer.Serialize(known));
            }
        }
        finally
        {
            PlaylistLock.Release();
        }

        if (Plugin.Instance is { } plugin && plugin.Configuration.Recipients is { } recipients)
        {
            var left = recipients.Where(r => !Guid.TryParse(r.UserId, out var id) || users.Contains(id)).ToList();
            if (left.Count < recipients.Count())
            {
                plugin.Configuration.Recipients = [.. left];
                plugin.SaveConfiguration();
            }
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
    public static string UnsubscribeToken(Guid userId) => Sign(userId.ToString("N"));

    /// <summary>Signs a text with this server's own secret.</summary>
    internal static string Sign(string text)
    {
        var plugin = Plugin.Instance ?? throw new InvalidOperationException("Plugin not loaded");
        var cfg = plugin.Configuration;
        if (string.IsNullOrEmpty(cfg.UnsubscribeSecret))
        {
            cfg.UnsubscribeSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            plugin.SaveConfiguration();
        }

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(cfg.UnsubscribeSecret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(text))).ToLowerInvariant()[..32];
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
                        new Dictionary<string, (byte[] Data, string Mime, string Name)>(),
                        null,
                        ct).ConfigureAwait(false);
                }
                catch (Exception e) when (!ct.IsCancellationRequested)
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

    /// <summary>A section of a chat message: a title and either some titles (with a line each) or a line of text.</summary>
    private sealed record ChatBlock(string Id, string Title, IReadOnlyList<(BaseItem Item, string? Line)> Items, string? Text = null);

    /// <summary>The sections of a chat message, in the order and with the details chosen in the settings.</summary>
    private static List<ChatBlock> ChatBlocks(NewsletterContent c, PluginConfiguration cfg)
    {
        var t = c.Texts;
        var blocks = new List<ChatBlock>();
        IReadOnlyList<(BaseItem, string?)> Picks(IEnumerable<Pick> picks) =>
            picks.Select(p => (p.Item, cfg.ShowReason ? p.Reasons.FirstOrDefault() : null)).ToList();
        foreach (var section in EmailLayout.Order(cfg))
        {
            switch (section)
            {
                case "watched" when cfg.ShowWatched && c.Watched.Count > 0:
                    blocks.Add(new ChatBlock(section, t.WhatYouWatched, c.Watched.Take(Math.Max(1, cfg.WatchedCount))
                        .Select(w => (w.Item, (string?)(w.Episodes > 1 ? string.Format(CultureInfo.InvariantCulture, t.Episodes, w.Episodes) : null)))
                        .ToList()));
                    break;
                case "stats" when c.Stats is { } st:
                    blocks.Add(new ChatBlock(section, st.Title, [], string.Create(
                        CultureInfo.InvariantCulture,
                        $"{st.Movies} {t.StatMovies} · {st.Episodes} {t.StatEpisodes} · {Math.Round(st.Hours)} {t.StatHours}")
                        + (st.TopGenres.Count > 0 ? $"\n{t.StatGenres}: {string.Join(", ", st.TopGenres)}" : string.Empty)));
                    break;
                case "continue" when c.Continue.Count > 0:
                    blocks.Add(new ChatBlock(section, t.ContinueTitle, c.Continue.Select(x => (x.Item, (string?)x.Detail)).ToList()));
                    break;
                case "series" when c.Radar.Count > 0:
                    blocks.Add(new ChatBlock(section, t.RadarTitle, c.Radar.Select(x => (x.Item, (string?)x.Detail)).ToList()));
                    break;
                case "picks" when c.Picks.Count > 0:
                    blocks.Add(new ChatBlock(section, t.PicksTitle, Picks(c.Picks)));
                    break;
                case "themed" when c.ThemeTitle is { } title && c.Themed.Count > 0:
                    blocks.Add(new ChatBlock(section, title, Picks(c.Themed)));
                    break;
                case "anniversaries" when c.Anniversaries.Count > 0:
                    blocks.Add(new ChatBlock(section, t.AnniversariesTitle, Picks(c.Anniversaries)));
                    break;
            }
        }

        return blocks;
    }

    private static string NameAndYear(BaseItem item) =>
        item.ProductionYear is { } y ? $"{item.Name} ({y})" : item.Name;

    private async Task SendTelegramAsync(PluginConfiguration cfg, string chatId, NewsletterContent c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(cfg.TelegramBotToken))
        {
            throw new InvalidOperationException(c.Texts.ErrNoTelegramToken);
        }

        static string H(string? s) => System.Net.WebUtility.HtmlEncode(s ?? string.Empty);
        var sb = new StringBuilder();
        sb.Append("<b>").Append(H(c.Subject)).Append("</b>\n");
        if (!string.IsNullOrWhiteSpace(cfg.Greeting))
        {
            sb.Append(H(EmailLayout.Fill(cfg.Greeting, c))).Append('\n');
        }

        foreach (var block in ChatBlocks(c, cfg))
        {
            // Telegram takes up to 4096 characters: stop before, never in the middle of a tag.
            if (sb.Length > 3600)
            {
                break;
            }

            sb.Append("\n<b>").Append(H(block.Title)).Append("</b>\n");
            if (block.Text is not null)
            {
                sb.Append(H(block.Text)).Append('\n');
            }

            foreach (var (item, line) in block.Items)
            {
                var link = cfg.ShowButton ? JellyfinUrl(cfg, item) : null;
                var name = link is null ? H(NameAndYear(item)) : $"<a href=\"{H(link)}\">{H(NameAndYear(item))}</a>";
                sb.Append("• ").Append(name);
                if (!string.IsNullOrEmpty(line))
                {
                    sb.Append("\n   <i>").Append(H(line)).Append("</i>");
                }

                sb.Append('\n');
            }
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
        var accent = Convert.ToInt32(EmailLayout.Accent(cfg)[1..], 16);
        var lines = new StringBuilder("**" + c.Subject + "**");
        if (!string.IsNullOrWhiteSpace(cfg.Greeting))
        {
            lines.Append('\n').Append(EmailLayout.Fill(cfg.Greeting, c));
        }

        // Titles to watch become cards ("embeds", at most 10) with their poster; the other sections are text.
        using var form = new MultipartFormDataContent();
        var embeds = new List<object>();
        var n = 0;
        foreach (var block in ChatBlocks(c, cfg))
        {
            var cards = block.Id is "picks" or "themed" or "anniversaries";
            if (!cards)
            {
                lines.Append("\n\n**").Append(block.Title).Append("**");
                if (block.Text is not null)
                {
                    lines.Append('\n').Append(block.Text);
                }

                foreach (var (item, line) in block.Items)
                {
                    lines.Append("\n• ").Append(NameAndYear(item));
                    if (!string.IsNullOrEmpty(line))
                    {
                        lines.Append(" — ").Append(line);
                    }
                }

                continue;
            }

            foreach (var (item, line) in block.Items)
            {
                if (n >= 10)
                {
                    break;
                }

                var facts = HtmlRenderer.Facts(item, t, cfg);
                string? thumb = null;
                if (cfg.Images != ImageMode.None && await GetPosterAsync(item, 300).ConfigureAwait(false) is { } img)
                {
                    var file = $"poster{n}.jpg";
                    var part = new ByteArrayContent(img.Data);
                    part.Headers.ContentType = new MediaTypeHeaderValue(img.Mime);
                    form.Add(part, $"files[{n}]", file);
                    thumb = "attachment://" + file;
                }

                var description = string.Join("\n", new[] { line, facts }.Where(x => !string.IsNullOrEmpty(x)));
                embeds.Add(new
                {
                    title = item.Name,
                    url = cfg.ShowButton ? JellyfinUrl(cfg, item) : null,
                    description = string.IsNullOrEmpty(description) ? null : description,
                    color = accent,
                    footer = new { text = block.Title },
                    thumbnail = thumb is null ? null : new { url = thumb },
                });
                n++;
            }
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
        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(cfg.Greeting))
        {
            sb.Append(EmailLayout.Fill(cfg.Greeting, c)).Append("\n\n");
        }

        foreach (var block in ChatBlocks(c, cfg))
        {
            sb.Append("**").Append(block.Title).Append("**\n");
            if (block.Text is not null)
            {
                sb.Append(block.Text).Append('\n');
            }

            foreach (var (item, line) in block.Items)
            {
                sb.Append("- **").Append(NameAndYear(item)).Append("**");
                if (!string.IsNullOrEmpty(line))
                {
                    sb.Append(" — ").Append(line);
                }

                sb.Append('\n');
            }

            sb.Append('\n');
        }

        // ntfy takes up to 4096 bytes: anything longer arrives as a file to open instead of a message.
        var message = sb.ToString().TrimEnd();
        while (Encoding.UTF8.GetByteCount(message) > 3900 && message.LastIndexOf('\n') is > 0 and var end)
        {
            message = message[..end].TrimEnd();
        }

        var server = string.IsNullOrWhiteSpace(cfg.NtfyServer) ? "https://ntfy.sh" : cfg.NtfyServer.Trim().TrimEnd('/');
        var body = new Dictionary<string, object>
        {
            ["topic"] = topic,
            ["title"] = c.Subject,
            ["message"] = message,
            ["markdown"] = true,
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
