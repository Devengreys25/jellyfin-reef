using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>What <see cref="SyncFix"/> found.</summary>
/// <param name="Shift">Seconds added at the start of the film (positive: the subtitles came too early).</param>
/// <param name="Drift">Seconds added per second of film (another frame rate: 25 against 23.976 fps).</param>
/// <param name="Sure">Whether the shift is clear enough to be applied.</param>
public sealed record SyncResult(double Shift, double Drift, bool Sure);

/// <summary>
/// Puts subtitles made for another copy of the film back in time with this one: the times of the lines are compared
/// with where the dialogue audio has voice, and the shift (and, if there is one, the slow drift of another frame rate)
/// that fits best is found. Applied only when one answer is clearly better than any other and the three parts of the
/// film agree; otherwise the times stay as they are.
/// </summary>
public static class SyncFix
{
    /// <summary>Largest shift looked for, in seconds.</summary>
    public const double MaxShift = 60;

    /// <summary>Smallest shift worth applying, in seconds.</summary>
    public const double Smallest = 0.25;

    private const double Frame = 0.1;

    private static readonly double[] Speeds = [1, 25 / 23.976, 23.976 / 25, 25 / 24.0, 24 / 25.0, 24 / 23.976, 23.976 / 24];

    /// <summary>Finds the shift between subtitles and audio.</summary>
    /// <param name="cues">The subtitles.</param>
    /// <param name="energy">Loudness of the dialogue audio, one value every 0.1 s.</param>
    /// <returns>The result.</returns>
    public static SyncResult Find(IReadOnlyList<Cue> cues, float[] energy)
    {
        var none = new SyncResult(0, 0, false);
        if (cues.Count < 30 || energy.Length < 600)
        {
            return none;
        }

        var voice = Voice(energy);

        // Same speed first, then the usual pairs of frame rates (25 against 23.976 or 24, and 24 against 23.976).
        foreach (var speed in Speeds)
        {
            var scaled = cues.Select(c => new Cue { Start = c.Start * speed, End = c.End * speed, Lines = c.Lines }).ToList();
            var whole = Best(scaled, voice, 0, double.MaxValue);
            if (whole is null)
            {
                continue;
            }

            // The three parts of the film must agree, each found on its own.
            var end = scaled[^1].End;
            var agree = true;
            for (var k = 0; k < 3 && agree; k++)
            {
                var part = Best(scaled, voice, end * k / 3, end * (k + 1) / 3);
                agree = part is not null && Math.Abs(part.Value - whole.Value) <= 0.3;
            }

            if (!agree)
            {
                continue;
            }

            if (speed == 1 && Math.Abs(whole.Value) < Smallest)
            {
                return none;
            }

            return new SyncResult(whole.Value, speed - 1, true);
        }

        return none;
    }

    /// <summary>The subtitles with the shift applied.</summary>
    /// <param name="cues">The subtitles.</param>
    /// <param name="r">The shift found.</param>
    /// <returns>New subtitles; the ones given are not changed.</returns>
    public static List<Cue> Apply(IReadOnlyList<Cue> cues, SyncResult r)
    {
        double T(double t) => Math.Max(0, t + r.Shift + (r.Drift * t));
        return cues.Select(c => new Cue { Start = T(c.Start), End = T(c.End), Lines = c.Lines.ToList() }).ToList();
    }

    // Loudness as a log, centred and scaled, clipped: a scene of shouting or an explosion counts no more than voice.
    private static float[] Voice(float[] energy)
    {
        var log = energy.Select(e => Math.Log(e + 1e-4)).ToArray();
        var mean = log.Average();
        var sd = Math.Sqrt(log.Select(x => (x - mean) * (x - mean)).Average());
        if (sd < 1e-6)
        {
            return new float[energy.Length];
        }

        return log.Select(x => (float)Math.Clamp((x - mean) / sd, -2, 2.5)).ToArray();
    }

    // The shift (seconds) at which the lines between from and to best match the voice, if it is clearly the best.
    private static double? Best(IReadOnlyList<Cue> cues, float[] voice, double from, double to)
    {
        var frames = voice.Length;
        var on = new List<(int A, int B)>();
        foreach (var c in cues.Where(c => c.Start >= from && c.Start < to))
        {
            var a = (int)(c.Start / Frame);
            var b = (int)(c.End / Frame);
            if (b > a)
            {
                on.Add((a, b));
            }
        }

        if (on.Count < 10)
        {
            return null;
        }

        // Prefix sums make each try one pass over the lines, not over every frame.
        var sum = new double[frames + 1];
        for (var i = 0; i < frames; i++)
        {
            sum[i + 1] = sum[i] + voice[i];
        }

        var max = (int)(MaxShift / Frame);
        var scores = new double[(2 * max) + 1];
        for (var o = -max; o <= max; o++)
        {
            double s = 0;
            long n = 0;
            foreach (var (a, b) in on)
            {
                var x = Math.Clamp(a + o, 0, frames);
                var y = Math.Clamp(b + o, 0, frames);
                s += sum[y] - sum[x];
                n += y - x;
            }

            scores[o + max] = n > 0 ? s / n : double.MinValue;
        }

        var bestAt = Array.IndexOf(scores, scores.Max());
        var mean = scores.Where(v => v > double.MinValue).Average();
        var sd = Math.Sqrt(scores.Where(v => v > double.MinValue).Select(v => (v - mean) * (v - mean)).Average());
        var second = scores.Where((v, i) => Math.Abs(i - bestAt) > 10 && v > double.MinValue).DefaultIfEmpty(mean).Max();
        var best = scores[bestAt];

        // Clearly above the rest, and clearly above any other shift more than a second away.
        if (sd < 1e-9 || (best - mean) / sd < 4 || best - second < 0.15 * (best - mean))
        {
            return null;
        }

        return (bestAt - max) * Frame;
    }
}
