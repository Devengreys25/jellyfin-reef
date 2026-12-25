using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace Jellyfin.Plugin.PopcornMatch.Services;

/// <summary>
/// Remembers each Jellyfin user's swipes (like, super like, no) after the session ends, so other plugins
/// (What's Next) can use them as taste. Guests are not kept. Saved in the plugin's data folder.
/// </summary>
public static class TasteLog
{
    private const int MaxPerUser = 3000;
    private static readonly object Lock = new();
    private static Dictionary<string, Dictionary<string, Entry>>? _data;

    /// <summary>One remembered swipe.</summary>
    public sealed class Entry
    {
        /// <summary>Gets or sets like, super or nope.</summary>
        public string Kind { get; set; } = string.Empty;

        /// <summary>Gets or sets when (UTC).</summary>
        public DateTime At { get; set; }
    }

    private static string? FilePath()
    {
        var folder = Plugin.Instance?.DataFolderPath;
        return string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, "taste.json");
    }

    private static Dictionary<string, Dictionary<string, Entry>> Data()
    {
        if (_data is not null)
        {
            return _data;
        }

        try
        {
            var path = FilePath();
            _data = path is not null && File.Exists(path)
                ? JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, Entry>>>(File.ReadAllText(path)) ?? new()
                : new();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            _data = new();
        }

        return _data;
    }

    // Everybody swipes at once, and the file holds thousands of swipes: written when they pause, not at each one.
    private static readonly Timer Later = new(_ => SaveNow(), null, Timeout.Infinite, Timeout.Infinite);
    private static bool _waiting;

    static TasteLog() => AppDomain.CurrentDomain.ProcessExit += (_, _) => SaveNow();

    private static void SaveSoon()
    {
        if (!_waiting)
        {
            _waiting = true;
            Later.Change(TimeSpan.FromSeconds(5), Timeout.InfiniteTimeSpan);
        }
    }

    private static void SaveNow()
    {
        lock (Lock)
        {
            if (_waiting)
            {
                Save();
            }
        }
    }

    private static void Save()
    {
        _waiting = false;
        var path = FilePath();
        if (path is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_data));
            File.Move(tmp, path, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Not worth failing a swipe for: the taste is a bonus.
        }
    }

    /// <summary>Remembers a swipe.</summary>
    /// <param name="userId">Jellyfin user.</param>
    /// <param name="itemId">Film or series.</param>
    /// <param name="kind">The vote.</param>
    public static void Record(Guid userId, Guid itemId, VoteKind kind)
    {
        if (userId.Equals(Guid.Empty) || Plugin.Instance?.Configuration.RememberTaste == false)
        {
            return;
        }

        lock (Lock)
        {
            var all = Data();
            var key = userId.ToString("N");
            if (!all.TryGetValue(key, out var mine))
            {
                mine = new Dictionary<string, Entry>();
                all[key] = mine;
            }

            mine[itemId.ToString("N")] = new Entry { Kind = kind.ToString().ToLowerInvariant(), At = DateTime.UtcNow };
            if (mine.Count > MaxPerUser)
            {
                foreach (var old in mine.OrderBy(x => x.Value.At).Take(mine.Count - MaxPerUser).Select(x => x.Key).ToList())
                {
                    mine.Remove(old);
                }
            }

            SaveSoon();
        }
    }

    /// <summary>Forgets a swipe that was undone.</summary>
    /// <param name="userId">Jellyfin user.</param>
    /// <param name="itemId">Film or series.</param>
    public static void Forget(Guid userId, Guid itemId)
    {
        lock (Lock)
        {
            if (Data().TryGetValue(userId.ToString("N"), out var mine) && mine.Remove(itemId.ToString("N")))
            {
                Save();
            }
        }
    }

    /// <summary>Forgets the swipes of who isn't among these users any more.</summary>
    /// <param name="users">The users of the server.</param>
    public static void KeepOnly(IReadOnlySet<Guid> users)
    {
        lock (Lock)
        {
            var gone = Data().Keys.Where(k => !(Guid.TryParse(k, out var id) && users.Contains(id))).ToList();
            gone.ForEach(k => Data().Remove(k));
            if (gone.Count > 0)
            {
                Save();
            }
        }
    }

    /// <summary>A user's swipes.</summary>
    /// <param name="userId">Jellyfin user.</param>
    /// <returns>Item id (N format) → swipe.</returns>
    public static Dictionary<string, Entry> For(Guid userId)
    {
        lock (Lock)
        {
            return Data().TryGetValue(userId.ToString("N"), out var mine) ? new Dictionary<string, Entry>(mine) : new();
        }
    }
}

/// <summary>
/// What other plugins (What's Next) can read from Popcorn Match without depending on its code:
/// they find this class by name and call <see cref="Swipes"/>, which answers in JSON.
/// </summary>
public static class PopcornMatchBridge
{
    /// <summary>Gets the version of the answer's format.</summary>
    public const int Version = 1;

    /// <summary>
    /// A user's swipes as JSON: <c>[{"ItemId":"…","Kind":"like|super|nope","At":"…"}]</c>.
    /// </summary>
    /// <param name="userId">Jellyfin user id.</param>
    /// <returns>The JSON (an empty list for an unknown user).</returns>
    public static string Swipes(string userId)
    {
        if (!Guid.TryParse(userId, out var id))
        {
            return "[]";
        }

        return JsonSerializer.Serialize(TasteLog.For(id).Select(x => new { ItemId = x.Key, x.Value.Kind, x.Value.At }));
    }
}
