using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Jellyfin.Plugin.PopcornMatch.Services;

/// <summary>
/// What is left of an evening once its session is gone: the matches, for who was there to find them again, and the
/// titles everybody refused, so they aren't dealt again for a while. Saved in the plugin's data folder.
/// </summary>
public static class EveningLog
{
    private const int MostEvenings = 300;
    private static readonly object Lock = new();
    private static Store? _data;

    /// <summary>One evening with at least a match.</summary>
    public sealed class Evening
    {
        /// <summary>Gets or sets its id.</summary>
        public Guid Id { get; set; }

        /// <summary>Gets or sets when it started (UTC).</summary>
        public DateTime At { get; set; }

        /// <summary>Gets or sets "Movie" or "Series".</summary>
        public string ItemType { get; set; } = "Movie";

        /// <summary>Gets or sets the names of who was there, guests too.</summary>
        public List<string> Names { get; set; } = new();

        /// <summary>Gets or sets the Jellyfin users who were there: only they see it.</summary>
        public List<Guid> Users { get; set; } = new();

        /// <summary>Gets or sets the titles everyone liked.</summary>
        public List<Guid> Matches { get; set; } = new();
    }

    private sealed class Refusal
    {
        public Guid Item { get; set; }

        public DateTime At { get; set; }

        public List<Guid> Users { get; set; } = new();
    }

    private sealed class Store
    {
        public List<Evening> Evenings { get; set; } = new();

        public List<Refusal> Refused { get; set; } = new();
    }

    /// <summary>Notes the matches of an evening as they are now; without any, the evening isn't kept.</summary>
    /// <param name="evening">The evening.</param>
    public static void Keep(Evening evening)
    {
        lock (Lock)
        {
            var all = Data().Evenings;
            var had = all.RemoveAll(e => e.Id == evening.Id) > 0;
            if (evening.Matches.Count == 0 && !had)
            {
                return;
            }

            if (evening.Matches.Count > 0)
            {
                all.Add(evening);
                if (all.Count > MostEvenings)
                {
                    all.RemoveRange(0, all.Count - MostEvenings);
                }
            }

            Save();
        }
    }

    /// <summary>The evenings a user took part in, the latest first.</summary>
    /// <param name="user">The user.</param>
    /// <returns>The evenings.</returns>
    public static List<Evening> Of(Guid user)
    {
        lock (Lock)
        {
            return Data().Evenings.Where(e => e.Users.Contains(user)).OrderByDescending(e => e.At).ToList();
        }
    }

    /// <summary>Takes an evening off a user's list; the others who were there keep theirs.</summary>
    /// <param name="user">The user.</param>
    /// <param name="id">The evening.</param>
    /// <returns>False if it isn't on their list.</returns>
    public static bool Forget(Guid user, Guid id)
    {
        lock (Lock)
        {
            var evening = Data().Evenings.FirstOrDefault(e => e.Id == id && e.Users.Contains(user));
            if (evening is null)
            {
                return false;
            }

            evening.Users.Remove(user);
            if (evening.Users.Count == 0)
            {
                Data().Evenings.Remove(evening);
            }

            Save();
            return true;
        }
    }

    /// <summary>Takes who isn't among these users any more off the evenings; those left without anyone go.</summary>
    /// <param name="users">The users of the server.</param>
    public static void KeepOnly(IReadOnlySet<Guid> users)
    {
        lock (Lock)
        {
            var changed = 0;
            foreach (var list in Data().Evenings.Select(e => e.Users).Concat(Data().Refused.Select(r => r.Users)))
            {
                changed += list.RemoveAll(u => !users.Contains(u));
            }

            if (changed > 0)
            {
                Data().Evenings.RemoveAll(e => e.Users.Count == 0);
                Data().Refused.RemoveAll(r => r.Users.Count == 0);
                Save();
            }
        }
    }

    /// <summary>Notes a title that everybody refused.</summary>
    /// <param name="item">The title.</param>
    /// <param name="users">The Jellyfin users who were there.</param>
    public static void Refuse(Guid item, IReadOnlyCollection<Guid> users)
    {
        if (users.Count == 0)
        {
            return;
        }

        lock (Lock)
        {
            var all = Data().Refused;
            all.RemoveAll(r => (r.Item == item && r.Users.ToHashSet().SetEquals(users)) || r.At < DateTime.UtcNow.AddDays(-400));
            all.Add(new Refusal { Item = item, At = DateTime.UtcNow, Users = users.ToList() });
            Save();
        }
    }

    /// <summary>Someone thought again about a title that everybody refused.</summary>
    /// <param name="item">The title.</param>
    /// <param name="users">The Jellyfin users who are there.</param>
    public static void Reconsider(Guid item, IReadOnlyCollection<Guid> users)
    {
        lock (Lock)
        {
            if (Data().Refused.RemoveAll(r => r.Item == item && r.Users.Any(users.Contains)) > 0)
            {
                Save();
            }
        }
    }

    /// <summary>The titles refused by everybody in the evenings these users took part in, in the last days.</summary>
    /// <param name="users">The users.</param>
    /// <param name="days">How many days they stay away; 0 = none.</param>
    /// <returns>The titles.</returns>
    public static HashSet<Guid> Refused(IReadOnlyCollection<Guid> users, int days)
    {
        if (days <= 0)
        {
            return new HashSet<Guid>();
        }

        lock (Lock)
        {
            var since = DateTime.UtcNow.AddDays(-days);
            return Data().Refused.Where(r => r.At > since && r.Users.Any(users.Contains)).Select(r => r.Item).ToHashSet();
        }
    }

    private static string? FilePath()
    {
        var folder = Plugin.Instance?.DataFolderPath;
        return string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, "evenings.json");
    }

    private static Store Data()
    {
        if (_data is not null)
        {
            return _data;
        }

        try
        {
            var path = FilePath();
            _data = path is not null && File.Exists(path) ? JsonSerializer.Deserialize<Store>(File.ReadAllText(path)) ?? new Store() : new Store();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            _data = new Store();
        }

        return _data;
    }

    private static void Save()
    {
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
            // Not worth failing a swipe for.
        }
    }
}
