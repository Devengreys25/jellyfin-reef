using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Jellyfin.Plugin.Scribe.Text;

namespace Jellyfin.Plugin.Scribe.Engines;

/// <summary>
/// One film heard by two engines. A word both write is right 99 times in 100; where they differ, what Whisper wrote is wrong
/// half of the times. So the two are laid side by side, and where they differ the surer one is taken, words that don't
/// exist counting against it. No word is made up: each was heard by one of the two.
/// </summary>
public static class TwoEars
{
    // Measured on 48 half minutes of Italian, with turbo and with large-v3 (71 and 81 words wrong alone, 59 and 49 together).
    private const double Margin = 0.1;
    private const double NoWord = 0.3;

    // With a table of which words go together, what each clue is worth: how much surer it is, that its words exist, that they make
    // sense where they are (each word more makes a line less likely by about Each: a longer one is not worse for that). Measured on
    // 640 places of a film where the two differ, read one by one, and on an hour and a half of other talk whose words are known.
    // Hearing the same places again with the sound a little changed adds nothing: 1,170 words wrong without, 1,186 with.
    private const double ByEar = 5.7;
    private const double Real = 0.8;
    private const double Sense = 0.12;

    // More than this the sense doesn't count: over a long line the little doubts about each word add up to a certainty.
    private const double Enough = 6;
    private const double EnoughForOne = 8;
    private const double Each = 5.5;
    private const double Added = 9.3;
    private const double Doubt = 1;
    private const double Spaces = 1;

    // How much surer it must be to take the place of a name of the film, which Whisper was told and the other wasn't.
    private const double Lost = 0.14;

    // A call closer than this may as well have gone the other way.
    private const double Unclear = 0.3;

    // From this share of words that don't exist on, nothing in it can be read; and how many fewer the other must have.
    private const double Unreadable = 0.5;
    private const double Better = 0.3;

    // Something only the second engine heard must be clear.
    private const double Alone = 0.7;
    private const double Certain = 0.85;

    // Whisper can write the first words of a line seconds before they are said. Farther than this it is another word, in
    // seconds; and each second apart counts a little against it.
    private const double Far = 12;
    private const double Second = 0.03;

    // Silence in both that starts a new piece to compare, in seconds; less where people never stop talking.
    private const double Silence = 6;
    private const long Most = 9_000_000;

    private const double Gap = 0.55;

    /// <summary>What came out of the comparison.</summary>
    /// <param name="Words">The words, in time order.</param>
    /// <param name="Same">Words both wrote.</param>
    /// <param name="Changed">Places where the second engine was right.</param>
    /// <param name="Added">Words only the second engine heard, kept.</param>
    /// <param name="Doubts">The choices that were a close call.</param>
    public sealed record Joined(List<Word> Words, int Same, int Changed, int Added, List<Doubt> Doubts);

    /// <summary>Puts the two together.</summary>
    /// <param name="first">What the first engine heard, in time order.</param>
    /// <param name="second">What the second one heard.</param>
    /// <param name="vocabulary">Words of the language and names, if there is a list.</param>
    /// <param name="log">Optional log of each place where they differ.</param>
    /// <param name="phrases">Which words go together in the language, if there is a table.</param>
    /// <returns>The words.</returns>
    public static Joined Join(IReadOnlyList<Word> first, IReadOnlyList<Word> second, Vocabulary? vocabulary, Action<string>? log = null, Phrases? phrases = null)
    {
        // The film side by side, from its start to its end: each word both have, and each stretch where they differ.
        var parts = new List<(bool Same, List<Word> A, List<Word> B)>();
        foreach (var (a, b) in Pieces(Placed(first, second), second))
        {
            foreach (var (from, to, at, till) in Differences(a, b))
            {
                parts.Add(from < 0 ? (true, [a[to]], [b[till]]) : (false, a.GetRange(from, to - from), b.GetRange(at, till - at)));
            }
        }

        Reunite(parts, log);
        var judge = new Judge(vocabulary, phrases, parts.Where(p => p.Same).Select(p => p.A[0].Text), [.. first, .. second]);
        var words = new List<Said>();
        var doubts = new List<Doubt>();
        int same = 0, changed = 0, added = 0;
        for (var k = 0; k < parts.Count; k++)
        {
            var (both, had, other) = parts[k];
            if (both)
            {
                // Both: the first one's writing, the surer of the two, and its time if it takes it from the sound.
                var (x, y) = (had[0], other[0]);

                // One of them with an accent no word has ("Mandà" and "Manda").
                x = vocabulary is not null && x.Text != y.Text && vocabulary.Strange(x.Text) >= 0.5 && vocabulary.Strange(y.Text) <= 0 ? x with { Text = Marked(char.IsUpper(x.Text.FirstOrDefault(char.IsLetter)) ? Cased(y.Text, true, false) : y.Text, x.Text) } : x;
                words.Add(new Said(Timed(x, y) with { P = Math.Max(Math.Max(x.P, y.P), SpellFix.UnsureBelow), Both = true }, false, k, y.Text));
                same++;
                continue;
            }

            // The sentence before it again, or the one after it before its time, and the second engine heard it once ("Chiede il perché
            // del ritardo. Chiedere il perché del ritardo."): once.
            if (other.Count == 0 && Again(had, words, parts.Skip(k + 1).TakeWhile(p => p.Same).Take(had.Count).Select(p => p.A[0]).ToList()))
            {
                log?.Invoke($"{Clock(had[0].Start)} {Show(had)} | (nothing) -> said once");
                continue;
            }

            var after = parts.Skip(k + 1).Take(3).SelectMany(p => p.A).Take(2).Select(w => w.Text).ToList();
            var alone = words.Count == 0 || SentenceMarks.Ends(words[^1].Word.Text) || (other.Count > 0 && other[0].Start - words[^1].Word.End > LongestBreath);
            var takes = judge.Takes(words.TakeLast(3).Select(w => w.Word.Text).ToList(), had, other, after, alone);
            log?.Invoke($"{Clock((had.Count > 0 ? had[0] : other[0]).Start)} {Show(had)} | {Show(other)} -> {(takes ? "the second" : "the first")}");
            if (judge.Close is { } close && close < Unclear && (had.Count > 0 || takes))
            {
                var (said, not) = takes ? (other, had) : (had, other);
                var starts = words.Count == 0 || SentenceMarks.Ends(words[^1].Word.Text);
                doubts.Add(new Doubt(said[0].Start, said[^1].End, string.Join(' ', said.Select(w => w.Text)),
                    string.Join(' ', not.Select((w, n) => n == 0 ? Cased(w.Text, starts, judge.Proper(w.Text)) : w.Text)), close));
            }

            if (takes)
            {
                changed += had.Count > 0 ? 1 : 0;
                added += had.Count == 0 ? other.Count : 0;

                // The mark before them is the second engine's too: theirs is the sentence that goes on.
                if (words.Count > 0 && words[^1] is { Other: { } mine } last && last.Part == k - 1)
                {
                    words[^1] = last with { Word = last.Word with { Text = Marked(last.Word.Text, mine) } };
                }
            }

            words.AddRange((takes ? other : had).Select(w => new Said(w, takes, k, null)));
        }

        Settle(words);

        // Where the words pass from one engine to the other, the capital follows the marks now before it.
        var list = new List<Word>();
        for (var i = 0; i < words.Count; i++)
        {
            var w = words[i].Word;
            if (i > 0 && (words[i - 1].Second != words[i].Second || words[i].Part - words[i - 1].Part > 1))
            {
                w = w with { Text = Cased(w.Text, SentenceMarks.Ends(words[i - 1].Word.Text), judge.Proper(w.Text)) };
            }

            // Taken from one or the other, two words can overlap by a hair.
            list.Add(i > 0 && w.Start < list[^1].Start ? w with { Start = list[^1].Start + 0.01, End = Math.Max(w.End, list[^1].Start + 0.05) } : w);
        }

        return new Joined(list, same, changed, added, doubts);
    }

    /// <summary>A line heard once more, in the place of the one written: where the two differ, words both engines wrote stay.</summary>
    /// <param name="line">The line as written.</param>
    /// <param name="fresh">Heard again.</param>
    /// <returns>The line; just what was heard again when no word of it was written by both.</returns>
    public static List<Word> Keep(IReadOnlyList<Word> line, IReadOnlyList<Word> fresh)
    {
        if (!line.Any(w => w.Both))
        {
            return fresh.ToList();
        }

        var a = line.ToList();
        var b = fresh.ToList();
        var words = new List<Word>();
        var mine = true;
        foreach (var (from, to, at, till) in Differences(a, b).SelectMany(d => d.From >= 0 && d.To - d.From == d.Till - d.At ? Enumerable.Range(0, d.To - d.From).Select(n => (From: d.From + n, To: d.From + n + 1, At: d.At + n, Till: d.At + n + 1)) : [d]))
        {
            // Both the same word; or a stretch where they differ, and it stays when both engines wrote all of it. Something heard
            // between two words they agree on is not added.
            var stays = from < 0 || (to > from ? a.GetRange(from, to - from).TrueForAll(w => w.Both) : (from == 0 || a[from - 1].Both) && (to == a.Count || a[to].Both));
            var (list, k, end) = from < 0 ? (a, to, to + 1) : stays ? (a, from, to) : (b, at, till);
            for (; k < end; k++)
            {
                var w = list[k];
                if (words.Count > 0 && mine != stays)
                {
                    var name = k > 0 && char.IsUpper(w.Text.FirstOrDefault(char.IsLetter)) && !SentenceMarks.Ends(list[k - 1].Text);
                    w = w with { Text = Cased(w.Text, SentenceMarks.Ends(words[^1].Text), name) };
                }

                words.Add(words.Count > 0 && w.Start <= words[^1].Start ? w with { Start = words[^1].Start + 0.01, End = Math.Max(w.End, words[^1].Start + 0.05) } : w);
                mine = stays;
            }
        }

        return words;
    }

    // Whether some words only the first engine has are the ones after them, or before, written once more: four or more, the same but
    // for the first or the last.
    private static bool Again(List<Word> had, List<Said> before, List<Word> after)
    {
        var a = had.ConvertAll(w => Hallucinations.Key(w.Text));
        bool Same(List<string> other) => a.Zip(other).Count(p => p.First == p.Second) is var same && other.Count >= a.Count - 1 && same >= Math.Max(LongEnough, a.Count - 1) && a.Sum(t => t.Length) >= 14;
        return a.Count >= LongEnough && (Same(after.ConvertAll(w => Hallucinations.Key(w.Text)))
            || (before.Count >= a.Count && before.TakeLast(a.Count).All(w => w.Other is not null) && Same(before.TakeLast(a.Count).Select(w => Hallucinations.Key(w.Word.Text)).ToList())));
    }

    private const int LongEnough = 4;

    // After a silence as long as this a new sentence starts, mark or not.
    private const double LongestBreath = 3;

    private static string Key(List<Word> l) => string.Join(' ', l.Select(w => Hallucinations.Key(w.Text)));

    // A word as it goes into the subtitles: whose it is, the part of the film it comes from, and how the second engine wrote it
    // when both have it.
    private sealed record Said(Word Word, bool Second, int Part, string? Other);

    // Words Whisper wrote long before a silence they come after ("Deve leggere le basi", a minute and a half before the film
    // speaks): where the second engine heard nothing there and the same ones after it, they go beside the word they belong with.
    private static List<Word> Placed(IReadOnlyList<Word> first, IReadOnlyList<Word> second)
    {
        const int Longest = 12;
        var list = first.ToList();
        var x = second.Select(w => Hallucinations.Key(w.Text)).ToList();
        var j = 0;
        for (var i = 1; i < list.Count; i++)
        {
            var silence = list[i].Start - list[i - 1].End;
            if (silence < Silence)
            {
                continue;
            }

            while (j < second.Count && second[j].End < list[i].Start - Math.Min(silence, 8))
            {
                j++;
            }

            // The last words before the silence, as many as the second engine has together after it.
            var last = list.GetRange(Math.Max(0, i - Longest), i - Math.Max(0, i - Longest)).Select(w => Hallucinations.Key(w.Text)).ToList();
            for (var n = last.Count; n >= 2; n--)
            {
                var run = last.TakeLast(n).ToList();
                var at = Enumerable.Range(j, Math.Max(0, second.Count - n + 1 - j)).TakeWhile(k => second[k].Start < list[i].Start + 2).Where(k => x.Skip(k).Take(n).SequenceEqual(run)).DefaultIfEmpty(-1).First();
                var (from, to) = (list[i - n].Start, list[i - 1].End);
                if (at < 0 || second[at].Start - list[i - n].Start < Silence / 2 || second.Skip(Math.Max(0, j - 60)).Take(120).Any(w => (w.Start + w.End) / 2 is var t && t > from && t < to))
                {
                    continue;
                }

                // In their order: before the word the silence ends with.
                var limit = list[i].Start;
                for (var k = 1; k <= n; k++)
                {
                    var w = second[at + n - k];
                    var start = Math.Min(w.Start, limit - 0.1);
                    list[i - k] = list[i - k] with { Start = start, End = Math.Min(Math.Max(w.End, start + 0.08), limit) };
                    limit = start;
                }

                break;
            }
        }

        return list;
    }

    // A sentence the first engine wrote with times by guess, in a silence of the second, which heard the same one a little before or
    // after, where the first has nothing: said once, there.
    private static void Reunite(List<(bool Same, List<Word> A, List<Word> B)> parts, Action<string>? log)
    {
        const double Near = 45;
        const double Most = 0.75;
        for (var k = 0; k < parts.Count; k++)
        {
            var (same, had, beside) = parts[k];
            if (same || had.Count < 2 || had.Exists(w => w.Exact) || had.Sum(w => w.Text.Count(char.IsLetter)) < 6)
            {
                continue;
            }

            bool Said(int i)
            {
                var (both, mine, other) = parts[i];
                return !both && mine.Count == 0 && other.Count == had.Count && Math.Abs(other[0].Start - had[0].Start) <= Near
                    && had.Zip(other).Count(p => Hallucinations.Key(p.First.Text) == Hallucinations.Key(p.Second.Text)) >= Math.Max(2, had.Count * Most);
            }

            var at = Enumerable.Range(1, 60).SelectMany(d => new[] { k + d, k - d }).Where(i => i >= 0 && i < parts.Count).Cast<int?>().FirstOrDefault(i => Said(i!.Value));
            if (at is not { } there)
            {
                continue;
            }

            log?.Invoke($"{Clock(had[0].Start)} {Show(had)} is the line heard at {Clock(parts[there].B[0].Start)}, written once");
            var words = had.Zip(parts[there].B).Select(p => (true, new List<Word> { Timed(p.First, p.Second) }, new List<Word> { p.Second })).ToList();
            parts[k] = (false, [], beside);
            parts.RemoveAt(there);
            parts.InsertRange(there, words);
            k += there < k ? words.Count - 1 : 0;
        }

        parts.RemoveAll(p => p.A.Count == 0 && p.B.Count == 0);
    }

    // A word with the mark another writing of it has at its end.
    private static string Marked(string text, string like)
    {
        const string Marks = ".,!?;:…";
        var bare = text.TrimEnd(Marks.ToCharArray());
        return bare.Length == 0 ? text : bare + like[like.TrimEnd(Marks.ToCharArray()).Length..];
    }

    private static string Cased(string text, bool starts, bool proper)
    {
        var at = 0;
        while (at < text.Length && !char.IsLetter(text[at]))
        {
            at++;
        }

        // A word all in capitals ("DVD") stays so, and one after its article ("L'Aquila").
        if (at == text.Length || (!starts && (proper || text.Skip(at + 1).Any(char.IsUpper))))
        {
            return text;
        }

        return text[..at] + (starts ? char.ToUpperInvariant(text[at]) : char.ToLowerInvariant(text[at])) + text[(at + 1)..];
    }

    // Which of two hearings is the right one.
    private sealed class Judge
    {
        private readonly Vocabulary? _vocabulary;
        private readonly Phrases? _phrases;
        private readonly HashSet<string> _proper;
        private readonly bool _nouns;
        private readonly Dictionary<string, double> _film;

        public Judge(Vocabulary? vocabulary, Phrases? phrases, IEnumerable<string> agreed, IReadOnlyList<Word> all)
        {
            _vocabulary = vocabulary;
            _phrases = phrases;

            // Written with a capital away from the start of a sentence, and never without one: a name.
            var inside = Enumerable.Range(1, Math.Max(0, all.Count - 1)).Where(i => !SentenceMarks.Ends(all[i - 1].Text) && all[i].Start - all[i - 1].End < 1).Select(i => Bare(all[i].Text)).Where(t => t.Length > 0).ToList();
            var small = inside.Where(t => char.IsLower(t[0])).ToHashSet(StringComparer.Ordinal);
            _proper = inside.Where(t => char.IsUpper(t[0]) && !small.Contains(t.ToLowerInvariant())).Select(t => t.ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);

            // German writes every noun so: there a capital is never taken away.
            _nouns = inside.Count(t => char.IsUpper(t[0])) > inside.Count * 0.12;

            // How much of the film each word is, among those both engines wrote: what is said once is said again.
            var said = agreed.SelectMany(Phrases.Words).ToList();
            _film = said.GroupBy(w => w, StringComparer.Ordinal).ToDictionary(g => g.Key, g => (double)g.Count() / said.Count, StringComparer.Ordinal);
        }

        // How close the last call was, as a difference in how surely the two were heard; null when it wasn't one.
        public double? Close { get; private set; }

        public bool Proper(string text) => _nouns || IsName(text) || _proper.Contains(Bare(text).ToLowerInvariant());

        // Whether what the second engine heard takes the place of the first one's words.
        public bool Takes(List<string> before, List<Word> had, List<Word> other, List<string> after, bool starts = false)
        {
            Close = null;
            if (other.Count == 0 || other.All(Broken))
            {
                return false;
            }

            // Another language, written by ear by both: no version is the right one, and with a word of the second in its middle
            // it would no longer look like what it is.
            if (Nonsense(had, other))
            {
                return false;
            }

            if (had.Count == 0)
            {
                // The word beside it once more: nobody writes a stammer.
                var keys = other.Select(w => Hallucinations.Key(w.Text)).ToList();
                if (keys.SequenceEqual(before.TakeLast(keys.Count).Select(Hallucinations.Key)) || keys.SequenceEqual(after.Take(keys.Count).Select(Hallucinations.Key)))
                {
                    return false;
                }

                // Beside a name of the film, which the second engine was not told: a vowel it heard as a word of its own ("a Rakis").
                if (other is [{ Text: var one }] && one.Count(char.IsLetter) <= 1 && (IsName(before.LastOrDefault()) || IsName(after.FirstOrDefault())))
                {
                    return false;
                }

                // The words after it go on in small letters from nothing: here is how the sentence starts ("Trentotto" … "milioni di").
                if (other.Count <= 2 && Sure(other) >= Certain && Strange(other) <= 0 && char.IsUpper(other[0].Text[0]) && starts
                    && after.FirstOrDefault() is { Length: > 1 } next && char.IsLower(next[0]) && !SentenceMarks.Ends(other[^1].Text))
                {
                    Close = null;
                    return true;
                }

                Close = Sure(other) - Alone;
                return Sure(other) >= Alone && Strange(other) < 0.3 && !(_vocabulary is not null && other.All(w => _vocabulary.English(w.Text)))
                    && (_phrases is null || Fits(before, other, after, Added) > Fits(before, had, after, Added));
            }

            // The same thing written another way ("5 euro" and "cinque euro", "Sudafrica" and "Sud Africa"): the first one's. Nor
            // is a word cut short better than the whole one ("Cos" for "Così").
            var (x, y) = (Letters(had), Letters(other));

            // The same letters with the spaces elsewhere ("Risparmi a mio padre" and "Risparmia mio padre", "contrabbandone" and
            // "contrabbando ne"): both heard the same thing, and which words go together tells what it is.
            if (x == y && _phrases is not null && _vocabulary is not null && had.Count != other.Count && !(x + y).Any(char.IsDigit))
            {
                return Sure(other) > Sure(had) && Strange(other) <= 0 && Fits(before, other, after, 0) > Fits(before, had, after, 0) + Spaces;
            }

            if (x == y || (y.Length < x.Length && x.StartsWith(y, StringComparison.Ordinal) && Strange([other[^1]]) > 0) || (had.Exists(w => w.Text.Any(char.IsDigit)) && !other.Exists(w => w.Text.Any(char.IsDigit))))
            {
                return false;
            }

            // A name the film says, but for its last letter ("Chan." for "Chani"): put right later, not lost for a common word.
            if (had is [{ Text: var cut }] && Bare(cut) is { Length: >= 4 } start && char.IsUpper(start[0]) && Sure(other) - Sure(had) < Better
                && _proper.Any(n => n.Length == start.Length + 1 && n.StartsWith(start, StringComparison.OrdinalIgnoreCase) && _film.ContainsKey(n)) && !other.Exists(w => IsName(w.Text)))
            {
                return false;
            }

            // Whisper was told the names of the film, the other wasn't: one it wrote is not lost easily.
            bool Named(List<Word> l) => l.Exists(w => char.IsUpper(w.Text.FirstOrDefault(char.IsLetter)) && IsName(w.Text));
            var name = Named(had) && !Named(other) ? Lost : 0;

            // Words that sound like a name no list has, and are none: the name, as well as the other could write it ("Sietch Tabr"
            // and "Sit Tab").
            if (name > 0 && had.SelectMany(w => w.Text.Split(' ')).All(t => _vocabulary!.IsName(t) && _vocabulary.Unlisted(t)) && GlossaryFixer.Similarity(GlossaryFixer.Sound(x), GlossaryFixer.Sound(y)) >= 0.5)
            {
                return false;
            }

            if (_phrases is null)
            {
                var surer = Sure(other) - (NoWord * Strange(other)) - Sure(had) + (NoWord * Strange(had)) - Margin - name;
                Close = Math.Abs(surer);
                return surer > 0;
            }

            var enough = had.Count == 1 && other.Count == 1 ? EnoughForOne : Enough;
            var better = (ByEar * (Sure(other) - Sure(had))) + (Real * (Strange(had) - Strange(other))) + (Sense * Math.Clamp(Fits(before, other, after, Each) - Fits(before, had, after, Each), -enough, enough)) - Doubt - (ByEar * name);
            Close = Math.Abs(better) / ByEar;
            return better > 0;
        }

        // A name put right is one word with spaces inside ("Sietch Tabr").
        private bool IsName(string? text) => text is { Length: > 0 } && text.Split(' ').All(t => _vocabulary?.IsName(t) == true);

        // Whether the first one's words are mostly ones that don't exist, and the second one's no better: as strange, English, or
        // a word or two in the place of many.
        private bool Nonsense(List<Word> had, List<Word> other)
        {
            if (_vocabulary is null || had.Count == 0)
            {
                return false;
            }

            var (first, second) = (Strange(had), Strange(other));
            if (other.Count(w => _vocabulary.English(w.Text)) is var english && (english >= 2 || (english == 1 && other.Count <= 3)) && !had.Exists(w => _vocabulary.English(w.Text)))
            {
                return true;
            }

            return had.Count >= 2 && first >= (had.Count == 2 ? Unreadable * 1.5 : Unreadable) && (second > (first >= 0.7 ? 0.2 : Math.Min(first - Better, Unreadable * 0.7)) || (had.Count >= 4 && (other.Count < 3 || second > 0.2) && Letters(other).Length < Letters(had).Length * 0.5));
        }

        // How well some words go with those around them: each word counts for what it is worth more than any would.
        private double Fits(List<string> before, List<Word> words, List<string> after, double each)
        {
            var b = Phrases.Words(string.Join(' ', before));
            var w = Phrases.Words(string.Join(' ', words.Select(x => x.Text)));
            return _phrases!.Likely(b, w, Phrases.Words(string.Join(' ', after)), _film) + (each * w.Count);
        }

        private bool Broken(Word w) => Hallucinations.Key(w.Text) is { Length: 1 } k && char.IsLetter(k[0]) && _vocabulary?.Letter(w.Text) == false;

        private double Strange(List<Word> l) => _vocabulary is null ? 0 : l.Average(w => Broken(w) ? 1 : _vocabulary.Strange(w.Text));

        private static double Sure(List<Word> l) => l.Average(w => w.P);

        private static string Letters(List<Word> l) => string.Concat(l.Select(w => Hallucinations.Key(w.Text))).Replace(" ", string.Empty, StringComparison.Ordinal);

        private static string Bare(string text) => new(text.SkipWhile(c => !char.IsLetter(c)).TakeWhile(char.IsLetter).ToArray());
    }

    // The second engine takes the times of its words from the sound. Whisper does too, and even closer, when it is asked to;
    // what it heard without being asked (in an older version, or translating) has times by guess.
    private static Word Timed(Word x, Word y) => x.Exact ? x : x with { Start = y.Start, End = Math.Max(y.End, y.Start + 0.08), Exact = true };

    private static bool Paused(string text) => text.TrimEnd('"', '»', '”', ')') is { Length: > 0 } t && t[^1] is '.' or ',' or '!' or '?' or ';' or ':' or '…';

    // Words only the first engine has, with times by guess, between two whose time is known: said between them, each for as long
    // as its letters take. Where there is more room than that, beside the word they go on from or lead to: a mark tells which.
    private static void Settle(List<Said> words)
    {
        const double Letter = 0.065;
        static double Takes(Word w) => 0.06 + (Letter * Math.Max(1, w.Text.Count(char.IsLetterOrDigit)));
        for (var i = 0; i < words.Count; i++)
        {
            if (words[i].Second || words[i].Word.Exact)
            {
                continue;
            }

            var to = i;
            while (to < words.Count && !words[to].Second && !words[to].Word.Exact)
            {
                to++;
            }

            var run = words.GetRange(i, to - i).ConvertAll(w => w.Word);
            var from = i > 0 ? words[i - 1].Word.End : double.MinValue;
            var until = to < words.Count ? words[to].Word.Start : double.MaxValue;

            // Only the words between two others: a whole line has its own pauses, and where it is said nobody else knows.
            if (i > 0 && to < words.Count && until - from < 4 && run.Count <= 8)
            {
                var needed = run.Sum(Takes);
                var room = Math.Max(0.05 * run.Count, until - from);
                var each = Math.Min(1, room / needed);
                var last = Math.Max(from, until - (needed * each));
                var (before, after) = (Paused(words[i - 1].Word.Text), Paused(run[^1].Text));
                var at = before == after ? Math.Clamp(run[0].Start, from, last) : before ? last : from;
                for (var k = 0; k < run.Count; k++)
                {
                    var end = at + (Takes(run[k]) * each);
                    words[i + k] = words[i + k] with { Word = run[k] with { Start = at, End = end } };
                    at = end;
                }
            }

            i = to - 1;
        }
    }

    // The film in pieces short enough to compare word by word: from a silence in both to the next.
    private static IEnumerable<(List<Word> A, List<Word> B)> Pieces(IReadOnlyList<Word> first, IReadOnlyList<Word> second, double silence = Silence)
    {
        int i = 0, j = 0;
        while (i < first.Count || j < second.Count)
        {
            var a = new List<Word>();
            var b = new List<Word>();
            var end = double.NegativeInfinity;
            while (i < first.Count || j < second.Count)
            {
                var takesFirst = j >= second.Count || (i < first.Count && first[i].Start <= second[j].Start);
                var w = takesFirst ? first[i] : second[j];
                if (a.Count + b.Count > 0 && w.Start - end >= silence)
                {
                    break;
                }

                (takesFirst ? a : b).Add(w);
                end = Math.Max(end, w.End);
                i += takesFirst ? 1 : 0;
                j += takesFirst ? 0 : 1;
            }

            if ((long)a.Count * b.Count <= Most || silence < 0.1)
            {
                yield return (a, b);
                continue;
            }

            foreach (var piece in Pieces(a, b, silence / 2))
            {
                yield return piece;
            }
        }
    }

    // The words side by side: (-1, i, _, j) for a word both have, or the stretch of each where they differ.
    private static IEnumerable<(int From, int To, int At, int Till)> Differences(List<Word> a, List<Word> b)
    {
        var x = a.Select(w => Hallucinations.Key(w.Text)).ToList();
        var y = b.Select(w => Hallucinations.Key(w.Text)).ToList();
        int n = a.Count, m = b.Count;
        var cost = new float[n + 1, m + 1];
        for (var i = 1; i <= n; i++)
        {
            cost[i, 0] = (float)(i * Gap);
        }

        for (var j = 1; j <= m; j++)
        {
            cost[0, j] = (float)(j * Gap);
        }

        float Sub(int i, int j) => Math.Abs(a[i].Start - b[j].Start) is var apart && apart > Far ? 9 : (float)((x[i] == y[j] ? 0 : 1 - (0.5 * GlossaryFixer.Similarity(x[i], y[j]))) + (apart * Second));
        for (var i = 1; i <= n; i++)
        {
            for (var j = 1; j <= m; j++)
            {
                cost[i, j] = Math.Min(cost[i - 1, j - 1] + Sub(i - 1, j - 1), Math.Min(cost[i - 1, j], cost[i, j - 1]) + (float)Gap);
            }
        }

        // From the end back to the start, then turned round.
        var steps = new List<(int I, int J, bool Same)>();
        for (int i = n, j = m; i > 0 || j > 0;)
        {
            if (i > 0 && j > 0 && Math.Abs(cost[i, j] - (cost[i - 1, j - 1] + Sub(i - 1, j - 1))) < 1e-4)
            {
                i--;
                j--;
                steps.Add((i, j, x[i] == y[j]));
            }
            else if (i > 0 && Math.Abs(cost[i, j] - (cost[i - 1, j] + (float)Gap)) < 1e-4)
            {
                i--;
                steps.Add((i, -1, false));
            }
            else
            {
                j--;
                steps.Add((-1, j, false));
            }
        }

        steps.Reverse();
        int from = 0, at = 0, to = 0, till = 0;
        foreach (var (i, j, equal) in steps)
        {
            if (!equal)
            {
                to = i >= 0 ? i + 1 : to;
                till = j >= 0 ? j + 1 : till;
                continue;
            }

            if (to > from || till > at)
            {
                yield return (from, to, at, till);
            }

            yield return (-1, i, 0, j);
            (from, to, at, till) = (i + 1, i + 1, j + 1, j + 1);
        }

        if (to > from || till > at)
        {
            yield return (from, to, at, till);
        }
    }

    private static string Show(List<Word> l) => l.Count == 0 ? "(nothing)" : string.Join(' ', l.Select(w => w.Text)) + " [" + l.Average(w => w.P).ToString("0.00", CultureInfo.InvariantCulture) + "]";

    private static string Clock(double s) => TimeSpan.FromSeconds(Math.Max(0, s)).ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture);
}
