using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Jellyfin.Plugin.SeriesRadar.Data;

namespace Jellyfin.Plugin.SeriesRadar.Radar;

/// <summary>One date on the calendar: an episode, a season premiere, or a new season announced.</summary>
/// <param name="Date">When it airs (null: date to be announced).</param>
/// <param name="SeriesId">Jellyfin series id.</param>
/// <param name="Name">Series name.</param>
/// <param name="Season">Season number.</param>
/// <param name="Episode">Episode number (0 for a season announced).</param>
/// <param name="Title">Episode title.</param>
/// <param name="Kind">episode, premiere or season.</param>
/// <param name="State">have, missing, new or future.</param>
/// <param name="Network">Channel or streaming service.</param>
/// <param name="NetworkKind">tv or web.</param>
/// <param name="YourSeason">The season it is in for Jellyfin, when that is another one.</param>
/// <param name="YourEpisode">The number it has in Jellyfin, when that is another one.</param>
/// <param name="Unsure">Whether the series is numbered so differently that what you have can't be told.</param>
public sealed record CalEvent(DateTime? Date, string SeriesId, string Name, int Season, int Episode, string Title, string Kind, string State, string Network, string NetworkKind, int? YourSeason = null, int? YourEpisode = null, bool Unsure = false);

/// <summary>Builds the calendar of the followed series.</summary>
public static class RadarEvents
{
    /// <summary>The dates of the followed series in a window around today.</summary>
    /// <param name="store">The store.</param>
    /// <param name="days">Days ahead (0: the setting).</param>
    /// <param name="past">Days back.</param>
    /// <returns>The events, by date (undated last).</returns>
    public static List<CalEvent> Build(RadarStore store, int days, int past)
    {
        var config = Plugin.Instance?.Configuration ?? new Configuration.PluginConfiguration();
        var now = DateTime.UtcNow;
        var until = now.AddDays(days > 0 ? Math.Min(days, 730) : Math.Max(7, config.CalendarDays));
        var from = now.AddDays(-Math.Clamp(past, 0, 400));
        var events = new List<CalEvent>();
        foreach (var s in store.All().Where(x => x.Follow != 0 && RadarService.Followed(x) && !string.IsNullOrEmpty(x.Analysis)))
        {
            Analysis? a;
            try
            {
                a = JsonSerializer.Deserialize<Analysis>(s.Analysis);
            }
            catch (JsonException)
            {
                continue;
            }

            if (a is null)
            {
                continue;
            }

            var kindNet = a.Show?.NetworkKind ?? string.Empty;
            foreach (var season in a.Grid)
            {
                foreach (var e in season.Eps.Where(e => e.D is not null && e.D <= until && e.D >= from && (!s.SeasonsOnly || e.E == 1)))
                {
                    if (e.D > now && e.S != "future" && e.S != "have")
                    {
                        continue;
                    }

                    events.Add(new CalEvent(e.D, s.SeriesId, s.Name, season.N, e.E, e.T, e.E == 1 ? "premiere" : "episode", e.S, s.Network, kindNet, e.YS, e.YE, a.OddNumbers > 0));
                }
            }

            // A new season announced but further away (or without a date yet).
            if (a.UpcomingSeason is int n && (a.UpcomingPremiere is null || a.UpcomingPremiere > until))
            {
                events.Add(new CalEvent(a.UpcomingPremiere, s.SeriesId, s.Name, n, 0, string.Empty, "season", "future", s.Network, kindNet));
            }
        }

        return events.OrderBy(e => e.Date ?? DateTime.MaxValue).ToList();
    }
}
