using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Jellyfin.Plugin.WhatsNext.Configuration;

namespace Jellyfin.Plugin.WhatsNext.Newsletter;

/// <summary>What someone said about a title from the email.</summary>
public sealed class Verdict
{
    /// <summary>Gets or sets what they said: "no" (not interested) or "seen" (already watched).</summary>
    public string What { get; set; } = string.Empty;

    /// <summary>Gets or sets when.</summary>
    public DateTime At { get; set; }
}

/// <summary>
/// "Not interested" and "Already seen", the two links under each title of the email. They need no sign-in: each link is
/// signed for one person and one title. What was said stays in feedback.json and those titles don't come back.
/// </summary>
public static class Feedback
{
    /// <summary>Not interested.</summary>
    public const string No = "no";

    /// <summary>Already seen.</summary>
    public const string Seen = "seen";

    private const string FileName = "feedback.json";
    private static readonly object Lock = new();

    /// <summary>The link for a title, or null without a public address or with the links switched off.</summary>
    /// <param name="cfg">Settings.</param>
    /// <param name="user">The person.</param>
    /// <param name="item">The title.</param>
    /// <param name="what">What the link says.</param>
    /// <returns>The address.</returns>
    public static string? Url(PluginConfiguration cfg, Guid user, Guid item, string what) =>
        !cfg.FeedbackLinks || string.IsNullOrWhiteSpace(cfg.PublicUrl)
            ? null
            : string.Create(CultureInfo.InvariantCulture, $"{cfg.PublicUrl.Trim().TrimEnd('/')}/WhatsNext/Feedback?user={user:N}&item={item:N}&what={what}&token={Token(user, item)}");

    /// <summary>The signature of the links for a person and a title.</summary>
    /// <param name="user">The person.</param>
    /// <param name="item">The title.</param>
    /// <returns>The signature.</returns>
    public static string Token(Guid user, Guid item) => NewsletterService.Sign("feedback:" + user.ToString("N") + ":" + item.ToString("N"));

    /// <summary>Whether a link was made by this server.</summary>
    /// <param name="user">The person.</param>
    /// <param name="item">The title.</param>
    /// <param name="token">The signature in the link.</param>
    /// <returns>True if so.</returns>
    public static bool Check(Guid user, Guid item, string? token) =>
        !string.IsNullOrEmpty(token)
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Token(user, item)), Encoding.UTF8.GetBytes(token.ToLowerInvariant()));

    /// <summary>What a person said, title by title.</summary>
    /// <param name="user">The person.</param>
    /// <returns>Title id and verdict.</returns>
    public static Dictionary<Guid, Verdict> Of(Guid user)
    {
        lock (Lock)
        {
            try
            {
                return Read().TryGetValue(user.ToString("N"), out var mine)
                    ? mine.Where(kv => Guid.TryParse(kv.Key, out _)).ToDictionary(kv => Guid.Parse(kv.Key), kv => kv.Value)
                    : [];
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The email goes out all the same.
                return [];
            }
        }
    }

    /// <summary>Notes what a person said about a title, or forgets it.</summary>
    /// <param name="user">The person.</param>
    /// <param name="item">The title.</param>
    /// <param name="what">no, seen, or anything else to forget.</param>
    public static void Set(Guid user, Guid item, string? what)
    {
        lock (Lock)
        {
            var all = Read();
            if (!all.TryGetValue(user.ToString("N"), out var mine))
            {
                all[user.ToString("N")] = mine = [];
            }

            if (what is No or Seen)
            {
                mine[item.ToString("N")] = new Verdict { What = what, At = DateTime.UtcNow };
            }
            else
            {
                mine.Remove(item.ToString("N"));
            }

            Storage.Write(FileName, JsonSerializer.Serialize(all));
        }
    }

    /// <summary>Forgets what was said by who isn't among these users any more.</summary>
    /// <param name="users">The users of the server.</param>
    public static void KeepOnly(IReadOnlySet<Guid> users)
    {
        lock (Lock)
        {
            var all = Read();
            if (Storage.DropOthers(all, users))
            {
                Storage.Write(FileName, JsonSerializer.Serialize(all));
            }
        }
    }

    private static Dictionary<string, Dictionary<string, Verdict>> Read()
    {
        try
        {
            var path = Storage.File(FileName);
            return File.Exists(path) ? JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, Verdict>>>(File.ReadAllText(path)) ?? [] : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
