using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Where somebody may be whispering. The voice detection listens for the tone of a voice, and a whisper has none: measured
/// on the same eleven seconds, it heard seven of them said aloud, at most three whispered and none whispered low. What a
/// whisper does have is breath, high and hoarse, that comes and goes as often as syllables do. Wind, hiss, a hum and slow drums don't; steps and fast drums
/// do, so this says where to listen, never what is said.
/// </summary>
public static class Whispers
{
    private const double Frame = 0.02;

    // Each syllable is at least this much louder than the moments around it, in decibels.
    private const double Swing = 4;

    // Syllables in two seconds.
    private const double Window = 2;
    private const int Fewest = 4;
    private const int Most = 14;

    // Quieter than this, above 1.5 kHz, is the noise of the recording.
    private const double Floor = 0.0004;

    /// <summary>The stretches of a film where the sound rises and falls like a whisper.</summary>
    /// <param name="path">The audio (16-bit PCM).</param>
    /// <returns>The stretches, in time order.</returns>
    public static List<Stretch> Find(string path)
    {
        var w = WavAudio.Read(path);
        var loud = Smooth(High(path, w));
        var starts = Rises(loud);
        var found = new List<Stretch>();
        int first = 0, last = 0;
        for (var t = 0.0; t + Window <= (loud.Length * Frame) + 0.01; t += 0.5)
        {
            while (first < starts.Count && starts[first] * Frame < t)
            {
                first++;
            }

            last = Math.Max(last, first);
            while (last < starts.Count && starts[last] * Frame < t + Window)
            {
                last++;
            }

            if (last - first is < Fewest or > Most || !starts.GetRange(first, last - first).Any(i => loud[i] >= Floor))
            {
                continue;
            }

            if (found.Count > 0 && t <= found[^1].End)
            {
                found[^1] = new Stretch(found[^1].Start, t + Window);
            }
            else
            {
                found.Add(new Stretch(t, t + Window));
            }
        }

        return found;
    }

    /// <summary>The moments where a sound gets louder after getting quieter, both by a syllable's worth.</summary>
    /// <param name="loud">Loudness of each moment.</param>
    /// <returns>Their places.</returns>
    public static List<int> Rises(IReadOnlyList<double> loud)
    {
        var starts = new List<int>();
        if (loud.Count == 0)
        {
            return starts;
        }

        static double Decibels(double e) => 20 * Math.Log10(e + 1e-6);
        double low = Decibels(loud[0]), high = low;
        var up = false;
        for (var i = 0; i < loud.Count; i++)
        {
            var d = Decibels(loud[i]);
            if (up)
            {
                high = Math.Max(high, d);
                if (high - d >= Swing)
                {
                    up = false;
                    low = d;
                }
            }
            else
            {
                low = Math.Min(low, d);
                if (d - low >= Swing)
                {
                    starts.Add(i);
                    up = true;
                    high = d;
                }
            }
        }

        return starts;
    }

    // A blink of noise is no syllable.
    private static double[] Smooth(double[] loud)
        => loud.Select((_, i) => (loud[Math.Max(0, i - 1)] + loud[i] + loud[Math.Min(loud.Length - 1, i + 1)]) / 3).ToArray();

    // How loud the sound above 1.5 kHz is, moment by moment, read a piece at a time: a film is hundreds of megabytes.
    private static double[] High(string path, WavInfo w)
    {
        var block = w.Channels * 2;
        var frame = (int)(w.SampleRate * Frame);
        var loud = new double[w.DataLength / block / frame];
        double[] q = [0.5412, 1.3066];
        var k = Math.Tan(Math.PI * 1500 / w.SampleRate);
        var filters = q.Select(x => new Pass(k, x)).ToArray();
        using var f = File.OpenRead(path);
        f.Position = w.DataOffset;
        var buffer = new byte[frame * block * 50];
        for (var at = 0; at < loud.Length;)
        {
            var read = f.ReadAtLeast(buffer, buffer.Length, false);
            var frames = Math.Min(read / block / frame, loud.Length - at);
            if (frames == 0)
            {
                break;
            }

            for (var i = 0; i < frames; i++, at++)
            {
                double sum = 0;
                for (var n = i * frame; n < (i + 1) * frame; n++)
                {
                    double s = (short)(buffer[n * block] | (buffer[(n * block) + 1] << 8)) / 32768.0;
                    foreach (var filter in filters)
                    {
                        s = filter.Next(s);
                    }

                    sum += s * s;
                }

                loud[at] = Math.Sqrt(sum / frame);
            }
        }

        return loud;
    }

    // Lets the high sounds through (second order; two in a row make a steep one).
    private sealed class Pass(double k, double q)
    {
        private readonly double _norm = 1 / (1 + (k / q) + (k * k));
        private double _x1;
        private double _x2;
        private double _y1;
        private double _y2;

        public double Next(double x)
        {
            var y = (_norm * (x - (2 * _x1) + _x2)) - (2 * ((k * k) - 1) * _norm * _y1) - ((1 - (k / q) + (k * k)) * _norm * _y2);
            (_x2, _x1, _y2, _y1) = (_x1, x, _y1, y);
            return y;
        }
    }
}
