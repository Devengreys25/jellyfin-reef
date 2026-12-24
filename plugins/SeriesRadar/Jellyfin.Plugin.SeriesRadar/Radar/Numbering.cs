using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.SeriesRadar.Radar;

/// <summary>What your episodes are on TVmaze, when the two number them differently.</summary>
/// <param name="Owned">The episodes you have, with TVmaze's numbers.</param>
/// <param name="Straight">Whether some were numbered straight through and were matched by their place in the series.</param>
/// <param name="Odd">Episodes you have that TVmaze doesn't, whatever way they are counted.</param>
/// <param name="Yours">For the episodes matched by their place: TVmaze's numbers and the ones you see in Jellyfin.</param>
public sealed record NumberingResult(HashSet<(int Season, int Episode)> Owned, bool Straight, int Odd, Dictionary<(int Season, int Episode), (int Season, int Episode)> Yours);

/// <summary>
/// Some series, anime above all, number their episodes straight through: one long season, or a second season starting at
/// 25. TVmaze starts again from 1 in every season, so everything past the first one would look missing. Episodes
/// numbered that way are matched by their place in the series; when even that doesn't fit, it is said.
/// </summary>
public static class Numbering
{
    /// <summary>Matches your episodes with TVmaze's.</summary>
    /// <param name="owned">What you have, as Jellyfin numbers it.</param>
    /// <param name="known">TVmaze's regular episodes.</param>
    /// <returns>The match.</returns>
    public static NumberingResult Match(IReadOnlyCollection<(int Season, int Episode)> owned, IEnumerable<(int Season, int Episode)> known)
    {
        var all = known.Where(k => k.Season > 0).Distinct().OrderBy(k => k.Season).ThenBy(k => k.Episode).ToList();
        var there = all.ToHashSet();
        var result = owned.Where(o => o.Season <= 0).ToHashSet();
        var yours = new Dictionary<(int Season, int Episode), (int Season, int Episode)>();
        var straight = false;
        var odd = 0;
        var onlyOne = owned.Where(o => o.Season > 0).Select(o => o.Season).Distinct().Count() == 1;
        foreach (var season in owned.Where(o => o.Season > 0).GroupBy(o => o.Season))
        {
            var numbers = season.Select(o => o.Episode).ToList();
            var strange = numbers.Count(n => !there.Contains((season.Key, n)));
            var before = all.Count(k => k.Season < season.Key);

            // Counted from the start of the series: the only season goes on past its end (one or two episodes more are
            // extras, not a way of counting), or a later one starts where the one before ended.
            var goesOn = season.Key == 1 && onlyOne && numbers.Max() > all.Count(k => k.Season == 1) + 2;
            var startsLate = before > 0 && numbers.Min() > before;
            if (strange > 0 && (goesOn || startsLate) && numbers.All(n => n >= 1 && n <= all.Count))
            {
                straight = true;
                foreach (var n in numbers)
                {
                    result.Add(all[n - 1]);
                    yours[all[n - 1]] = (season.Key, n);
                }

                continue;
            }

            odd += strange;
            result.UnionWith(season);
        }

        return new NumberingResult(result, straight, odd, yours);
    }

    /// <summary>Whether so many episodes don't fit that the missing ones can't be trusted.</summary>
    /// <param name="match">The match.</param>
    /// <returns>True when the two number the series differently.</returns>
    public static bool Differs(NumberingResult match) => match.Odd >= 3 && match.Odd * 5 >= match.Owned.Count(o => o.Season > 0);
}
