using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace Reef.Shared;

/// <summary>Somewhere a plugin sends its messages: Telegram, Discord or ntfy. Compiled into each plugin that uses it.</summary>
/// <param name="Name">The service's name.</param>
/// <param name="Send">Sends a title and a text.</param>
/// <param name="Secret">What must never end up in the log.</param>
public sealed record Channel(string Name, Func<HttpClient, string, string, Task<HttpResponseMessage>> Send, string? Secret = null)
{
    /// <summary>The channels that are filled in.</summary>
    /// <param name="telegramToken">Token of the Telegram bot.</param>
    /// <param name="telegramChat">Telegram chat.</param>
    /// <param name="discord">Discord webhook.</param>
    /// <param name="ntfyServer">The ntfy server; empty for ntfy.sh.</param>
    /// <param name="ntfyTopic">The ntfy topic.</param>
    /// <param name="ntfyToken">The ntfy token, for protected topics.</param>
    /// <returns>The channels.</returns>
    public static List<Channel> From(string? telegramToken, string? telegramChat, string? discord, string? ntfyServer, string? ntfyTopic, string? ntfyToken)
    {
        var list = new List<Channel>();
        if (!string.IsNullOrWhiteSpace(telegramToken) && !string.IsNullOrWhiteSpace(telegramChat))
        {
            var token = telegramToken.Trim();
            list.Add(new Channel(
                "Telegram",
                (h, title, text) => h.PostAsJsonAsync("https://api.telegram.org/bot" + token + "/sendMessage", new { chat_id = telegramChat.Trim(), text = Fit(title + "\n\n" + text, 4000), disable_web_page_preview = true }),
                token));
        }

        if (!string.IsNullOrWhiteSpace(discord))
        {
            list.Add(new Channel("Discord", (h, title, text) => h.PostAsJsonAsync(discord.Trim(), new { content = Fit("**" + title + "**\n" + text, 1900) }), discord.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(ntfyTopic))
        {
            list.Add(new Channel(
                "ntfy",
                (h, title, text) =>
                {
                    var req = new HttpRequestMessage(HttpMethod.Post, string.IsNullOrWhiteSpace(ntfyServer) ? "https://ntfy.sh" : ntfyServer.Trim().TrimEnd('/'))
                    {
                        Content = JsonContent.Create(new { topic = ntfyTopic.Trim(), title, message = Fit(text, 1800) }),
                    };
                    if (!string.IsNullOrWhiteSpace(ntfyToken))
                    {
                        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ntfyToken.Trim());
                    }

                    return h.SendAsync(req);
                },
                string.IsNullOrWhiteSpace(ntfyToken) ? null : ntfyToken.Trim()));
        }

        return list;
    }

    /// <summary>Sends a message.</summary>
    /// <param name="http">HTTP clients.</param>
    /// <param name="title">Title.</param>
    /// <param name="text">Text.</param>
    /// <returns>What went wrong, or null.</returns>
    public async Task<string?> TryAsync(IHttpClientFactory http, string title, string text)
    {
        string problem;
        try
        {
            using var client = http.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(20);
            using var res = await Send(client, title, text).ConfigureAwait(false);
            if (res.IsSuccessStatusCode)
            {
                return null;
            }

            var body = await res.Content.ReadAsStringAsync().ConfigureAwait(false);
            problem = (int)res.StatusCode + " " + (body.Length > 200 ? body[..200] : body);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException or UriFormatException)
        {
            problem = e.Message;
        }

        problem = Name + ": " + problem.Trim();
        return string.IsNullOrEmpty(Secret) ? problem : problem.Replace(Secret, "…", StringComparison.Ordinal);
    }

    // Each service has its own limit: the text ends at the last line that fits.
    private static string Fit(string s, int most) => s.Length <= most ? s : s[..(s.LastIndexOf('\n', most - 2) is > 0 and var cut ? cut : most - 1)] + "\n…";
}
