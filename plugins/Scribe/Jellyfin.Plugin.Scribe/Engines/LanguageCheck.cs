using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Engines;

/// <summary>A stretch of the film spoken in another language.</summary>
/// <param name="Start">Start, in seconds.</param>
/// <param name="End">End, in seconds.</param>
/// <param name="Language">The language heard there, or empty if Whisper couldn't tell.</param>
public sealed record ForeignStretch(double Start, double End, string Language);

/// <summary>What the check found and did.</summary>
/// <param name="Words">The words to keep (stretches in another language taken out, recovered ones put back).</param>
/// <param name="Foreign">Stretches in another language.</param>
/// <param name="Recovered">Stretches written in the wrong language and heard again correctly.</param>
public sealed record LanguageCheckResult(List<Word> Words, List<ForeignStretch> Foreign, int Recovered);

/// <summary>
/// Finds the stretches of a film where Whisper wrote another language, or was very unsure, and asks the audio itself
/// which language is spoken there. Measured on real speech: forced to English, Whisper still writes a French scene
/// in French (and very sure of it), may go on in French over the English that follows, and invents text over a
/// language it doesn't know. So: written in another language or very unsure, then the audio decides:
/// the film's language (Whisper was dragged along: listen again from scratch) or another one (mark it).
/// </summary>
public static class LanguageCheck
{
    private const double UnsureBelow = 0.5;

    // Heard again, a stretch counts as recovered only if Whisper is fairly sure: on real speech it was 0.8-0.9,
    // on reversed speech (like an invented language) it made up an English-sounding line at 0.6.
    private const double RecoveredFrom = 0.7;
    private const int MostChecks = 200;

    /// <summary>Checks the words of a film.</summary>
    /// <param name="engine">whisper.cpp, to detect and listen again.</param>
    /// <param name="audio">The film's audio (16 kHz mono WAV).</param>
    /// <param name="words">The words heard.</param>
    /// <param name="spoken">The film's language.</param>
    /// <param name="written">The language the words should be in (the spoken one, or English when translating).</param>
    /// <param name="mark">Take stretches in other languages out (to mark them); otherwise only recover the dragged ones.</param>
    /// <param name="work">A folder for the short slices.</param>
    /// <param name="ct">Cancellation.</param>
    /// <param name="log">Optional log of each decision.</param>
    /// <param name="known">Optional words of the written language, so real lines are never taken for invented ones.</param>
    /// <returns>What was found.</returns>
    public static async Task<LanguageCheckResult> RunAsync(WhisperCppEngine engine, string audio, List<Word> words, string spoken, string written, bool mark, string work, CancellationToken ct, Action<string>? log = null, IReadOnlyDictionary<string, int>? known = null)
    {
        var wav = WavAudio.Read(audio);
        var keep = words.ToList();
        var foreign = new List<ForeignStretch>();
        var recovered = 0;

        // A long stretch can hold more than one thing (a scene in another language, then dialogue dragged along):
        // ask about blocks of whole sentences, at most about 8 seconds each; longer where every sentence is clearly
        // written in the same other language, since each question costs as much as half a minute of film.
        var questions = Suspicious(words, written, known)
            .SelectMany(s => Join(Blocks(words.Where(w => Within(w, s.Start, s.End)).ToList(), 8), words, written))
            .Take(MostChecks)
            .Select(b => new Question(b.Start, b.End, words, written, known, wav.Seconds))
            .ToList();
        if (questions.Count == 0)
        {
            return new LanguageCheckResult(keep, foreign, 0);
        }

        // All questions together: whisper.cpp loads its model once, not once for each.
        var folder = Path.Combine(work, "check-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        try
        {
            string File(int i) => i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".wav";
            for (var i = 0; i < questions.Count; i++)
            {
                WavAudio.WriteSlice(audio, wav, questions[i].Offset, Math.Min(wav.Seconds, questions[i].HearTo + 0.3), Path.Combine(folder, File(i)));
            }

            var detected = await engine.DetectManyAsync(folder, questions.Select((_, i) => File(i)).ToList(), ct).ConfigureAwait(false);

            // The film's own language: heard again on its own, with the most careful settings.
            var again = questions.Select((_, i) => i).Where(i => detected[i].Code == spoken && detected[i].P >= 0.5).ToList();
            var heardAgain = again.Count == 0 ? new List<Transcript>() : await engine.TranscribeManyAsync(folder, again.Select(File).ToList(), spoken, string.Empty, written != spoken, true, null, ct).ConfigureAwait(false);

            for (var i = 0; i < questions.Count; i++)
            {
                var q = questions[i];
                var (heard, p) = detected[i];
                log?.Invoke($"{q.From:0.0}-{q.To:0.0}: heard {heard} p={p:0.00}" + (q.OnlyUnsure ? $" (unsure words, p={q.P:0.00})" : string.Empty));
                if (heard.Length == 0)
                {
                    // No answer: left as it is.
                    continue;
                }

                // The last words of a stretch in another language ("km².", names) can't tell by themselves.
                var tail = p >= 0.5 && heard != spoken && foreign.Count > 0 && foreign[^1].Language == heard && q.From - foreign[^1].End < 1;
                var nth = again.IndexOf(i);
                if (nth >= 0)
                {
                    var fresh = heardAgain[nth].Words.Select(w => w with { Start = w.Start + q.Offset, End = w.End + q.Offset }).ToList();
                    var freshText = string.Join(' ', fresh.Select(w => w.Text));
                    var lang = TextLanguage.Detect(freshText, written);
                    var freshP = fresh.Count > 0 ? fresh.Average(w => w.P) : 0;
                    log?.Invoke($"   again: p={freshP:0.00} [{lang}] " + freshText);
                    var freshOk = fresh.Count > 0 && (lang.Length == 0 || lang == written) && !TextLanguage.LooksForeign(freshText, written, known);
                    if (freshOk && (freshP >= RecoveredFrom || (q.OnlyUnsure && freshP > q.P + 0.05)))
                    {
                        Replace(keep, q.From, q.To, Segmenter.Clean(fresh));
                        recovered++;
                        continue;
                    }

                    if (q.OnlyUnsure)
                    {
                        // Not better the second time: what was written stays.
                        continue;
                    }

                    heard = string.Empty;
                }
                else if (q.OnlyUnsure && p < 0.8 && !tail)
                {
                    // Readable words of the right language and no clear other language: left as they are.
                    continue;
                }

                if (mark)
                {
                    Replace(keep, q.From, q.To, null);
                    var label = (p >= 0.8 || tail) && heard != spoken ? heard : string.Empty;
                    if (foreign.Count > 0 && foreign[^1].Language == label && q.From - foreign[^1].End < 3)
                    {
                        foreign[^1] = foreign[^1] with { End = q.HearTo };
                    }
                    else
                    {
                        foreign.Add(new ForeignStretch(q.From, q.HearTo, label));
                    }
                }
            }
        }
        finally
        {
            Directory.Delete(folder, true);
        }

        return new LanguageCheckResult(keep.OrderBy(w => w.Start).ToList(), foreign, recovered);
    }

    // Blocks one after the other, all written in the same language that isn't the film's: one question, up to
    // Whisper's window.
    private static List<(double Start, double End)> Join(List<(double Start, double End)> blocks, List<Word> words, string written)
    {
        string Language((double Start, double End) b)
        {
            var lang = TextLanguage.Detect(string.Join(' ', words.Where(w => Within(w, b.Start, b.End)).Select(w => w.Text)), written);
            return lang == written ? string.Empty : lang;
        }

        var joined = new List<(double Start, double End, string Language)>();
        foreach (var b in blocks)
        {
            var lang = Language(b);
            if (lang.Length > 0 && joined.Count > 0 && joined[^1].Language == lang && b.End - joined[^1].Start <= 28)
            {
                joined[^1] = (joined[^1].Start, b.End, lang);
            }
            else
            {
                joined.Add((b.Start, b.End, lang));
            }
        }

        return joined.Select(j => (j.Start, j.End)).ToList();
    }

    // One block to ask about.
    private sealed class Question
    {
        public Question(double from, double to, List<Word> words, string written, IReadOnlyDictionary<string, int>? known, double seconds)
        {
            From = from;
            To = to;

            // Listen to at least as long as the words take to say, up to the next word heard: the times Whisper
            // gives to invented text can be squeezed into a fraction of a second.
            var inside = words.Where(w => Within(w, from, to)).ToList();
            var said = inside.Sum(w => WordTiming.Usual(w.Text)) * 0.8;
            var next = words.Where(w => w.Start > to + 0.01).Select(w => w.Start).DefaultIfEmpty(seconds).First();
            HearTo = to - from >= said ? to : Math.Max(to, Math.Min(from + said, next - 0.05));
            Offset = Math.Max(0, from - 0.3);

            // What was written: real words of the right language, only heard with little confidence? Then this is
            // a second listen to do better, never a reason to take the words out.
            var text = string.Join(' ', inside.Select(w => w.Text));
            var lang = TextLanguage.Detect(text, written);
            P = inside.Count > 0 ? inside.Average(w => w.P) : 0;
            OnlyUnsure = inside.Count > 0 && (lang.Length == 0 || lang == written) && !TextLanguage.LooksForeign(text, written, known);
        }

        public double From { get; }

        public double To { get; }

        public double HearTo { get; }

        public double Offset { get; }

        public double P { get; }

        public bool OnlyUnsure { get; }
    }

    // A word belongs to a stretch if it starts inside it; one that starts as the stretch ends ("Fuoco!" right after)
    // is the next line, not part of it.
    private static bool Within(Word w, double from, double to) => w.Start >= from - 0.01 && (w.Start < to - 0.005 || w.Start <= from + 0.01);

    private static void Replace(List<Word> words, double from, double to, List<Word>? with)
    {
        words.RemoveAll(w => Within(w, from, to));
        if (with is not null)
        {
            words.AddRange(with);
        }
    }

    /// <summary>Groups whole sentences into blocks of at most about <paramref name="seconds"/>.</summary>
    /// <param name="words">The words of a stretch.</param>
    /// <param name="seconds">Longest block.</param>
    /// <returns>Start and end of each block.</returns>
    public static List<(double Start, double End)> Blocks(IReadOnlyList<Word> words, double seconds)
    {
        var blocks = new List<(double Start, double End)>();

        // A "sentence" longer than a block is usually invented text running over several things: cut it by time.
        var pieces = new List<List<Word>>();
        foreach (var sentence in Sentences(words))
        {
            var cur = new List<Word>();
            foreach (var w in sentence)
            {
                if (cur.Count > 0 && w.End - cur[0].Start > seconds)
                {
                    pieces.Add(cur);
                    cur = new List<Word>();
                }

                cur.Add(w);
            }

            pieces.Add(cur);
        }

        foreach (var unit in pieces)
        {
            if (blocks.Count > 0 && unit[^1].End - blocks[^1].Start <= seconds && unit[0].Start - blocks[^1].End < 2)
            {
                blocks[^1] = (blocks[^1].Start, unit[^1].End);
            }
            else
            {
                blocks.Add((unit[0].Start, unit[^1].End));
            }
        }

        return blocks;
    }

    /// <summary>The stretches to check: sentences written in another language, or heard with very little confidence.</summary>
    /// <param name="words">The words.</param>
    /// <param name="written">The language they should be in.</param>
    /// <param name="known">Optional words of the written language.</param>
    /// <returns>Start and end of each stretch, in time order.</returns>
    public static List<(double Start, double End)> Suspicious(IReadOnlyList<Word> words, string written, IReadOnlyDictionary<string, int>? known = null)
    {
        var textCheck = TextLanguage.Knows(written);
        var units = SplitTails(Sentences(words), known);

        // 1 = odd (another language, or very unsure), 0 = can't tell, -1 = fine.
        var state = new int[units.Count];
        for (var i = 0; i < units.Count; i++)
        {
            var unit = units[i];
            var text = string.Join(' ', unit.Select(w => w.Text));
            var lang = TextLanguage.Detect(text, written);
            var otherLanguage = (textCheck || (lang.Length == 2 && !TextLanguage.Knows(lang))) && lang.Length > 0 && lang != written;
            var unsure = unit.Count >= 3 && unit.Average(w => w.P) < UnsureBelow;
            var nonsense = TextLanguage.LooksForeign(text, written, known);
            state[i] = otherLanguage || unsure || nonsense ? 1 : lang == written ? -1 : 0;
        }

        // A shout of one or two real words right after a stretch in another language ("Fuoco!", "Basta!") is the
        // film's language: it must not be swallowed by the stretch beside it.
        for (var i = 0; i < units.Count; i++)
        {
            if (state[i] == 0 && units[i].Count <= 2 && RealWords(units[i], known))
            {
                state[i] = -1;
            }
        }

        // Short sentences that can't tell ("Sa capitale est Paris.") go with the odd ones they touch.
        for (var changed = true; changed;)
        {
            changed = false;
            for (var i = 0; i < units.Count; i++)
            {
                if (state[i] != 0)
                {
                    continue;
                }

                var left = i > 0 && state[i - 1] == 1 && units[i][0].Start - units[i - 1][^1].End < 2;
                var right = i + 1 < units.Count && state[i + 1] == 1 && units[i + 1][0].Start - units[i][^1].End < 2;
                if (left || right)
                {
                    state[i] = 1;
                    changed = true;
                }
            }
        }

        // Neighbouring odd sentences make one stretch, but never across a line kept as it is: that line would go
        // with them. Very short stretches aren't worth a label.
        var merged = new List<(double Start, double End)>();
        var lastOdd = -1;
        for (var i = 0; i < units.Count; i++)
        {
            if (state[i] != 1)
            {
                continue;
            }

            var s = (Start: units[i][0].Start, End: units[i][^1].End);
            var keptBetween = lastOdd >= 0 && Enumerable.Range(lastOdd + 1, i - lastOdd - 1).Any(j => state[j] == -1);
            if (merged.Count > 0 && !keptBetween && s.Start - merged[^1].End < 3)
            {
                merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, s.End));
            }
            else
            {
                merged.Add(s);
            }

            lastOdd = i;
        }

        // Whisper's times for invented text can be squeezed into a blink: a stretch with several words counts anyway.
        return merged.Where(s => s.End - s.Start >= 1.2 || words.Count(w => w.Start >= s.Start - 0.01 && w.Start <= s.End + 0.01) >= 4).ToList();
    }

    /// <summary>
    /// Real words stuck on the end of a line of invented ones ("Fashur rikazim Fuoco!"): Whisper often writes them
    /// without a full stop between. They become a line of their own, so they are kept.
    /// </summary>
    private static List<List<Word>> SplitTails(List<List<Word>> units, IReadOnlyDictionary<string, int>? known)
    {
        if (known is null)
        {
            return units;
        }

        var result = new List<List<Word>>();
        foreach (var unit in units)
        {
            var cut = -1;
            for (var k = 2; k >= 1 && cut < 0; k--)
            {
                if (unit.Count < k + 2)
                {
                    continue;
                }

                var tail = unit.GetRange(unit.Count - k, k);
                var head = unit.GetRange(0, unit.Count - k);
                if (RealWords(tail, known) && head.Count(w => RealWords([w], known)) * 2 < head.Count)
                {
                    cut = unit.Count - k;
                }
            }

            if (cut > 0)
            {
                result.Add(unit.GetRange(0, cut));
                result.Add(unit.GetRange(cut, unit.Count - cut));
            }
            else
            {
                result.Add(unit);
            }
        }

        return result;
    }

    /// <summary>Whether a short line is made of real words of the language (or, with no word list, heard clearly).</summary>
    private static bool RealWords(List<Word> unit, IReadOnlyDictionary<string, int>? known)
    {
        var parts = unit.Select(w => new string(w.Text.Where(ch => char.IsLetter(ch) || ch == '\'').ToArray()).Trim('\'').ToLowerInvariant()).Where(p => p.Length > 1).ToList();
        if (parts.Count == 0)
        {
            return false;
        }

        if (known is null)
        {
            return unit.Average(w => w.P) >= 0.6;
        }

        // Common words only: the list also holds rare oddities from subtitles ("gondo"), which invented speech can match.
        return parts.All(p => Common(known, p) || (p.Contains('\'') && Common(known, p[(p.IndexOf('\'') + 1)..])));
    }

    private static bool Common(IReadOnlyDictionary<string, int> known, string word) => known.TryGetValue(word, out var n) && n >= 500;

    private static List<List<Word>> Sentences(IReadOnlyList<Word> words)
    {
        var units = new List<List<Word>>();
        var cur = new List<Word>();
        foreach (var w in words)
        {
            if (cur.Count > 0 && w.Start - cur[^1].End > 1.0)
            {
                units.Add(cur);
                cur = new List<Word>();
            }

            cur.Add(w);
            var t = w.Text.TrimEnd('"', '»', '”', ')');
            if (t.EndsWith('.') || t.EndsWith('!') || t.EndsWith('?') || t.EndsWith('…') || t.EndsWith('。'))
            {
                units.Add(cur);
                cur = new List<Word>();
            }
        }

        if (cur.Count > 0)
        {
            units.Add(cur);
        }

        return units;
    }
}
