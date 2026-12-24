using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Scribe.Jobs;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Engines;

/// <summary>
/// Listens again where nothing was written but there is a voice, or the dialogue audio is not quiet. In a window with
/// a voice in another language Whisper can stop writing altogether, and the voice detection can miss a rasping voice
/// over a loud crowd; these stretches are heard again on their own, with the most careful settings, and some once more
/// without the deep sounds: a whisper has none, a chant or a rumble over it hardly anything else. What comes back is
/// kept only if Whisper was fairly sure of it, it is not one of the phrases it invents over music, and it comes out
/// the same twice.
/// </summary>
public static class GapFill
{
    /// <summary>Shortest silence in the text worth a look, in seconds.</summary>
    public const double ShortestGap = 5;

    private const double Frame = 0.1;
    private const double Loud = 0.02;

    // Where the voice detection heard somebody, much less is enough: a whisper is ten times quieter than a voice.
    private const double Whispered = 0.003;
    private const double LongestSlice = 28;

    // Where the first listen heard nothing, a line must be surer than usual to be written: a line missing is
    // better than a line invented. Very short lines ("Sì", "Ah!") are what is most often invented, so surer still.
    private const double SureFrom = 0.75;
    private const double ShortSureFrom = 0.85;

    // Shouted over a battle, a real line is heard with less confidence. It is listened to a second time from here,
    // and written only if it then comes out word for word the same.
    private const double WorthAnotherListen = 0.6;
    private const double WordForWord = 0.95;
    private const double ShortestSound = 1.5;
    private const double LongestWait = 2;

    // How much of a line must come out the same the second time.
    private const double SameFrom = 0.66;

    // Most stretches heard again, whatever the film; and for how many of these once more without the deep sounds.
    private const int MostOnCpu = 55;
    private const int MostOnGpu = 135;
    private const int OnceMore = 5;

    // The deep sounds go when they are most of what is heard, or the second time would be the same as the first.
    private const double MostlyDeep = 0.6;

    /// <summary>The most stretches heard again in a film.</summary>
    /// <param name="engine">whisper.cpp.</param>
    /// <returns>How many.</returns>
    public static int Most(WhisperCppEngine engine) => engine.Device.StartsWith("gpu", StringComparison.Ordinal) ? MostOnGpu : MostOnCpu;

    /// <summary>How loud a film is, moment by moment, as <see cref="Gaps"/> wants it.</summary>
    /// <param name="audio">The film's audio (16 kHz mono WAV).</param>
    /// <returns>One value for each frame.</returns>
    public static float[] Loudness(string audio) => WavAudio.Energy(audio, WavAudio.Read(audio), Frame);

    /// <summary>The stretches to hear again: where there is enough sound in the long silences of the text.</summary>
    /// <param name="words">The words heard.</param>
    /// <param name="energy">Loudness of the dialogue audio, one value per <paramref name="frameSeconds"/>.</param>
    /// <param name="frameSeconds">Frame length.</param>
    /// <param name="most">Most stretches: each costs as much as half a minute of film.</param>
    /// <param name="voices">Optional: where there are voices in the film. A voice with nothing written comes first.</param>
    /// <param name="log">Optional: told which silences are left alone, and why.</param>
    /// <param name="told">Optional: where other subtitles of the film have a line and nothing was written, however short.</param>
    /// <returns>Start and end of each stretch, at most about 28 s each, in time order.</returns>
    public static List<(double Start, double End)> Gaps(IReadOnlyList<Word> words, float[] energy, double frameSeconds = Frame, int most = MostOnCpu, IReadOnlyList<Stretch>? voices = null, Action<string>? log = null, IReadOnlyList<Stretch>? told = null)
    {
        var sorted = words.OrderBy(w => w.Start).ToList();
        var found = new List<(double Start, double End, double Voiced, double Away)>();
        var quiet = new List<(double Start, double End)>();

        // Frame by frame: whether there is a voice, and whether there is something to hear.
        var voice = new bool[energy.Length];
        foreach (var v in voices ?? [])
        {
            for (var i = Math.Max(0, (int)(v.Start / frameSeconds)); i < Math.Min(energy.Length, (int)(v.End / frameSeconds)); i++)
            {
                voice[i] = energy[i] > Whispered;
            }
        }

        var sound = energy.Select((e, i) => e > Loud || voice[i]).ToArray();
        for (var i = -1; i + 1 < sorted.Count; i++)
        {
            var from = i < 0 ? 0 : sorted[i].End + 0.2;
            var to = sorted[i + 1].Start - 0.2;
            if (to - from < ShortestGap)
            {
                continue;
            }

            var before = found.Count;
            foreach (var (a, b) in Sounds(sound, frameSeconds, from, to))
            {
                // Cut long ones at their quietest moments, so none is longer than Whisper's window.
                var start = a;
                while (b - start > 0.5)
                {
                    var end = b - start <= LongestSlice ? b : Quietest(energy, frameSeconds, start + (LongestSlice * 0.6), start + LongestSlice);
                    var voiced = Voiced(sound, frameSeconds, start, end);
                    if (voiced >= ShortestSound)
                    {
                        found.Add((start, end, voiced, Math.Min(start - from, to - end)));
                    }

                    start = end;
                }
            }

            if (found.Count == before)
            {
                quiet.Add((from, to));
            }
        }

        // Other subtitles of the film say where somebody speaks: those moments come first, and of all the other silences,
        // where they have no line either, a fifth of the places is enough.
        var picked = new List<(double Start, double End, double Voiced, double Away)>();
        if (told is not null)
        {
            var audible = energy.Select(e => e > Whispered).ToArray();
            var lines = told.Select(l => (l.Start, l.End, Voiced: Voiced(audible, frameSeconds, l.Start, l.End), Away: 0.0)).Where(l => l.Voiced >= 0.5).ToList();
            found = found.Where(g => !lines.Any(l => l.Start < g.End && l.End > g.Start)).ToList();
            picked = Pick(lines, most - (most / 5));
            most = picked.Count + (most / 5);
        }

        // Then where there is a voice and no line; a fifth of the places is for loud moments where no voice was found.
        var places = most - picked.Count;
        var with = found.Where(g => voices is null || Voiced(voice, frameSeconds, g.Start, g.End) >= ShortestSound).ToList();
        var without = found.Except(with).ToList();
        var spoken = Pick(with, places - Math.Min(without.Count, places / 5));
        picked.AddRange(spoken);
        picked.AddRange(Pick(without, places - spoken.Count));
        string Times(IEnumerable<(double Start, double End)> l) => string.Join(", ", l.OrderBy(g => g.Start).Select(g => Clock(g.Start) + "-" + Clock(g.End)));
        if (found.Except(picked).Any())
        {
            log?.Invoke($"left alone, {picked.Count} are already many: {Times(found.Except(picked).Select(g => (g.Start, g.End)))}");
        }

        if (quiet.Count > 0)
        {
            log?.Invoke($"left alone, nothing to hear: {Times(quiet)}");
        }

        return picked.OrderBy(g => g.Start).Select(g => (g.Start, g.End)).ToList();
    }

    // Lines are missed in the middle of a scene more than in the music between two: nearest to a line first. But a loud
    // scene (a battle, a crowd) can hide minutes of dialogue with no line heard near: a third of the stretches is for
    // those, spread over the film.
    private static List<(double Start, double End, double Voiced, double Away)> Pick(List<(double Start, double End, double Voiced, double Away)> found, int most)
    {
        var near = found.OrderBy(g => g.Away).ThenByDescending(g => g.Voiced).ToList();
        if (near.Count > most)
        {
            var close = near.Take(most - (most / 3)).ToList();
            var far = near.Skip(close.Count).OrderBy(g => g.Start).ToList();
            var few = most / 3;
            near = close.Concat(Enumerable.Range(0, few).Select(i => far[(int)((i + 0.5) * far.Count / few)])).ToList();
        }

        return near;
    }

    // The parts of a silence where there is sound, with quiet moments of up to two seconds inside and a little margin.
    private static List<(double Start, double End)> Sounds(bool[] sound, double frameSeconds, double from, double to)
    {
        var sounds = new List<(double Start, double End)>();
        for (var i = Math.Max(0, (int)(from / frameSeconds)); i < Math.Min(sound.Length, (int)(to / frameSeconds)); i++)
        {
            if (!sound[i])
            {
                continue;
            }

            var a = Math.Max(from, (i * frameSeconds) - 0.4);
            var b = Math.Min(to, ((i + 1) * frameSeconds) + 0.4);
            if (sounds.Count > 0 && a - sounds[^1].End < 1.2)
            {
                sounds[^1] = (sounds[^1].Start, b);
            }
            else
            {
                sounds.Add((a, b));
            }
        }

        return sounds;
    }

    /// <summary>Hears the gaps again and adds what was said.</summary>
    /// <param name="engine">whisper.cpp.</param>
    /// <param name="audio">The film's audio (16 kHz mono WAV).</param>
    /// <param name="words">The words heard.</param>
    /// <param name="language">The film's language.</param>
    /// <param name="toEnglish">Translate into English while listening.</param>
    /// <param name="folder">A folder for the short slices.</param>
    /// <param name="ct">Cancellation.</param>
    /// <param name="log">Optional log of each decision.</param>
    /// <returns>All the words, and how many lines were found.</returns>
    /// <param name="vocabulary">Optional words of the language and names of the film: a line heard in a gap must be
    /// mostly made of them.</param>
    /// <param name="memory">Optional: records where lines were found; when it already holds an earlier listen of the
    /// same film (the English one after the film's language), only those stretches are heard again.</param>
    /// <param name="work">Told how many windows are heard, and how many there are in all.</param>
    /// <param name="voices">Optional: where there are voices in the film.</param>
    /// <param name="lines">Optional: when other subtitles of the film, in any language, have a line.</param>
    public static async Task<(List<Word> Words, int Found)> RunAsync(WhisperCppEngine engine, string audio, List<Word> words, string language, bool toEnglish, string folder, CancellationToken ct, Action<string>? log = null, Vocabulary? vocabulary = null, GapMemory? memory = null, Action<double, double>? work = null, IReadOnlyList<Stretch>? voices = null, IReadOnlyList<Stretch>? lines = null)
    {
        var wav = WavAudio.Read(audio);
        var energy = WavAudio.Energy(audio, wav, Frame);
        var sorted = words.OrderBy(w => w.Start).ToList();
        var heardLines = new List<(int Gap, bool Thin, List<Word> Line)>();
        var known = memory is { Done: true };
        string Places(IEnumerable<Stretch> l) => string.Join(", ", l.Select(x => Clock(x.Start)));
        List<Stretch>? told = null;
        if (lines is not null && !known)
        {
            told = SubtitleGuide.Fits(lines, words, out var share) ? SubtitleGuide.Missing(lines, words) : null;
            log?.Invoke(told is null
                ? $"the subtitles already in the file don't go with what is said ({share:0%} of the words fall on their lines): not used"
                : $"the subtitles already in the file go with what is said ({share:0%} of the words fall on their lines); {told.Count} places where they have a line and nothing was written: {Places(told)}");
        }

        var slices = known ? memory!.Hits.Select(h => (h.Start, h.End)).ToList() : Gaps(words, energy, most: Most(engine), voices: voices, log: log, told: told);
        double total = slices.Count * JobClock.Gap, done = 0;
        IProgress<double>? Part(double cost)
        {
            var before = done;
            done += cost;
            return work is null || cost <= 0 ? null : new Straight<double>(p => work(before + (cost * p), Math.Max(total, before + cost)));
        }

        work?.Invoke(0, total);
        var first = await HearAsync(engine, audio, wav, slices, i => known && memory!.Hits[i].Thin, language, toEnglish, folder, Part(slices.Count), ct).ConfigureAwait(false);
        for (var i = 0; i < slices.Count; i++)
        {
            var kept = KeepLines(first[i], vocabulary, WorthAnotherListen);
            log?.Invoke($"{Clock(slices[i].Start)}-{Clock(slices[i].End)}: " + (kept.Count > 0 ? string.Join(" | ", kept.Select(Show)) : "nothing sure (" + Show(first[i]) + ")"));
            heardLines.AddRange(kept.Select(l => (i, known && memory!.Hits[i].Thin, l)));
        }

        // A voice, nothing understood, and deep sounds over it: once more without them, nearest to other lines first.
        var under = known ? [] : Enumerable.Range(0, slices.Count)
            .Where(i => heardLines.All(h => h.Gap != i) && (voices is null || (told?.Any(l => l.Start < slices[i].End && l.End > slices[i].Start) ?? false) || voices.Any(v => Math.Min(v.End, slices[i].End) - Math.Max(v.Start, slices[i].Start) >= ShortestSound)))
            .Where(i => WavAudio.Deep(audio, wav, slices[i].Start, slices[i].End, Frame) is var (deep, thin) && deep >= MostlyDeep && Voiced(thin.Select(e => e > Whispered).ToArray(), Frame, 0, slices[i].End - slices[i].Start) >= ShortestSound)
            .OrderBy(i => Math.Min(slices[i].Start - (sorted.LastOrDefault(w => w.Start <= slices[i].Start)?.End ?? 0), (sorted.FirstOrDefault(w => w.Start >= slices[i].End)?.Start ?? wav.Seconds) - slices[i].End))
            .Take(Math.Max(1, Most(engine) / OnceMore)).Order().ToList();
        total = Math.Max(total, done + (under.Count * JobClock.Gap));
        var thinly = await HearAsync(engine, audio, wav, under.Select(i => slices[i]).ToList(), _ => true, language, toEnglish, folder, Part(under.Count), ct).ConfigureAwait(false);
        for (var k = 0; k < under.Count; k++)
        {
            var kept = KeepLines(thinly[k], vocabulary, WorthAnotherListen);
            log?.Invoke($"   without the deep sounds {Clock(slices[under[k]].Start)}-{Clock(slices[under[k]].End)}: " + (kept.Count > 0 ? string.Join(" | ", kept.Select(Show)) : "nothing sure (" + Show(thinly[k]) + ")"));
            heardLines.AddRange(kept.Select(l => (under[k], true, l)));
        }

        heardLines = heardLines.OrderBy(h => h.Gap).ThenBy(h => h.Line[0].Start).ToList();

        // Heard twice the same way: each line found is listened to once more, on its own and cut a little differently.
        // What is really said comes out again; what Whisper invents over music changes with the slightest change.
        var groups = new List<(int Gap, bool Thin, List<Word> Lines)>();
        foreach (var (gap, thin, line) in heardLines)
        {
            if (groups.Count > 0 && groups[^1].Gap == gap && line[0].Start - groups[^1].Lines[^1].End < 2)
            {
                groups[^1].Lines.AddRange(line);
            }
            else
            {
                groups.Add((gap, thin, line.ToList()));
            }
        }

        var close = groups.Select(g => (
            Start: Math.Max(g.Lines[0].Start - 1, sorted.LastOrDefault(w => w.Start <= g.Lines[0].Start)?.End + 0.1 ?? 0),
            End: Math.Min(g.Lines[^1].End + 1, sorted.FirstOrDefault(w => w.Start >= g.Lines[^1].End)?.Start - 0.1 ?? wav.Seconds))).ToList();
        total = slices.Count + under.Count + (close.Count * (1 + JobClock.Ask));
        var second = await HearAsync(engine, audio, wav, close, i => groups[i].Thin, language, toEnglish, folder, Part(close.Count), ct).ConfigureAwait(false);
        heardLines.Clear();
        for (var i = 0; i < groups.Count; i++)
        {
            foreach (var line in KeepLines(second[i], vocabulary, WorthAnotherListen))
            {
                var same = Agreement(line, groups[i].Lines);
                var before = groups[i].Lines.Average(w => w.P);
                var sure = line.Average(w => w.P);
                var enough = line.Count <= 2 ? ShortSureFrom : SureFrom;
                var keep = sure >= enough && before >= enough ? same >= SameFrom : line.Count > 2 && same >= WordForWord;
                log?.Invoke($"   again {Clock(close[i].Start)}-{Clock(close[i].End)}: {Show(line)} (the same for {same:0%}) -> {(keep ? "kept" : "left out")}");
                if (keep)
                {
                    heardLines.Add((groups[i].Gap, groups[i].Thin, line));
                }
            }
        }

        // Real voices in a language Whisper doesn't know come out twice the same too, as words that sound like the
        // film's ("Occhito ora nelanico"). The audio itself says which language each line is in: it stays if that is
        // the film's, or if the audio isn't sure and nearly every word is a real one.
        if (heardLines.Count > 0)
        {
            var said = await LanguagesAsync(engine, audio, wav, heardLines.Select(h => (h.Line, h.Thin)).ToList(), folder, Part(heardLines.Count * JobClock.Ask), ct).ConfigureAwait(false);
            for (var i = heardLines.Count - 1; i >= 0; i--)
            {
                var line = heardLines[i].Line;
                var strange = vocabulary?.Strangeness(line.Select(w => w.Text)) ?? 0;
                var ours = said[i].Code == language && said[i].P >= 0.5;
                if (!ours && (said[i].Code != language && said[i].P >= 0.8 || strange >= 0.15))
                {
                    log?.Invoke($"   {Clock(line[0].Start)} left out, the audio says {said[i].Code} {said[i].P:0.00}: {Show(line)}");
                    heardLines.RemoveAt(i);
                }
            }
        }

        // The same line in three or more separate silences is what Whisper says over silence ("Grazie a tutti"),
        // not dialogue.
        var invented = heardLines.GroupBy(h => Hallucinations.Key(string.Join(' ', h.Line.Select(w => w.Text))))
            .Where(g => g.Select(h => h.Gap).Distinct().Count() >= 3)
            .Select(g => g.Key)
            .ToHashSet(StringComparer.Ordinal);
        var keptLines = heardLines.Where(h => !invented.Contains(Hallucinations.Key(string.Join(' ', h.Line.Select(w => w.Text))))).ToList();
        foreach (var key in invented)
        {
            log?.Invoke($"heard in many silences, left out: {key}");
        }

        var together = words.Concat(keptLines.SelectMany(h => h.Line)).OrderBy(w => w.Start).ToList();
        if (memory is { Done: false })
        {
            memory.Hits.AddRange(keptLines.Select(h => (h.Gap, h.Thin)).Distinct().Select(h => (slices[h.Gap].Start, slices[h.Gap].End, h.Thin)));
            memory.Done = true;
        }

        if (told is { Count: > 0 } && SubtitleGuide.Missing(lines!, together) is { Count: > 0 } still)
        {
            log?.Invoke($"still nothing in {still.Count} of these places: {Places(still)}");
        }

        return (together, keptLines.Count);
    }

    /// <summary>
    /// Listens to some stretches in one run, each in a window of its own: with several in one, a sentence Whisper
    /// invents over the first goes on over the others, and the real lines among them are lost.
    /// </summary>
    private static async Task<List<List<Word>>> HearAsync(WhisperCppEngine engine, string audio, WavInfo wav, List<(double Start, double End)> stretches, Func<int, bool> thin, string language, bool toEnglish, string work, IProgress<double>? progress, CancellationToken ct)
    {
        if (stretches.Count == 0)
        {
            return new List<List<Word>>();
        }

        var windows = stretches.Select(g => new List<Stretch> { new(g.Start, g.End) }).ToList();
        var folder = Path.Combine(work, "silences-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        try
        {
            var files = windows.Select((_, i) => i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".wav").ToList();
            for (var i = 0; i < windows.Count; i++)
            {
                VoiceWindows.Write(audio, wav, windows[i], Path.Combine(folder, files[i]));
                if (thin(i))
                {
                    WavAudio.WithoutDeep(Path.Combine(folder, files[i]));
                }
            }

            var said = await engine.TranscribeManyAsync(folder, files, language, string.Empty, toEnglish, true, progress, ct).ConfigureAwait(false);
            return said.Select((t, i) => Hallucinations.Remove(Segmenter.Clean(VoiceWindows.Back(t.Words, windows[i])))).ToList();
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private static async Task<List<(string Code, double P)>> LanguagesAsync(WhisperCppEngine engine, string audio, WavInfo wav, List<(List<Word> Words, bool Thin)> lines, string work, IProgress<double>? progress, CancellationToken ct)
    {
        var folder = Path.Combine(work, "silences-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        try
        {
            var files = lines.Select((_, i) => i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".wav").ToList();
            for (var i = 0; i < lines.Count; i++)
            {
                WavAudio.WriteSlice(audio, wav, Math.Max(0, lines[i].Words[0].Start - 0.3), Math.Min(wav.Seconds, lines[i].Words[^1].End + 0.3), Path.Combine(folder, files[i]));
                if (lines[i].Thin)
                {
                    WavAudio.WithoutDeep(Path.Combine(folder, files[i]));
                }
            }

            return await engine.DetectManyAsync(folder, files, ct, progress).ConfigureAwait(false);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private static string Clock(double t) => TimeSpan.FromSeconds(Math.Max(0, t)).ToString(@"h\:mm\:ss", System.Globalization.CultureInfo.InvariantCulture);

    private static string Show(List<Word> line) => line.Count == 0 ? string.Empty : string.Join(' ', line.Select(w => w.Text)) + $" [{line.Average(w => w.P):0.00}]";

    /// <summary>How much of a line was also heard the first time, in the same order.</summary>
    /// <param name="line">The line, as heard the second time.</param>
    /// <param name="before">The words heard the first time.</param>
    /// <returns>0 to 1.</returns>
    public static double Agreement(IReadOnlyList<Word> line, IReadOnlyList<Word> before)
    {
        var a = line.Select(w => Hallucinations.Key(w.Text)).Where(k => k.Length > 0).ToList();
        var b = before.Select(w => Hallucinations.Key(w.Text)).ToList();
        var row = new int[b.Count + 1];
        foreach (var k in a)
        {
            var diagonal = 0;
            for (var j = 1; j <= b.Count; j++)
            {
                var up = row[j];
                row[j] = k == b[j - 1] ? diagonal + 1 : Math.Max(up, row[j - 1]);
                diagonal = up;
            }
        }

        return a.Count == 0 ? 0 : (double)row[b.Count] / a.Count;
    }

    /// <summary>The sentences Whisper was fairly sure of, and that aren't credits or one word over and over.</summary>
    /// <param name="words">The words heard in a gap.</param>
    /// <returns>The words to keep.</returns>
    public static List<Word> Keep(IReadOnlyList<Word> words) => KeepLines(words, null).SelectMany(l => l).ToList();

    /// <summary>The lines heard in a gap that are worth keeping.</summary>
    /// <param name="words">The words heard in a gap.</param>
    /// <param name="vocabulary">Optional words of the language and names: then most words of a line must be in it.</param>
    /// <param name="sureFrom">How sure Whisper must be of a line of three words or more; a shorter one, a little surer.</param>
    /// <returns>One list of words per line kept.</returns>
    public static List<List<Word>> KeepLines(IReadOnlyList<Word> words, Vocabulary? vocabulary, double sureFrom = SureFrom)
    {
        var keep = new List<List<Word>>();
        var cur = new List<Word>();
        void Close()
        {
            if (cur.Count == 0)
            {
                return;
            }

            // What Whisper says over silence, also when stuck on the end of a real line ("Lo schiavo non Grazie a tutti").
            foreach (var tail in Hallucinations.SilencePhrases)
            {
                var n = tail.Split(' ').Length;
                if (cur.Count >= n && Hallucinations.Key(string.Join(' ', cur.Skip(cur.Count - n).Select(w => w.Text))) == tail)
                {
                    cur.RemoveRange(cur.Count - n, n);
                    break;
                }
            }

            if (cur.Count == 0)
            {
                return;
            }

            var text = string.Join(' ', cur.Select(w => w.Text));
            var distinct = cur.Select(w => Hallucinations.Key(w.Text)).Where(k => k.Length > 0).Distinct().Count();
            if (cur.Average(w => w.P) >= (cur.Count <= 2 ? ShortSureFrom : sureFrom) && !Hallucinations.IsNoise(Hallucinations.Key(text)) && !Hallucinations.IsCredit(text) && !Hallucinations.ToAudience(text) && Whole(cur) && (cur.Count < 3 || distinct > 1) && !Repeats(cur) && RealEnough(cur, vocabulary))
            {
                keep.Add(cur);
            }

            cur = new List<Word>();
        }

        foreach (var w in words)
        {
            cur.Add(w);
            var t = w.Text.TrimEnd('"', '»', '”', ')');
            if (t.EndsWith('.') || t.EndsWith('!') || t.EndsWith('?') || t.EndsWith('…'))
            {
                Close();
            }
        }

        Close();
        return keep;
    }

    /// <summary>Whether a line says the same four words or more again and again ("e non è stato un po' di più, e non è
    /// stato un po' di più"): Whisper going round over something it doesn't understand.</summary>
    /// <param name="line">The line.</param>
    /// <returns>True if so.</returns>
    public static bool Repeats(IReadOnlyList<Word> line)
    {
        var keys = line.Select(w => Hallucinations.Key(w.Text)).Where(k => k.Length > 0).ToList();
        for (var i = 0; i + 8 <= keys.Count; i++)
        {
            for (var j = i + 4; j + 4 <= keys.Count; j++)
            {
                if (keys.Skip(i).Take(4).SequenceEqual(keys.Skip(j).Take(4)))
                {
                    return true;
                }
            }
        }

        // Or is made of three words said twice and hardly anything else ("e il suo figlio è il suo figlio"), with no
        // mark between the two: a person who repeats stops to breathe.
        for (var i = 0; i + 6 <= keys.Count && keys.Count == line.Count; i++)
        {
            for (var j = i + 3; j + 3 <= keys.Count; j++)
            {
                if (keys.Count <= 10 && line.Skip(i).Take(j - i).All(w => char.IsLetterOrDigit(w.Text[^1])) && keys.Skip(i).Take(3).SequenceEqual(keys.Skip(j).Take(3)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Nobody waits seconds between two words of a sentence: text spread thin over music is invented.
    private static bool Whole(List<Word> line) => line.Zip(line.Skip(1)).All(p => p.Second.Start - p.First.End <= LongestWait);

    // An invented language heard in a gap ("Acapsa", "Osallaveji") is not the film's: most words must be real ones
    // of the language, or names from the plot.
    private static bool RealEnough(List<Word> line, Vocabulary? vocabulary)
    {
        if (vocabulary is null)
        {
            return true;
        }

        var parts = line.Select(w => w.Text).Where(t => t.Count(char.IsLetter) > 1).ToList();
        return parts.Count > 0 && parts.Sum(vocabulary.Strange) * 2 < parts.Count;
    }

    private static double Voiced(bool[] sound, double frameSeconds, double from, double to)
    {
        var a = Math.Max(0, (int)(from / frameSeconds));
        var b = Math.Min(sound.Length, (int)(to / frameSeconds));
        var n = 0;
        for (var i = a; i < b; i++)
        {
            if (sound[i])
            {
                n++;
            }
        }

        return n * frameSeconds;
    }

    private static double Quietest(float[] energy, double frameSeconds, double from, double to)
    {
        var a = Math.Max(0, (int)(from / frameSeconds));
        var b = Math.Min(energy.Length - 1, (int)(to / frameSeconds));
        if (b <= a)
        {
            return to;
        }

        var best = a;
        for (var i = a; i <= b; i++)
        {
            if (energy[i] < energy[best])
            {
                best = i;
            }
        }

        return best * frameSeconds;
    }
}

/// <summary>Where the first listen of a film found lines in its silences, so a second listen hears only those.</summary>
public sealed class GapMemory
{
    /// <summary>Gets the stretches where lines were found, and whether only without the deep sounds.</summary>
    public List<(double Start, double End, bool Thin)> Hits { get; } = new();

    /// <summary>Gets or sets a value indicating whether the first listen is done.</summary>
    public bool Done { get; set; }
}
