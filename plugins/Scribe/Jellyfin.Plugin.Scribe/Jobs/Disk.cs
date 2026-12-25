using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace Jellyfin.Plugin.Scribe.Jobs;

/// <summary>Writing without losing anything, and knowing beforehand whether there is room.</summary>
public static class Disk
{
    // Always left free: a full disk hurts Jellyfin too.
    private const long Spare = 200L * 1024 * 1024;

    /// <summary>
    /// Writes a text file all at once: whole under another name first, then in its place. If anything goes wrong (a full
    /// disk, no permission) the file that was there stays as it was.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="text">Its text, saved as UTF-8.</param>
    public static void Save(string path, string text)
    {
        var part = path + ".part";
        try
        {
            File.WriteAllText(part, text, new UTF8Encoding(false));
            File.Move(part, path, true);
        }
        catch (Exception)
        {
            try
            {
                File.Delete(part);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The first error is the one to tell.
            }

            throw;
        }
    }

    /// <summary>Whether a folder has room for something, with a little left over.</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="bytes">How much it takes.</param>
    /// <param name="free">How much is free; null when the system doesn't say (then there is room).</param>
    /// <returns>True when it fits.</returns>
    public static bool HasRoom(string folder, long bytes, out long? free)
    {
        try
        {
            free = new DriveInfo(Path.GetFullPath(folder)).AvailableFreeSpace;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            free = null;
        }

        return free is null || free >= bytes + Spare;
    }

    /// <summary>The error when there is no room, for the pages to tell in their language: what it takes and what is free, in MB.</summary>
    /// <param name="bytes">What it takes.</param>
    /// <param name="free">What is free.</param>
    /// <returns>"no_space:640:120".</returns>
    public static string NoRoom(long bytes, long? free) => string.Create(CultureInfo.InvariantCulture, $"no_space:{Math.Ceiling((bytes + Spare) / 1048576.0):0}:{Math.Floor((free ?? 0) / 1048576.0):0}");
}
