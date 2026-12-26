using System;
using System.IO;
using System.Linq;

namespace Jellyfin.Plugin.Scribe;

/// <summary>
/// The version at work and the one waiting. Jellyfin puts an update in a folder of its own ("Scribe_1.0.28.0") and goes on
/// with the old one until it is restarted: without saying so, hours of work are done again with the version of before.
/// </summary>
public static class Installed
{
    /// <summary>Gets the version at work.</summary>
    public static string Running => Text(typeof(Installed).Assembly.GetName().Version ?? new Version(0, 0, 0));

    /// <summary>Gets the newer version that waits for a restart, if there is one.</summary>
    public static string? Waiting
    {
        get
        {
            var assembly = typeof(Installed).Assembly;
            return Newer(Path.GetDirectoryName(assembly.Location), Path.GetFileName(assembly.Location), assembly.GetName().Version);
        }
    }

    /// <summary>The newest version in the folders beside this one, when it is newer than the one at work.</summary>
    /// <param name="folder">The folder of the version at work.</param>
    /// <param name="file">The plugin's file: a folder without it holds nothing to start.</param>
    /// <param name="running">The version at work.</param>
    /// <returns>The version, or null.</returns>
    public static string? Newer(string? folder, string file, Version? running)
    {
        try
        {
            if (string.IsNullOrEmpty(folder) || file.Length == 0 || running is null || Path.GetDirectoryName(folder) is not { Length: > 0 } plugins)
            {
                return null;
            }

            var name = Path.GetFileName(folder);
            var cut = name.LastIndexOf('_');
            var start = (cut > 0 ? name[..cut] : name) + "_";
            var newest = Directory.EnumerateDirectories(plugins, start + "*")
                .Where(d => File.Exists(Path.Combine(d, file)))
                .Select(d => Version.TryParse(Path.GetFileName(d)[start.Length..], out var v) ? v : null)
                .Where(v => v is not null).Max();
            return newest is not null && Three(newest) > Three(running) ? Text(newest) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static Version Three(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    private static string Text(Version v) => Three(v).ToString(3);
}
