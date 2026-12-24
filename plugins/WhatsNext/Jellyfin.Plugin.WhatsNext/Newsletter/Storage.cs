using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Jellyfin.Plugin.WhatsNext.Newsletter;

/// <summary>
/// The plugin's data folder (history of recommended titles), next to the settings in
/// plugins/configurations/WhatsNext, so it stays the same across versions.
/// </summary>
internal static class Storage
{
    private static readonly object MigrateLock = new();
    private static bool _migrated;

    /// <summary>The folder itself.</summary>
    public static string Folder => Dir();

    public static string File(string name)
    {
        var dir = Dir();
        MigrateOnce(dir);
        return Path.Combine(dir, name);
    }

    /// <summary>
    /// Writes a file in one go: to the side first, then in place of the old one. If the power goes in the middle, the
    /// old one is still there, whole.
    /// </summary>
    public static void Write(string name, string text)
    {
        var path = File(name);
        var side = path + ".tmp";
        using (var stream = new FileStream(side, FileMode.Create, FileAccess.Write))
        {
            stream.Write(System.Text.Encoding.UTF8.GetBytes(text));
            stream.Flush(flushToDisk: true);
        }

        System.IO.File.Move(side, path, overwrite: true);
    }

    /// <summary>Takes out of a list kept by user what isn't of these users.</summary>
    /// <returns>True if something went.</returns>
    public static bool DropOthers<T>(Dictionary<string, T> byUser, IReadOnlySet<Guid> users)
    {
        var gone = byUser.Keys.Where(k => !(Guid.TryParse(k, out var id) && users.Contains(id))).ToList();
        gone.ForEach(k => byUser.Remove(k));
        return gone.Count > 0;
    }

    private static string BaseDir()
    {
        var cfgFile = Plugin.Instance?.ConfigurationFilePath;
        return cfgFile is null ? Path.GetTempPath() : Path.GetDirectoryName(cfgFile) ?? Path.GetTempPath();
    }

    private static string Dir()
    {
        var dir = Path.Combine(BaseDir(), "WhatsNext");
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>
    /// Earlier versions (named "Newsletter settimanale") kept the history in
    /// plugins/configurations/WatchNewsletter or plugins/Jellyfin.Plugin.WatchNewsletter_&lt;version&gt;: copy it from there.
    /// </summary>
    private static void MigrateOnce(string dir)
    {
        lock (MigrateLock)
        {
            if (_migrated)
            {
                return;
            }

            _migrated = true;
            try
            {
                var target = Path.Combine(dir, "history.json");
                if (System.IO.File.Exists(target))
                {
                    return;
                }

                var candidates = new[] { Path.Combine(BaseDir(), "WatchNewsletter", "history.json") }.AsEnumerable();
                var pluginsDir = Path.GetDirectoryName(Plugin.Instance?.DataFolderPath ?? string.Empty);
                if (!string.IsNullOrEmpty(pluginsDir) && Directory.Exists(pluginsDir))
                {
                    candidates = candidates.Concat(
                        Directory.GetDirectories(pluginsDir, "Jellyfin.Plugin.WatchNewsletter*").Select(d => Path.Combine(d, "history.json")));
                }

                var old = candidates
                    .Select(p => new FileInfo(p))
                    .Where(f => f.Exists)
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .FirstOrDefault();
                old?.CopyTo(target);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The history only avoids repeating titles: if it can't be recovered, start afresh.
            }
        }
    }
}
