using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Turns timed words into subtitles that read like professional ones: one idea per subtitle, sentences kept whole
/// when they fit, breaks at pauses and punctuation, at most two short lines, enough time to read, and no flashes.
/// </summary>
public static class Segmenter
{
    private static readonly char[] SentenceEnd = ['.', '!', '?', '…'];

    /// <summary>Builds the subtitles.</summary>
    /// <param name="words">The words, in order.</param>
    /// <param name="rules">The rules.</param>
    /// <param name="lang">Language code.</param>
    /// <returns>The subtitles.</returns>
    public static List<Cue> Build(IReadOnlyList<Word> words, SubtitleRules rules, string lang)
    {
        var w = Capitals(Ended(Clean(words)));
        var groups = new List<List<Word>>();
        var cur = new List<Word>();
        for (var i = 0; i < w.Count; i++)
        {
            var word = w[i];
            if (cur.Count > 0)
            {
                var prev = cur[^1];
                var text = Join(cur, word);
                var tooLong = !LineBreaker.Fits(text, rules, lang) || (word.End - cur[0].Start > rules.MaxDuration && !EndsSoon(cur, w, i, rules, lang));
                var pause = word.Start - prev.End >= rules.PauseSplit;
                var sentenceDone = EndsSentence(prev.Text, word.Text) && !KeepShortSentencesTogether(cur, w, i, rules, lang);
                if (pause || sentenceDone)
                {
                    groups.Add(cur);
                    cur = new List<Word>();
                }
                else if (tooLong)
                {
                    // Cut at the best place inside the subtitle: after a comma if there is one in the second half,
                    // and never right after an article or a preposition.
                    var cut = BestCut(cur, rules, lang, ToEnd(w, i, rules));
                    groups.Add(cur.Take(cut).ToList());
                    cur = cur.Skip(cut).ToList();
                }
            }

            cur.Add(word);
        }

        if (cur.Count > 0)
        {
            groups.Add(cur);
        }

        // A word left alone for a blink ("And" then "the Emperor…") joins the subtitle after it when they fit together.
        for (var i = 0; i + 1 < groups.Count; i++)
        {
            var g = groups[i];
            var n = groups[i + 1];
            if (g.Count > 0 && n.Count > 0 && g.Count <= 2 && g[^1].End - g[0].Start < 0.6 && !EndsSentence(g[^1].Text, n[0].Text)
                && n[0].Start - g[^1].End < rules.PauseSplit && n[^1].End - g[0].Start <= rules.MaxDuration && LineBreaker.Fits(Join(g.Concat(n).ToList(), null), rules, lang))
            {
                groups[i + 1] = g.Concat(n).ToList();
                groups[i] = new List<Word>();
            }
        }

        MoveWeakEnds(groups, rules, lang);
        JoinStrays(groups, rules, lang);

        var cues = new List<Cue>();
        foreach (var g in groups.Where(g => g.Count > 0))
        {
            var text = Join(g, null);
            var lines = LineBreaker.Break(text, rules.MaxCharsPerLine, rules.MaxLines, lang) ?? LineBreaker.ForceTwo(text, rules.MaxCharsPerLine);

            // A question and what follows it, short enough for one line: most often two people, so a line each
            // ("Stai bene?" / "Sì").
            var asked = g.FindLastIndex(g.Count - 2 < 0 ? 0 : g.Count - 2, w => w.Text.TrimEnd('"', '»', '”', ')').EndsWith('?'));
            if (lines.Count == 1 && rules.MaxLines >= 2 && asked >= 0 && asked < g.Count - 1)
            {
                lines = [Join(g.Take(asked + 1).ToList(), null), Join(g.Skip(asked + 1).ToList(), null)];
            }

            cues.Add(new Cue { Start = g[0].Start, End = g[^1].End, Lines = lines, Moments = Moments.Of(g, lines) });
        }

        Pair(cues, rules);
        Time(cues, rules);
        return cues;
    }

    // How many words are left to the end of the sentence, or to the pause in it.
    private static int ToEnd(List<Word> all, int from, SubtitleRules rules)
    {
        var i = from;
        while (i + 1 < all.Count && !EndsSentence(all[i].Text, all[i + 1].Text) && all[i + 1].Start - all[i].End < rules.PauseSplit)
        {
            i++;
        }

        return i - from + 1;
    }

    // Said slowly, a sentence can take a little more than a subtitle should last: its last word or two or three stay
    // with it when they fit ("…un'abilità Bene Gesserit | avanzata").
    private static bool EndsSoon(List<Word> cur, List<Word> all, int from, SubtitleRules rules, string lang)
    {
        var left = ToEnd(all, from, rules);
        return left <= 3 && all[from + left - 1].End - cur[0].Start <= rules.MaxDuration * 1.4 && LineBreaker.Fits(Join(cur.Concat(all.Skip(from).Take(left)).ToList(), null), rules, lang);
    }

    /// <summary>Longest silence, in seconds, between a stray piece and the rest of its sentence.</summary>
    public const double LongestStray = 15;

    /// <summary>
    /// One or two words cut off from their sentence by a silence ("Ci vuole un profeta" … "per vedere"): Whisper often
    /// places the last or first words of a sentence seconds away from the rest. Alone on screen they make no sense, so
    /// they join the rest of the sentence, shown when the rest is said. Only when the sentence is clearly unfinished
    /// on the side they join, and the whole still fits in one subtitle.
    /// </summary>
    private static void JoinStrays(List<List<Word>> groups, SubtitleRules rules, string lang)
    {
        bool Fits(List<Word> g) => LineBreaker.Fits(Join(g, null), rules, lang);
        for (var i = 0; i < groups.Count; i++)
        {
            var g = groups[i];
            if (g.Count is 0 or > 2)
            {
                continue;
            }

            var prev = groups.Take(i).LastOrDefault(x => x.Count > 0);
            var next = groups.Skip(i + 1).FirstOrDefault(x => x.Count > 0);

            // The end of a sentence that started in the subtitle before: it joins it, right after its last word.
            if (prev is not null && !EndsSentence(prev[^1].Text, g[0].Text) && StartsLower(g[0].Text) && g[0].Start - prev[^1].End >= rules.PauseSplit && g[0].Start - prev[^1].End <= LongestStray)
            {
                var joined = prev.Concat(Shift(g, prev[^1].End + 0.05)).ToList();
                if (Fits(joined))
                {
                    prev.Clear();
                    prev.AddRange(joined);
                    g.Clear();
                    continue;
                }
            }

            // The start of a sentence that goes on in the subtitle after: it joins it, shown when the rest is said.
            if (next is not null && !EndsSentence(g[^1].Text, next[0].Text) && StartsLower(next[0].Text) && (prev is null || EndsSentence(prev[^1].Text, g[0].Text)) && next[0].Start - g[^1].End >= rules.PauseSplit && next[0].Start - g[^1].End <= LongestStray)
            {
                var joined = Shift(g, next[0].Start - (0.05 * g.Count) - 0.01).Concat(next).ToList();
                if (Fits(joined))
                {
                    next.Clear();
                    next.AddRange(joined);
                    g.Clear();
                }
            }
        }
    }

    // A sentence going on starts with a small letter ("per vedere"); a capital starts a new one.
    private static bool StartsLower(string text)
    {
        var first = text.FirstOrDefault(char.IsLetter);
        return first != default && char.IsLower(first);
    }

    private static List<Word> Shift(List<Word> words, double start)
    {
        var result = new List<Word>();
        var t = start;
        foreach (var w in words)
        {
            result.Add(w with { Start = t, End = t + 0.04 });
            t += 0.05;
        }

        return result;
    }

    /// <summary>Takes out echoes, fixes times and empty words, and glues lone punctuation to the word before.</summary>
    /// <param name="words">The words.</param>
    /// <returns>The clean words.</returns>
    public static List<Word> Clean(IReadOnlyList<Word> words)
    {
        var list = new List<Word>();
        foreach (var raw in WordTiming.Fix(WordTiming.RemoveEchoes(words)))
        {
            var t = raw.Text.Trim();
            if (t.Length == 0)
            {
                continue;
            }

            var start = Math.Max(0, raw.Start);
            var end = Math.Max(start, raw.End);
            if (list.Count > 0 && t.All(c => char.IsPunctuation(c) && c is not '¿' and not '¡' and not '«' and not '"' and not '(' and not '“'))
            {
                var last = list[^1];
                list[^1] = last with { Text = last.Text + t, End = Math.Max(last.End, end) };
                continue;
            }

            if (list.Count > 0 && start < list[^1].Start)
            {
                start = list[^1].Start;
                end = Math.Max(start, end);
            }

            list.Add(new Word(start, end, t, raw.P));
        }

        return list;
    }

    // Three dots end a sentence only when a new one starts after them ("mio padre... Tuo padre perderà"), not when it
    // goes on ("Altri... un falso profeta"). A dot inside too is an abbreviation ("U.S.A.").
    private static bool EndsSentence(string text, string? next)
    {
        var t = text.TrimEnd('"', '»', '”', ')');
        if (t.Length == 0 || Array.IndexOf(SentenceEnd, t[^1]) < 0)
        {
            return false;
        }

        if (t[^1] == '…' || t.EndsWith("..", StringComparison.Ordinal))
        {
            return next is null || !StartsLower(next);
        }

        var body = t.TrimEnd(SentenceEnd);
        return t[^1] != '.' || body.IndexOf('.', StringComparison.Ordinal) < 0;
    }

    // After a comma, a new sentence this much later (or anything at all, after the longer one) doesn't go on from it.
    private const double NewSentence = 2;
    private const double NewScene = 8;

    /// <summary>A comma left hanging before a long silence ("Eva," and twenty seconds of nothing) is the end of the sentence.</summary>
    /// <param name="words">The words.</param>
    /// <returns>The words.</returns>
    public static List<Word> Ended(IReadOnlyList<Word> words)
    {
        var list = words.ToList();
        for (var i = 0; i < list.Count; i++)
        {
            var silence = i + 1 < list.Count ? list[i + 1].Start - list[i].End : double.MaxValue;
            if (list[i].Text.Length > 1 && list[i].Text[^1] is ',' or '،' or '，' && (silence > NewScene || (silence > NewSentence && char.IsUpper(list[i + 1].Text.FirstOrDefault(char.IsLetter)))))
            {
                list[i] = list[i] with { Text = list[i].Text[..^1] + (list[i].Text[^1] == '，' ? "。" : ".") };
            }
        }

        return list;
    }

    /// <summary>A new sentence starts with a capital: Whisper forgets it where one of its windows ends.</summary>
    /// <param name="words">The words, in order.</param>
    /// <returns>The words.</returns>
    public static List<Word> Capitals(IReadOnlyList<Word> words)
    {
        var list = words.ToList();
        for (var i = 0; i < list.Count; i++)
        {
            var text = list[i].Text;
            var at = text.TakeWhile(c => !char.IsLetter(c)).Count();
            if (at == text.Length || !char.IsLower(text[at]) || text.StartsWith('.') || text.StartsWith('…'))
            {
                continue;
            }

            // Not after three dots, nor right after a short word with a dot: it can be an abbreviation ("ecc. e poi").
            var before = i > 0 ? list[i - 1] : null;
            var gap = before is null ? double.MaxValue : list[i].Start - before.End;
            var ended = before is null || gap > LongestStray
                || (!before.Text.EndsWith("..", StringComparison.Ordinal) && !before.Text.EndsWith('…') && EndsSentence(before.Text, null)
                    && (gap >= 0.6 || !before.Text.EndsWith('.') || before.Text.Count(char.IsLetter) > 4));
            if (ended)
            {
                list[i] = list[i] with { Text = text[..at] + char.ToUpperInvariant(text[at]) + text[(at + 1)..] };
            }
        }

        return list;
    }

    /// <summary>
    /// A subtitle never ends on an article or a preposition when somebody stops to breathe after it ("Quando avremo
    /// abbastanza acqua, il" … "Lisan al-Gaib cambierà"): it goes with what follows.
    /// </summary>
    private static void MoveWeakEnds(List<List<Word>> groups, SubtitleRules rules, string lang)
    {
        for (var i = 0; i + 1 < groups.Count; i++)
        {
            var g = groups[i];
            var n = groups[i + 1];

            // The first words of a sentence said in one breath with the one before ("Cosa c'è? C'è della" … "spezia nel
            // cibo."): all of them go.
            var begun = g.Count - 1 - g.FindLastIndex(w => EndsSentence(w.Text, null));
            if (begun is 1 or 2 or 3 && begun < g.Count && n.Count > 0 && StartsLower(n[0].Text) && n[0].Start - g[^1].End is >= 0 and <= LongestWeak)
            {
                var all = Shift(g.TakeLast(begun).ToList(), Math.Max(g[^begun].Start, n[0].Start - (0.05 * begun) - 0.01)).Concat(n).ToList();
                if (LineBreaker.Fits(Join(all, null), rules, lang) && all[^1].End - all[0].Start <= rules.MaxDuration)
                {
                    g.RemoveRange(g.Count - begun, begun);
                    groups[i + 1] = all;
                    continue;
                }
            }

            if (g.Count < 3 || n.Count == 0 || n[0].Start - g[^1].End > LongestWeak || !g[^1].Text.All(char.IsLetter) || !Languages.IsWeakEnd(lang, g[^1].Text) || (!StartsLower(n[0].Text) && g[^1].Text.Length > 3))
            {
                continue;
            }

            var moved = Shift([g[^1]], Math.Max(g[^1].Start, n[0].Start - 0.06)).Concat(n).ToList();
            if (LineBreaker.Fits(Join(moved, null), rules, lang) && moved[^1].End - moved[0].Start <= rules.MaxDuration)
            {
                g.RemoveAt(g.Count - 1);
                groups[i + 1] = moved;
            }
        }
    }

    // Longest breath after an article or a preposition, in seconds.
    private const double LongestWeak = 4;

    // Two very short sentences ("Yes. Let's go.") read better together.
    private static bool KeepShortSentencesTogether(List<Word> cur, List<Word> all, int next, SubtitleRules rules, string lang)
    {
        var curText = Join(cur, null);
        if (curText.Length > 18)
        {
            return false;
        }

        var sentence = new List<Word>();
        for (var j = next; j < all.Count; j++)
        {
            sentence.Add(all[j]);
            if (EndsSentence(all[j].Text, j + 1 < all.Count ? all[j + 1].Text : null) || (j + 1 < all.Count && all[j + 1].Start - all[j].End >= rules.PauseSplit))
            {
                break;
            }
        }

        var together = curText + " " + Join(sentence, null);
        return together.Length <= rules.MaxCharsPerLine + 10
            && LineBreaker.Fits(together, rules, lang)
            && sentence[^1].End - cur[0].Start <= rules.MaxDuration
            && sentence[0].Start - cur[^1].End < rules.PauseSplit / 2;
    }

    // Where to end a subtitle that got too long: a good place to break the sentence (comma, before a conjunction),
    // never after an article or inside a name, with nicely broken lines, and as late as possible.
    private static int BestCut(List<Word> cur, SubtitleRules rules, string lang, int toEnd)
    {
        var best = cur.Count;
        var bestScore = double.MaxValue;
        for (var k = cur.Count; k >= Math.Max(1, (cur.Count + 1) / 2); k--)
        {
            var (lines, lineScore) = LineBreaker.BreakScored(Join(cur.Take(k).ToList(), null), rules.MaxCharsPerLine, rules.MaxLines, lang);
            if (lines is null)
            {
                continue;
            }

            var last = cur[k - 1].Text;
            var score = (lineScore * 0.5) + (cur.Count - k);
            if (last.EndsWith(',') || last.EndsWith(';') || last.EndsWith(':'))
            {
                score -= 30;
            }

            // Nor with a word or two left for the next one ("…il loro futuro è appeso | a un filo").
            if (cur.Count - k + toEnd <= 3 && char.IsLetterOrDigit(last[^1]))
            {
                score += 25;
            }

            if (Languages.IsWeakEnd(lang, last) || Languages.IsGoodStart(lang, last))
            {
                score += 40; // nor after a conjunction: "prima | che"
            }

            if (k < cur.Count && Languages.IsGoodStart(lang, cur[k].Text))
            {
                score -= 12;
            }

            if (k < cur.Count && LineBreaker.IsCapital(last) && LineBreaker.IsCapital(cur[k].Text) && !LineBreaker.EndsSentence(last))
            {
                score += 35;
            }

            if (score < bestScore)
            {
                bestScore = score;
                best = k;
            }
        }

        return best;
    }

    private static string Join(List<Word> words, Word? extra)
    {
        var all = extra is null ? words.Select(x => x.Text) : words.Select(x => x.Text).Append(extra.Text);
        return LineBreaker.Normalize(string.Join(' ', all));
    }

    /// <summary>Times: a little hang after the last word, enough time to read, gaps closed or kept clean.</summary>
    /// <param name="cues">The subtitles, in order.</param>
    /// <param name="rules">The rules.</param>
    public static void Time(List<Cue> cues, SubtitleRules rules)
    {
        Pace(cues, rules);
        for (var i = 0; i < cues.Count; i++)
        {
            var c = cues[i];
            var limit = i + 1 < cues.Count ? cues[i + 1].Start - rules.MinGap : double.MaxValue;
            var chars = c.Text.Length;
            var needed = Math.Max(rules.MinDuration, chars / Math.Max(1, rules.MaxCps));
            var end = Math.Max(c.End + rules.HangTime, c.Start + needed);
            end = Math.Min(end, c.Start + Math.Max(rules.MaxDuration, Math.Min(c.End - c.Start, rules.MaxDuration * 1.5)));
            if (i + 1 < cues.Count && cues[i + 1].Start - end < rules.CloseGap)
            {
                end = limit; // close small gaps: the next subtitle follows right away
            }

            c.End = Math.Max(c.Start + 0.2, Math.Min(end, limit));
        }
    }

    // How far a subtitle may move from the moment it is said, in seconds, and in which steps.
    private const double Earliest = 0.5;
    private const double Latest = 1.5;
    private const double Step = 0.05;

    // Nothing can be read in less.
    private const double Blink = 0.5;

    /// <summary>
    /// People who talk fast, or over one another: the subtitles follow each other with no silence between, and one of them
    /// can be left with less than a second for two lines. They share the time instead: each may start a little before or
    /// after it is said, so that none goes by too fast to read. Where there is time for all, nothing moves.
    /// </summary>
    private static void Pace(List<Cue> cues, SubtitleRules rules)
    {
        var n = cues.Count;
        if (n < 2)
        {
            return;
        }

        var early = (int)Math.Round(Earliest / Step);
        var states = early + (int)Math.Round(Latest / Step) + 1;
        double At(int i, int s) => Math.Max(0, cues[i].Start + ((s - early) * Step));
        double Off(int i, int s)
        {
            var by = (s - early) * Step;
            return by < 0 ? 25 * by * by : by > Math.Max(0.4, cues[i].End - cues[i].Start - 0.3) + 1e-6 ? 1000 : 6 * by * by;
        }

        double Read(int i, double time)
        {
            var needed = Math.Max(rules.MinDuration, cues[i].Text.Length / Math.Max(1, rules.MaxCps));
            var short_ = time >= needed ? 0 : (needed / Math.Max(0.05, time)) - 1;
            return (30 * short_ * short_) + (time < Blink ? 500 + (1000 * (Blink - time)) : 0);
        }

        var cost = new double[states];
        var from = new int[n, states];
        for (var s = 0; s < states; s++)
        {
            cost[s] = Off(0, s);
        }

        for (var i = 1; i < n; i++)
        {
            var next = new double[states];
            for (var s = 0; s < states; s++)
            {
                next[s] = double.MaxValue;
                var at = At(i, s) - rules.MinGap;
                for (var b = 0; b < states; b++)
                {
                    var c = cost[b] + Read(i - 1, at - At(i - 1, b));
                    if (c < next[s] - 1e-9)
                    {
                        next[s] = c;
                        from[i, s] = b;
                    }
                }

                next[s] += Off(i, s);
            }

            cost = next;
        }

        var best = Enumerable.Range(0, states).MinBy(s => (cost[s], Math.Abs(s - early)));
        for (var i = n - 1; i >= 0; i--)
        {
            var c = cues[i];
            var start = At(i, best);
            c.End = Math.Max(c.End, start + 0.1);
            best = i > 0 ? from[i, best] : best;
            c.Start = start;
        }
    }

    // Two short lines one right after the other, with no time to read them one at a time: together, a line each.
    private static void Pair(List<Cue> cues, SubtitleRules rules)
    {
        if (rules.MaxLines < 2)
        {
            return;
        }

        for (var i = 0; i + 1 < cues.Count; i++)
        {
            var a = cues[i];
            var b = cues[i + 1];
            var after = i + 2 < cues.Count ? cues[i + 2].Start : double.MaxValue;
            bool Fast(Cue c, double until) => (c.Text.Length / Math.Max(0.1, until - c.Start)) > rules.MaxCps * 1.15;
            if (a.Lines.Count == 1 && b.Lines.Count == 1 && b.Start - a.End < 0.3 && b.End - a.Start <= rules.MaxDuration && (Fast(a, b.Start) || Fast(b, after)))
            {
                cues[i] = new Cue { Start = a.Start, End = Math.Max(a.End, b.End), Lines = [a.Lines[0], b.Lines[0]], Moments = a.Moments is null || b.Moments is null ? null : [.. a.Moments, .. b.Moments] };
                cues.RemoveAt(i + 1);
            }
        }
    }
}
