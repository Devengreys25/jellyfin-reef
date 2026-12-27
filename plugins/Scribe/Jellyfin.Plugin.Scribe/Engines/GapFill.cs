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
/// without the deep sounds: a whisper has none, a chant or a rumble over it hardly anything else. Where the middle of
/// the sound, which is what is listened to, has nothing to understand, a voice may be at its sides (a thought, a ghost, a
/// crowd): it is looked for there. What comes back is kept only if Whisper was fairly sure of it, it is not one of the phrases it invents over music, and it comes out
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
    private const double Faint = 0.0015;
    private const double LongestSlice = 28;

    // Where the first listen heard nothing, a line must be surer than usual to be written: a line missing is
    // better than a line invented. Very short lines ("Sì", "Ah!") are what is most often invented, so surer still.
    private const double SureFrom = 0.75;
    private const double ShortSureFrom = 0.85;

    // Shouted over a battle, a real line is heard with less confidence. It is listened to a second time from here,
    // and written only if it then comes out word for word the same.
    private const double WorthAnotherListen = 0.6;
    private const double HardlySure = 0.4;
    private const double WordForWord = 0.95;
    private const double MuchTheSame = 0.8;
    private const double ShortestSound = 1.5;
    private const double LongestWait = 2;

    // Said slowly, or by two people ("Perché non interrompono?" … "Piani dentro altri piani"), when heard clearly.
    private const double LongerWait = 4;
    private const double ClearFrom = 0.8;

    // How much of a line must come out the same the second time.
    private const double SameFrom = 0.66;

    // Most stretches heard again, whatever the film; and for how many of these once more without the deep sounds.
    private const int MostOnCpu = 55;
    private const int MostOnGpu = 135;
    private const int OnceMore = 5;

    // With the second engine: how many of the silences where it wrote no line Whisper hears all the same.
    private const int Others = 9;

    // The deep sounds go when they are most of what is heard, or the second time would be the same as the first.
    private const double MostlyDeep = 0.6;

    /// <summary>The most stretches heard again in a film.</summary>
    /// <param name="engine">whisper.cpp.</param>
    /// <returns>How many.</returns>
    public static int Most(WhisperCppEngine engine) => engine.Instead is not null || engine.Device.StartsWith("gpu", StringComparison.Ordinal) ? MostOnGpu : MostOnCpu;

    /// <summary>The most stretches heard at the sides of the sound.</summary>
    /// <param name="engine">whisper.cpp.</param>
    /// <returns>How many.</returns>
    public static int MostBeside(WhisperCppEngine engine) => Math.Max(1, Most(engine) / OnceMore);

    /// <summary>How loud a film is, moment by moment, as <see cref="Gaps"/> wants it.</summary>
    /// <param name="audio">The film's audio (16 kHz mono WAV).</param>
    /// <returns>One value for each frame.</returns>
    public static float[] Loudness(string audio) => WavAudio.Energy(audio, WavAudio.Read(audio), Frame);

    /// <summary>Where somebody may be whispering in a film. Kept for the last few files: the time left asks for it again and again.</summary>
    /// <param name="audio">The film's audio (16 kHz mono WAV).</param>
    /// <returns>The stretches.</returns>
    public static List<Stretch> WhispersIn(string audio)
    {
        var info = new FileInfo(audio);
        var file = (audio, info.Length, info.LastWriteTimeUtc);
        lock (Whispering)
        {
            if (Whispering.Find(w => w.File == file).Found is not { } found)
            {
                found = Whispers.Find(audio);
                Whispering.Add((file, found));
                if (Whispering.Count > 3)
                {
                    Whispering.RemoveAt(0);
                }
            }

            return found;
        }
    }

    private static readonly List<((string Path, long Length, DateTime Time) File, List<Stretch> Found)> Whispering = [];

    /// <summary>The stretches to hear again: where there is enough sound in the long silences of the text.</summary>
    /// <param name="words">The words heard.</param>
    /// <param name="energy">Loudness of the dialogue audio, one value per <paramref name="frameSeconds"/>.</param>
    /// <param name="frameSeconds">Frame length.</param>
    /// <param name="most">Most stretches: each costs as much as half a minute of film.</param>
    /// <param name="voices">Optional: where there are voices in the film. A voice with nothing written comes first.</param>
    /// <param name="log">Optional: told which silences are left alone, and why.</param>
    /// <param name="told">Optional: where other subtitles of the film have a line and nothing was written, however short.</param>
    /// <param name="nothing">Optional: filled with the silences where there is nothing to hear.</param>
    /// <param name="whispers">Optional: where somebody may be whispering, which the voice detection doesn't hear.</param>
    /// <returns>Start and end of each stretch, at most about 28 s each, in time order.</returns>
    public static List<(double Start, double End)> Gaps(IReadOnlyList<Word> words, float[] energy, double frameSeconds = Frame, int most = MostOnCpu, IReadOnlyList<Stretch>? voices = null, Action<string>? log = null, IReadOnlyList<Stretch>? told = null, List<(double Start, double End)>? nothing = null, IReadOnlyList<Stretch>? whispers = null)
    {
        var sorted = words.OrderBy(w => w.Start).ToList();
        var found = new List<(double Start, double End, double Voiced, double Away)>();
        var quiet = new List<(double Start, double End)>();

        // Frame by frame: whether there is a voice, and whether there is something to hear.
        bool[] There(IReadOnlyList<Stretch>? stretches)
        {
            var there = new bool[energy.Length];
            foreach (var v in stretches ?? [])
            {
                for (var i = Math.Max(0, (int)(v.Start / frameSeconds)); i < Math.Min(energy.Length, (int)(v.End / frameSeconds)); i++)
                {
                    there[i] = energy[i] > Faint;
                }
            }

            return there;
        }

        var voice = There(voices);
        var breath = There(whispers);
        var loud = energy.Select(e => e > Loud).ToArray();
        var sound = energy.Select((_, i) => loud[i] || voice[i] || breath[i]).ToArray();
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

        // Then where there is a voice and no line; two places in five are for what may be a whisper, the quiet ones first (drums and
        // steps sound like one too, but louder), and one in ten for loud moments where no voice was found: on a whole film whispers
        // gave twice as many lines as voices, and these none.
        var places = most - picked.Count;
        var with = found.Where(g => voices is null || Voiced(voice, frameSeconds, g.Start, g.End) >= ShortestSound).ToList();
        var soft = found.Except(with).Where(g => Voiced(breath, frameSeconds, g.Start, g.End) >= ShortestSound)
            .OrderBy(g => Voiced(loud, frameSeconds, g.Start, g.End) >= ShortestSound).ThenBy(g => g.Away).ToList();
        var without = found.Except(with).Except(soft).ToList();
        var spoken = Pick(with, places - Math.Min(soft.Count, places * 2 / 5) - Math.Min(without.Count, places / 10));
        var whispered = soft.Take(places - spoken.Count - Math.Min(without.Count, places / 10)).ToList();
        picked.AddRange(spoken);
        picked.AddRange(whispered);
        picked.AddRange(Pick(without, places - spoken.Count - whispered.Count));
        string Times(IEnumerable<(double Start, double End)> l) => string.Join(", ", l.OrderBy(g => g.Start).Select(g => Clock(g.Start) + "-" + Clock(g.End)));
        if (found.Except(picked).Any())
        {
            log?.Invoke($"left alone, {picked.Count} are already many: {Times(found.Except(picked).Select(g => (g.Start, g.End)))}");
        }

        nothing?.AddRange(quiet);
        if (quiet.Count > 0)
        {
            log?.Invoke($"left alone, nothing to hear: {Times(quiet)}");
        }

        return picked.OrderBy(g => g.Start).Select(g => (g.Start, g.End)).ToList();
    }

    // Lines are missed in the middle of a scene more than in the music between two: nearest to a line first. But a loud
    // scene (a battle, a crowd) can hide minutes of dialogue with no line heard near: a fifth of the stretches is for
    // those, spread over the film (it was a third: on a whole film nothing at all came out of them).
    private static List<(double Start, double End, double Voiced, double Away)> Pick(List<(double Start, double End, double Voiced, double Away)> found, int most)
    {
        var near = found.OrderBy(g => g.Away).ThenByDescending(g => g.Voiced).ToList();
        if (near.Count > most)
        {
            var close = near.Take(most - (most / 5)).ToList();
            var far = near.Skip(close.Count).OrderBy(g => g.Start).ToList();
            var few = most / 5;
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
    /// <param name="sides">Optional: what is at the sides of the sound (16 kHz mono WAV), when <paramref name="audio"/> is only the middle.</param>
    /// <param name="ear">Optional: the second engine. It hears the same moments in a few seconds: a line both write is said, and
    /// where it hears nothing either there is no need to try in other ways.</param>
    public static async Task<(List<Word> Words, int Found)> RunAsync(WhisperCppEngine engine, string audio, List<Word> words, string language, bool toEnglish, string folder, CancellationToken ct, Action<string>? log = null, Vocabulary? vocabulary = null, GapMemory? memory = null, Action<double, double>? work = null, IReadOnlyList<Stretch>? voices = null, IReadOnlyList<Stretch>? lines = null, string? sides = null, ParakeetEngine? ear = null)
    {
        var wav = WavAudio.Read(audio);
        var energy = WavAudio.Energy(audio, wav, Frame);
        var sorted = words.OrderBy(w => w.Start).ToList();
        var heardLines = new List<(int Gap, GapWay Way, List<Word> Line)>();
        var both = new List<(int Gap, GapWay Way, List<Word> Line)>();
        ear = toEnglish || !ParakeetEngine.Knows(language) || memory is { Done: true } ? null : ear;
        sides = sides is not null && File.Exists(sides) ? sides : null;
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

        var nothing = new List<(double Start, double End)>();
        var whispers = known ? [] : WhispersIn(audio);
        var silences = known ? [] : Gaps(words, energy, most: ear is null ? Most(engine) : int.MaxValue, voices: voices, log: log, told: told, nothing: nothing, whispers: whispers);
        var slices = known ? memory!.Hits.Select(h => (h.Start, h.End)).ToList() : silences.ToList();
        double Away((double Start, double End) g) => Math.Min(g.Start - (sorted.LastOrDefault(w => w.Start <= g.Start)?.End ?? 0), (sorted.FirstOrDefault(w => w.Start >= g.End)?.Start ?? wav.Seconds) - g.End);
        bool Written((double Start, double End) g) => told?.Any(l => l.Start < g.End && l.End > g.Start) ?? false;
        double total = ear is null ? silences.Count * JobClock.Gap : silences.Count * JobClock.Scouted, done = 0;
        IProgress<double>? Part(double cost)
        {
            var before = done;
            done += cost;
            return work is null || cost <= 0 ? null : new Straight<double>(p => work(before + (cost * p), Math.Max(total, before + cost)));
        }

        work?.Invoke(0, total);
        List<List<Word>>? other = null;
        if (ear is not null)
        {
            // The second engine hears every silence, in the time Whisper takes for ten: Whisper goes where it wrote a line of the
            // language, and to a few of the others. Of a hundred and thirty silences of a film Whisper alone gave none that was said.
            var all = await HearAsync(engine, audio, sides, silences, _ => GapWay.Middle, language, false, folder, Part(silences.Count * JobClock.Scout), ct, ear).ConfigureAwait(false);
            var likely = Enumerable.Range(0, silences.Count).Where(i => LanguageCheck.Readable(all[i], language, vocabulary)).ToHashSet();
            var few = Enumerable.Range(0, silences.Count).Where(i => !likely.Contains(i))
                .OrderByDescending(i => Written(silences[i])).ThenByDescending(i => all[i].Sum(w => w.Text.Count(char.IsLetter)) >= 4).ThenBy(i => Away(silences[i])).Take(Math.Max(1, Most(engine) / Others)).ToList();
            var chosen = likely.Concat(few).Order().ToList();
            log?.Invoke($"the second engine heard {silences.Count} silences and wrote a line in {likely.Count}: Whisper hears those, and {few.Count} more");
            foreach (var i in Enumerable.Range(0, silences.Count).Except(chosen).Where(i => all[i].Count > 0))
            {
                log?.Invoke($"{Clock(silences[i].Start)}-{Clock(silences[i].End)}: left alone / second engine: {Show(all[i])}");
            }

            slices = chosen.ConvertAll(i => silences[i]);
            other = chosen.ConvertAll(i => all[i]);
        }

        // For the report: what made a silence worth hearing again.
        bool Has(IReadOnlyList<Stretch> there, (double Start, double End) g) => there.Sum(v => Math.Max(0, Math.Min(v.End, g.End) - Math.Max(v.Start, g.Start))) >= ShortestSound;
        string Why((double Start, double End) g) => known ? string.Empty : voices is not null && Has(voices, g) ? " (a voice)" : Has(whispers, g) ? " (a whisper?)" : string.Empty;
        total = done + ((slices.Count + (sides is not null && !known ? ear is null ? JobClock.Beside(slices.Count, MostBeside(engine)) : 2 : 0)) * JobClock.Gap);
        work?.Invoke(done, total);
        GapWay Way(int i) => !known ? GapWay.Middle : memory!.Hits[i].Way == GapWay.Sides && sides is null ? GapWay.Middle : memory.Hits[i].Way;
        var first = await HearAsync(engine, audio, sides, slices, Way, language, toEnglish, folder, Part(slices.Count), ct).ConfigureAwait(false);

        // What Whisper heard somewhere, and the second engine if there is one: a line both wrote needs nothing else.
        List<List<Word>> Take(int gap, GapWay way, List<Word> said, List<Word>? also)
        {
            var kept = new List<List<Word>>();
            foreach (var line in KeepLines(said, vocabulary, also is null ? WorthAnotherListen : HardlySure, also is null ? ShortSureFrom : WorthAnotherListen))
            {
                if (also is not null && Told(line, also))
                {
                    both.Add((gap, way, TwoEars.Join(line, also.Where(w => w.End > line[0].Start - 0.5 && w.Start < line[^1].End + 0.5).ToList(), vocabulary).Words));
                }
                else if (also is not null && Shared(line, also) is { Count: > 0 } part)
                {
                    both.Add((gap, way, part));
                }
                else if (line.Average(w => w.P) >= (line.Count <= 2 ? ShortSureFrom : WorthAnotherListen))
                {
                    kept.Add(line);
                }
            }

            return kept;
        }

        string Heard(int gap, GapWay way, List<List<Word>> kept, List<Word> said, List<Word>? also)
        {
            var sure = both.Where(b => b.Gap == gap && b.Way == way).Select(b => Show(b.Line) + " by both").Concat(kept.Select(Show)).ToList();
            return (sure.Count > 0 ? string.Join(" | ", sure) : "nothing sure (" + Show(said) + ")") + (also is { Count: > 0 } ? " / second engine: " + Show(also) : string.Empty);
        }

        for (var i = 0; i < slices.Count; i++)
        {
            var kept = Take(i, Way(i), first[i], other?[i]);
            log?.Invoke($"{Clock(slices[i].Start)}-{Clock(slices[i].End)}{Why(slices[i])}: " + Heard(i, Way(i), kept, first[i], other?[i]));
            heardLines.AddRange(kept.Select(l => (i, Way(i), l)));
        }

        bool Open(int gap) => heardLines.All(h => h.Gap != gap) && both.All(b => b.Gap != gap);

        // Before trying in another way, which costs half a minute of film each time, the second engine listens there in a moment:
        // where it hears no word there is nothing to try.
        async Task<(List<(double Start, double End)> There, List<List<Word>>? Also)> Scout(List<(double Start, double End)> places, GapWay way, string how)
        {
            if (ear is null || places.Count == 0)
            {
                return (places, null);
            }

            var also = await HearAsync(engine, audio, sides, places, _ => way, language, false, folder, null, ct, ear).ConfigureAwait(false);
            var there = Enumerable.Range(0, places.Count).Where(i => LanguageCheck.Readable(also[i], language, vocabulary)).ToList();
            if (there.Count < places.Count)
            {
                log?.Invoke($"   {how}, the second engine hears no line: {string.Join(", ", places.Where((_, i) => !there.Contains(i)).Select(g => Clock(g.Start) + "-" + Clock(g.End)))}");
            }

            return (there.Select(i => places[i]).ToList(), there.Select(i => also[i]).ToList());
        }

        // A voice, nothing understood, and deep sounds over it: once more without them, nearest to other lines first. With the second
        // engine, which listens first, all of these silences; Whisper alone tries as many as there is time for.
        var most = Math.Max(1, Most(engine) / OnceMore);
        var under = known ? [] : silences.Where(g => slices.IndexOf(g) is var i && (i < 0 || Open(i)))
            .Where(g => voices is null || Written(g) || Has(voices, g) || Has(whispers, g))
            .Where(g => WavAudio.Deep(audio, wav, g.Start, g.End, Frame) is var (deep, thin) && deep >= MostlyDeep && Voiced(thin.Select(e => e > Whispered).ToArray(), Frame, 0, g.End - g.Start) >= ShortestSound)
            .OrderBy(Away).Take(ear is null ? most : int.MaxValue).OrderBy(g => g.Start).ToList();
        (under, var alsoThin) = await Scout(under, GapWay.Thin, "without the deep sounds").ConfigureAwait(false);
        (under, alsoThin) = (under.Take(most).ToList(), alsoThin?.Take(most).ToList());
        total = Math.Max(total, done + (under.Count * JobClock.Gap));
        var thinly = await HearAsync(engine, audio, sides, under, _ => GapWay.Thin, language, toEnglish, folder, Part(under.Count), ct).ConfigureAwait(false);
        for (var k = 0; k < under.Count; k++)
        {
            var at = slices.IndexOf(under[k]);
            if (at < 0)
            {
                at = slices.Count;
                slices.Add(under[k]);
            }

            var kept = Take(at, GapWay.Thin, thinly[k], alsoThin?[k]);
            log?.Invoke($"   without the deep sounds {Clock(under[k].Start)}-{Clock(under[k].End)}: " + Heard(at, GapWay.Thin, kept, thinly[k], alsoThin?[k]));
            heardLines.AddRange(kept.Select(l => (at, GapWay.Thin, l)));
        }

        // Nothing in the middle of the sound, or nothing to understand: is there a voice at its sides?
        if (sides is not null && !known)
        {
            var open = nothing.Concat(silences.Where(g => slices.IndexOf(g) is var i && (i < 0 || Open(i)))).OrderBy(g => g.Start).ToList();
            var (beside, alsoBeside) = await Scout(await BesideAsync(engine, sides, open, sorted, MostBeside(engine), folder, log, ct).ConfigureAwait(false), GapWay.Sides, "at the sides").ConfigureAwait(false);
            total = Math.Max(total, done + (beside.Count * JobClock.Gap));
            var aside = await HearAsync(engine, audio, sides, beside, _ => GapWay.Sides, language, toEnglish, folder, Part(beside.Count), ct).ConfigureAwait(false);
            for (var k = 0; k < beside.Count; k++)
            {
                var kept = Take(slices.Count, GapWay.Sides, aside[k], alsoBeside?[k]);
                log?.Invoke($"   at the sides {Clock(beside[k].Start)}-{Clock(beside[k].End)}: " + Heard(slices.Count, GapWay.Sides, kept, aside[k], alsoBeside?[k]));
                heardLines.AddRange(kept.Select(l => (slices.Count, GapWay.Sides, l)));
                slices.Add(beside[k]);
            }
        }
        else if (!known)
        {
            log?.Invoke("the sides of the sound: none to listen to (the audio has one channel, or they couldn't be read)");
        }

        heardLines = heardLines.OrderBy(h => h.Gap).ThenBy(h => h.Line[0].Start).ToList();

        // Heard twice the same way: each line found is listened to once more, on its own and cut a little differently.
        // What is really said comes out again; what Whisper invents over music changes with the slightest change.
        var groups = new List<(int Gap, GapWay Way, List<Word> Lines)>();
        foreach (var (gap, way, line) in heardLines)
        {
            if (groups.Count > 0 && groups[^1].Gap == gap && line[0].Start - groups[^1].Lines[^1].End < 2)
            {
                groups[^1].Lines.AddRange(line);
            }
            else
            {
                groups.Add((gap, way, line.ToList()));
            }
        }

        var close = groups.Select(g => (
            Start: Math.Max(g.Lines[0].Start - 1, sorted.LastOrDefault(w => w.Start <= g.Lines[0].Start)?.End + 0.1 ?? 0),
            End: Math.Min(g.Lines[^1].End + 1, sorted.FirstOrDefault(w => w.Start >= g.Lines[^1].End)?.Start - 0.1 ?? wav.Seconds))).ToList();
        total = Math.Max(total, done + (close.Count * (1 + JobClock.Ask)));
        var second = await HearAsync(engine, audio, sides, close, i => groups[i].Way, language, toEnglish, folder, Part(close.Count), ct).ConfigureAwait(false);
        heardLines.Clear();
        List<List<Word>> Same(int i, List<Word> heard, string how, (double Start, double End) where)
        {
            var kept = new List<List<Word>>();
            var lines = KeepLines(heard, vocabulary, WorthAnotherListen, WorthAnotherListen);
            foreach (var line in lines)
            {
                var before = groups[i].Lines.Average(w => w.P);
                var same = Agreement(line, groups[i].Lines);
                var keep = Confirmed(line, groups[i].Lines, same, vocabulary);

                // Written twice this time, much the same, and once the first: Whisper repeats itself when the clip is longer
                // than the line. The one more like the first time stays.
                if (keep && kept.FindIndex(l => Agreement(line, l) >= MuchTheSame) is >= 0 and var twin && Agreement([.. kept.SelectMany(l => l), .. line], groups[i].Lines) < MuchTheSame)
                {
                    keep = same > Agreement(kept[twin], groups[i].Lines);
                    if (keep)
                    {
                        kept.RemoveAt(twin);
                    }
                }

                log?.Invoke($"   {how} {Clock(where.Start)}-{Clock(where.End)}: {Show(line)} (the same for {same:0%}) -> {(keep ? "kept" : "left out")}");
                if (keep)
                {
                    kept.Add(line);
                }
            }

            if (lines.Count == 0)
            {
                log?.Invoke($"   {how} {Clock(where.Start)}-{Clock(where.End)}: nothing sure ({Show(heard)}), it was {Show(groups[i].Lines)}");
            }

            return kept;
        }

        var found = Enumerable.Range(0, groups.Count).Select(i => Same(i, second[i], "again", close[i])).ToList();

        // Cut out on its own, a line heard clearly can be lost: in half a minute of film Whisper's times are now and then
        // seconds off. Those are heard once more in all of their silence, cut elsewhere: all the lines lost in one
        // silence together, since what comes back holds them all.
        var lost = new List<int>();
        for (var i = 0; i < groups.Count; i++)
        {
            if (found[i].Count == 0 && KeepLines(second[i], vocabulary, WorthAnotherListen).Count == 0
                && groups[i].Lines.Average(w => w.P) >= (groups[i].Lines.Count <= 2 ? ShortSureFrom : SureFrom))
            {
                if (lost.Count > 0 && groups[lost[^1]].Gap == groups[i].Gap && groups[lost[^1]].Way == groups[i].Way)
                {
                    groups[lost[^1]].Lines.AddRange(groups[i].Lines);
                    groups[i].Lines.Clear();
                }
                else
                {
                    lost.Add(i);
                }
            }
        }

        var wide = lost.Select(i =>
        {
            var (start, end) = slices[groups[i].Gap];
            var from = Math.Max(start - 1.5, sorted.LastOrDefault(w => w.Start <= start)?.End + 0.05 ?? 0);
            var to = Math.Min(end + 1.5, sorted.FirstOrDefault(w => w.Start >= end)?.Start - 0.05 ?? wav.Seconds);
            return (Start: start - from >= 0.5 ? from : Math.Max(from, Math.Min(start + 0.6, groups[i].Lines[0].Start - 1)), End: Math.Min(to, from + LongestSlice + 1));
        }).ToList();
        total = Math.Max(total, done + wide.Count + (groups.Count * engine.AskCost));
        var third = await HearAsync(engine, audio, sides, wide, k => groups[lost[k]].Way, language, toEnglish, folder, Part(wide.Count), ct).ConfigureAwait(false);
        for (var k = 0; k < lost.Count; k++)
        {
            found[lost[k]] = Same(lost[k], third[k], "once more", wide[k]);
        }

        for (var i = 0; i < groups.Count; i++)
        {
            heardLines.AddRange(Better(groups[i].Lines, found[i], vocabulary).Select(l => (groups[i].Gap, groups[i].Way, l)));
        }

        // Real voices in a language Whisper doesn't know come out twice the same too, as words that sound like the
        // film's ("Occhito ora nelanico"). The audio itself says which language each line is in: it stays if that is
        // the film's, or if the audio isn't sure and nearly every word is a real one.
        if (heardLines.Count > 0)
        {
            var said = await LanguagesAsync(engine, audio, sides, heardLines.Select(h => (h.Line, h.Way)).ToList(), folder, Part(heardLines.Count * engine.AskCost), ct).ConfigureAwait(false);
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

        heardLines.AddRange(both);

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

        var together = Together(words, keptLines.Select(h => h.Line).ToList(), log);
        if (memory is { Done: false })
        {
            memory.Hits.AddRange(keptLines.Select(h => (h.Gap, h.Way)).Distinct().Select(h => (slices[h.Gap].Start, slices[h.Gap].End, h.Way)));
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
    private static async Task<List<List<Word>>> HearAsync(WhisperCppEngine engine, string audio, string? sides, List<(double Start, double End)> stretches, Func<int, GapWay> way, string language, bool toEnglish, string work, IProgress<double>? progress, CancellationToken ct, ParakeetEngine? ear = null)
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
                var source = way(i) == GapWay.Sides ? sides! : audio;
                VoiceWindows.Write(source, WavAudio.Read(source), windows[i], Path.Combine(folder, files[i]));
                if (way(i) == GapWay.Thin)
                {
                    WavAudio.WithoutDeep(Path.Combine(folder, files[i]));
                }
            }

            var said = ear is not null ? await ear.HearAsync(folder, files, language, engine.Memory, progress, ct).ConfigureAwait(false)
                : await engine.TranscribeManyAsync(folder, files, language, string.Empty, toEnglish, true, progress, ct).ConfigureAwait(false);
            return said.Select((t, i) => Hallucinations.Remove(Segmenter.Clean(VoiceWindows.Back(t.Words, windows[i])))).ToList();
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private static async Task<List<(string Code, double P)>> LanguagesAsync(WhisperCppEngine engine, string audio, string? sides, List<(List<Word> Words, GapWay Way)> lines, string work, IProgress<double>? progress, CancellationToken ct)
    {
        var folder = Path.Combine(work, "silences-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        try
        {
            var files = lines.Select((_, i) => i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".wav").ToList();
            for (var i = 0; i < lines.Count; i++)
            {
                var source = lines[i].Way == GapWay.Sides ? sides! : audio;
                var wav = WavAudio.Read(source);
                WavAudio.WriteSlice(source, wav, Math.Max(0, lines[i].Words[0].Start - 0.3), Math.Min(wav.Seconds, lines[i].Words[^1].End + 0.3), Path.Combine(folder, files[i]));
                if (lines[i].Way == GapWay.Thin)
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

    /// <summary>
    /// Whether a line heard again is the one heard before, and really said. Clearly heard both times, most of it is the
    /// same; not so clearly, it is word for word the same. A line of a word or two comes out by chance more easily: two
    /// words, the very same both times and the first time clearly ("Faccio io.", "Quanti danni?"), are enough. And a longer
    /// one, all real words, may be clear once and less so the other time ("Che sta accadendo, madre?").
    /// </summary>
    /// <param name="line">The line heard again.</param>
    /// <param name="before">What was heard there the first time.</param>
    /// <param name="same">How much of it is the same.</param>
    /// <param name="vocabulary">Optional words of the language and names.</param>
    /// <returns>True to write it.</returns>
    public static bool Confirmed(List<Word> line, List<Word> before, double same, Vocabulary? vocabulary)
    {
        var first = before.Count == 0 ? 0 : before.Average(w => w.P);
        var sure = line.Average(w => w.P);
        if (line.Count <= 2)
        {
            return (sure >= ShortSureFrom && first >= ShortSureFrom && same >= SameFrom)
                || (line.Count == 2 && first >= ShortSureFrom && sure >= WorthAnotherListen && same >= WordForWord && line.Sum(w => w.Text.Count(char.IsLetter)) >= 7);
        }

        return (sure >= SureFrom && first >= SureFrom && same >= SameFrom) || same >= WordForWord
            || (line.Count >= 4 && same >= SameFrom && (sure + first) / 2 >= SureFrom && vocabulary is not null
                && vocabulary.Strangeness(line.Concat(before).Select(w => w.Text)) == 0);
    }

    /// <summary>Whether the second engine heard a line too: three words of it at least, or two that aren't little ones, and most of it.</summary>
    /// <param name="line">The line.</param>
    /// <param name="also">What the second engine heard there.</param>
    /// <returns>True if so: two engines don't invent the same words.</returns>
    public static bool Told(List<Word> line, List<Word> also)
        => line.Count >= 2 && Agreement(line, also) >= SameFrom && line.Where(w => also.Any(o => Hallucinations.Key(o.Text) == Hallucinations.Key(w.Text))).ToList() is var same
            && same.Count >= 2 && same.Sum(w => w.Text.Count(char.IsLetter)) >= (same.Count == 2 ? 8 : 7) && also.Average(w => w.P) >= HardlySure;

    /// <summary>The part of a line the second engine wrote too, word for word, up to the end of it or to a mark: four words or more in
    /// a row ("Se la destra con il freno tornerà presto, sta tranquilla" and "Sate strangoli tornerà presto. Sta tranquilla"). Or all
    /// of a short one, when that is all it wrote ("Cosa c'è?").</summary>
    /// <param name="line">The line.</param>
    /// <param name="also">What the second engine heard there.</param>
    /// <returns>The words, or none.</returns>
    public static List<Word> Shared(List<Word> line, List<Word> also)
    {
        var a = line.ConvertAll(w => Hallucinations.Key(w.Text));
        var b = also.ConvertAll(w => Hallucinations.Key(w.Text));
        int Letters(IEnumerable<string> l) => l.Sum(t => t.Count(char.IsLetter));
        if (a.SequenceEqual(b))
        {
            return Letters(a) >= 5 && !Hallucinations.IsNoise(string.Join(' ', a)) && (line.Average(w => w.P) + also.Average(w => w.P)) / 2 >= WorthAnotherListen ? line : [];
        }

        for (var n = Math.Min(a.Count, b.Count); n >= 4; n--)
        {
            for (var i = a.Count - n; i >= 0; i--)
            {
                var part = line.GetRange(i, n);
                if ((i + n == a.Count || !char.IsLetterOrDigit(part[^1].Text[^1])) && Letters(a.GetRange(i, n)) >= 15
                    && Enumerable.Range(0, b.Count - n + 1).Any(j => a.GetRange(i, n).SequenceEqual(b.GetRange(j, n))))
                {
                    return part;
                }
            }
        }

        return [];
    }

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
    /// <param name="shortFrom">How sure it must be of a line of a word or two.</param>
    /// <returns>One list of words per line kept.</returns>
    public static List<List<Word>> KeepLines(IReadOnlyList<Word> words, Vocabulary? vocabulary, double sureFrom = SureFrom, double shortFrom = ShortSureFrom)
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
            if (cur.Average(w => w.P) >= (cur.Count <= 2 ? shortFrom : sureFrom) && !Hallucinations.IsNoise(Hallucinations.Key(text)) && !Hallucinations.IsCredit(text) && !Hallucinations.ToAudience(text) && Whole(cur) && (cur.Count < 3 || distinct > 1) && !Repeats(cur) && RealEnough(cur, vocabulary))
            {
                keep.Add(cur);
            }

            cur = new List<Word>();
        }

        foreach (var w in words)
        {
            // Said slowly, with a long breath after a comma ("Ora che puoi vedere il nostro passato," … "puoi vedere il tuo
            // futuro"): two halves, each a line of its own.
            if (cur.Count >= 3 && cur[^1].Text.EndsWith(',') && w.Start - cur[^1].End > LongestWait && !Whole([.. cur, w]))
            {
                Close();
            }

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
    private static bool Whole(List<Word> line) => line.Zip(line.Skip(1)).All(p => p.Second.Start - p.First.End <= (line.Count >= 4 && line.Average(w => w.P) >= ClearFrom ? LongerWait : LongestWait));

    /// <summary>
    /// Of a line heard twice, much the same: the time its words are real ones ("Salvami da questi inetti", not "Saldomi"),
    /// or, when both are, the one with its marks, or heard much more clearly. When each has something the other hasn't
    /// (one the marks, the other a word that exists, or the end of one cut short), the best of the two.
    /// </summary>
    /// <param name="before">What was heard first.</param>
    /// <param name="after">The lines kept of what was heard again.</param>
    /// <param name="vocabulary">Words of the language and names of the film.</param>
    /// <returns>The lines to write.</returns>
    public static List<List<Word>> Better(List<Word> before, List<List<Word>> after, Vocabulary? vocabulary)
    {
        var again = after.SelectMany(l => l).ToList();
        if (again.Count == 0 || vocabulary is null || Math.Min(Agreement(before, again), Agreement(again, before)) < SameFrom)
        {
            return after;
        }

        static int Marks(List<Word> l) => l.Count(w => w.Text.Length > 0 && !char.IsLetterOrDigit(w.Text[^1]));
        static double Sure(List<Word> l) => l.Average(w => w.P);
        after = after.Select(l => Mended(l, before, vocabulary)).ToList();
        again = after.SelectMany(l => l).ToList();
        var (a, b) = (vocabulary.Strangeness(before.Select(w => w.Text)), vocabulary.Strangeness(again.Select(w => w.Text)));
        return a < b - 0.01 || (Math.Abs(a - b) <= 0.01 && (Marks(before) > Marks(again) || (Marks(before) == Marks(again) && before.Count >= again.Count && Sure(before) >= Sure(again) + 0.1))) ? [before] : after;
    }

    // A line with the words that don't exist, or are cut short, as they were heard the other time.
    private static List<Word> Mended(List<Word> line, List<Word> other, Vocabulary vocabulary)
    {
        var a = line.Select(w => Hallucinations.Key(w.Text)).ToList();
        var b = other.Select(w => Hallucinations.Key(w.Text)).ToList();
        var pairs = Pairs(a, b);
        var result = line.ToList();
        for (var i = 0; i < line.Count; i++)
        {
            // Its place in the other hearing: between the words around it that are the same.
            var left = pairs.FindLastIndex(p => p.A < i);
            var right = pairs.FindIndex(p => p.A > i);
            if (pairs.Any(p => p.A == i) || (left < 0 && right < 0))
            {
                continue;
            }

            var (fromA, fromB) = left < 0 ? (-1, right < 0 ? -1 : pairs[right].B - pairs[right].A - 1) : pairs[left];
            var (toA, toB) = right < 0 ? (line.Count, fromB + line.Count - fromA) : pairs[right];
            var k = fromB + i - fromA;
            if (toA - fromA != toB - fromB || k < 0 || k >= other.Count || b[k].Length < 3)
            {
                continue;
            }

            var cut = vocabulary.Strange(line[i].Text) > 0 && a[i].Length >= 3 && b[k].Length > a[i].Length && b[k].StartsWith(a[i], StringComparison.Ordinal) && i == line.Count - 1;
            if (cut || vocabulary.Strange(line[i].Text) > vocabulary.Strange(other[k].Text) + 0.4)
            {
                static string Core(string t) => t.Trim('.', ',', '!', '?', ';', ':', '"', '«', '»', '…', '“', '”', '(', ')');
                var word = Core(other[k].Text);
                if (Core(line[i].Text) is { Length: > 0 } old && char.IsUpper(old[0]) && word.Length > 0 && i == 0)
                {
                    word = char.ToUpperInvariant(word[0]) + word[1..];
                }

                result[i] = line[i] with { Text = Core(line[i].Text) is { Length: > 0 } core ? line[i].Text.Replace(core, word, StringComparison.Ordinal) : other[k].Text };
            }
        }

        return result;
    }

    // The words two hearings have in common, in the same order: their places in one and in the other.
    private static List<(int A, int B)> Pairs(List<string> a, List<string> b)
    {
        var best = new int[a.Count + 1, b.Count + 1];
        for (var i = a.Count - 1; i >= 0; i--)
        {
            for (var j = b.Count - 1; j >= 0; j--)
            {
                best[i, j] = a[i].Length > 0 && a[i] == b[j] ? best[i + 1, j + 1] + 1 : Math.Max(best[i + 1, j], best[i, j + 1]);
            }
        }

        var pairs = new List<(int A, int B)>();
        for (int i = 0, j = 0; i < a.Count && j < b.Count;)
        {
            if (a[i].Length > 0 && a[i] == b[j])
            {
                pairs.Add((i++, j++));
            }
            else if (best[i + 1, j] >= best[i, j + 1])
            {
                i++;
            }
            else
            {
                j++;
            }
        }

        return pairs;
    }

    /// <summary>
    /// The words with the lines found, once each: what Whisper wrote seconds away from where it was said, or half of it,
    /// goes when the line is heard in its place ("…di decalitri." and then "38 milioni di decalitri.").
    /// </summary>
    /// <param name="words">The words heard the first time.</param>
    /// <param name="lines">The lines found in the silences.</param>
    /// <param name="log">Optional log.</param>
    /// <returns>All of them, in time order.</returns>
    public static List<Word> Together(IReadOnlyList<Word> words, IReadOnlyList<List<Word>> lines, Action<string>? log = null)
    {
        var film = words.OrderBy(w => w.Start).ToList();
        var found = new List<List<Word>>();

        // Words with a time by guess, among others whose time is known: only Whisper wrote them, and it may be far off.
        var timed = film.Exists(w => w.Exact);
        bool Guessed(List<Word> l) => timed && !l.Exists(w => w.Exact);
        static string Sound(List<Word> l) => GlossaryFixer.Sound(Hallucinations.Key(string.Join(' ', l.Select(w => w.Text)))).Replace(" ", string.Empty, StringComparison.Ordinal);
        foreach (var line in lines.Where(l => l.Count > 0).OrderBy(l => l[0].Start))
        {
            var twice = false;
            foreach (var near in new[] { Before(film, line[0].Start), After(film, line[^1].End) })
            {
                if (near.Count == 0)
                {
                    continue;
                }

                var away = Math.Max(line[0].Start - near[^1].End, near[0].Start - line[^1].End);
                var inside = Agreement(near, line);
                var sure = near.Average(w => w.P);
                var better = line.Average(w => w.P) > sure;
                var equal = inside >= 0.99 && Agreement(line, near) >= 0.99;
                var alike = near.Count >= 2 && away < 40 && Guessed(near) && Sound(near) is { Length: >= 10 } x && Sound(line) is var y && y.Length >= x.Length && GlossaryFixer.Similarity(x, y[^x.Length..]) >= SoundsTheSame;
                if (alike || (equal ? near.Count >= 2 && (sure < ClearlyThere || Guessed(near)) && away < 60
                    : (inside >= 0.99 && line.Count > near.Count && (near.Count >= 2 || sure < 0.5) && away < 10) || (inside >= SameFrom && near.Count >= 3 && better && sure < ClearlyThere && away < 10)))
                {
                    // With the words of it that Whisper had put further back, on their own ("38" … "milioni di decalitri.").
                    var first = film.IndexOf(near[0]);
                    var said = line.Select(w => Hallucinations.Key(w.Text)).ToList();
                    for (var at = said.IndexOf(Hallucinations.Key(near[0].Text)) - 1; at >= 0 && first > 0 && !SentenceMarks.Ends(film[first - 1].Text) && Hallucinations.Key(film[first - 1].Text) == said[at]; at--)
                    {
                        near.Insert(0, film[--first]);
                    }

                    log?.Invoke($"   {Clock(near[0].Start)} {Show(near)} is the line heard at {Clock(line[0].Start)}, written once");
                    film.RemoveAll(near.Contains);
                }
                else if (!equal && line.Count >= 2 && line.Count < near.Count && away < 3 && Agreement(line, near) >= 0.99)
                {
                    log?.Invoke($"   {Clock(line[0].Start)} {Show(line)} is already in the line beside it");
                    twice = true;
                    break;
                }
            }

            if (!twice)
            {
                found.Add(line);
            }
        }

        return film.Concat(found.SelectMany(l => SentenceMarks.Close(l, null, film.FirstOrDefault(w => w.Start >= l[^1].Start)))).OrderBy(w => w.Start).ToList();
    }

    // Heard at least this clearly, a line is where it was said, also when it is said again.
    private const double ClearlyThere = 0.85;

    // Two lines this much alike by ear are one heard twice ("Tutto bene, Atreides" and "Ti sei battuto bene, Atreides").
    private const double SoundsTheSame = 0.7;

    // The sentence that ends before a moment, and the one that starts after it.
    private static List<Word> Before(List<Word> film, double time)
    {
        var near = new List<Word>();
        for (var i = film.FindLastIndex(w => w.Start <= time); i >= 0 && near.Count < 14; i--)
        {
            if (near.Count > 0 && (SentenceMarks.Ends(film[i].Text) || near[0].Start - film[i].End > Segmenter.LongestStray))
            {
                break;
            }

            near.Insert(0, film[i]);
        }

        return near;
    }

    private static List<Word> After(List<Word> film, double time)
    {
        var near = new List<Word>();
        for (var i = film.FindIndex(w => w.Start >= time - 0.05); i >= 0 && i < film.Count && near.Count < 14; i++)
        {
            if (near.Count > 0 && (SentenceMarks.Ends(near[^1].Text) || film[i].Start - near[^1].End > Segmenter.LongestStray))
            {
                break;
            }

            near.Add(film[i]);
        }

        return near;
    }

    // Where there is a voice at the sides of the sound, among some silences: nearest to other lines first.
    private static async Task<List<(double Start, double End)>> BesideAsync(WhisperCppEngine engine, string sides, List<(double Start, double End)> silences, List<Word> sorted, int most, string work, Action<string>? log, CancellationToken ct)
    {
        var wav = WavAudio.Read(sides);
        var energy = WavAudio.Energy(sides, wav, Frame);
        var sound = energy.Select(e => e > Faint).ToArray();
        var parts = silences.SelectMany(g => Sounds(sound, Frame, g.Start, g.End)).Where(g => g.End - g.Start >= ShortestSound).ToList();
        if (parts.Count == 0)
        {
            log?.Invoke($"the sides of the sound: nothing to hear in {silences.Count} silences" + (energy.Any(e => e > Faint) ? string.Empty : " (nor anywhere: the two sides are the same)"));
            return [];
        }

        var whispers = Whispers.Find(sides);

        var folder = Path.Combine(work, "sides-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        try
        {
            // The voice detection goes over all of them in one run, in files of at most twenty minutes.
            const double Between = 1;
            var files = new List<List<(double Start, double End)>> { new() };
            foreach (var part in parts)
            {
                if (files[^1].Count > 0 && files[^1].Sum(x => x.End - x.Start + Between) + part.End - part.Start > 1200)
                {
                    files.Add([]);
                }

                files[^1].Add(part);
            }

            string Name(int i) => i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".wav";
            for (var i = 0; i < files.Count; i++)
            {
                WavAudio.WriteParts(sides, wav, files[i], Between, Path.Combine(folder, Name(i)));
            }

            var found = await engine.VoicesAsync(folder, files.Select((_, i) => Name(i)).ToList(), ct).ConfigureAwait(false);
            var places = new List<(double Start, double End, double Voiced, double Away)>();
            for (var i = 0; i < files.Count; i++)
            {
                double at = 0;
                foreach (var (start, end) in files[i])
                {
                    var here = VoiceWindows.Merge((found?[i].Voices ?? []).Select(v => new Stretch(Math.Max(v.Start, at) - at + start, Math.Min(v.End, at + end - start) - at + start))
                        .Concat(whispers.Select(v => new Stretch(Math.Max(v.Start, start), Math.Min(v.End, end)))).Where(v => v.End - v.Start > 0.1).OrderBy(v => v.Start));
                    at += end - start + Between;
                    for (var from = here.Count > 0 ? here[0].Start : end; here.Count > 0 && from < here[^1].End - 0.3;)
                    {
                        // As long as a window at most, cut at the end of a voice.
                        var some = here.Where(v => v.End > from && v.End - from <= LongestSlice - 1).ToList();
                        var to = some.Count > 0 ? some[^1].End : from + LongestSlice - 1;
                        var voiced = here.Sum(v => Math.Max(0, Math.Min(v.End, to) - Math.Max(v.Start, from)));
                        if (voiced >= 1)
                        {
                            var a = Math.Max(start, from - 0.4);
                            var b = Math.Min(end, to + 0.4);
                            places.Add((a, b, voiced, Math.Min(a - (sorted.LastOrDefault(w => w.Start <= a)?.End ?? 0), (sorted.FirstOrDefault(w => w.Start >= b)?.Start ?? wav.Seconds) - b)));
                        }

                        from = here.Where(v => v.Start >= to - 0.01).Select(v => v.Start).DefaultIfEmpty(double.MaxValue).First();
                    }
                }
            }

            log?.Invoke($"the sides of the sound: {places.Count} places with a voice or a whisper in {silences.Count} silences" + (places.Count > most ? $", the {most} nearest to other lines heard" : string.Empty));
            return Pick(places, most).OrderBy(g => g.Start).Select(g => (g.Start, g.End)).ToList();
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    // An invented language heard in a gap ("Acapsa", "Osallaveji") is not the film's: most words must be real ones
    // of the language, or names from the plot.
    private static bool RealEnough(List<Word> line, Vocabulary? vocabulary)
    {
        if (vocabulary is null)
        {
            return true;
        }

        // "Oh, come on." over a sigh, in a film that isn't in English.
        var parts = line.Select(w => w.Text).Where(t => t.Count(char.IsLetter) > 1).ToList();
        return parts.Count > 0 && !(line.Count <= 5 && parts.Any(vocabulary.English)) && parts.Sum(vocabulary.Strange) * 2 < parts.Count;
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

/// <summary>How a silence is heard again.</summary>
public enum GapWay
{
    /// <summary>The audio listened to for the whole film: the dialogue only, or all of it.</summary>
    Middle,

    /// <summary>The same without the deep sounds.</summary>
    Thin,

    /// <summary>What is at the sides of the sound.</summary>
    Sides,
}

/// <summary>Where the first listen of a film found lines in its silences, so a second listen hears only those.</summary>
public sealed class GapMemory
{
    /// <summary>Gets the stretches where lines were found, and how they were heard.</summary>
    public List<(double Start, double End, GapWay Way)> Hits { get; } = new();

    /// <summary>Gets or sets a value indicating whether the first listen is done.</summary>
    public bool Done { get; set; }
}
