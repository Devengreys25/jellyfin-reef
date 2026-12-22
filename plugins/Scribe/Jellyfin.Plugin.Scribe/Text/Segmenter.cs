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
        var w = Clean(words);
        var groups = new List<List<Word>>();
        var cur = new List<Word>();
        for (var i = 0; i < w.Count; i++)
        {
            var word = w[i];
            if (cur.Count > 0)
            {
                var prev = cur[^1];
                var text = Join(cur, word);
                var tooLong = !LineBreaker.Fits(text, rules, lang) || word.End - cur[0].Start > rules.MaxDuration;
                var pause = word.Start - prev.End >= rules.PauseSplit;
                var sentenceDone = EndsSentence(prev.Text) && !KeepShortSentencesTogether(cur, w, i, rules, lang);
                if (pause || sentenceDone)
                {
                    groups.Add(cur);
                    cur = new List<Word>();
                }
                else if (tooLong)
                {
                    // Cut at the best place inside the subtitle: after a comma if there is one in the second half,
                    // and never right after an article or a preposition.
                    var cut = BestCut(cur, rules, lang);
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
            if (g.Count > 0 && n.Count > 0 && g.Count <= 2 && g[^1].End - g[0].Start < 0.6 && !EndsSentence(g[^1].Text)
                && n[0].Start - g[^1].End < rules.PauseSplit && n[^1].End - g[0].Start <= rules.MaxDuration && LineBreaker.Fits(Join(g.Concat(n).ToList(), null), rules, lang))
            {
                groups[i + 1] = g.Concat(n).ToList();
                groups[i] = new List<Word>();
            }
        }

        var cues = new List<Cue>();
        foreach (var g in groups.Where(g => g.Count > 0))
        {
            var text = Join(g, null);
            var lines = LineBreaker.Break(text, rules.MaxCharsPerLine, rules.MaxLines, lang) ?? LineBreaker.ForceTwo(text, rules.MaxCharsPerLine);
            cues.Add(new Cue { Start = g[0].Start, End = g[^1].End, Lines = lines });
        }

        Time(cues, rules);
        return cues;
    }

    /// <summary>Fixes times and empty words, and glues lone punctuation to the word before.</summary>
    /// <param name="words">The words.</param>
    /// <returns>The clean words.</returns>
    public static List<Word> Clean(IReadOnlyList<Word> words)
    {
        var list = new List<Word>();
        foreach (var raw in WordTiming.Fix(words))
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

    private static bool EndsSentence(string text) => text.TrimEnd('"', '»', '”', ')').IndexOfAny(SentenceEnd) == text.TrimEnd('"', '»', '”', ')').Length - 1 && text.Length > 0;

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
            if (EndsSentence(all[j].Text) || (j + 1 < all.Count && all[j + 1].Start - all[j].End >= rules.PauseSplit))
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
    private static int BestCut(List<Word> cur, SubtitleRules rules, string lang)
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
        // Two subtitles starting at (nearly) the same moment: the second waits until the first can be read, when it
        // can spare the time; otherwise the first one would only flash.
        for (var i = 0; i + 1 < cues.Count; i++)
        {
            var c = cues[i];
            var next = cues[i + 1];
            var needed = Math.Max(rules.MinDuration, c.Text.Length / Math.Max(1, rules.MaxCps));
            var wanted = c.Start + needed + rules.MinGap;
            if (next.Start < wanted)
            {
                // The second one moves later as a whole, as far as the one after it allows.
                var room = i + 2 < cues.Count ? cues[i + 2].Start - rules.MinGap : double.MaxValue;
                var shift = Math.Min(wanted, room - rules.MinDuration);
                if (shift > next.Start)
                {
                    next.End = Math.Min(Math.Max(next.End, shift + Math.Max(rules.MinDuration, next.End - next.Start)), room);
                    next.Start = shift;
                }
            }
        }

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
}
