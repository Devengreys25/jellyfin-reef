using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.WhatsNext.Configuration;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WhatsNext.Newsletter;

/// <summary>
/// "Your series": new episodes and coming seasons of the series the user watches, read from the Series Radar plugin
/// when it is installed. The two plugins don't depend on each other: this finds Series Radar's bridge by name.
/// </summary>
public partial class NewsletterService
{
    private sealed class RadarEvent
    {
        public DateTime? Date { get; set; }

        public string SeriesId { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public int Season { get; set; }

        public int Episode { get; set; }

        public string Title { get; set; } = string.Empty;

        public string Kind { get; set; } = string.Empty;

        public string State { get; set; } = string.Empty;

        public string Network { get; set; } = string.Empty;
    }

    private sealed class RadarDigest
    {
        public int Version { get; set; }

        public List<RadarEvent> Events { get; set; } = [];
    }

    /// <summary>Gets a value indicating whether Series Radar is installed and running.</summary>
    internal static bool RadarAvailable => RadarMethod("get_Ready") is { } m && m.Invoke(null, null) is true;

    private static MethodInfo? RadarMethod(string name)
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (!asm.GetName().Name!.StartsWith("Jellyfin.Plugin.SeriesRadar", StringComparison.Ordinal))
            {
                continue;
            }

            var type = asm.GetType("Jellyfin.Plugin.SeriesRadar.SeriesRadarBridge", false);
            if (type?.GetMethod(name, BindingFlags.Public | BindingFlags.Static) is { } m)
            {
                return m;
            }
        }

        return null;
    }

    private void AddRadar(User user, PluginConfiguration cfg, NewsletterContent content, DateTime since)
    {
        var t = content.Texts;
        var now = DateTime.UtcNow;
        RadarDigest? digest;
        try
        {
            var method = RadarMethod("Digest");
            if (method is null)
            {
                return;
            }

            var past = (int)Math.Ceiling(Math.Max(1, (now - since).TotalDays)) + 1;
            var json = method.Invoke(null, [past, Math.Clamp(cfg.RadarDays, 1, 180)]) as string;
            if (string.IsNullOrEmpty(json))
            {
                return;
            }

            digest = JsonSerializer.Deserialize<RadarDigest>(json);
        }
        catch (Exception e) when (e is TargetInvocationException or JsonException or InvalidOperationException or NotSupportedException)
        {
            _logger.LogWarning("What's Next: Series Radar not readable: {Message}", e.Message);
            return;
        }

        if (digest?.Events is not { Count: > 0 } events)
        {
            return;
        }

        var news = new List<(DateTime When, ContinueTitle Row)>();
        var coming = new List<(DateTime When, ContinueTitle Row)>();
        foreach (var group in events.GroupBy(e => e.SeriesId))
        {
            if (!Guid.TryParse(group.Key, out var id) || _library.GetItemById(id) is not Series series || !series.IsVisible(user))
            {
                continue;
            }

            // Only the series this user watches, unless the setting says otherwise
            var played = _library.GetItemList(new InternalItemsQuery(user)
            {
                AncestorIds = [id],
                IncludeItemTypes = [BaseItemKind.Episode],
                Recursive = true,
                IsPlayed = true,
                DtoOptions = new DtoOptions(false),
            }).OfType<Episode>().Select(e => (e.ParentIndexNumber ?? 0, e.IndexNumber ?? 0)).ToHashSet();
            var favourite = _userData.GetUserData(user, series)?.IsFavorite == true;
            if (cfg.RadarOnlyWatched && played.Count == 0 && !favourite)
            {
                continue;
            }

            // Out since the previous email, and not watched yet
            var fresh = group
                .Where(e => e.Kind != "season" && e.Date is { } d && d >= since && d <= now && !played.Contains((e.Season, e.Episode)))
                .OrderBy(e => e.Season).ThenBy(e => e.Episode)
                .ToList();
            if (fresh.Count > 0)
            {
                var first = fresh[0];
                var last = fresh[^1];
                var label = fresh.Count == 1
                    ? Code(first.Season, first.Episode) + (string.IsNullOrWhiteSpace(first.Title) ? string.Empty : " «" + first.Title + "»")
                    : Code(first.Season, first.Episode) + "–" + (first.Season == last.Season ? "E" + last.Episode.ToString("00", CultureInfo.InvariantCulture) : Code(last.Season, last.Episode));
                var missing = fresh.Any(e => e.State != "have");
                var detail = string.Format(
                    CultureInfo.InvariantCulture,
                    fresh.Count == 1 ? t.RadarNewOne : t.RadarNewMany,
                    label,
                    missing ? t.RadarMissing : (fresh.Count == 1 ? t.RadarReadyOne : t.RadarReadyMany));
                news.Add((last.Date!.Value, new ContinueTitle { Item = series, Detail = detail, LastPlayed = last.Date!.Value }));
                continue;
            }

            // Otherwise the next thing coming
            var next = group.Where(e => e.Date is null || e.Date > now).OrderBy(e => e.Date ?? DateTime.MaxValue).FirstOrDefault();
            if (next is null)
            {
                continue;
            }

            string text;
            if (next.Kind == "season" || next.Kind == "premiere")
            {
                text = next.Date is { } d
                    ? string.Format(CultureInfo.InvariantCulture, t.RadarSeason, next.Season, Day(t, d))
                    : string.Format(CultureInfo.InvariantCulture, t.RadarSeasonTba, next.Season);
            }
            else
            {
                text = string.Format(CultureInfo.InvariantCulture, t.RadarEpisode, Code(next.Season, next.Episode), Day(t, next.Date!.Value));
            }

            if (!string.IsNullOrWhiteSpace(next.Network))
            {
                text += " · " + next.Network;
            }

            coming.Add((next.Date ?? DateTime.MaxValue, new ContinueTitle { Item = series, Detail = text, LastPlayed = next.Date ?? now }));
        }

        var count = Math.Clamp(cfg.RadarCount, 1, 20);
        content.Radar = news.OrderByDescending(x => x.When).Select(x => x.Row)
            .Concat(coming.OrderBy(x => x.When).Select(x => x.Row))
            .Take(count)
            .ToList();
    }

    private static string Code(int season, int episode) =>
        "S" + season.ToString("00", CultureInfo.InvariantCulture) + "E" + episode.ToString("00", CultureInfo.InvariantCulture);

    private static string Day(Texts t, DateTime utc)
    {
        var d = utc.ToLocalTime();
        return d.Day.ToString(CultureInfo.InvariantCulture) + " " + t.Months[d.Month - 1];
    }
}
