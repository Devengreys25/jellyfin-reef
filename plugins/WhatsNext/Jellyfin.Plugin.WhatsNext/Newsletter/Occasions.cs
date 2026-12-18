using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.WhatsNext.Configuration;

namespace Jellyfin.Plugin.WhatsNext.Newsletter;

/// <summary>
/// A holiday or a film day that can add a themed section to the email.
/// Titles are found by their TMDB keywords (saved by Jellyfin as tags) or by their TMDB saga/film id,
/// so they are recognised whatever language the library uses.
/// </summary>
public sealed class Occasion
{
    /// <summary>Gets the id, also the key of the texts in <see cref="Texts.Occasions"/>.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the first day (month, day). The window may cross the new year.</summary>
    public required (int Month, int Day) From { get; init; }

    /// <summary>Gets the last day (month, day).</summary>
    public required (int Month, int Day) To { get; init; }

    /// <summary>Gets the TMDB keywords (Jellyfin tags) that mark a title for this occasion.</summary>
    public string[] Tags { get; init; } = [];

    /// <summary>Gets the TMDB collection (saga) ids of this occasion.</summary>
    public string[] TmdbCollections { get; init; } = [];

    /// <summary>Gets the TMDB film ids of this occasion.</summary>
    public string[] TmdbMovies { get; init; } = [];

    /// <summary>Gets the occasion created in the settings this one comes from, or null for a built-in one.</summary>
    public CustomOccasion? Custom { get; init; }

    /// <summary>True if the date falls in this occasion's window.</summary>
    public bool Covers(DateTime date)
    {
        var d = (date.Month * 100) + date.Day;
        var from = (From.Month * 100) + From.Day;
        var to = (To.Month * 100) + To.Day;
        return from <= to ? d >= from && d <= to : d >= from || d <= to;
    }
}

/// <summary>The occasions the plugin knows. Film days come first: they are more specific than holiday windows.</summary>
public static class Occasions
{
    public static readonly IReadOnlyList<Occasion> All =
    [
        // Film days (one day each)
        new() { Id = "groundhog", From = (2, 2), To = (2, 2), TmdbMovies = ["137"] },
        new() { Id = "starwars", From = (5, 4), To = (5, 4), TmdbCollections = ["10"] },
        new() { Id = "ghostbusters", From = (6, 8), To = (6, 8), TmdbCollections = ["2980"] },
        new() { Id = "hogwarts", From = (9, 1), To = (9, 1), TmdbCollections = ["1241"] },
        new() { Id = "hobbit", From = (9, 22), To = (9, 22), TmdbCollections = ["119", "121"] },
        new() { Id = "backtothefuture", From = (10, 21), To = (10, 21), TmdbCollections = ["264"] },

        // Holidays (a few weeks each)
        new()
        {
            Id = "valentine",
            From = (2, 7),
            To = (2, 14),
            Tags = ["valentine's day", "valentine", "romantic comedy"],
        },
        new()
        {
            Id = "halloween",
            From = (10, 15),
            To = (10, 31),
            Tags = ["halloween", "trick or treating", "jack-o'-lantern", "haunted house"],
        },
        new()
        {
            Id = "christmas",
            From = (12, 1),
            To = (1, 6),
            Tags =
            [
                "christmas", "christmas eve", "christmas party", "christmas tree", "christmas present",
                "christmas carol", "christmas spirit", "christmas lights", "christmas movie", "santa claus",
                "xmas", "holiday season", "nativity",
            ],
        },
    ];

    /// <summary>
    /// The occasion falling between today and the day of the next email (excluded), so the email
    /// announces it in time; null when there is none. Occasions created in the settings come first,
    /// then the built-in ones that are not switched off.
    /// </summary>
    public static Occasion? Upcoming(DateTime today, DateTime nextSendDay, PluginConfiguration cfg)
    {
        var custom = (cfg.CustomOccasions ?? [])
            .Where(c => c.Enabled && !string.IsNullOrWhiteSpace(c.Name) && !string.IsNullOrWhiteSpace(c.Value)
                && ValidDay(c.FromMonth, c.FromDay) && ValidDay(c.ToMonth, c.ToDay))
            .Select(c => new Occasion { Id = "custom", From = (c.FromMonth, c.FromDay), To = (c.ToMonth, c.ToDay), Custom = c });
        var disabled = new HashSet<string>(cfg.DisabledOccasions ?? [], StringComparer.OrdinalIgnoreCase);
        var candidates = custom.Concat(All.Where(o => !disabled.Contains(o.Id)));

        var last = nextSendDay.Date > today.Date ? nextSendDay.Date : today.Date.AddDays(1);
        foreach (var occasion in candidates)
        {
            for (var d = today.Date; d < last; d = d.AddDays(1))
            {
                if (occasion.Covers(d))
                {
                    return occasion;
                }
            }
        }

        return null;
    }

    private static bool ValidDay(int month, int day) => month is >= 1 and <= 12 && day is >= 1 and <= 31;
}
