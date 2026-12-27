using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Scribe.Jobs;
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
/// Finds the stretches of a film where Whisper wrote another language, made-up words, or was very unsure, and settles
/// each one by listening again. Measured on real speech: forced to English, Whisper still writes a French scene in
/// French (and very sure of it), may go on in French over the English that follows, and makes up text over a language
/// it doesn't know. What is really said in the film's language comes out the same when it is heard again, cut a little
/// differently; what is made up changes every time. So a line is taken out, and marked as another language, only
/// when nothing readable comes out twice.
/// </summary>
public static class LanguageCheck
{
    private const double UnsureBelow = 0.5;
    private const double HardlyHeard = 0.35;

    // Heard again once: enough by itself only if Whisper is fairly sure and the audio says it is the film's language.
    // On real speech it was 0.8-0.9; on reversed speech (like an invented language) it made up a line at 0.6.
    private const double RecoveredFrom = 0.7;

    // Heard the same twice: a little less sure is enough. A word or two come out the same by chance more easily.
    private const double TwiceFrom = 0.45;
    private const double TwiceShortFrom = 0.6;

    // Surer when the audio is sure of another language: over a dialect or a language near its own, Whisper may write
    // a translation of its own, much the same twice.
    private const double AgainstAudio = 0.55;
    private const double SameFrom = 0.66;

    // A line of five words or more with this many out of place ("Occhito ora nelanico di molle trappona") may be an
    // unknown language that sounds like the film's: it stays only if the audio says it is the film's.
    private const double HalfStrange = 0.25;
    private const int LongEnough = 5;

    // A title or a few words quoted in another language, in the middle of the film's own, heard at least this clearly.
    private const double QuoteFrom = 0.7;

    // The audio is sure of its language from here; below, on short or shouted lines, it is often wrong.
    private const double SureLanguage = 0.8;

    // Stretches marked one after the other with nothing said between them are one scene: one label.
    private const double SameScene = 15;

    // Most stretches heard again, whatever the film: each costs as much as half a minute of it, up to three times.
    private const int MostOnCpu = 100;
    private const int MostOnGpu = 250;

    // With the second engine alone, chosen to be done soon: telling the language is still Whisper's, and slow.
    private const int MostInHaste = 40;

    /// <summary>What to do with a stretch.</summary>
    public enum Verdict
    {
        /// <summary>What was written stays.</summary>
        Keep,

        /// <summary>Other words take its place.</summary>
        Replace,

        /// <summary>It is in another language.</summary>
        Foreign,

        /// <summary>Nobody says it: it goes, with nothing in its place.</summary>
        Drop,
    }

    /// <summary>Checks the words of a film.</summary>
    /// <param name="engine">whisper.cpp, to detect and listen again.</param>
    /// <param name="audio">The film's audio (16 kHz mono WAV).</param>
    /// <param name="words">The words heard.</param>
    /// <param name="spoken">The film's language.</param>
    /// <param name="written">The language the words should be in (the spoken one, or English when translating).</param>
    /// <param name="mark">Take stretches in other languages out (to mark them); otherwise only recover the dragged ones.</param>
    /// <param name="slices">A folder for the short slices.</param>
    /// <param name="ct">Cancellation.</param>
    /// <param name="log">Optional log of each decision.</param>
    /// <param name="vocabulary">Optional words of the written language and names of the film, so real lines are never
    /// taken for made-up ones, and made-up ones are found.</param>
    /// <param name="work">Told how many windows are heard, and how many there are in all.</param>
    /// <param name="ear">Optional: what the second engine heard in the film. Where it wrote nothing readable either, once more is enough.</param>
    /// <returns>What was found.</returns>
    public static async Task<LanguageCheckResult> RunAsync(WhisperCppEngine engine, string audio, List<Word> words, string spoken, string written, bool mark, string slices, CancellationToken ct, Action<string>? log = null, Vocabulary? vocabulary = null, Action<double, double>? work = null, IReadOnlyList<Word>? ear = null)
    {
        var wav = WavAudio.Read(audio);
        var keep = words.OrderBy(w => w.Start).ToList();
        if (vocabulary is not null)
        {
            var names = vocabulary.NamesIn(Sentences(keep).Select(s => (IReadOnlyList<string>)s.Select(w => w.Text).ToList()));
            log?.Invoke("names said in the film: " + (names.Count == 0 ? "none" : string.Join(", ", names)));
            vocabulary = vocabulary.With(names);
        }

        var questions = Questions(keep, written, vocabulary, wav.Seconds, MostMisheard(engine));
        var most = Most(engine);
        var unasked = new List<Question>();
        if (questions.Count > most)
        {
            // Too many: the ones that read like no language of the film first, then the least sure. Of the others,
            // several words that can't be of the language are another one, asked or not.
            log?.Invoke($"{questions.Count} stretches to check, the {most} that need it most");
            var ranked = questions.OrderBy(q => q.Clearly).ThenBy(q => q.OnlyUnsure).ThenBy(q => q.Alien ? 0 : 1).ThenBy(q => q.P).ToList();
            questions = ranked.Take(most).OrderBy(q => q.From).ToList();
            unasked = ranked.Skip(most).Where(q => q.Words.Count >= 2 && vocabulary is not null && TextLanguage.Knows(written) && vocabulary.Alien(q.Words.Select(w => w.Text)) >= 0.75).OrderBy(q => q.From).ToList();
        }

        if (questions.Count == 0)
        {
            return new LanguageCheckResult(keep, new List<ForeignStretch>(), 0);
        }

        foreach (var q in ear is null ? [] : questions)
        {
            q.Deaf = !Readable(ear!.Where(w => w.End > q.From - 0.5 && w.Start < q.HearTo + 0.5).ToList(), written, vocabulary);
        }

        // All questions together: whisper.cpp loads its model once, not once for each.
        var folder = Path.Combine(slices, "check-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        try
        {
            string Name(int i, bool wide) => i.ToString(System.Globalization.CultureInfo.InvariantCulture) + (wide ? "w.wav" : ".wav");
            for (var i = 0; i < questions.Count; i++)
            {
                WavAudio.WriteSlice(audio, wav, Math.Max(0, questions[i].From - Pad), Math.Min(wav.Seconds, questions[i].HearTo + Pad), Path.Combine(folder, Name(i, false)));
            }

            // A line heard again also says which language it is in, at no cost: asking first is worth it only where the words are
            // clearly another one's, which are not heard again, or when the engine that hears can't tell.
            var ask = Enumerable.Range(0, questions.Count).Where(i => !questions[i].Clearly && (engine.Instead is not null || Other(questions[i], written))).ToList();
            double total = (ask.Count * engine.AskCost) + (questions.Count * JobClock.Doubt), done = 0;
            IProgress<double>? Part(double cost)
            {
                var before = done;
                done += cost;
                return work is null || cost <= 0 ? null : new Straight<double>(p => work(before + (cost * p), Math.Max(total, before + cost)));
            }

            work?.Invoke(0, total);

            // A line heard clearly but for a word is taken to be in the film's language, unless what is heard says otherwise.
            var detected = questions.Select(_ => (Code: spoken, P: 1.0)).ToList();
            async Task Ask(List<int> which)
            {
                var told = which.Count == 0 ? [] : await engine.DetectManyAsync(folder, which.Select(i => Name(i, false)).ToList(), ct, Part(which.Count * engine.AskCost)).ConfigureAwait(false);
                for (var k = 0; k < which.Count; k++)
                {
                    detected[which[k]] = told[k];
                }
            }

            await Ask(ask).ConfigureAwait(false);

            // The words heard again in some of the stretches, with their times in the film.
            async Task<Dictionary<int, List<Word>>> Again(List<int> which, bool wide, Action<int, (string Code, double P)?>? says = null)
            {
                var heard = which.Count == 0 ? new List<Transcript>() : await engine.TranscribeManyAsync(folder, which.Select(i => Name(i, wide)).ToList(), spoken, string.Empty, written != spoken, true, Part(which.Count), ct).ConfigureAwait(false);
                for (var n = 0; n < which.Count; n++)
                {
                    says?.Invoke(which[n], heard[n].Spoken);
                }

                return which.Select((i, n) => (i, Words: Segmenter.Clean(heard[n].Words.Select(w => w with { Start = w.Start + Math.Max(0, questions[i].From - (wide ? WidePad : Pad)), End = w.End + Math.Max(0, questions[i].From - (wide ? WidePad : Pad)) }).ToList())))
                    .ToDictionary(x => x.i, x => Fit(x.Words, questions[x.i], keep));
            }

            // Written in the very language heard there: nothing to listen to. No answer: left as it is.
            var listen = Enumerable.Range(0, questions.Count).Where(i => detected[i].Code.Length > 0 && !Clear(questions[i], detected[i], spoken) && !(ask.Contains(i) && Plain(questions[i], detected[i], spoken, written, vocabulary))).ToList();
            total = done + (listen.Count * JobClock.Doubt);
            var silent = new List<int>();
            var first = await Again(listen, false, (i, says) =>
            {
                if (says is { } known)
                {
                    detected[i] = ask.Contains(i) ? detected[i] : known;
                }
                else if (!ask.Contains(i) && !questions[i].Clearly)
                {
                    silent.Add(i);
                }
            }).ConfigureAwait(false);
            await Ask(silent).ConfigureAwait(false);

            // Settled by the first time, or once more, cut differently.
            var open = first.Keys.Where(i => detected[i].Code.Length > 0 && !Clear(questions[i], detected[i], spoken) && !Plain(questions[i], detected[i], spoken, written, vocabulary)
                && Settle(questions[i], detected[i].Code == spoken, detected[i].P, first[i], null, written, vocabulary) is null).ToList();
            foreach (var i in open)
            {
                WavAudio.WriteSlice(audio, wav, Math.Max(0, questions[i].From - WidePad), Math.Min(wav.Seconds, questions[i].HearTo + WidePad), Path.Combine(folder, Name(i, true)));
            }

            total = done + open.Count;
            var second = await Again(open, true).ConfigureAwait(false);

            return Decide(keep, questions, unasked, detected, first, second, spoken, written, mark, log, vocabulary);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>Whether there is a line of the language in what an engine heard: real words, one that means something, and in no
    /// other language. Over one it doesn't know, or noise, an engine writes English or words that don't exist.</summary>
    /// <param name="heard">What it heard.</param>
    /// <param name="written">The language it should be in.</param>
    /// <param name="vocabulary">Words of the language and names, if there is a list.</param>
    /// <returns>True if so.</returns>
    public static bool Readable(IReadOnlyList<Word> heard, string written, Vocabulary? vocabulary)
        => Sentences(heard).Any(s => s.Average(w => w.P) >= (s.Count >= 2 ? UnsureBelow : QuoteFrom) && s.Sum(w => w.Text.Count(char.IsLetter)) >= 4 && ReadsAs(s, written, vocabulary)
            && (vocabulary is null || (vocabulary.Strangeness(s.Select(w => w.Text)) < HalfStrange && vocabulary.HasContent(s.Select(w => w.Text)) && !s.Exists(w => vocabulary.English(w.Text)))));

    // Without a part between commas in another language, or that means nothing, when the rest is right ("Sussurrano di
    // notte, I wish not see God").
    private static List<Word> OurPart(List<Word> line, string written, Vocabulary? vocabulary)
    {
        if (vocabulary is null || !TextLanguage.Knows(written))
        {
            return line;
        }

        var parts = new List<List<Word>> { new() };
        foreach (var w in line)
        {
            parts[^1].Add(w);
            if (w.Text.EndsWith(',') || SentenceMarks.Ends(w.Text))
            {
                parts.Add([]);
            }
        }

        bool Other(List<Word> part)
        {
            var texts = part.Select(w => w.Text).ToList();
            return part.Count >= 3 && (vocabulary.Strangeness(texts) >= 0.35 || vocabulary.NoneOwn(texts) || (TextLanguage.Detect(string.Join(' ', texts), written, vocabulary) is { Length: > 0 } l && l != written && TextLanguage.Knows(l)));
        }

        var ours = parts.Where(p => p.Count > 0 && !Other(p)).SelectMany(p => p).ToList();
        if (ours.Count == line.Count || ours.Count < 2 || vocabulary.Strangeness(ours.Select(w => w.Text)) > 0.1)
        {
            return line;
        }

        return ours[^1].Text.EndsWith(',') ? [.. ours.SkipLast(1), ours[^1] with { Text = ours[^1].Text.TrimEnd(',') + "." }] : ours;
    }

    /// <summary>Whether a few words are the middle of a sentence heard well: the words before them lead to them with no mark ("ai piedi
    /// di" … "ovvero dei canti"). Without them the sentence would have a hole.</summary>
    /// <param name="q">The words in doubt.</param>
    /// <param name="film">The words of the film.</param>
    /// <returns>True if so.</returns>
    public static bool Inside(Question q, IReadOnlyList<Word> film)
    {
        var after = film.Where(w => w.Start > q.To - 0.01 && !Within(w, q.From, q.To)).Take(3).ToList();
        return q.Words.Count is >= 1 and <= 4 && after.Count >= 2 && after[0].Start - q.To < LongestBreath && char.IsLower(after[0].Text.FirstOrDefault(char.IsLetter)) && !SentenceMarks.Ends(q.Words[^1].Text)
            && after.Average(w => w.P) >= ClearlyHeard && Leads(q, film);
    }

    // The words before it, heard well, lead to it: no mark, and little more than a breath.
    private const double LongestBreath = 3;

    private static bool Leads(Question q, IReadOnlyList<Word> film)
        => film.Where(w => w.Start < q.From - 0.01).TakeLast(3).ToList() is { Count: 3 } before && char.IsLetter(before[^1].Text[^1]) && q.From - before[^1].End < LongestBreath && before.Average(w => w.P) >= ClearlyHeard;

    // The first words of a stretch in another language that end the sentence before it ("Sono Paul Muad'Dib" … "Atreides,
    // Duca di Arrakis, eru di dina"): three or more up to a comma, all real ones, with a name of the film, clearly heard.
    private static List<Word> GoesOn(Question q, List<Word> film, Vocabulary? vocabulary)
    {
        var before = film.LastOrDefault(w => w.Start < q.From - 0.01);
        if (vocabulary is null || before is null || SentenceMarks.Ends(before.Text) || q.From - before.End > Segmenter.LongestStray / 2)
        {
            return [];
        }

        // The word it ends with ("C'è della spezia nel" … "cibo.").
        var last = q.Words.FindIndex(w => SentenceMarks.Ends(w.Text)) + 1;
        if (last is 1 or 2 && last < q.Words.Count && char.IsLower(q.Words[0].Text.FirstOrDefault(char.IsLetter)) && q.Words.Take(last).All(w => vocabulary.Strange(w.Text) == 0 && w.P >= DoubtBelow))
        {
            return q.Words.Take(last).ToList();
        }

        for (var n = q.Words.Count - 1; n >= 3; n--)
        {
            var part = q.Words.Take(n).ToList();
            if (part[^1].Text.EndsWith(',') && part.Average(w => w.P) >= SureName && part.All(w => vocabulary.Strange(w.Text) == 0) && part.Any(w => vocabulary.IsName(w.Text)) && vocabulary.HasContent(part.Select(w => w.Text)))
            {
                part[^1] = part[^1] with { Text = part[^1].Text.TrimEnd(',') + "." };
                return part;
            }
        }

        return [];
    }

    // The other way round: the start of the other language, written as the end of the sentence before it ("Sono Paul Atreides, Duca
    // di Arrakis, eru di dina" … "Eshidani malaruk"): a few words after a comma, with no mark at their end and one that doesn't exist.
    private static List<Word> Leading(Question q, List<Word> film, Vocabulary? vocabulary)
    {
        var before = film.Where(w => w.Start < q.From - 0.01).TakeLast(8).ToList();
        if (vocabulary is null || before.Count < 4 || !char.IsLetter(before[^1].Text[^1]) || q.From - before[^1].End > SameScene / 2)
        {
            return [];
        }

        var part = before.Skip(before.FindLastIndex(w => !char.IsLetterOrDigit(w.Text[^1])) + 1).ToList();
        return part.Count <= 4 && part.Count <= before.Count - 2 && before[^(part.Count + 1)].Text.EndsWith(',') && part.Exists(w => w.Text.Count(char.IsLetter) >= 3 && vocabulary.Strange(w.Text) >= 1) ? part : [];
    }

    // A line heard again, ready to take the place of the other: the clip may start a moment late and lose the first
    // word or two ("È spaventata" came back as "spaventata"), and its end mark is often missing.
    private static List<Word> Placed(Question q, List<Word> fresh, List<Word> film, Vocabulary? vocabulary)
    {
        for (var k = 1; k <= 2 && k < q.Words.Count; k++)
        {
            if (Hallucinations.Key(q.Words[k].Text) == Hallucinations.Key(fresh[0].Text) && q.Words.Take(k).All(w => w.Text.Any(char.IsLetter) && !SentenceMarks.Ends(w.Text) && (vocabulary is null || vocabulary.Strange(w.Text) == 0)))
            {
                var at = Math.Max(fresh[0].Start, q.Words[k - 1].Start + 0.1);
                fresh = [.. q.Words.Take(k).Select(w => w with { End = Math.Min(w.End, at) }), fresh[0] with { Start = at, End = Math.Max(fresh[0].End, at + 0.1) }, .. fresh.Skip(1)];
                break;
            }
        }

        return SentenceMarks.Close(fresh, q.Words.Count > 0 ? q.Words[^1] : null, film.FirstOrDefault(w => w.Start > q.From && !Within(w, q.From, q.To)));
    }

    // Several words, hardly one of the film's language in any sentence, and the audio sure of another: a second time never
    // changed anything there, and costs half a minute of film each.
    private static bool Plain(Question q, (string Code, double P) heard, string spoken, string written, Vocabulary? vocabulary)
        => vocabulary is not null && TextLanguage.Knows(written) && heard.Code.Length > 0 && heard.Code != spoken && heard.P >= SureLanguage && q.Words.Count >= 3
            && Sentences(q.Words).All(s => vocabulary.Strangeness(s.Select(w => w.Text)) >= 0.5);

    // The words are those of another language that can be told from its text.
    private static bool Other(Question q, string written) => q.Language.Length > 0 && q.Language != written;

    // Written in the very language heard there: nothing to listen to.
    private static bool Clear(Question q, (string Code, double P) heard, string spoken) => heard.Code != spoken && heard.P >= 0.5 && q.Language == heard.Code;

    /// <summary>What becomes of the words, from what was heard again in each stretch.</summary>
    /// <param name="keep">The words, in time order.</param>
    /// <param name="questions">The stretches.</param>
    /// <param name="unasked">Stretches nobody listened to, in another language for sure.</param>
    /// <param name="detected">The language heard in each stretch, and how sure.</param>
    /// <param name="first">What was heard again.</param>
    /// <param name="second">What was heard once more, where it was needed.</param>
    /// <param name="spoken">The film's language.</param>
    /// <param name="written">The language the words should be in.</param>
    /// <param name="mark">Take stretches in other languages out, to mark them.</param>
    /// <param name="log">Optional log of each decision.</param>
    /// <param name="vocabulary">Words of the language and names.</param>
    /// <returns>What was found.</returns>
    public static LanguageCheckResult Decide(List<Word> keep, List<Question> questions, List<Question> unasked, List<(string Code, double P)> detected, Dictionary<int, List<Word>> first, Dictionary<int, List<Word>> second, string spoken, string written, bool mark, Action<string>? log, Vocabulary? vocabulary)
    {
        var foreign = new List<ForeignStretch>();
        var recovered = 0;
        var all = Enumerable.Range(0, questions.Count).ToList();
        bool Clear(int i) => LanguageCheck.Clear(questions[i], detected[i], spoken);
        int Unlisted(List<Word> l) => l.Count(w => w.Text.Count(char.IsLetter) >= 4 && vocabulary!.Strange(w.Text) >= 1);

        // Words that can't be of the language, heard clearly: a name nobody lists, or another language? The scene
        // tells: others like them, or a stretch in another language, a few seconds away.
        (Verdict Verdict, List<Word>? Words) Judge(int i, bool near) => detected[i].Code.Length == 0 ? (Verdict.Keep, null)
            : Clear(i) || Plain(questions[i], detected[i], spoken, written, vocabulary) ? (Verdict.Foreign, null)
            : Settle(questions[i], detected[i].Code == spoken, detected[i].P, first[i], second.GetValueOrDefault(i) ?? new List<Word>(), written, vocabulary, near)!.Value;
        bool Strange(int i) => questions[i].Alien && questions[i].OnlyUnsure
            ? Judge(i, true).Verdict == Verdict.Foreign
            : Judge(i, false).Verdict == Verdict.Foreign;
        var strange = all.Select(Strange).ToList();
        // The same word said again nearby ("Sihaia." "Sihaia?") is no sign of another language, a different one is.
        bool Near(int i) => all.Any(j => j != i && strange[j] && !Alike(questions[i].Words, questions[j].Words) && questions[j].From - questions[i].HearTo < SameScene && questions[i].From - questions[j].HearTo < SameScene);

        // Said again elsewhere, but as part of a stretch in another language: that is what it is here too.
        bool Echo(int i) => questions[i].Elsewhere && all.Any(j => j != i && strange[j] && questions[j].Words.Count > 2 && Sentences(questions[j].Words).Any(l => Alike(l, questions[i].Words)));

        // Another language is spoken in a scene: other lines of it are near, or it goes on for a while, or the audio has no doubt.
        // A second or two in the middle of the film's own language is a line heard badly, unless the film has such scenes.
        bool Scene(int i) => strange[i] && (Near(i) || (questions[i].Words.Count >= 4 && vocabulary?.Strangeness(questions[i].Words.Select(w => w.Text)) >= (questions[i].Words.Count >= 8 ? 0.35 : 0.5))
            || (questions[i].Words.Count >= 3 && detected[i].Code != spoken && detected[i].P >= (questions[i].OnlyUnsure && questions[i].HearTo - questions[i].From < 3 ? 0.9 : SureLanguage) && !Quote(i)));
        bool Quote(int i) => vocabulary is not null && questions[i].Language.Length > 0 && questions[i].Language != written && questions[i].Words.Count is >= 2 and <= 8 && questions[i].P >= QuoteFrom;
        var others = all.Count(Scene) + unasked.Count >= 3;
        var said = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < questions.Count; i++)
        {
            var q = questions[i];
            var (heard, p) = detected[i];
            var one = first.GetValueOrDefault(i);
            var two = second.GetValueOrDefault(i);
            var (verdict, fresh) = Judge(i, Near(i) || Echo(i));
            var why = string.Empty;
            if (verdict == Verdict.Foreign && vocabulary is not null && TextLanguage.Knows(written) && !others && !Scene(i))
            {
                // Alone: the title of a song said in passing stays as it is, and so does a line all right but for a word, or a name
                // nobody lists in the middle of a sentence.
                verdict = Quote(i) || Inside(q, keep) || (q.P >= 0.6 && q.Words.Count >= 4 && p < SureLanguage && Unlisted(q.Words) <= 1 && vocabulary.Strangeness(q.Words.Select(w => w.Text)) <= HalfStrange) ? Verdict.Keep : Verdict.Drop;
                why = " (no other language near)";
            }

            if (verdict == Verdict.Replace && fresh is { Count: > 0 })
            {
                // Words no list has, that the sentence before leads to, are a name of it, when the audio is sure of the film's language.
                fresh = Placed(q, heard == spoken && p >= SureLanguage && Leads(q, keep) ? fresh : OurPart(fresh, written, vocabulary), keep, vocabulary);
            }

            // Word by word: one hearing gets right what another gets wrong. What was written stays the base when it was heard
            // as well as the rest, or when the other time lost its end.
            if (vocabulary is not null && TextLanguage.Knows(written) && one is not null && verdict is Verdict.Keep or Verdict.Replace)
            {
                var voted = Hearings.Vote(q.Words, one, two, vocabulary, out var changed);
                var cut = fresh is { Count: > 0 } && Hearings.Cut(q.Words, fresh, written);
                if (verdict == Verdict.Replace && OurPart(voted, written, vocabulary) is var ours && ours.Count < voted.Count)
                {
                    voted = ours;
                }

                if (verdict == Verdict.Keep)
                {
                    fresh = voted;
                    verdict = changed > 0 ? Verdict.Replace : verdict;
                    Replace(ref keep, q.From, q.To, voted);
                }
                else if (fresh is { Count: > 0 } && (q.Clearly || (heard == spoken && p >= 0.5)) && q.P >= DoubtBelow - 0.12 && (q.P >= fresh.Average(w => w.P) - 0.1 || cut)
                    && Math.Min(GapFill.Agreement(q.Words, fresh), GapFill.Agreement(fresh, q.Words)) >= (cut || q.P >= fresh.Average(w => w.P) ? 0.5 : SameFrom) && Unlisted(voted) <= Unlisted(fresh))
                {
                    fresh = voted;
                }

                // Words both engines wrote stay also when the rest of the line is taken from the other time.
                if (verdict == Verdict.Replace && fresh is { Count: > 0 } && !ReferenceEquals(fresh, voted))
                {
                    fresh = TwoEars.Keep(q.Words, fresh);
                }

                fresh = verdict == Verdict.Keep ? null : fresh;

                // A word that doesn't exist, and what the other times say it is.
                if (ReferenceEquals(fresh, voted))
                {
                    foreach (var (had, now) in q.Words.Zip(voted).Where(x => x.First.Text != x.Second.Text && x.First.Text.Count(char.IsLetter) >= 5 && vocabulary.Strange(x.First.Text) >= 1))
                    {
                        said.TryAdd(Hallucinations.Key(had.Text), Hearings.Core(now.Text));
                    }
                }
            }

            // The last words of a stretch in another language ("km².", a name) can't tell by themselves.
            var goesOn = !q.Clearly && heard != spoken && p >= 0.5 && foreign.Count > 0 && foreign[^1].Language == heard && q.From - foreign[^1].End < 1;
            if (goesOn && verdict == Verdict.Keep)
            {
                verdict = Verdict.Foreign;
            }

            log?.Invoke($"{Clock(q.From)}-{Clock(q.HearTo)} {(q.Clearly ? "a word that doesn't exist" : $"audio {(heard.Length == 0 ? "?" : heard)} {p:0.00}")} -> {verdict.ToString().ToLowerInvariant()}{why}\n      had:   {Show(q.Words)}"
                + (one is null ? string.Empty : "\n      again: " + Show(one)) + (two is null ? string.Empty : "\n      twice: " + Show(two)) + (fresh is null ? string.Empty : "\n      now:   " + Show(fresh)));
            if (verdict == Verdict.Replace)
            {
                Replace(ref keep, q.From, q.To, fresh);
                recovered++;
                if (mark && !q.OnlyUnsure)
                {
                    foreach (var (from, to) in Leftover(q, fresh!))
                    {
                        Mark(foreign, keep, from, to, string.Empty);
                    }
                }
            }
            else if (verdict == Verdict.Drop)
            {
                // The word or two that ended the sentence, a little later, go with it ("non" … "lo so.").
                var rest = keep.SkipWhile(w => w.Start < q.To - 0.005 || Within(w, q.From, q.To)).ToList() is { Count: > 0 } after ? Sentences(after)[0] : [];
                Replace(ref keep, q.From, q.To, null);
                if (rest.Count is 1 or 2 && q.Words.Count > 0 && char.IsLetterOrDigit(q.Words[^1].Text[^1]) && char.IsLower(rest[0].Text.FirstOrDefault(char.IsLetter))
                    && rest[0].Start - q.HearTo < Segmenter.LongestStray && rest.Average(w => w.P) < ClearlyHeard && !questions.Skip(i + 1).Any(x => Within(rest[0], x.From, x.To)))
                {
                    Replace(ref keep, rest[0].Start, rest[^1].End, null);
                }
            }
            else if (verdict == Verdict.Foreign && mark)
            {
                // Named only when the words themselves are in that language, or go on from a stretch that was:
                // on invented languages and shouts the audio alone says English, Korean or anything else.
                var ours = GoesOn(q, keep, vocabulary);
                if (ours.Count == 0 && Leading(q, keep, vocabulary) is { Count: > 0 } start)
                {
                    log?.Invoke("      with it: " + Show(start));
                    var closed = keep.FindIndex(w => w.Start >= start[0].Start - 0.001) - 1;
                    keep.RemoveAll(start.Contains);
                    keep[closed] = keep[closed] with { Text = keep[closed].Text.TrimEnd(',') + "." };
                }

                Replace(ref keep, q.From, q.To, ours.Count > 0 ? ours : null);
                if (ours.Count > 0)
                {
                    log?.Invoke("      stays: " + Show(ours));
                }

                Mark(foreign, keep, ours.Count > 0 ? ours[^1].End + 0.05 : q.From, q.HearTo, heard != spoken && p >= SureLanguage && (Clear(i) || goesOn) ? heard : string.Empty);
            }
        }

        foreach (var q in unasked)
        {
            log?.Invoke($"{Clock(q.From)}-{Clock(q.HearTo)} not asked -> foreign\n      had:   {Show(q.Words)}");
            Replace(ref keep, q.From, q.To, null);
        }

        if (mark && unasked.Count > 0)
        {
            // In their place among the others, so neighbours share a label.
            var marked = foreign.Concat(unasked.Select(q => new ForeignStretch(q.From, q.HearTo, string.Empty))).OrderBy(f => f.Start).ToList();
            foreign.Clear();
            foreach (var f in marked)
            {
                Mark(foreign, keep, f.Start, f.End, f.Language);
            }
        }

        // A line with words that don't exist, the same as one just marked, or as good as: Whisper was sure of it this
        // time, but it is the same language.
        if (mark)
        {
            var marked = questions.Where((q, i) => foreign.Any(f => f.Start < q.HearTo + 0.01 && f.End > q.From - 0.01) && !keep.Any(w => Within(w, q.From, q.To))).SelectMany(q => Sentences(q.Words).Select(l => (q.From, q.HearTo, Line: l))).ToList();
            var again = Sentences(keep).Where(l => vocabulary?.HasUnknown(l.Select(w => w.Text)) == true && marked.Any(m => l[0].Start - m.HearTo < 2 * SameScene && m.From - l[^1].End < 2 * SameScene && Alike(l, m.Line))).ToList();
            foreach (var l in again)
            {
                log?.Invoke($"{Clock(l[0].Start)}-{Clock(l[^1].End)} the same again -> foreign\n      had:   {Show(l)}");
                Replace(ref keep, l[0].Start, l[^1].End, null);
            }

            if (again.Count > 0)
            {
                var sorted = foreign.Concat(again.Select(l => new ForeignStretch(l[0].Start, l[^1].End, string.Empty))).OrderBy(f => f.Start).ToList();
                foreign.Clear();
                foreach (var f in sorted)
                {
                    Mark(foreign, keep, f.Start, f.End, f.Language);
                }
            }
        }

        // The same word where it was not heard again: it is the same one there.
        for (var i = 0; said.Count > 0 && i < keep.Count; i++)
        {
            var core = Hearings.Core(keep[i].Text);
            if (core.Length >= 5 && said.TryGetValue(Hallucinations.Key(core), out var right) && vocabulary!.Strange(core) >= 1)
            {
                right = char.IsUpper(core[0]) ? char.ToUpperInvariant(right[0]) + right[1..] : right;
                log?.Invoke($"{Clock(keep[i].Start)} {core} -> {right}, as elsewhere");
                keep[i] = keep[i] with { Text = keep[i].Text.Replace(core, right, StringComparison.Ordinal) };
            }
        }

        return new LanguageCheckResult(keep, foreign, recovered);
    }

    /// <summary>The most lines heard again in a film only for a word that doesn't exist.</summary>
    /// <param name="engine">whisper.cpp.</param>
    /// <returns>How many.</returns>
    public static int MostMisheard(WhisperCppEngine engine) => engine.Device.StartsWith("gpu", StringComparison.Ordinal) ? MostMisheardOnGpu : MostMisheardOnCpu;

    /// <summary>The most stretches checked in a film.</summary>
    /// <param name="engine">whisper.cpp.</param>
    /// <returns>How many.</returns>
    public static int Most(WhisperCppEngine engine) => engine.Instead is not null ? MostInHaste : engine.Device.StartsWith("gpu", StringComparison.Ordinal) ? MostOnGpu : MostOnCpu;

    /// <summary>The stretches to check.</summary>
    /// <param name="keep">The words heard, in order.</param>
    /// <param name="written">The language they should be in.</param>
    /// <param name="vocabulary">Words of the language and names.</param>
    /// <param name="seconds">Length of the film.</param>
    /// <param name="mostMisheard">Most lines heard clearly but for a word that doesn't exist.</param>
    /// <returns>The stretches.</returns>
    public static List<Question> Questions(List<Word> keep, string written, Vocabulary? vocabulary, double seconds, int mostMisheard = MostMisheardOnCpu)
    {
        // A long stretch can hold more than one thing (a scene in another language, then dialogue dragged along):
        // ask about blocks of whole sentences, at most about 8 seconds each; longer where every sentence is clearly
        // written in the same other language, since each question costs as much as half a minute of film.
        var stretches = Suspicious(keep, written, vocabulary);
        var asked = stretches
            .SelectMany(s => Join(Blocks(keep.Where(w => Within(w, s.Start, s.End)).ToList(), 8), keep, written))
            .Concat(Lonely(keep, vocabulary).Where(l => !stretches.Any(s => l.Start < s.End && l.End > s.Start)))
            .ToList();
        return asked.Select(b => new Question(b.Start, b.End, keep, written, vocabulary, seconds))
            .Concat(OddWords(keep, written, vocabulary).Where(l => !asked.Any(s => l.Start < s.End && l.End > s.Start) && !Belongs(l)).Take(mostMisheard)
                .Select(b => new Question(b.Start, b.End, keep, written, vocabulary, seconds) { Clearly = true }))
            .OrderBy(q => q.From)
            .ToList();

        // A word or two beside a stretch in doubt, or the same as a line of one: that stretch tells what they are.
        bool Belongs((double Start, double End) l)
        {
            var line = keep.Where(w => Within(w, l.Start, l.End)).ToList();
            return stretches.Any(s => line.Count <= 3 && l.Start - s.End < SameScene && s.Start - l.End < SameScene)
                || stretches.Any(s => Sentences(keep.Where(w => Within(w, s.Start, s.End)).ToList()).Any(x => Alike(x, line)));
        }
    }

    // Lines heard clearly, all but a word: one that doesn't exist and is no name. Not one said again elsewhere in the film
    // (it has words of its own), nor one that differs from a real one only in its ending. The least sure first.
    private static List<(double Start, double End)> OddWords(List<Word> words, string written, Vocabulary? vocabulary)
    {
        if (vocabulary is null || !TextLanguage.Knows(written))
        {
            return [];
        }

        var units = Sentences(words);
        var said = new Dictionary<string, List<double>>(StringComparer.Ordinal);
        foreach (var w in words)
        {
            var key = Hallucinations.Key(w.Text);
            said.TryAdd(key, []);
            said[key].Add(w.Start);
        }

        bool Odd(List<Word> unit, int i)
        {
            var w = unit[i];
            if (w.Both)
            {
                return false; // two engines heard it so: a third time says the same
            }

            var first = i == 0 && !w.Text.Skip(1).Any(char.IsUpper);
            if (w.Text.Count(char.IsLetter) < 5 || w.Text.Trim('.', ',', '!', '?', ';', ':', '"', '«', '»', '…', '“', '”', '(', ')').Any(c => !char.IsLetter(c) && c is not ('\'' or '’')) || (!first && w.Text.Any(char.IsUpper)) || vocabulary.Strange(w.Text) < 1 || vocabulary.Ending(w.Text))
            {
                return false;
            }

            var times = said[Hallucinations.Key(w.Text)];
            return times.Count < 3 && times[^1] - times[0] < 60;
        }

        return units.Where(u => u.Average(w => w.P) >= DoubtBelow && u.Count(w => vocabulary.Strange(w.Text) >= 1) is 1 or 2 && Enumerable.Range(0, u.Count).Any(i => Odd(u, i)))
            .OrderBy(u => u.Average(w => w.P)).Select(u => (u[0].Start, u[^1].End)).ToList();
    }

    // A line heard clearly but for a word that doesn't exist: the other times say it if that word is a real one, and the
    // rest is still there. Otherwise it stays: it may be a rare word, or one the film made up.
    private static (Verdict Verdict, List<Word>? Words)? SettleMisheard(Question q, bool ours, double p, List<Word> one, List<Word>? two, string written, Vocabulary? vocabulary)
    {
        if (vocabulary is null)
        {
            return (Verdict.Keep, null);
        }

        int Unknown(List<Word> l) => l.Count(w => w.Text.Count(char.IsLetter) >= 4 && vocabulary.Strange(w.Text) >= 1);
        static string Sound(List<Word> l) => GlossaryFixer.Sound(Hallucinations.Key(string.Join(' ', l.Select(w => w.Text)))).Replace(" ", string.Empty, StringComparison.Ordinal);
        var rest = q.Words.Where(w => vocabulary.Strange(w.Text) < 1).ToList();
        bool Right(List<Word> l) => l.Count > 0 && Unknown(l) < Unknown(q.Words) && vocabulary.Strangeness(l.Select(w => w.Text)) < 0.2 && ReadsAs(l, written, vocabulary)
            && l.Average(w => w.P) >= Math.Min(RecoveredFrom, q.P - 0.15) && (rest.Count == 0 || GapFill.Agreement(rest, l) >= 0.75)
            && Math.Abs(l.Count - q.Words.Count) <= 2 + (q.Words.Count / 5) && GlossaryFixer.Similarity(Sound(q.Words), Sound(l)) >= (rest.Count >= 3 ? 0.6 : 0.5);

        // With hardly anything else in the line to hold on to, both times must say it.
        var sure = rest.Count >= 2;
        if (sure && Right(one))
        {
            return (Verdict.Replace, one);
        }

        if (two is null)
        {
            // The very same, that word too: it is what they say.
            return Same(q.Words, one) && Unknown(one) >= Unknown(q.Words) && GapFill.Agreement(q.Words, one) >= 0.99 ? (Verdict.Keep, null) : null;
        }

        if (Right(two) && (sure || (Right(one) && Same(one, two))))
        {
            return (Verdict.Replace, two);
        }

        // Something else every time, and the audio doesn't say the film's language: nobody says it ("Mi nasi ho fischle").
        bool Unlike(List<Word> l) => Math.Max(GapFill.Agreement(q.Words, l), l.Count == 0 ? 0 : GapFill.Agreement(l, q.Words)) < 0.4;
        return !ours && Unlike(one) && Unlike(two) && !Same(one, two) ? (Verdict.Foreign, null) : (Verdict.Keep, null);
    }

    // How much of the film around a stretch goes in its slice, the first time and the second.
    private const double Pad = 0.3;
    private const double WidePad = 0.8;

    /// <summary>What a stretch turns out to be, from what was written and what was heard again.</summary>
    /// <param name="q">The stretch.</param>
    /// <param name="ours">Whether the audio says the film's language.</param>
    /// <param name="p">How sure the audio is of its language.</param>
    /// <param name="one">Heard again.</param>
    /// <param name="two">Heard once more, cut differently; null when not done yet.</param>
    /// <param name="written">The language the words should be in.</param>
    /// <param name="vocabulary">Words of the language and names.</param>
    /// <returns>The verdict and the words to put there, or null when it takes a second time to tell.</returns>
    /// <param name="near">Whether another language is spoken in the same scene.</param>
    public static (Verdict Verdict, List<Word>? Words)? Settle(Question q, bool ours, double p, List<Word> one, List<Word>? two, string written, Vocabulary? vocabulary, bool near = false)
    {
        if (q.Clearly)
        {
            return SettleMisheard(q, ours, p, one, two, written, vocabulary);
        }

        if (q.Alien && q.OnlyUnsure && vocabulary is not null)
        {
            return SettleAlien(q, ours, p, one, two, written, vocabulary, near);
        }

        // Without the audio saying it is the film's language, a line needs nearly all real words.
        var confirmed = ours && p >= 0.5;

        // Whisper going round and round over what it doesn't understand ("Il matto è saluto. Il matto è saluto."): no
        // line of it is worth anything, however real its words.
        var spun = Rounds(one, confirmed) || (two is not null && Rounds(two, confirmed));
        one = Rounds(one, confirmed) ? [] : one;
        two = two is null || !Rounds(two, confirmed) ? two : [];
        var made = !q.OnlyUnsure || (q.Half && !confirmed);
        bool Real(IReadOnlyList<Word> l) => l.Count > 0 && ReadsAs(l, written, vocabulary) && (confirmed || !Half(l, vocabulary)) && Said(l, ours, vocabulary);
        static double Sure(IReadOnlyList<Word> l) => l.Count == 0 ? 0 : l.Average(w => w.P);
        var enough = !ours && p >= SureLanguage ? AgainstAudio : TwiceFrom;

        // The same again: that is what is said. The time with fewer words that don't exist, or the surer of the two.
        int Unheard(IReadOnlyList<Word> l) => vocabulary is null ? 0 : l.Count(w => w.Text.Count(char.IsLetter) >= 4 && vocabulary.Strange(w.Text) >= 1);
        bool Finer(IReadOnlyList<Word> l) => Real(l) && (Unheard(l) < Unheard(q.Words) ? Sure(l) >= q.P - 0.15 : Unheard(l) == Unheard(q.Words) && Sure(l) > q.P);
        if (!made && Same(q.Words, one))
        {
            return Finer(one) ? (Verdict.Replace, one) : (Verdict.Keep, null);
        }

        // Only names of the film ("Usul…"), and the second time something that sounds like them: said, whatever the
        // audio takes it for.
        if (!made && Named(q.Words, one, vocabulary))
        {
            return (Verdict.Keep, null);
        }

        // Clearly the film's language this time (Whisper had been dragged along by the scene before).
        if (confirmed && Real(one) && Sure(one) >= RecoveredFrom)
        {
            return (Verdict.Replace, one);
        }

        if (two is null)
        {
            // Made-up words, another language in the audio and nothing readable this time: once more changes nothing.
            // Nor for a word or two hardly heard, that neither engine writes again.
            if (!made && q.Deaf && q.Words.Count <= 2 && q.P < UnsureBelow && !q.Elsewhere && !Sentences(one).Any(l => Real(l)))
            {
                return (Verdict.Drop, null);
            }

            return made && (!ours || (q.Deaf && !confirmed)) && q.Words.Count >= 3 && (spun || one.Count > 0 || q.Deaf) && !Sentences(one).Any(l => Real(l)) ? (Verdict.Foreign, null) : null;
        }

        if (!made)
        {
            // Readable words, only heard badly: they go when two other hearings agree on something else, or when the
            // audio is sure of another language and every hearing said a different thing.
            if (Same(one, two) && Real(one) && Real(two))
            {
                // A word or two come out the same by chance more easily.
                var best = Sure(two) > Sure(one) ? two : one;
                var little = best.Count <= 2 && !confirmed;
                if (Sure(best) >= (little ? TwiceShortFrom : enough))
                {
                    return (Verdict.Replace, best);
                }

                if (little && q.Words.Count <= 2 && q.P < UnsureBelow)
                {
                    return (Verdict.Drop, null);
                }

                return !ours && p >= SureLanguage ? (Verdict.Foreign, null) : (Verdict.Keep, null);
            }

            if (Same(q.Words, two) || Named(q.Words, two, vocabulary))
            {
                return Same(q.Words, two) && Finer(two) ? (Verdict.Replace, two) : (Verdict.Keep, null);
            }

            // A word or two on their own, a line hardly heard or a piece of one, and nothing like it the other times:
            // made up. Not a name said again elsewhere, clearly.
            if (q.Elsewhere && !near && q.P >= HardlyHeard)
            {
                return (Verdict.Keep, null);
            }

            if (q.Words.Count <= 2 || q.P < HardlyHeard || (q.Piece && q.P < UnsureBelow && !confirmed))
            {
                return (Verdict.Drop, null);
            }

            if (Crumbs(q.Words))
            {
                return (confirmed ? Verdict.Drop : Verdict.Foreign, null);
            }

            if (confirmed)
            {
                return Real(one) && Sure(one) > q.P + 0.05 ? (Verdict.Replace, one) : (Verdict.Keep, null);
            }

            // A line heard well enough, or one of a scene all in the film's language, with a single word that isn't right and
            // the rest that is: that word was misheard ("Gliate una Bene Gesserit").
            if (q.P >= DoubtBelow || (!near && p < SureLanguage && Misheard(q, one, two, vocabulary)))
            {
                return (Verdict.Keep, null);
            }

            // Heard three times in three ways, not in the film's language, with a word that doesn't exist: made up.
            return p >= SureLanguage || vocabulary?.HasUnknown(q.Words.Select(w => w.Text)) == true ? (Verdict.Foreign, null) : (Verdict.Keep, null);
        }

        // Nothing is said there, the other times: words made up over music or noise.
        if (one.Count == 0 && two.Count == 0)
        {
            return (spun ? Verdict.Foreign : Verdict.Drop, null);
        }

        // Made-up words or another language: every line of the film's language that comes out twice is real, also when
        // the rest of the stretch isn't.
        bool Unknown(Word w) => vocabulary is not null && vocabulary.Strange(w.Text) >= 1;
        bool Hangs(Word w) => Hearings.Hangs(w.Text, written);
        var lines = Twice(one, two.Concat(q.Words).ToList(), enough, Real, Unknown, Hangs, confirmed ? null : vocabulary);
        if (lines.Count == 0)
        {
            lines = Twice(two, q.Words, enough, Real, Unknown, Hangs, confirmed ? null : vocabulary);
        }
        else if (Twice(two, one.Concat(q.Words).ToList(), enough, Real, Unknown, Hangs, confirmed ? null : vocabulary) is { Count: > 0 } other
            && Same(lines, other) && Sure(other) > Sure(lines) + 0.05 && Unheard(other) <= Unheard(lines))
        {
            // The same line both times, much clearer the second.
            lines = other;
        }

        if (lines.Count > 0)
        {
            return (Verdict.Replace, lines);
        }

        if (ours && p >= SureLanguage)
        {
            // The film's language for sure. Words no list has, the same every time: a dialect, or names.
            if (Same(q.Words, one) || Same(q.Words, two))
            {
                // But not a sentence in another language, when the audio says it is the film's: a slip of Whisper.
                var ownWords = Sentences(q.Words).Where(s => TextLanguage.Detect(string.Join(' ', s.Select(w => w.Text)), written, vocabulary) is var l && (l.Length == 0 || l == written || !TextLanguage.Knows(l))).SelectMany(s => s).ToList();
                return ownWords.Count == q.Words.Count ? (Verdict.Keep, null) : ownWords.Count == 0 ? (Verdict.Drop, null) : (Verdict.Replace, ownWords);
            }

            var best = Sure(two) > Sure(one) && Real(two) ? two : one;
            if (Real(best) && Sure(best) >= 0.55)
            {
                return (Verdict.Replace, best);
            }
        }

        // Full of names nobody lists, but the words around them are the same all three times ("Lakkha Singh ha inoltre presentato il
        // bhajan per Chappan Bhog"): a sentence of the language.
        return (ours || p < SureLanguage) && Steady(q.Words, one, two, vocabulary) ? (Verdict.Keep, null) : (Verdict.Foreign, null);
    }

    // Four words or more, in the same order every time, one of them long and three real ones: what is made up changes.
    private static bool Steady(List<Word> line, List<Word> one, List<Word> two, Vocabulary? vocabulary)
    {
        List<Word> Common(List<Word> a, List<Word> b)
        {
            var best = new int[a.Count + 1, b.Count + 1];
            for (var i = a.Count - 1; i >= 0; i--)
            {
                for (var j = b.Count - 1; j >= 0; j--)
                {
                    best[i, j] = Hallucinations.Key(a[i].Text) == Hallucinations.Key(b[j].Text) ? best[i + 1, j + 1] + 1 : Math.Max(best[i + 1, j], best[i, j + 1]);
                }
            }

            var common = new List<Word>();
            for (int i = 0, j = 0; i < a.Count && j < b.Count;)
            {
                if (Hallucinations.Key(a[i].Text) == Hallucinations.Key(b[j].Text))
                {
                    common.Add(a[i++]);
                    j++;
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

            return common;
        }

        var same = Common(Common(line, one), two);
        return vocabulary is not null && same.Select(w => Hallucinations.Key(w.Text)).Distinct().Count() >= 4 && same.Exists(w => w.Text.Count(char.IsLetter) >= 5) && same.Count(w => vocabulary.Strange(w.Text) <= 0) >= 3;
    }

    // Words that can't be of the language, heard clearly: right when heard again as a real line, or when the audio is
    // sure of the film's language and they come out the same (a dialect, a name). A word or two that come out the same
    // with nothing foreign near are a name nobody lists; anything else is another language, or nothing.
    private static (Verdict Verdict, List<Word>? Words)? SettleAlien(Question q, bool ours, double p, List<Word> one, List<Word>? two, string written, Vocabulary vocabulary, bool near)
    {
        bool Real(IReadOnlyList<Word> l) => l.Count > 0 && ReadsAs(l, written, vocabulary) && Said(l, ours, vocabulary);
        static double Sure(IReadOnlyList<Word> l) => l.Count == 0 ? 0 : l.Average(w => w.P);
        if (ours && p >= 0.5 && Real(one) && Sure(one) >= RecoveredFrom)
        {
            return (Verdict.Replace, one);
        }

        if (two is null)
        {
            // Nothing readable from either engine, three times over: once more changes nothing.
            return q.Deaf && q.Words.Count > 2 && !(ours && p >= 0.5) && !Sentences(one).Any(l => Real(l)) ? (Verdict.Foreign, null) : null;
        }

        if (Same(one, two) && Real(one) && Real(two) && Math.Max(Sure(one), Sure(two)) >= TwiceFrom)
        {
            return (Verdict.Replace, Sure(two) > Sure(one) ? two : one);
        }

        if (one.Count == 0 && two.Count == 0)
        {
            return (Verdict.Drop, null);
        }

        // The film's language, and among the words that don't exist a line that does ("Zehla. Che cos'è? Bevele."): that one.
        if (ours && p >= 0.5 && !Same(q.Words, one) && !Same(q.Words, two)
            && Twice(one, two, TwiceFrom, Real, w => vocabulary.Strange(w.Text) >= 1, w => Hearings.Hangs(w.Text, written), vocabulary) is { Count: > 0 } real)
        {
            return (Verdict.Replace, real);
        }

        var same = Alike(q.Words, one) || Alike(q.Words, two);
        if (same && ours && p >= SureLanguage)
        {
            return (Verdict.Keep, null);
        }

        // A name nobody lists: the same every time, clearly heard, or said again elsewhere in the film. Not when the
        // audio is sure of another language.
        var other = !ours && p >= SureLanguage;
        return near || q.Words.Count > 2 || (same && other) ? (Verdict.Foreign, null) : (same && q.P >= SureEnough) || q.Elsewhere ? (Verdict.Keep, null) : (Verdict.Drop, null);
    }

    // Only names of the film, heard again as something that sounds like them; a long one less exactly.
    private static bool Named(List<Word> names, List<Word> heard, Vocabulary? vocabulary)
    {
        if (vocabulary is null || heard.Count == 0 || names.Count is 0 or > 3 || !names.All(w => vocabulary.IsName(w.Text) || w.Text.Split(' ').All(vocabulary.IsName)))
        {
            return false;
        }

        static string Sound(List<Word> l) => GlossaryFixer.Sound(Hallucinations.Key(string.Join(' ', l.Select(w => w.Text)))).Replace(" ", string.Empty, StringComparison.Ordinal);
        return Alike(names, heard) || (Sound(names).Length >= 8 && heard.Count <= names.Count + 4 && GlossaryFixer.Similarity(Sound(names), Sound(heard)) >= 0.55);
    }

    // One word that doesn't exist among two or more that do, heard fairly well; and the rest is there again the other times,
    // or holds a name of the film that is no word of the language.
    private static bool Misheard(Question q, List<Word> one, List<Word> two, Vocabulary? vocabulary)
    {
        if (vocabulary is null || q.P < 0.6 || q.Words.Count is < 3 or > 6 || q.Words.Count(w => vocabulary.Strange(w.Text) >= 1) != 1)
        {
            return false;
        }

        var rest = q.Words.Where(w => vocabulary.Strange(w.Text) == 0).ToList();
        var again = one.Concat(two).Select(w => Hallucinations.Key(w.Text)).ToHashSet(StringComparer.Ordinal);
        return rest.Count == q.Words.Count - 1
            && (rest.Any(w => vocabulary.IsName(w.Text) && vocabulary.Unlisted(w.Text)) || rest.Any(w => vocabulary.HasContent([w.Text]) && again.Contains(Hallucinations.Key(w.Text))));
    }

    // A row of tiny words, more than one of them cut short: Whisper spelling out sounds it doesn't understand.
    private static bool Crumbs(IReadOnlyList<Word> line)
        => line.Count >= 7 && line.Average(w => w.P) < ClearlyHeard && line.Count(w => w.Text.TrimEnd('.', ',', '!', '?') is { Length: > 1 } t && t[^1] is '\'' or '’') >= 2
            && line.Count(w => w.Text.Count(char.IsLetter) <= 3) >= line.Count * 0.7;

    // The rest of a sentence heard at least this clearly answers for its first word or two.
    private const double ClearlyHeard = 0.85;

    // A name nobody lists, said once, must be heard at least this clearly.
    private const double SureEnough = 0.65;

    // The same three words (two different ones at least) three times in what was heard, or twice when they are most of
    // it and the audio doesn't say the film's language: people do repeat themselves.
    private static bool Rounds(List<Word> heard, bool confirmed)
    {
        var keys = heard.Select(w => Hallucinations.Key(w.Text)).Where(k => k.Length > 0).ToList();
        if (keys.Count < 6)
        {
            return false;
        }

        var inside = new HashSet<int>();
        foreach (var g in Enumerable.Range(0, keys.Count - 2).Where(i => keys[i] != keys[i + 1] || keys[i] != keys[i + 2]).GroupBy(i => keys[i] + " " + keys[i + 1] + " " + keys[i + 2]))
        {
            var apart = g.Aggregate(new List<int>(), (l, i) => { if (l.Count == 0 || i - l[^1] >= 3) { l.Add(i); } return l; });
            if (apart.Count >= 3)
            {
                return true;
            }

            if (apart.Count == 2)
            {
                inside.UnionWith(apart.SelectMany(i => new[] { i, i + 1, i + 2 }));
            }
        }

        return !confirmed && inside.Count >= keys.Count * 0.6;
    }

    // The same as it sounds: a name nobody lists is spelled a little differently every time ("Sihaia", "Sihaya").
    private static bool Alike(List<Word> a, List<Word> b)
    {
        static string Sound(List<Word> l) => GlossaryFixer.Sound(Hallucinations.Key(string.Join(' ', l.Select(w => w.Text)))).Replace(" ", string.Empty, StringComparison.Ordinal);
        return a.Count > 0 && b.Count > 0 && (Same(a, b) || GlossaryFixer.Similarity(Sound(a), Sound(b)) >= 0.75);
    }

    // The sentences of a hearing that are also in another one, and read like the film's language.
    // Words that don't exist at either end of one, heard only this time, are left out ("Voi state con me, raffrezzate").
    // When the audio doesn't say the film's language (then <paramref name="doubt"/> is given), neither is a line with a word
    // that doesn't exist and is no name ("L'uco era lì"), nor two or three little words between two lines of nonsense.
    private static List<Word> Twice(List<Word> heard, List<Word> other, double sure, Func<List<Word>, bool> real, Func<Word, bool> unknown, Func<Word, bool> hangs, Vocabulary? doubt = null)
    {
        var also = other.Select(w => Hallucinations.Key(w.Text)).ToHashSet(StringComparer.Ordinal);
        bool Odd(Word w) => unknown(w) && !also.Contains(Hallucinations.Key(w.Text));
        var all = Sentences(heard);
        bool Nonsense(int i) => i >= 0 && i < all.Count && all[i].Count >= 3 && doubt!.Strangeness(all[i].Select(w => w.Text)) >= 0.25;
        return all
            .Where((l, i) => doubt is null || l.Count > 3 || !Nonsense(i - 1) || !Nonsense(i + 1))
            .Where(l => l.Average(w => w.P) >= (l.Count <= 2 ? TwiceShortFrom : sure) && l.Sum(w => w.Text.Count(char.IsLetter)) >= 3)
            .Where(l => real(l) && GapFill.Agreement(l, other) >= SameFrom)
            .Select(l => (Whole: l, Left: l.SkipWhile(Odd).Reverse().SkipWhile(Odd).Reverse().ToList()))

            // Without the words that don't exist it must still be a line: "Non è vero che si" is not one.
            .Where(x => x.Left.Count == x.Whole.Count || (x.Left.Count > 0 && ((x.Left[^1] == x.Whole[^1] || !char.IsLetterOrDigit(x.Left[^1].Text[^1])) || (doubt is null && !hangs(x.Left[^1])))))
            .Select(x => x.Left)
            .Where(l => l.Count > 0 && (doubt is null || !l.Any(w => unknown(w) && !(char.IsUpper(w.Text.FirstOrDefault(char.IsLetter)) && w.Text.Count(char.IsLetter) >= 4 && !w.Text.Contains('\'')))))
            .SelectMany(l => SentenceMarks.Close(l, null, null))
            .ToList();
    }

    // A line heard again can take the place of what was written only if somebody could have said it: no words that can't
    // be of the language. When the audio says another language it must be made of frequent words, with one that means
    // something: over what it doesn't know Whisper writes little words ("C'è la, c'è la va di sì") or English.
    private static bool Said(IReadOnlyList<Word> line, bool ours, Vocabulary? vocabulary)
    {
        if (vocabulary is null)
        {
            return true;
        }

        var texts = line.Select(w => w.Text).ToList();
        return vocabulary.Alien(texts) < AlienFrom && (ours || (vocabulary.Own(texts) && vocabulary.HasContent(texts)));
    }

    private static bool Half(IReadOnlyList<Word> line, Vocabulary? vocabulary)
        => vocabulary is not null && line.Count >= LongEnough && vocabulary.Strangeness(line.Select(w => w.Text)) >= HalfStrange;

    // Reads like a line of the language, and isn't something Whisper says over noise.
    private static bool ReadsAs(IReadOnlyList<Word> line, string written, Vocabulary? vocabulary)
    {
        var text = string.Join(' ', line.Select(w => w.Text));
        var language = TextLanguage.Detect(text, written, vocabulary);
        return (language.Length == 0 || language == written) && !TextLanguage.LooksForeign(text, written, vocabulary, true)
            && !Hallucinations.IsCredit(text) && !Hallucinations.ToAudience(text) && !Hallucinations.IsNoise(Hallucinations.Key(text)) && !GapFill.Repeats(line);
    }

    // Two hearings that say the same thing: most words of the longer one are in the other, in the same order.
    private static bool Same(List<Word> a, List<Word> b)
        => a.Count > 0 && b.Count > 0 && Math.Min(GapFill.Agreement(a, b), GapFill.Agreement(b, a)) >= SameFrom;

    /// <summary>
    /// What was heard again, cut to its place: a slice holds a little of what is around the stretch, so the end of
    /// the line before and the start of the one after come with it, and would be written twice.
    /// </summary>
    /// <param name="fresh">The words heard again, with their times in the film.</param>
    /// <param name="q">The stretch.</param>
    /// <param name="film">The film's words, in time order.</param>
    /// <returns>The words that belong to the stretch.</returns>
    public static List<Word> Fit(List<Word> fresh, Question q, List<Word> film)
    {
        var list = fresh.Where(w => (w.Start + w.End) / 2 >= q.From - 0.15 && (w.Start + w.End) / 2 <= q.HearTo + 0.15).ToList();
        var before = film.Where(w => w.Start < q.From - 0.01 && !Within(w, q.From, q.To)).TakeLast(4).ToList();
        var after = film.Where(w => w.Start > q.From && !Within(w, q.From, q.To)).Take(4).ToList();
        static bool Equal(IEnumerable<Word> a, IEnumerable<Word> b) => a.Select(w => Hallucinations.Key(w.Text)).SequenceEqual(b.Select(w => Hallucinations.Key(w.Text)));
        for (var k = Math.Min(before.Count, list.Count); k >= 1 && q.From - before[^1].End < 1; k--)
        {
            if (list[0].Start < q.From + 0.15 && Equal(before.TakeLast(k), list.Take(k)))
            {
                list.RemoveRange(0, k);
                break;
            }
        }

        for (var k = Math.Min(after.Count, list.Count); k >= 1 && after[0].Start - q.HearTo < 1; k--)
        {
            if (list[^1].End > q.HearTo - 0.15 && Equal(after.Take(k), list.TakeLast(k)))
            {
                list.RemoveRange(list.Count - k, k);
                break;
            }
        }

        // The first word of the next line, and what little of it was still in the clip ("Stai scherzando? Rocco, mi" before
        // "Rocco, Rocco, non puoi capire").
        if (list.Count >= 2 && after.Count > 0 && after[0].Start - q.HearTo < 1 && Enumerable.Range(1, Math.Min(2, list.Count - 1)).FirstOrDefault(k => Equal(after.Take(1), [list[^k]]) && list[^k].End > q.HearTo - 0.6) is var crumb and > 0)
        {
            list.RemoveRange(list.Count - crumb, crumb);
        }

        // A word on its own after the end of the line, not sure: the start of the next one, cut in the middle ("…dell'ultimo
        // raccolto! Più" for "Mio signore").
        if (list.Count >= 4 && after.Count > 0 && after[0].Start - list[^1].Start < 0.7 && list[^1].Start > q.HearTo - 0.8 && list[^1].P < 0.7 && SentenceMarks.Ends(list[^2].Text) && !SentenceMarks.Ends(list[^1].Text))
        {
            list.RemoveAt(list.Count - 1);
        }

        // Never before the end of the line before, nor after the start of the next one.
        var from = before.Count > 0 ? before[^1].End : 0;
        var to = after.Count > 0 ? after[0].Start - 0.01 : double.MaxValue;
        return list.Select(w => w with { Start = Math.Clamp(w.Start, Math.Min(from, to), to), End = Math.Clamp(w.End, Math.Min(from, to), to) }).ToList();
    }

    // Parts of a stretch with several words in them that no recovered line covers: still another language.
    private static IEnumerable<(double From, double To)> Leftover(Question q, List<Word> fresh)
    {
        var at = q.From;
        foreach (var w in fresh.Append(new Word(q.HearTo, q.HearTo, string.Empty)))
        {
            if (w.Start - at >= 2 && q.Words.Count(x => x.Start >= at - 0.01 && x.End <= w.Start + 0.3) >= 3)
            {
                yield return (at, w.Start);
            }

            at = Math.Max(at, w.End);
        }
    }

    // Adds a stretch to the marked ones, or to the last one when nothing is said between the two.
    private static void Mark(List<ForeignStretch> foreign, List<Word> keep, double from, double to, string language)
    {
        if (foreign.Count > 0 && foreign[^1] is var last && from - last.End < SameScene && !keep.Any(w => w.Start >= last.Start - 0.01 && w.Start < from))
        {
            if (last.Language == language || from - last.End < 3)
            {
                foreign[^1] = last with { End = Math.Max(last.End, to), Language = last.Language.Length > 0 ? last.Language : last.Language == language ? language : from - last.End < 3 ? language : last.Language };
                return;
            }
        }

        foreign.Add(new ForeignStretch(from, to, language));
    }

    private static string Clock(double t) => TimeSpan.FromSeconds(Math.Max(0, t)).ToString(@"h\:mm\:ss", System.Globalization.CultureInfo.InvariantCulture);

    private static string Show(IReadOnlyList<Word> l) => l.Count == 0 ? "(nothing)" : string.Join(' ', l.Select(w => w.Text)) + $" [{l.Average(w => w.P):0.00}]";

    // A word or two on their own, with nobody speaking around, heard with little confidence ("Strati!"), or hardly heard at
    // all, wherever they are ("Sì!" as somebody breathes in).
    private static List<(double Start, double End)> Lonely(List<Word> words, Vocabulary? vocabulary)
    {
        var units = Sentences(words);
        var found = new List<(double Start, double End)>();
        for (var i = 0; i < units.Count; i++)
        {
            var u = units[i];

            // Not the start of a sentence that goes on, clearly heard ("Ho trovato" … "la mia via.").
            if (i + 1 < units.Count && char.IsLetterOrDigit(u[^1].Text[^1]) && char.IsLower(units[i + 1][0].Text.FirstOrDefault(char.IsLetter))
                && units[i + 1][0].Start - u[^1].End < Segmenter.LongestStray && units[i + 1].Average(w => w.P) >= ClearlyHeard)
            {
                continue;
            }

            if (u.Count <= 2 && u.Average(w => w.P) < HardlyHeard && !u.All(w => vocabulary?.IsName(w.Text) == true))
            {
                found.Add((u[0].Start, u[^1].End));
            }
            else if (u.Count <= 2 && u.Average(w => w.P) < UnsureBelow
                && (i == 0 || u[0].Start - units[i - 1][^1].End >= 1.5) && (i + 1 == units.Count || units[i + 1][0].Start - u[^1].End >= 1.5))
            {
                found.Add((u[0].Start, u[^1].End));
            }
        }

        return found;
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

    /// <summary>One block to ask about.</summary>
    public sealed class Question
    {
        /// <summary>Initializes a new instance of the <see cref="Question"/> class.</summary>
        /// <param name="from">Start.</param>
        /// <param name="to">End.</param>
        /// <param name="words">The film's words.</param>
        /// <param name="written">The language they should be in.</param>
        /// <param name="vocabulary">Words of the language and names.</param>
        /// <param name="seconds">Length of the film.</param>
        public Question(double from, double to, IReadOnlyList<Word> words, string written, Vocabulary? vocabulary, double seconds)
        {
            From = from;
            To = to;

            // Listen to at least as long as the words take to say, up to the next word heard: the times Whisper
            // gives to invented text can be squeezed into a fraction of a second.
            Words = words.Where(w => Within(w, from, to)).ToList();
            var said = Words.Sum(w => WordTiming.Usual(w.Text)) * 0.8;
            var next = words.Where(w => w.Start > to + 0.01).Select(w => w.Start).DefaultIfEmpty(seconds).First();
            HearTo = to - from >= said ? to : Math.Max(to, Math.Min(from + said, next - 0.05));

            // What was written: real words of the right language, only heard with little confidence? Then this is
            // a second listen to do better, hardly ever a reason to take the words out.
            var text = string.Join(' ', Words.Select(w => w.Text));
            Language = TextLanguage.Detect(text, written, vocabulary);
            P = Words.Count > 0 ? Words.Average(w => w.P) : 0;
            Half = TextLanguage.Knows(written) && Half(Words, vocabulary);
            Alien = TextLanguage.Knows(written) && vocabulary is not null && vocabulary.Alien(Words.Select(w => w.Text)) >= AlienFrom
                && Sentences(words).Where(s => s[^1].End > from && s[0].Start < to).All(s => vocabulary.Alien(s.Select(w => w.Text)) >= AlienFrom);
            Piece = Words.Count > 0 && char.IsLower(Words[0].Text.FirstOrDefault(char.IsLetter)) && !SentenceMarks.Ends(Words[^1].Text);
            Elsewhere = Words.Count is 1 or 2 && Sentences(words).Any(s => s.Count == Words.Count && (s[^1].End < from || s[0].Start > to) && s.Average(w => w.P) >= SureName && Alike(s, Words));
            OnlyUnsure = Words.Count > 0 && (Language.Length == 0 || Language == written) && !TextLanguage.LooksForeign(text, written, vocabulary, P < SureName);
        }

        /// <summary>Gets the start.</summary>
        public double From { get; }

        /// <summary>Gets the end of what was written.</summary>
        public double To { get; }

        /// <summary>Gets the end of what to listen to.</summary>
        public double HearTo { get; }

        /// <summary>Gets what was written there.</summary>
        public List<Word> Words { get; }

        /// <summary>Gets the language it is written in, or empty when it can't be told.</summary>
        public string Language { get; }

        /// <summary>Gets how sure Whisper was.</summary>
        public double P { get; }

        /// <summary>Gets a value indicating whether it reads like the film's language, only heard with little confidence.</summary>
        public bool OnlyUnsure { get; }

        /// <summary>Gets a value indicating whether its words look like none of the language, though they may be names.</summary>
        public bool Alien { get; }

        /// <summary>Gets a value indicating whether it is a piece of a sentence: no capital, no mark at its end.</summary>
        public bool Piece { get; }

        /// <summary>Gets a value indicating whether a line as short is said again elsewhere, heard clearly.</summary>
        public bool Elsewhere { get; }

        /// <summary>Gets a value indicating whether many of its words, though not most, are out of place.</summary>
        public bool Half { get; }

        /// <summary>Gets or sets a value indicating whether the second engine wrote nothing of the language there either.</summary>
        public bool Deaf { get; set; }

        /// <summary>Gets a value indicating whether it was heard clearly, all but a word that doesn't exist.</summary>
        public bool Clearly { get; init; }
    }

    // From this share of words that can't be of the language on, a line is worth asking about even when it is heard
    // clearly and its words have a capital, as names do.
    private const double AlienFrom = 0.5;

    // Unknown words with a capital, heard at least this clearly, are taken for names.
    private const double SureName = 0.8;

    // A line with a word that doesn't exist is worth hearing again below this.
    private const double DoubtBelow = 0.72;

    // Heard better than that, the line is right but for that word ("nessuna treda se la scampi"): at most this many are
    // heard again, the least sure first.
    private const int MostMisheardOnCpu = 15;
    private const int MostMisheardOnGpu = 30;

    // A word belongs to a stretch if it starts inside it; one that starts as the stretch ends ("Fuoco!" right after)
    // is the next line, not part of it.
    private static bool Within(Word w, double from, double to) => w.Start >= from - 0.01 && (w.Start < to - 0.005 || w.Start <= from + 0.01);

    private static void Replace(ref List<Word> words, double from, double to, List<Word>? with)
        => words = words.Where(w => !Within(w, from, to)).Concat(with ?? []).OrderBy(w => w.Start).ToList();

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
    /// <param name="vocabulary">Optional words of the written language and names of the film.</param>
    /// <returns>Start and end of each stretch, in time order.</returns>
    public static List<(double Start, double End)> Suspicious(IReadOnlyList<Word> words, string written, Vocabulary? vocabulary = null)
    {
        var textCheck = TextLanguage.Knows(written);
        var units = SplitRuns(Sentences(words), written, vocabulary);

        // 1 = odd (another language, or very unsure), 0 = can't tell, -1 = fine.
        var state = new int[units.Count];
        var alien = new bool[units.Count];
        var badly = new bool[units.Count];
        var whole = new Dictionary<double, List<Word>>();
        foreach (var s in Sentences(words))
        {
            foreach (var w in s)
            {
                whole.TryAdd(w.Start, s);
            }
        }
        for (var i = 0; i < units.Count; i++)
        {
            var unit = units[i];
            var text = string.Join(' ', unit.Select(w => w.Text));
            var lang = TextLanguage.Detect(text, written, vocabulary);
            var otherLanguage = (textCheck || (lang.Length == 2 && !TextLanguage.Knows(lang))) && lang.Length > 0 && lang != written;
            var unsure = unit.Count >= 3 && unit.Average(w => w.P) < UnsureBelow;

            // The whole sentence, not a piece of it: a real one can hold the name of a foreign dish or song.
            alien[i] = textCheck && vocabulary is not null && vocabulary.Alien(unit.Select(w => w.Text)) >= AlienFrom
                && whole.TryGetValue(unit[0].Start, out var sentence) && vocabulary.Alien(sentence.Select(w => w.Text)) >= AlienFrom;
            // A word that doesn't exist in a line heard so and so ("Gliate una Bene Gesserit", "Adam Rishia Zanta"): the
            // second time often says it right.
            var p = unit.Average(w => w.P);
            var unknown = vocabulary is null || !textCheck ? 0 : unit.Count(w => !w.Both && w.Text.Count(char.IsLetter) >= 4 && vocabulary.Strange(w.Text) >= 1);
            unsure |= unit.Count >= 2 && unknown >= 1 && p < DoubtBelow;
            var nonsense = alien[i] || TextLanguage.LooksForeign(text, written, vocabulary, unit.Average(w => w.P) < SureName) || (textCheck && Half(unit, vocabulary));

            // Nor are crumbs of words ("Sai, è fa' ha oggi, no, ci va' fa' i dati").
            unsure |= textCheck && Crumbs(unit);

            // A few words with one that doesn't exist ("Mi nazi ho deji"): the little ones say the film's language, but
            // beside another one they go with it.
            var doubtful = unit.Count <= 6 && vocabulary?.HasUnknown(unit.Select(w => w.Text)) == true;
            badly[i] = unsure && !otherLanguage && !nonsense;
            state[i] = otherLanguage || unsure || nonsense ? 1 : lang == written && !doubtful ? -1 : 0;
        }

        // A shout of one or two real words right after a stretch in another language ("Fuoco!", "Basta!"), or a short
        // sentence of frequent words ("Non chiedo altro."), is the film's language: it must not be swallowed by
        // the stretch beside it.
        for (var i = 0; i < units.Count; i++)
        {
            if (state[i] == 0 && ((units[i].Count <= 2 && RealWords(units[i], vocabulary)) || (vocabulary is not null && units[i].All(w => vocabulary.Strange(w.Text) == 0) && vocabulary.Own(units[i].Select(w => w.Text)))))
            {
                state[i] = -1;
            }
        }

        // Short sentences that can't tell ("Sa capitale est Paris.") go with the odd ones they touch, but not real
        // words beside ones that can't be of the language ("È spaventata" and "Gislavà!"), nor beside a line only heard badly.
        bool Drags(int odd, int i) => state[odd] == 1 && !((alien[odd] || badly[odd]) && vocabulary is not null && vocabulary.Strangeness(units[i].Select(w => w.Text)) == 0);
        for (var changed = true; changed;)
        {
            changed = false;
            for (var i = 0; i < units.Count; i++)
            {
                if (state[i] != 0)
                {
                    continue;
                }

                var left = i > 0 && Drags(i - 1, i) && units[i][0].Start - units[i - 1][^1].End < 2;
                var right = i + 1 < units.Count && Drags(i + 1, i) && units[i + 1][0].Start - units[i][^1].End < 2;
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

        // Whisper's times for invented text can be squeezed into a blink: a stretch with several words counts anyway,
        // and so does a single word that can't be of the language.
        return merged.Where(s => s.End - s.Start >= 1.2 || units.Where((u, i) => alien[i] || (state[i] == 1 && u.Count <= 3 && vocabulary?.HasUnknown(u.Select(w => w.Text)) == true)).Any(u => u[0].Start >= s.Start - 0.01 && u[0].Start <= s.End) || words.Count(w => w.Start >= s.Start - 0.01 && w.Start <= s.End + 0.01) >= 4).ToList();
    }

    /// <summary>
    /// Made-up words and real ones in the same line ("Fashur rikazim Fuoco!", "Ki rassi astilgoi, dobbiamo andare"):
    /// Whisper often writes them without a full stop between. Three made-up words or more in a row become a line of
    /// their own, and so do the real ones before and after them, so those are kept.
    /// </summary>
    private static List<List<Word>> SplitRuns(List<List<Word>> units, string written, Vocabulary? vocabulary)
    {
        if (vocabulary is null || !TextLanguage.Knows(written))
        {
            return units;
        }

        // What is left beside a run stands by itself: a few words, nearly all real, or, after it, a new sentence of
        // everyday ones. A word or two before it belong to it ("Fai tur þeirra erum").
        // Nor does a line that stops at a little word, not heard for sure ("Mi nazi ho a", "Mio Signore Ma").
        bool Stands(List<Word> part) => part.Count == 0
            || (part.Count >= 3 && !((Languages.IsWeakEnd(written, part[^1].Text) || Languages.IsGoodStart(written, part[^1].Text)) && part.Average(w => w.P) < SureName) && part.Sum(w => vocabulary.Strange(w.Text)) <= part.Count / 4.0)
            || (part.Count <= 2 && char.IsUpper(part[0].Text.FirstOrDefault(char.IsLetter)) && vocabulary.Everyday(part.Select(w => w.Text)));
        var result = new List<List<Word>>();
        foreach (var whole in units)
        {
            var unit = whole;
            for (var at = 0; at < unit.Count;)
            {
                if (vocabulary.Strange(unit[at].Text) == 0)
                {
                    at++;
                    continue;
                }

                // The run goes on over one short real word between two strange ones ("zelhan su gondo").
                var end = at;
                double strange = 0;
                for (var i = at; i < unit.Count; i++)
                {
                    var s = vocabulary.Strange(unit[i].Text);
                    if (s > 0)
                    {
                        strange += s;
                        end = i;
                    }
                    else if (i > end + 1 || unit[i].Text.Count(char.IsLetter) > 3)
                    {
                        break;
                    }
                }

                if (at <= 2 && strange >= 2.5)
                {
                    at = 0;
                }

                var left = unit.GetRange(0, at);
                var right = unit.GetRange(end + 1, unit.Count - end - 1);
                if (strange >= 2.5 && (left.Count > 0 || right.Count > 0) && Stands(left))
                {
                    if (left.Count > 0)
                    {
                        result.Add(left);
                    }

                    if (!Stands(right))
                    {
                        // Not clear where the real words start again: they stay with the run.
                        result.Add(unit.GetRange(at, unit.Count - at));
                        unit = new List<Word>();
                        break;
                    }

                    result.Add(unit.GetRange(at, end - at + 1));
                    unit = right;
                    at = 0;
                    continue;
                }

                at = end + 1;
            }

            if (unit.Count > 0)
            {
                result.Add(unit);
            }
        }

        return result;
    }

    /// <summary>Whether a short line is made of real words of the language (or, with no word list, heard clearly).</summary>
    private static bool RealWords(List<Word> unit, Vocabulary? vocabulary)
        => vocabulary?.Everyday(unit.Select(w => w.Text)) ?? (unit.Any(w => w.Text.Any(char.IsLetter)) && unit.Average(w => w.P) >= 0.6);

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
