using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MediaBrowser.Controller.Entities;

namespace Jellyfin.Plugin.Scribe.Jobs;

/// <summary>A subtitle file Scribe made for a title.</summary>
/// <param name="Name">The file name.</param>
/// <param name="Where">"media" (next to the video) or "metadata" (Jellyfin's folder for the title).</param>
/// <param name="Language">Two-letter language code, or the tag as written when unknown.</param>
/// <param name="Format">"srt" or "ass".</param>
/// <param name="Modified">When it was written (UTC).</param>
/// <param name="FullPath">Where it is.</param>
/// <param name="Kind">"made" (made by Scribe), "draft" (to watch with while the rest is done) or "styled" (a copy of others' subtitles in Scribe's look).</param>
public sealed record ScribeFile(string Name, string Where, string Language, string Format, DateTime Modified, string FullPath, string Kind);

/// <summary>Finds the subtitle files Scribe (or Echo, its old name) made for a title, in both folders it may use.</summary>
public static class ScribeFiles
{
    /// <summary>Whether a subtitle file is one of Scribe's: made, draft or copy in its look.</summary>
    /// <param name="path">The file.</param>
    /// <returns>True for Scribe's.</returns>
    public static bool IsOurs(string? path) => !string.IsNullOrEmpty(path)
        && (path.Contains(".scribe.", StringComparison.OrdinalIgnoreCase) || path.Contains(".echo.", StringComparison.OrdinalIgnoreCase) || path.Contains(".styled.", StringComparison.OrdinalIgnoreCase) || IsDraft(path));

    /// <summary>Whether a subtitle file is a draft: it doesn't count as the subtitles of a title.</summary>
    /// <param name="path">The file.</param>
    /// <returns>True for a draft.</returns>
    public static bool IsDraft(string? path) => !string.IsNullOrEmpty(path)
        && (path.EndsWith(".scribe-bozza.srt", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".scribe-draft.srt", StringComparison.OrdinalIgnoreCase));

    /// <summary>Scribe's files for a film or episode.</summary>
    /// <param name="item">The film or episode.</param>
    /// <returns>The files, newest first.</returns>
    public static List<ScribeFile> Find(BaseItem item)
    {
        var result = new List<ScribeFile>();
        if (string.IsNullOrEmpty(item.Path))
        {
            return result;
        }

        var name = Path.GetFileNameWithoutExtension(item.Path);
        var pattern = new Regex("^" + Regex.Escape(name) + @"\.(?<lang>[^.]+)\.(?<kind>scribe|echo|styled|scribe-bozza|scribe-draft)\.(?<ext>srt|ass)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        foreach (var (folder, where) in new[] { (Path.GetDirectoryName(item.Path), "media"), (item.GetInternalMetadataPath(), "metadata") })
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                continue;
            }

            try
            {
                foreach (var path in Directory.EnumerateFiles(folder))
                {
                    var m = pattern.Match(Path.GetFileName(path));
                    if (!m.Success)
                    {
                        continue;
                    }

                    var tag = m.Groups["lang"].Value;
                    result.Add(new ScribeFile(Path.GetFileName(path), where, Text.Languages.Find(tag)?.Code ?? tag.ToLowerInvariant(), m.Groups["ext"].Value.ToLowerInvariant(), File.GetLastWriteTimeUtc(path), path, IsDraft(path) ? "draft" : m.Groups["kind"].Value.Equals("styled", StringComparison.OrdinalIgnoreCase) ? "styled" : "made"));
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }

        return result.OrderByDescending(f => f.Modified).ToList();
    }
}
