using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>Where the samples are in a WAV file (16-bit PCM, as ffmpeg writes it for Scribe).</summary>
/// <param name="DataOffset">Byte where the samples start.</param>
/// <param name="DataLength">Bytes of samples.</param>
/// <param name="SampleRate">Samples per second.</param>
/// <param name="Channels">Channels.</param>
public sealed record WavInfo(long DataOffset, long DataLength, int SampleRate, int Channels)
{
    /// <summary>Gets the bytes for one second of audio.</summary>
    public int BytesPerSecond => SampleRate * Channels * 2;

    /// <summary>Gets the length, in seconds.</summary>
    public double Seconds => (double)DataLength / BytesPerSecond;
}

/// <summary>
/// The audio of a whole film, read once: where it is quiet (so pieces are cut in pauses, never inside a sentence),
/// and slices of it written as small WAV files for the speech engine, with no further ffmpeg runs.
/// </summary>
public static class WavAudio
{
    /// <summary>Reads the header of a 16-bit PCM WAV file.</summary>
    /// <param name="path">The file.</param>
    /// <returns>Where the samples are.</returns>
    public static WavInfo Read(string path)
    {
        using var f = File.OpenRead(path);
        using var r = new BinaryReader(f, Encoding.ASCII, true);
        if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "RIFF")
        {
            throw new InvalidDataException("Not a WAV file.");
        }

        r.ReadUInt32();
        if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "WAVE")
        {
            throw new InvalidDataException("Not a WAV file.");
        }

        int rate = 0, channels = 0, bits = 0;
        while (f.Position + 8 <= f.Length)
        {
            var id = Encoding.ASCII.GetString(r.ReadBytes(4));
            long size = r.ReadUInt32();
            if (id == "fmt ")
            {
                r.ReadUInt16();
                channels = r.ReadUInt16();
                rate = (int)r.ReadUInt32();
                r.ReadUInt32();
                r.ReadUInt16();
                bits = r.ReadUInt16();
                f.Position += size - 16;
            }
            else if (id == "data")
            {
                if (bits != 16 || rate <= 0 || channels <= 0)
                {
                    throw new InvalidDataException("Scribe expects 16-bit PCM audio.");
                }

                // ffmpeg writes 0xFFFFFFFF (or 0) as size when it streams: trust the file length then.
                var left = f.Length - f.Position;
                var length = size == 0 || size == uint.MaxValue || size > left ? left : size;
                return new WavInfo(f.Position, length - (length % (channels * 2)), rate, channels);
            }
            else
            {
                f.Position += size + (size % 2);
            }
        }

        throw new InvalidDataException("No audio in the WAV file.");
    }

    /// <summary>The loudness of the audio, one value per frame (root mean square of the first channel, 0 to 1).</summary>
    /// <param name="path">The file.</param>
    /// <param name="w">Its header.</param>
    /// <param name="frameSeconds">Frame length.</param>
    /// <returns>One value per frame.</returns>
    public static float[] Energy(string path, WavInfo w, double frameSeconds = 0.1)
    {
        var frameSamples = Math.Max(1, (int)(w.SampleRate * frameSeconds));
        var frameBytes = frameSamples * w.Channels * 2;
        var frames = (int)(w.DataLength / frameBytes);
        var energy = new float[frames];
        using var f = File.OpenRead(path);
        f.Position = w.DataOffset;
        var buffer = new byte[frameBytes];
        for (var i = 0; i < frames; i++)
        {
            var read = 0;
            while (read < frameBytes)
            {
                var n = f.Read(buffer, read, frameBytes - read);
                if (n == 0)
                {
                    break;
                }

                read += n;
            }

            double sum = 0;
            var count = 0;
            for (var b = 0; b + 1 < read; b += w.Channels * 2)
            {
                double s = (short)(buffer[b] | (buffer[b + 1] << 8)) / 32768.0;
                sum += s * s;
                count++;
            }

            energy[i] = count == 0 ? 0 : (float)Math.Sqrt(sum / count);
        }

        return energy;
    }

    /// <summary>
    /// Brings the voices of a short file nearer to one level, as television does at night: what is loud goes down, all of it goes up.
    /// Whisper measures half a minute against its loudest moment, and loses a whisper beside a shout. Measured on 27 December 2026
    /// (engine: turbo): with every other line 24, 30 and 36 dB lower, 22, 31 and 90 words wrong in 325 as it is, 11, 8 and 9 like
    /// this; with 18 dB or less between them it makes no difference that can be told from chance. Taking noise or music out of the
    /// sound gave nothing, and Parakeet hears the same either way.
    /// </summary>
    /// <param name="source">A WAV file (16-bit PCM, one channel).</param>
    /// <param name="target">The new file.</param>
    public static void Level(string source, string target)
    {
        // Over -30 dB four steps up become one; how loud it is, followed in a few thousandths of a second going up and in a
        // quarter of a second going down. The curve bends over 9 dB around the threshold, so nothing is heard to jump.
        const double Threshold = 0.03, Ratio = 4, Up = 0.005, Down = 0.25, Knee = 2.82843, Gain = 4;
        var w = Read(source);
        var x = Samples(source, w, 0, w.Seconds);
        var over = Math.Log(Threshold);
        double bends = over - (Math.Log(Knee) / 2), ends = over + (Math.Log(Knee) / 2), width = ends - bends;
        double up = Math.Min(1, 4 / (Up * w.SampleRate)), down = Math.Min(1, 4 / (Down * w.SampleRate));
        double level = 0;
        for (var i = 0; i < x.Length; i++)
        {
            var now = x[i] * x[i];
            level += (now - level) * (now > level ? up : down);
            var gain = Gain;
            if (level > 0 && Math.Log(level) / 2 is var loud && loud > bends)
            {
                double wanted;
                if (loud < ends)
                {
                    // From one straight line to the other.
                    var t = (loud - bends) / width;
                    double t2 = t * t, t3 = t2 * t;
                    var last = ((ends - over) / Ratio) + over;
                    wanted = (((2 * t3) - (3 * t2) + 1) * bends) + ((t3 - (2 * t2) + t) * width) + (((3 * t2) - (2 * t3)) * last) + ((t3 - t2) * width / Ratio);
                }
                else
                {
                    wanted = ((loud - over) / Ratio) + over;
                }

                gain *= Math.Exp(wanted - loud);
            }

            x[i] *= gain;
        }

        Write(target, x, w.SampleRate);
    }

    /// <summary>Takes the deep sounds out of a short file, in place: the chest of a voice, a chant, an engine, a drum.</summary>
    /// <param name="path">A WAV file (16-bit PCM, one channel).</param>
    public static void WithoutDeep(string path)
    {
        var w = Read(path);
        var thin = HighPass(Samples(path, w, 0, w.Seconds), w.SampleRate);

        // As loud as it can be: what is left is quiet.
        var peak = thin.Length == 0 ? 0 : thin.Max(Math.Abs);
        var gain = peak > 0 ? Math.Min(20, 0.7 / peak) : 1;
        Write(path, Array.ConvertAll(thin, x => x * gain), w.SampleRate);
    }

    // One channel, -1 to 1.
    private static void Write(string path, double[] samples, int rate)
    {
        var bytes = new byte[samples.Length * 2];
        for (var i = 0; i < samples.Length; i++)
        {
            var s = (short)Math.Clamp(samples[i] * 32767, short.MinValue, short.MaxValue);
            bytes[2 * i] = (byte)s;
            bytes[(2 * i) + 1] = (byte)(s >> 8);
        }

        using var f = File.Create(path);
        WriteHeader(f, bytes.Length, rate, 1);
        f.Write(bytes, 0, bytes.Length);
    }

    /// <summary>How much of a stretch is deep sound, and how loud the rest is, moment by moment.</summary>
    /// <param name="path">The audio.</param>
    /// <param name="w">Its header.</param>
    /// <param name="start">Start, in seconds.</param>
    /// <param name="end">End, in seconds.</param>
    /// <param name="frameSeconds">Frame length.</param>
    /// <returns>The share of the sound that goes without the deep part (0 to 1), and the loudness of what stays.</returns>
    public static (double Deep, float[] Thin) Deep(string path, WavInfo w, double start, double end, double frameSeconds)
    {
        var all = Samples(path, w, start, end);
        var thin = HighPass(all, w.SampleRate);
        var frame = Math.Max(1, (int)(w.SampleRate * frameSeconds));
        var left = new float[thin.Length / frame];
        for (var i = 0; i < left.Length; i++)
        {
            double sum = 0;
            for (var k = i * frame; k < (i + 1) * frame; k++)
            {
                sum += thin[k] * thin[k];
            }

            left[i] = (float)Math.Sqrt(sum / frame);
        }

        var whole = all.Sum(x => x * x);
        return (whole <= 0 ? 0 : Math.Clamp(1 - (thin.Sum(x => x * x) / whole), 0, 1), left);
    }

    // The samples of the first channel, -1 to 1.
    private static double[] Samples(string path, WavInfo w, double start, double end)
    {
        var block = w.Channels * 2;
        var from = Math.Clamp((long)(start * w.SampleRate) * block, 0, w.DataLength);
        var to = Math.Clamp((long)(end * w.SampleRate) * block, from, w.DataLength);
        var bytes = new byte[to - from];
        using var f = File.OpenRead(path);
        f.Position = w.DataOffset + from;
        var read = f.ReadAtLeast(bytes, bytes.Length, false);
        var samples = new double[read / block];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = (short)(bytes[i * block] | (bytes[(i * block) + 1] << 8)) / 32768.0;
        }

        return samples;
    }

    // A second-order Butterworth filter: what is under 800 Hz goes, 12 dB an octave.
    private static double[] HighPass(double[] x, int rate)
    {
        var k = Math.Tan(Math.PI * 800 / rate);
        var norm = 1 / (1 + (Math.Sqrt(2) * k) + (k * k));
        double a1 = 2 * ((k * k) - 1) * norm, a2 = (1 - (Math.Sqrt(2) * k) + (k * k)) * norm;
        double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
        var y = new double[x.Length];
        for (var i = 0; i < x.Length; i++)
        {
            var v = (norm * (x[i] - (2 * x1) + x2)) - (a1 * y1) - (a2 * y2);
            (x2, x1, y2, y1) = (x1, x[i], y1, v);
            y[i] = v;
        }

        return y;
    }

    /// <summary>
    /// Splits the audio into pieces of about <paramref name="pieceSeconds"/>, each cut at the quietest half second
    /// found a little before (or just after) the planned point, so no word or sentence is cut in two.
    /// </summary>
    /// <param name="energy">Loudness per frame.</param>
    /// <param name="frameSeconds">Frame length.</param>
    /// <param name="duration">Length of the audio, in seconds.</param>
    /// <param name="pieceSeconds">Planned piece length.</param>
    /// <param name="back">How far before the planned point to look for a pause, in seconds.</param>
    /// <param name="ahead">How far after it, in seconds.</param>
    /// <returns>The pieces, from start to end.</returns>
    public static List<(double Start, double End)> Plan(float[] energy, double frameSeconds, double duration, double pieceSeconds = 600, double back = 60, double ahead = 20)
    {
        var pieces = new List<(double Start, double End)>();
        const int Window = 5; // half a second of 0.1 s frames
        var start = 0.0;
        while (duration - start > pieceSeconds * 1.25)
        {
            var target = start + pieceSeconds;
            var from = Math.Max((int)((start + (pieceSeconds / 2)) / frameSeconds), (int)((target - back) / frameSeconds));
            var to = Math.Min(energy.Length - Window, (int)((target + ahead) / frameSeconds));
            var cut = target;
            if (to > from)
            {
                double window = 0;
                for (var k = 0; k < Window; k++)
                {
                    window += energy[from + k];
                }

                var best = double.MaxValue;
                for (var i = from; i <= to; i++)
                {
                    if (i > from)
                    {
                        window += energy[i + Window - 1] - energy[i - 1];
                    }

                    // Prefer the point nearer the plan when two pauses are equally quiet.
                    var score = window + (Math.Abs((i * frameSeconds) - target) * 1e-6);
                    if (score < best)
                    {
                        best = score;
                        cut = (i + (Window / 2.0)) * frameSeconds;
                    }
                }
            }

            pieces.Add((start, cut));
            start = cut;
        }

        pieces.Add((start, duration));
        return pieces;
    }

    /// <summary>Writes a slice of the audio as its own WAV file.</summary>
    /// <param name="source">The whole audio.</param>
    /// <param name="w">Its header.</param>
    /// <param name="start">Start, in seconds.</param>
    /// <param name="end">End, in seconds.</param>
    /// <param name="target">The new file.</param>
    public static void WriteSlice(string source, WavInfo w, double start, double end, string target)
    {
        var block = w.Channels * 2;
        var from = Math.Clamp((long)(start * w.SampleRate) * block, 0, w.DataLength);
        var to = Math.Clamp((long)(end * w.SampleRate) * block, from, w.DataLength);
        using var src = File.OpenRead(source);
        using var dst = File.Create(target);
        WriteHeader(dst, to - from, w.SampleRate, w.Channels);
        src.Position = w.DataOffset + from;
        var buffer = new byte[1 << 16];
        var left = to - from;
        while (left > 0)
        {
            var n = src.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
            if (n == 0)
            {
                break;
            }

            dst.Write(buffer, 0, n);
            left -= n;
        }
    }

    /// <summary>Writes several slices one after the other, with silence between them, as one WAV file.</summary>
    /// <param name="source">The whole audio.</param>
    /// <param name="w">Its header.</param>
    /// <param name="parts">Start and end of each slice, in seconds.</param>
    /// <param name="between">Silence between two slices, in seconds.</param>
    /// <param name="target">The new file.</param>
    public static void WriteParts(string source, WavInfo w, IReadOnlyList<(double Start, double End)> parts, double between, string target)
    {
        var block = w.Channels * 2;
        var silence = new byte[(long)(between * w.SampleRate) * block];
        var spans = parts.Select(p =>
        {
            var from = Math.Clamp((long)(p.Start * w.SampleRate) * block, 0, w.DataLength);
            return (From: from, To: Math.Clamp((long)(p.End * w.SampleRate) * block, from, w.DataLength));
        }).ToList();
        using var src = File.OpenRead(source);
        using var dst = File.Create(target);
        WriteHeader(dst, spans.Sum(s => s.To - s.From) + (silence.Length * (long)Math.Max(0, spans.Count - 1)), w.SampleRate, w.Channels);
        var buffer = new byte[1 << 16];
        for (var k = 0; k < spans.Count; k++)
        {
            if (k > 0)
            {
                dst.Write(silence, 0, silence.Length);
            }

            src.Position = w.DataOffset + spans[k].From;
            var left = spans[k].To - spans[k].From;
            while (left > 0)
            {
                var n = src.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
                if (n == 0)
                {
                    break;
                }

                dst.Write(buffer, 0, n);
                left -= n;
            }
        }
    }

    /// <summary>Replaces a stretch of the audio with silence, in place (the times of everything else stay the same).</summary>
    /// <param name="path">The file.</param>
    /// <param name="w">Its header.</param>
    /// <param name="start">Start, in seconds.</param>
    /// <param name="end">End, in seconds.</param>
    public static void Silence(string path, WavInfo w, double start, double end)
    {
        var block = w.Channels * 2;
        var from = Math.Clamp((long)(start * w.SampleRate) * block, 0, w.DataLength);
        var to = Math.Clamp((long)(end * w.SampleRate) * block, from, w.DataLength);
        using var f = new FileStream(path, FileMode.Open, FileAccess.Write);
        f.Position = w.DataOffset + from;
        var zeros = new byte[1 << 16];
        var left = to - from;
        while (left > 0)
        {
            var n = (int)Math.Min(zeros.Length, left);
            f.Write(zeros, 0, n);
            left -= n;
        }
    }

    /// <summary>Writes a quiet WAV file (16 kHz mono), to try an engine without any media.</summary>
    /// <param name="target">The file.</param>
    /// <param name="seconds">Its length.</param>
    /// <param name="toneHz">A soft tone, or 0 for silence.</param>
    public static void WriteTest(string target, double seconds, double toneHz = 0)
    {
        const int Rate = 16000;
        var samples = (int)(seconds * Rate);
        using var dst = File.Create(target);
        WriteHeader(dst, samples * 2L, Rate, 1);
        var data = new byte[samples * 2];
        for (var i = 0; i < samples && toneHz > 0; i++)
        {
            var v = (short)(Math.Sin(2 * Math.PI * toneHz * i / Rate) * 3000);
            data[i * 2] = (byte)(v & 0xFF);
            data[(i * 2) + 1] = (byte)((v >> 8) & 0xFF);
        }

        dst.Write(data, 0, data.Length);
    }

    private static void WriteHeader(Stream s, long dataBytes, int rate, int channels)
    {
        using var w = new BinaryWriter(s, Encoding.ASCII, true);
        w.Write(Encoding.ASCII.GetBytes("RIFF"));
        w.Write((uint)(36 + dataBytes));
        w.Write(Encoding.ASCII.GetBytes("WAVE"));
        w.Write(Encoding.ASCII.GetBytes("fmt "));
        w.Write(16u);
        w.Write((ushort)1);
        w.Write((ushort)channels);
        w.Write((uint)rate);
        w.Write((uint)(rate * channels * 2));
        w.Write((ushort)(channels * 2));
        w.Write((ushort)16);
        w.Write(Encoding.ASCII.GetBytes("data"));
        w.Write((uint)dataBytes);
    }
}
