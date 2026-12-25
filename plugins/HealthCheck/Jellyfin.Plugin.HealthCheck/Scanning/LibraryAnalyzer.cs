using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.HealthCheck.Configuration;
using Jellyfin.Plugin.HealthCheck.Models;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using Reef.Shared;

namespace Jellyfin.Plugin.HealthCheck.Scanning;

/// <summary>
/// Checks that look at the library as a whole rather than one file: duplicates, missing episodes and
/// missing metadata. Its problems are stored with mode "library".
/// </summary>
public class LibraryAnalyzer
{
    /// <summary>The mode these problems are stored with.</summary>
    public const string Mode = "library";

    /// <summary>The kinds this analysis owns.</summary>
    public static readonly HashSet<string> Kinds = new(StringComparer.Ordinal) { IssueKind.Duplicate, IssueKind.MissingEpisodes, IssueKind.MetadataMissing };

    private readonly ILibraryManager _library;
    private readonly LibraryWalker _walker;
    private readonly OtherPlugins _others;

    /// <summary>Initializes a new instance of the <see cref="LibraryAnalyzer"/> class.</summary>
    /// <param name="library">Library manager.</param>
    /// <param name="walker">Library walker.</param>
    /// <param name="others">Series Radar, when it is installed.</param>
    public LibraryAnalyzer(ILibraryManager library, LibraryWalker walker, OtherPlugins others)
    {
        _others = others;
        _library = library;
        _walker = walker;
    }

    /// <summary>What's missing in a film's or series' metadata, as a list of codes (poster, overview, year, ids), or null.</summary>
    /// <param name="item">The film or series.</param>
    /// <returns>The codes joined by commas, or null when complete.</returns>
    public static string? MetadataProblems(BaseItem item)
    {
        if (item is not Movie && item is not Series)
        {
            return null;
        }

        var missing = new List<string>();
        if (!item.HasImage(ImageType.Primary))
        {
            missing.Add("poster");
        }

        if (string.IsNullOrWhiteSpace(item.Overview))
        {
            missing.Add("overview");
        }

        if (item is Movie && item.ProductionYear is null)
        {
            missing.Add("year");
        }

        var ids = item.ProviderIds ?? new Dictionary<string, string>();
        if (!ids.Any(p => !string.IsNullOrWhiteSpace(p.Value) && (p.Key.Equals("Tmdb", StringComparison.OrdinalIgnoreCase) || p.Key.Equals("Imdb", StringComparison.OrdinalIgnoreCase) || p.Key.Equals("Tvdb", StringComparison.OrdinalIgnoreCase))))
        {
            missing.Add("ids");
        }

        return missing.Count == 0 ? null : string.Join(",", missing);
    }

    /// <summary>Builds the metadata problem of one film or series, if any.</summary>
    /// <param name="item">The film or series.</param>
    /// <returns>The problem, or null.</returns>
    public Issue? MetadataIssue(BaseItem item)
    {
        var what = MetadataProblems(item);
        var file = what is null ? null : _walker.ForItem(item);
        return file is null ? null : Make(file, IssueKind.MetadataMissing, Severity.Info, what!);
    }

    /// <summary>Runs the whole-library checks.</summary>
    /// <param name="files">The files of the libraries being checked.</param>
    /// <param name="config">Settings.</param>
    /// <returns>Path to its problems.</returns>
    public Dictionary<string, List<Issue>> Analyze(IReadOnlyList<MediaFile> files, PluginConfiguration config)
    {
        files = files.Where(f => !LibraryWalker.OfAnother(f.Item)).ToList();
        var result = new Dictionary<string, List<Issue>>(StringComparer.Ordinal);
        void Add(Issue i)
        {
            if (!result.TryGetValue(i.Path, out var list))
            {
                result[i.Path] = list = new List<Issue>();
            }

            list.Add(i);
        }

        var episodes = files.Where(f => f.Item is Episode).ToList();
        var series = new Dictionary<Guid, Series>();
        foreach (var e in episodes)
        {
            var sid = ((Episode)e.Item).SeriesId;
            if (sid != Guid.Empty && !series.ContainsKey(sid) && _library.GetItemById(sid) is Series s && !string.IsNullOrEmpty(s.Path))
            {
                series[sid] = s;
            }
        }

        if (config.CheckDuplicates)
        {
            foreach (var i in Duplicates(files, series))
            {
                Add(i);
            }
        }

        if (config.CheckMissingEpisodes)
        {
            foreach (var i in MissingEpisodes(episodes, series))
            {
                Add(i);
            }
        }

        if (config.CheckMetadata)
        {
            foreach (var f in files.Where(f => f.Item is Movie))
            {
                var what = MetadataProblems(f.Item);
                if (what is not null)
                {
                    Add(Make(f, IssueKind.MetadataMissing, Severity.Info, what));
                }
            }

            foreach (var s in series.Values)
            {
                var issue = MetadataIssue(s);
                if (issue is not null)
                {
                    Add(issue);
                }
            }
        }

        return result;
    }

    private static Issue Make(MediaFile file, string kind, string severity, string detail) => new()
    {
        Path = file.Path,
        ItemId = file.Item.Id,
        Name = file.Item is Series ? file.Item.Name ?? string.Empty : QuickChecker.Title(file.Item),
        Library = file.Library,
        LibraryId = file.LibraryId,
        Kind = kind,
        Severity = severity,
        Detail = detail,
        Mode = Mode
    };

    private static string Quality(MediaFile f)
    {
        var streams = f.Item.GetMediaStreams() ?? new List<MediaStream>();
        var parts = new List<string>();
        var v = streams.FirstOrDefault(s => s.Type == MediaStreamType.Video);
        if (v is not null)
        {
            var h = v.Height ?? 0;
            var w = v.Width ?? 0;
            var res = h >= 2000 || w >= 3800 ? "2160p" : h >= 1000 || w >= 1900 ? "1080p" : h >= 700 || w >= 1260 ? "720p" : h > 0 ? h.ToString(CultureInfo.InvariantCulture) + "p" : "?";
            parts.Add(res + " " + (v.Codec ?? string.Empty).ToUpperInvariant());
        }

        var a = streams.Where(s => s.Type == MediaStreamType.Audio).OrderByDescending(s => s.Channels ?? 0).FirstOrDefault();
        if (a is not null)
        {
            parts.Add((a.Codec ?? string.Empty).ToUpperInvariant() + (a.Channels is int c && c > 0 ? " " + (c == 6 ? "5.1" : c == 8 ? "7.1" : c.ToString(CultureInfo.InvariantCulture) + ".0") : string.Empty));
        }

        try
        {
            var size = new FileInfo(f.Path).Length;
            parts.Add((size / 1073741824.0).ToString("0.0", CultureInfo.InvariantCulture) + " GB");
        }
        catch (IOException)
        {
        }

        return string.Join(" \u00b7 ", parts);
    }

    private static long Score(MediaFile f)
    {
        var streams = f.Item.GetMediaStreams() ?? new List<MediaStream>();
        var v = streams.FirstOrDefault(s => s.Type == MediaStreamType.Video);
        long pixels = (long)(v?.Width ?? 0) * (v?.Height ?? 0);
        var channels = streams.Where(s => s.Type == MediaStreamType.Audio).Select(s => s.Channels ?? 0).DefaultIfEmpty(0).Max();
        long size = 0;
        try
        {
            size = new FileInfo(f.Path).Length;
        }
        catch (IOException)
        {
        }

        // Resolution first, then audio channels, then size (a proxy for bit rate).
        return (pixels / 1000 * 100_000_000L) + (channels * 1_000_000L) + (size / 1_000_000L);
    }

    private static string Normalize(string? name)
    {
        var s = (name ?? string.Empty).ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in s)
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(ch);
            }
        }

        return sb.ToString();
    }

    private static string? MovieKey(Movie m)
    {
        var ids = m.ProviderIds ?? new Dictionary<string, string>();
        if (ids.TryGetValue("Tmdb", out var tmdb) && !string.IsNullOrWhiteSpace(tmdb))
        {
            return "tmdb:" + tmdb;
        }

        if (ids.TryGetValue("Imdb", out var imdb) && !string.IsNullOrWhiteSpace(imdb))
        {
            return "imdb:" + imdb;
        }

        var n = Normalize(m.Name);
        return n.Length == 0 ? null : "name:" + n + ":" + (m.ProductionYear?.ToString(CultureInfo.InvariantCulture) ?? "?");
    }

    private static IEnumerable<Issue> Duplicates(IReadOnlyList<MediaFile> files, Dictionary<Guid, Series> series)
    {
        var groups = new Dictionary<string, List<MediaFile>>(StringComparer.Ordinal);
        foreach (var f in files)
        {
            string? key = f.Item switch
            {
                Movie m => MovieKey(m),
                Episode e when e.SeriesId != Guid.Empty && e.IndexNumber is int n => "ep:" + (series.TryGetValue(e.SeriesId, out var s) ? WholeSeries.Key(s) : e.SeriesId.ToString("N")) + ":" + (e.ParentIndexNumber ?? 1).ToString(CultureInfo.InvariantCulture) + ":" + n.ToString(CultureInfo.InvariantCulture),
                _ => null
            };
            if (key is null)
            {
                continue;
            }

            if (!groups.TryGetValue(key, out var list))
            {
                groups[key] = list = new List<MediaFile>();
            }

            list.Add(f);
        }

        foreach (var g in groups.Values.Where(g => g.Select(f => f.Path).Distinct(StringComparer.Ordinal).Count() > 1))
        {
            var best = g.OrderByDescending(Score).First();
            foreach (var f in g)
            {
                var others = g.Where(o => !ReferenceEquals(o, f)).Select(o => o.Path + " (" + Quality(o) + ")" + (ReferenceEquals(o, best) ? " \u2605" : string.Empty));
                var detail = Quality(f) + (ReferenceEquals(f, best) ? " \u2605" : string.Empty) + "  \u21c4  " + string.Join("  \u00b7  ", others);
                yield return Make(f, IssueKind.Duplicate, Severity.Info, detail);
            }
        }
    }

    /// <summary>
    /// An episode's numbers. Jellyfin doesn't give any to the episodes added to a series whose metadata is locked: they are
    /// read from the file name then, the way Jellyfin itself does, without changing its data.
    /// </summary>
    /// <param name="e">The episode.</param>
    /// <returns>The same episode, or a stand-in with the numbers.</returns>
    private Episode Numbered(Episode e)
    {
        if (e.IndexNumber is not null || e.IsVirtualItem || string.IsNullOrEmpty(e.Path))
        {
            return e;
        }

        var twin = new Episode { Id = e.Id, Path = e.Path, ParentId = e.ParentId, SeriesId = e.SeriesId, SeasonId = e.SeasonId, VideoType = e.VideoType, ParentIndexNumber = e.ParentIndexNumber };
        try
        {
            _library.FillMissingEpisodeNumbersFromPath(twin, false);
        }
        catch (Exception ex) when (ex is NullReferenceException or ArgumentException or InvalidOperationException)
        {
            return e;
        }

        return twin;
    }

    private IEnumerable<Issue> MissingEpisodes(List<MediaFile> episodes, Dictionary<Guid, Series> series)
    {
        if (series.Count == 0)
        {
            yield break;
        }

        // Episodes Jellyfin knows about but has no file for (shown when "display missing episodes" is on), already aired.
        var known = new Dictionary<Guid, List<(int Season, int Episode)>>();
        var now = DateTime.UtcNow;
        foreach (var item in _library.GetItemList(new InternalItemsQuery { IncludeItemTypes = new[] { BaseItemKind.Episode }, IsVirtualItem = true, Recursive = true }))
        {
            if (item is Episode ve && series.ContainsKey(ve.SeriesId) && ve.IndexNumber is int n && (ve.ParentIndexNumber ?? 1) > 0
                && ve.PremiereDate is DateTime aired && aired < now.AddDays(-1))
            {
                if (!known.TryGetValue(ve.SeriesId, out var l))
                {
                    known[ve.SeriesId] = l = new List<(int, int)>();
                }

                l.Add((ve.ParentIndexNumber ?? 1, n));
            }
        }

        // Series Radar knows what has aired from TVmaze: one list for both plugins, and what is ignored there is ignored
        // here. The gaps in the numbers only for the series it doesn't have.
        var radar = _others.Radar();
        // A series can have its seasons in several folders (two disks): it is looked at as a whole.
        foreach (var whole in series.GroupBy(x => WholeSeries.Key(x.Value)))
        {
            var ids = whole.Select(x => x.Key).ToHashSet();
            var s = WholeSeries.First(whole.Select(x => x.Value));
            if (ids.Select(id => radar.GetValueOrDefault(id)).FirstOrDefault(r => r is not null) is { } aired && (aired.Ignored || aired.Known))
            {
                if (!aired.Ignored && aired.Missing.Length > 0 && _walker.ForItem(s) is { } there)
                {
                    yield return Make(there, IssueKind.MissingEpisodes, Severity.Warning, aired.Missing);
                }

                continue;
            }

            var present = new HashSet<(int, int)>();
            foreach (var e in episodes.Select(f => (Episode)f.Item).Where(e => ids.Contains(e.SeriesId)).Select(Numbered).Where(e => e.IndexNumber is not null))
            {
                var season = e.ParentIndexNumber ?? 1;
                for (var n = e.IndexNumber!.Value; n <= (e.IndexNumberEnd ?? e.IndexNumber.Value) && n < e.IndexNumber.Value + 50; n++)
                {
                    present.Add((season, n));
                }
            }

            var missing = new SortedSet<(int Season, int Episode)>();

            // Gaps inside each season (specials left out).
            foreach (var season in present.Select(p => p.Item1).Where(x => x > 0).Distinct())
            {
                var numbers = present.Where(p => p.Item1 == season).Select(p => p.Item2).ToList();
                var max = numbers.Max();
                for (var n = FirstOf(season, numbers.Min(), present); n < max; n++)
                {
                    if (!present.Contains((season, n)))
                    {
                        missing.Add((season, n));
                    }
                }
            }

            missing.UnionWith(ids.SelectMany(id => known.GetValueOrDefault(id) ?? []).Where(k => !present.Contains(k)));

            if (missing.Count == 0)
            {
                continue;
            }

            var file = _walker.ForItem(s);
            if (file is null)
            {
                continue;
            }

            yield return Make(file, IssueKind.MissingEpisodes, Severity.Warning, Describe(missing));
        }
    }

    // Where a season starts. Usually at 1; but some series number their episodes straight through (season 2 starting at
    // 25, season 10 at 326), and there everything before the first one would be reported missing for nothing.
    private static int FirstOf(int season, int first, HashSet<(int Season, int Episode)> present)
    {
        if (first <= 1)
        {
            return first;
        }

        var before = present.Where(p => p.Season == season - 1).Select(p => p.Episode).DefaultIfEmpty(0).Max();
        return first > 40 || (before > 0 && first == before + 1) ? first : 1;
    }

    // "S02: E06–E07, E10 · S04: E01–E10"
    private static string Describe(SortedSet<(int Season, int Episode)> missing)
    {
        var parts = new List<string>();
        foreach (var season in missing.GroupBy(m => m.Season))
        {
            var nums = season.Select(m => m.Episode).OrderBy(n => n).ToList();
            var ranges = new List<string>();
            var start = nums[0];
            var prev = nums[0];
            foreach (var n in nums.Skip(1).Append(int.MaxValue))
            {
                if (n == prev + 1)
                {
                    prev = n;
                    continue;
                }

                ranges.Add(start == prev ? "E" + start.ToString("00", CultureInfo.InvariantCulture) : "E" + start.ToString("00", CultureInfo.InvariantCulture) + "\u2013E" + prev.ToString("00", CultureInfo.InvariantCulture));
                start = prev = n;
            }

            parts.Add("S" + season.Key.ToString("00", CultureInfo.InvariantCulture) + ": " + string.Join(", ", ranges));
        }

        return string.Join(" \u00b7 ", parts);
    }
}
