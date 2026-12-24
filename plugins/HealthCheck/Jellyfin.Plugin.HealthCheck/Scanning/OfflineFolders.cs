using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Jellyfin.Plugin.HealthCheck.Scanning;

/// <summary>
/// Tells files that are gone from files on a disk that isn't connected. When a disk or a network folder is away, its
/// folder is missing or empty, and every title on it with it: that is one problem, not thousands.
/// </summary>
public static class OfflineFolders
{
    /// <summary>Missing files in one empty folder inside a library that make it a disk away rather than files deleted.</summary>
    public const int Many = 10;

    /// <summary>Splits missing files.</summary>
    /// <param name="missing">The files not found.</param>
    /// <param name="folders">The libraries' folders.</param>
    /// <param name="has">Whether a folder has anything in it; null when it isn't there or can't be read.</param>
    /// <returns>The folders away with their files, and the files really gone.</returns>
    public static (Dictionary<string, List<MediaFile>> Away, List<MediaFile> Gone) Split(IEnumerable<MediaFile> missing, IReadOnlyCollection<string> folders, Func<string, bool?>? has = null)
    {
        var known = new Dictionary<string, bool?>(StringComparer.Ordinal);
        bool? Has(string folder)
        {
            if (!known.TryGetValue(folder, out var there))
            {
                known[folder] = there = (has ?? HasAnything)(folder);
            }

            return there;
        }

        var away = new Dictionary<string, List<MediaFile>>(StringComparer.Ordinal);
        var gone = new List<MediaFile>();
        foreach (var f in missing)
        {
            var root = folders.Where(r => Inside(f.Path, r)).OrderByDescending(r => r.Length).FirstOrDefault();

            // The library's own folder missing, unreadable or empty.
            if (root is not null && Has(root) != true)
            {
                Add(away, root, f);
                continue;
            }

            // A disk attached further down ("/media/disk2" in the library "/media"): the first folder still there going
            // up is empty.
            var folder = Path.GetDirectoryName(f.Path);
            while (!string.IsNullOrEmpty(folder) && (root is null || folder.Length > root.Length) && Has(folder) is null)
            {
                folder = Path.GetDirectoryName(folder);
            }

            if (!string.IsNullOrEmpty(folder) && root is not null && folder.Length > root.Length && Has(folder) == false)
            {
                Add(away, folder, f);
            }
            else
            {
                gone.Add(f);
            }
        }

        // A film's or a season's folder left empty holds a few files: those were deleted.
        foreach (var few in away.Where(a => !folders.Contains(a.Key) && a.Value.Count < Many).ToList())
        {
            away.Remove(few.Key);
            gone.AddRange(few.Value);
        }

        return (away, gone);
    }

    private static void Add(Dictionary<string, List<MediaFile>> away, string folder, MediaFile f)
    {
        if (!away.TryGetValue(folder, out var list))
        {
            away[folder] = list = new List<MediaFile>();
        }

        list.Add(f);
    }

    private static bool Inside(string path, string folder) =>
        path.Length > folder.Length && path.StartsWith(folder, StringComparison.Ordinal) && (path[folder.Length] is '/' or '\\');

    private static bool? HasAnything(string folder)
    {
        try
        {
            return Directory.Exists(folder) ? Directory.EnumerateFileSystemEntries(folder).Any() : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
