using Jellyfin.Plugin.Scribe.Jobs;

// A job as Scribe does it, second by second: how far the time shown is from the real one, and whether it goes up.
var ok = true;
void Expect(string what, bool holds, string detail)
{
    Console.WriteLine((holds ? "PASS " : "FAIL ") + what + "  (" + detail + ")");
    ok &= holds;
}

// The second listens cost little or as much as the first (as measured on a hard film:
// 640 s of listening, 432 s for the silences, 473 s for the doubtful lines); someone watches meanwhile.
var usual = new Film("a film, first job ever", 7200, 200, 18, Gaps: 40, Checks: 40);
Run(usual, null, 0.12, 0.05);
var pace = Run(usual with { Name = "the same server, second job" }, null, 0.12, 0.05)!;
Run(new Film("another film, with what the first one taught", 9900, 290, 19, Gaps: 55, Checks: 60), pace, 0.12, 0.05);
Run(new Film("a hard film, first job ever", 9900, 300, 20, Gaps: 60, Checks: 100), null, 0.12, 0.05);
Run(new Film("a hard film, after an easy one", 9900, 300, 20, Gaps: 60, Checks: 100), pace, 0.12, 0.05);
Run(new Film("an easy film, after a hard one", 5400, 150, 18, Gaps: 5, Checks: 3), new Pace { Window = 18, Again = 1.3, Extra = 0.72, Read = 0.02 }, 0.25, 0.05);
Run(new Film("someone starts watching halfway", 7200, 200, 18, Gaps: 40, Checks: 40, SlowFrom: 100), pace, 0.3, 0.2);
Run(new Film("on a graphics card", 7200, 200, 1.2, Gaps: 60, Checks: 60), null, 0.2, 0.05);
Run(new Film("stopped and asked again", 7200, 200, 18, Gaps: 40, Checks: 40, Resumed: 140), pace, 0.12, 0.05);
Run(new Film("the silences heard at the sides too", 9900, 300, 20, Gaps: 60, Checks: 100, Sides: 12), pace, 0.12, 0.05);
Run(new Film("made again: everything heard before, most clips too", 9900, 300, 20, Gaps: 60, Checks: 100, Resumed: 300, Known: 0.9), pace, 0.2, 0.05);
Run(new Film("made again: everything heard before, no clip", 9900, 300, 20, Gaps: 60, Checks: 100, Resumed: 300), pace, 0.12, 0.05);
Translations();
Console.WriteLine(ok ? "CLOCK OK" : "CLOCK FAILED");
return ok ? 0 : 1;

// Only translations, with a translator ten times slower than usual: said as soon as it shows its speed.
void Translations()
{
    var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    var clock = new JobClock(() => now);
    clock.Translation("translate it", 6000);
    clock.Translation("translate fr", 6000);
    clock.At("translate it", 0);
    var quiet = clock.Now().Left is null;
    double worst = 0;
    foreach (var name in new[] { "translate it", "translate fr" })
    {
        clock.At(name, 0);
        for (var i = 1; i <= 20; i++)
        {
            now = now.AddSeconds(60);
            clock.At(name, i / 20.0);
            var real = 2400 - ((i + (name == "translate fr" ? 20 : 0)) * 60);
            if (i > 8 && clock.Now().Left is { } left)
            {
                worst = Math.Max(worst, Math.Abs(left - real) / 2400);
            }
        }
    }

    var learned = clock.LearnedTranslator()?.Translate ?? 0;
    Expect("two translations", quiet && worst < 0.1 && Math.Abs(learned - 0.2) < 0.01, $"wrong by at most {worst:0%}, learned {learned:0.000} s for a second of film");

    // The spoken language wasn't the one expected: what comes after is planned again.
    clock = new JobClock(() => now);
    clock.Listen(string.Empty, 6000, false, true, true);
    clock.Other("write", 2);
    clock.Translation("translate en", 6000);
    clock.After("write");
    clock.Translation("translate it", 6000);
    clock.At("translate en", 0);
    var ignored = clock.Now().Fraction < 0.5;
    clock.At("translate it", 0);
    Expect("another language than expected", ignored && clock.Now().Fraction > 0.5, "the step taken out no longer counts");
}

Pace? Run(Film f, Pace? before, double farthest, double climb)
{
    var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    var start = now;
    var clock = new JobClock(() => now);
    clock.Remember(before);
    clock.Listen(string.Empty, f.Seconds, true, true, true);
    var seen = new List<(double At, double Fraction, double? Left, double Old)>();
    var old = 0.04;
    void Pass(double seconds)
    {
        // The page asks every three seconds.
        for (double t = 0; t < seconds; t += 3)
        {
            now = now.AddSeconds(Math.Min(3, seconds - t));
            var (fraction, left) = clock.Now();
            var spent = (now - start).TotalSeconds;
            seen.Add((spent, fraction, left, old < 0.08 || spent < 60 ? double.NaN : spent * (1 - old) / old));
        }
    }

    var luck = new Random(7);
    double Vary() => 0.75 + (luck.NextDouble() * 0.5);
    var again = f.Window * 1.25;
    clock.At("read", 0);
    for (var i = 1; i <= 10; i++)
    {
        Pass(f.Seconds * 0.02 / 10);
        clock.At("read", i / 10.0);
    }

    var parts = (int)Math.Ceiling(f.Seconds / 1200);
    clock.At("voices", 0, parts);
    for (var i = 1; i <= parts; i++)
    {
        // Where the voices are is kept too.
        Pass(f.Resumed == f.Windows ? 0.1 : f.Window * JobClock.Ask);
        clock.At("voices", i, parts);
    }

    // What is already heard says how much there is to hear again: asked after every run of twelve windows.
    int gaps = f.Gaps * f.Resumed / f.Windows, doubts = f.Checks * f.Resumed / f.Windows;
    var ready = (int)(((f.Gaps * 1.1) + (f.Checks * 1.9)) * f.Known);
    clock.At("listen", f.Resumed, f.Windows, f.Resumed);
    if (f.Resumed > 0)
    {
        clock.Forecast(string.Empty, (double)f.Resumed / f.Windows, gaps, doubts, 60, 100, ready, f.Sides);
    }

    for (var i = f.Resumed + 1; i <= f.Windows; i++)
    {
        Pass(f.Window * Vary() * (i > f.SlowFrom ? 1.7 : 1));
        clock.At("listen", i, f.Windows, f.Resumed);
        old = 0.04 + (0.7 * i / f.Windows);
        gaps += luck.NextDouble() < (double)f.Gaps / f.Windows ? 1 : 0;
        doubts += luck.NextDouble() < (double)f.Checks / f.Windows ? 1 : 0;
        if ((i - f.Resumed) % 12 == 0)
        {
            clock.Forecast(string.Empty, (double)i / f.Windows, gaps, doubts, 60, 100, 0, f.Sides);
        }
    }

    foreach (var (name, count, most) in new[] { ("gaps", f.Gaps, 1.55), ("check", f.Checks, 1.5) })
    {
        // Known at first: how many stretches; how many need another listen only later.
        old = name == "gaps" ? 0.75 : 0.76;
        double total = (count * most) + (name == "gaps" ? f.Sides * JobClock.Gap : 0), did = 0;
        clock.At(name, 0, total);
        if (f.Known > 0)
        {
            // Cutting the clips takes a moment, then those heard in an earlier job are done at once.
            Pass(4);
            did = Math.Floor(total * f.Known);
            clock.At(name, did, total);
        }

        while (did < total)
        {
            Pass(again * Vary() * (f.SlowFrom < f.Windows ? 1.7 : 1));
            did++;
            clock.At(name, did, total);
        }
    }

    old = 0.78;
    var end = (now - start).TotalSeconds;
    var shown = seen.Where(s => s.Left is not null).ToList();
    double Off(double at, double left) => Math.Abs(left - (end - at)) / end;
    var late = shown.Where(s => s.At > end * 0.2).ToList();
    var worst = late.Max(s => Off(s.At, s.Left!.Value));
    double Up(IEnumerable<double> lefts)
    {
        double low = double.MaxValue, up = 0;
        foreach (var l in lefts.Where(l => !double.IsNaN(l)))
        {
            low = Math.Min(low, l);
            up = Math.Max(up, l - low);
        }

        return up / end;
    }

    if (f.Known > 0)
    {
        // The clips done at once say nothing of the speed of the others.
        Expect(f.Name + ", nothing learned from it", clock.Learned(f.Seconds) is null && end < f.Windows * f.Window / 4, $"{end / 60:0} min");
    }

    var before2 = seen.Where(s => s.At > end * 0.2 && !double.IsNaN(s.Old)).ToList();
    var share = seen.Select(s => s.Fraction).ToList();
    Expect(
        f.Name,
        worst <= farthest && Up(late.Select(s => s.Left!.Value)) <= climb && share.SequenceEqual(share.Order()) && shown[0].At < end * 0.25 && share[^1] > 0.95,
        $"{end / 60:0} min, first shown at {shown[0].At / end:0%}, first wrong by {Off(shown[0].At, shown[0].Left!.Value):0%}; after a fifth wrong by at most {worst:0%} (before {before2.Select(s => Off(s.At, s.Old)).DefaultIfEmpty().Max():0%}), goes up by at most {Up(late.Select(s => s.Left!.Value)):0%} (before {Up(before2.Select(s => s.Old)):0%})");
    return clock.Learned(f.Seconds);
}

internal sealed record Film(string Name, double Seconds, int Windows, double Window, int Gaps, int Checks, int SlowFrom = int.MaxValue, int Resumed = 0, double Known = 0, int Sides = 0);
