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
    // 640 places of a film where the two differ, read one by one: by sureness alone the second engine's words were taken rightly
    // 187 times and wrongly 86, like this 163 and 47; and less than that where it is asked again.
    private const double ByEar = 5.7;
    private const double Real = 0.8;
    private const double Sense = 0.12;
    private const double Each = 5.5;
    private const double Added = 9.3;
    private const double Doubt = 1;

    // How much surer it must be to take the place of a name of the film, which Whisper was told and the other wasn't; and when it
    // wrote something else one of the other times, twice as much when all of them. A little less when it wrote the same every time.
    private const double Lost = 0.14;
    private const double Unsaid = 0.05;

    // A call closer than this may as well have gone the other way.
    private const double Unclear = 0.3;

    // Something only the second engine heard must be clear.
    private const double Alone = 0.7;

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
    /// <param name="again">What the second engine heard the other times, the sound a little changed.</param>
    /// <returns>The words.</returns>
    public static Joined Join(IReadOnlyList<Word> first, IReadOnlyList<Word> second, Vocabulary? vocabulary, Action<string>? log = null, Phrases? phrases = null, IReadOnlyList<IReadOnlyList<Word>>? again = null)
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

        var judge = new Judge(vocabulary, phrases, parts.Where(p => p.Same).Select(p => p.A[0].Text), [.. first, .. second]);
        var witnesses = (again ?? []).Select(w => new Witness(second, w)).ToList();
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
                words.Add(new Said(Timed(x, y) with { P = Math.Max(Math.Max(x.P, y.P), SpellFix.UnsureBelow), Both = true }, false, k, y.Text));
                same++;
                continue;
            }

            var after = parts.Skip(k + 1).Take(3).SelectMany(p => p.A).Take(2).Select(w => w.Text).ToList();
            // What the second engine wrote there the other times: the first one's words, its own again, or something else.
            var told = witnesses.Select(w => w.Between(parts, k)).Where(l => l is not null).Select(l => Key(l!)).ToList();
            var known = told.Count == 0 || other.Count == 0 ? 1 : told.Max(t => t.Split(' ') is var l ? (double)other.Count(w => l.Contains(Hallucinations.Key(w.Text), StringComparer.Ordinal)) / other.Count : 0);
            var (forFirst, forSecond) = (told.Count(t => t == Key(had)), told.Count(t => t == Key(other)));
            var takes = judge.Takes(words.TakeLast(3).Select(w => w.Word.Text).ToList(), had, other, after, forFirst, forSecond, told.Count) && (had.Count > 0 || known >= 0.5);
            log?.Invoke($"{Clock((had.Count > 0 ? had[0] : other[0]).Start)} {Show(had)} | {Show(other)}{(told.Count > 0 ? $" ({forFirst}-{forSecond} of {told.Count})" : string.Empty)} -> {(takes ? "the second" : "the first")}");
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

    // How much of the film around a place where they differ is heard again with it, in seconds: enough for a few words on each side.
    private const double Around = 2.5;

    /// <summary>What the second engine hears again: the places where it may be right and the first wrong, each with a few words
    /// around it, cut where the voices pause and put together in windows. Half of a film that is all talk, much less of others.</summary>
    /// <param name="first">What the first engine heard, in time order.</param>
    /// <param name="second">What the second one heard.</param>
    /// <param name="duration">Length of the film, in seconds.</param>
    /// <returns>The windows.</returns>
    public static List<List<Stretch>> Again(IReadOnlyList<Word> first, IReadOnlyList<Word> second, double duration)
    {
        var parts = new List<Stretch>();
        foreach (var (a, b) in Pieces(first, second))
        {
            foreach (var (from, to, at, till) in Differences(a, b))
            {
                if (from < 0 || till == at || (to > from && b.GetRange(at, till - at).Average(w => w.P) <= a.GetRange(from, to - from).Average(w => w.P) - Margin))
                {
                    continue;
                }

                var start = Math.Min(b[at].Start, to > from ? a[from].Start : double.MaxValue);
                var end = Math.Max(b[till - 1].End, to > from ? a[to - 1].End : 0);
                var s = new Stretch(Math.Max(0, Pause(second, start, -1)), Math.Min(duration, Pause(second, end, 1)));
                if (parts.Count > 0 && s.Start - parts[^1].End < 1)
                {
                    parts[^1] = parts[^1] with { End = Math.Max(parts[^1].End, s.End) };
                }
                else
                {
                    parts.Add(s);
                }
            }
        }

        // One longer than a window is cut in the longest pause of its last part.
        var cut = new List<Stretch>();
        foreach (var p in parts)
        {
            var from = p.Start;
            while (p.End - from > VoiceWindows.Longest)
            {
                var (low, high) = (from + (VoiceWindows.Longest * 0.6), from + VoiceWindows.Longest);
                var best = Enumerable.Range(1, Math.Max(0, second.Count - 1)).Where(i => second[i].Start > low && second[i].Start < high)
                    .Select(i => (At: (second[i - 1].End + second[i].Start) / 2, Long: second[i].Start - second[i - 1].End)).OrderByDescending(x => x.Long).Select(x => x.At).DefaultIfEmpty(high).First();
                cut.Add(new Stretch(from, best));
                from = best;
            }

            cut.Add(new Stretch(from, p.End));
        }

        return VoiceWindows.Windows(cut);
    }

    // Where to cut, about Around seconds before or after a moment: in the longest pause between two words there.
    private static double Pause(IReadOnlyList<Word> words, double from, int side)
    {
        int low = 0, high = words.Count;
        while (low < high)
        {
            var middle = (low + high) / 2;
            (low, high) = words[middle].Start < from ? (middle + 1, high) : (low, middle);
        }

        var best = (At: from + (side * Around), Long: -1.0);
        for (var i = low - (side < 0 ? 1 : 0); i > 0 && i < words.Count; i += side)
        {
            var (end, start) = (words[i - 1].End, words[i].Start);
            var away = side < 0 ? from - start : end - from;
            if (away > Around + 1.5)
            {
                break;
            }

            // The silence before a scene, or after it, is as good a place as any.
            if ((away >= 1 || start - end > 1) && start - end > best.Long)
            {
                best = (side < 0 ? Math.Max((end + start) / 2, start - 0.4) : Math.Min((end + start) / 2, end + 0.4), start - end);
                if (start - end > 1)
                {
                    break;
                }
            }
        }

        return best.At;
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

    private static string Key(List<Word> l) => string.Join(' ', l.Select(w => Hallucinations.Key(w.Text)));

    // The second engine heard the same film more than once, the sound a little changed: what it wrote the other times in a place.
    private sealed class Witness
    {
        private readonly IReadOnlyList<Word> _words;
        private readonly Dictionary<Word, int> _same = new(ReferenceEqualityComparer.Instance);

        public Witness(IReadOnlyList<Word> second, IReadOnlyList<Word> again)
        {
            _words = again;
            var place = new Dictionary<Word, int>(ReferenceEqualityComparer.Instance);
            for (var i = 0; i < again.Count; i++)
            {
                place[again[i]] = i;
            }

            foreach (var (a, b) in Pieces(second, again))
            {
                foreach (var (from, to, _, till) in Differences(a, b))
                {
                    if (from < 0)
                    {
                        _same[a[to]] = place[b[till]];
                    }
                }
            }
        }

        // Between the words both engines have before and after a place; null when this time it didn't write one of them.
        public List<Word>? Between(List<(bool Same, List<Word> A, List<Word> B)> parts, int place)
        {
            int left = place - 1, right = place + 1;
            while (left >= 0 && !parts[left].Same)
            {
                left--;
            }

            while (right < parts.Count && !parts[right].Same)
            {
                right++;
            }

            var from = left < 0 ? -1 : _same.GetValueOrDefault(parts[left].B[0], -2);
            var to = right == parts.Count ? _words.Count : _same.GetValueOrDefault(parts[right].B[0], -2);
            if (from < -1 || to <= from)
            {
                return null;
            }

            // With other differences in between, or none of theirs before or after: only what is said in the same moment.
            var said = parts[place].A.Concat(parts[place].B).ToList();
            var (start, end) = (said.Min(w => w.Start) - 0.25, said.Max(w => w.End) + 0.25);
            var near = left == place - 1 && right == place + 1 && left >= 0 && right < parts.Count;
            return _words.Skip(from + 1).Take(to - from - 1).Where(w => near || ((w.Start + w.End) / 2 is var t && t > start && t < end)).ToList();
        }
    }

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

        public bool Proper(string text) => _nouns || _vocabulary?.IsName(text) == true || _proper.Contains(Bare(text).ToLowerInvariant());

        // Whether what the second engine heard takes the place of the first one's words.
        public bool Takes(List<string> before, List<Word> had, List<Word> other, List<string> after, int forFirst, int forSecond, int told)
        {
            Close = null;
            if (other.Count == 0 || other.All(Broken))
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

                Close = Sure(other) - Alone;
                return Sure(other) >= Alone && Strange(other) < 0.3 && !(_vocabulary is not null && other.All(w => _vocabulary.English(w.Text)))
                    && (_phrases is null || Fits(before, other, after, Added) > Fits(before, had, after, Added));
            }

            // The same thing written another way ("5 euro" and "cinque euro", "Sudafrica" and "Sud Africa"): the first one's. Nor
            // is a word cut short better than the whole one ("Cos" for "Così").
            var (x, y) = (Letters(had), Letters(other));
            if (x == y || (y.Length < x.Length && x.StartsWith(y, StringComparison.Ordinal) && Strange([other[^1]]) > 0) || (had.Exists(w => w.Text.Any(char.IsDigit)) && !other.Exists(w => w.Text.Any(char.IsDigit))))
            {
                return false;
            }

            // Whisper was told the names of the film, the other wasn't: one it wrote is not lost easily.
            bool Named(List<Word> l) => l.Exists(w => char.IsUpper(w.Text.FirstOrDefault(char.IsLetter)) && _vocabulary?.IsName(w.Text) == true);
            var name = Named(had) && !Named(other) ? Lost : 0;
            var less = (told == 0 ? 0 : forSecond == told ? -Unsaid : forSecond > 0 ? Unsaid : 2 * Unsaid) + name;
            if (_phrases is null)
            {
                var surer = Sure(other) - (NoWord * Strange(other)) - Sure(had) + (NoWord * Strange(had)) - Margin - less;
                Close = Math.Abs(surer);
                return forFirst == 0 && surer > 0;
            }

            var better = (ByEar * (Sure(other) - Sure(had))) + (Real * (Strange(had) - Strange(other))) + (Sense * (Fits(before, other, after, Each) - Fits(before, had, after, Each))) - Doubt - (ByEar * less);
            Close = Math.Abs(better) / ByEar;
            return forFirst == 0 && better > 0;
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

    // Words only the first engine has, with times by guess, between two whose time is known: said between them, each for as long
    // as its letters take. Where there is more room than that, as near as can be to where it guessed.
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
                var at = Math.Clamp(run[0].Start, from, Math.Max(from, until - (needed * each)));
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
