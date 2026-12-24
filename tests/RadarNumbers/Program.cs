// Series whose files are numbered in another way than TVmaze: which episodes are missing, and when it can't be told.
using Jellyfin.Plugin.SeriesRadar.Radar;

var failed = 0;
IEnumerable<(int, int)> Season(int season, int from, int to) => Enumerable.Range(from, to - from + 1).Select(n => (season, n));

void Check(string name, IEnumerable<(int, int)> yours, IEnumerable<(int, int)> tvmaze, int missing, bool straight, bool differs)
{
    var known = tvmaze.ToList();
    var match = Numbering.Match(yours.ToList(), known);
    var lacking = known.Count(k => !match.Owned.Contains(k));
    var ok = lacking == missing && match.Straight == straight && Numbering.Differs(match) == differs;
    failed += ok ? 0 : 1;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}: {lacking} missing, straight {match.Straight}, differs {Numbering.Differs(match)}");
}

var two = Season(1, 1, 12).Concat(Season(2, 1, 12)).ToList();
Check("numbered the same way", Season(1, 1, 12).Concat(Season(2, 1, 11)), two, 1, false, false);
Check("a single long season", Season(1, 1, 20), two, 4, true, false);
Check("the second season starts at 13", Season(1, 1, 12).Concat(Season(2, 13, 20)), two, 4, true, false);
Check("a second season longer than the first, starting at 13", Season(1, 1, 12).Concat(Season(2, 13, 36)), Season(1, 1, 12).Concat(Season(2, 1, 24)), 0, true, false);
Check("one extra episode is not another way of counting", Season(1, 1, 13), two, 12, false, false);
Check("nor is one in a series with every season", Season(1, 1, 13).Concat(Season(2, 1, 12)), two, 0, false, false);
Check("specials don't count", Season(0, 1, 3).Concat(Season(1, 1, 12)), two, 12, false, false);
Check("nothing yet", [], two, 24, false, false);
Check("far more episodes than TVmaze has", Season(1, 1, 40), two, 12, false, true);
Check("seasons split in another way", Season(1, 1, 30).Concat(Season(2, 1, 30)), Season(1, 1, 26).Concat(Season(2, 1, 20)).Concat(Season(3, 1, 20)), 20, false, true);

// The number an episode has in Jellyfin, for who has to look it up there.
var place = Numbering.Match(Season(1, 1, 12).Concat(Season(2, 13, 20)).ToList(), two).Yours;
var right = place.Count == 8 && place[(2, 1)] == (2, 13) && place[(2, 8)] == (2, 20);
Console.WriteLine((right ? "PASS" : "FAIL") + " each episode knows its number in Jellyfin");
return right ? failed : failed + 1;
