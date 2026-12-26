using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Puts back words Whisper placed seconds after they were said: the last words of a sentence written over the music
/// that follows it. A word moves only when everything says so: the sentence before it isn't finished, there is no
/// voice where Whisper put it, and there is voice right after the word before it. Otherwise it stays.
/// </summary>
public static class WordPlacement
{
    /// <summary>Shortest silence between two words of a sentence worth a look, in seconds.</summary>
    public const double ShortestGap = 2;

    private const double Frame = 0.1;

    /// <summary>The words, late ones moved back.</summary>
    /// <param name="words">The words, in time order.</param>
    /// <param name="energy">Loudness of the dialogue audio, one value every 0.1 s.</param>
    /// <param name="moved">How many words were moved.</param>
    /// <returns>New words; the ones given are not changed.</returns>
    public static List<Word> Fix(IReadOnlyList<Word> words, float[] energy, out int moved)
    {
        moved = 0;
        var list = words.ToList();
        if (energy.Length == 0 || list.Count < 2)
        {
            return Whole(list, null, ref moved);
        }

        var voice = VoiceFrames(energy);
        for (var i = 1; i < list.Count; i++)
        {
            var prev = list[i - 1];
            var w = list[i];
            var gap = w.Start - prev.End;
            // Never back over the logos: there it is the words before that are out of place.
            if (gap < ShortestGap || EndsSentence(prev.Text) || (gap > OverLogos && i <= 8 && list[0].Start < FirstSeconds))
            {
                continue;
            }

            // The words of this piece: up to the end of its sentence or the next silence.
            var last = i;
            while (last + 1 < list.Count && !EndsSentence(list[last].Text) && list[last + 1].Start - list[last].End < 1)
            {
                last++;
            }

            var length = Math.Max(0.3, list[last].End - w.Start);
            var hereVoice = Share(voice, w.Start, w.Start + length);
            var thereVoice = Share(voice, prev.End, prev.End + length);
            if (hereVoice >= 0.2 || thereVoice < 0.5)
            {
                continue;
            }

            var shift = prev.End + 0.05 - w.Start;
            for (var k = i; k <= last; k++)
            {
                list[k] = list[k] with { Start = list[k].Start + shift, End = list[k].End + shift };
                moved++;
            }

            i = last;
        }

        return Whole(list, voice, ref moved);
    }

    // A sentence broken in two by a silence nobody would make in the middle of it.
    private const double Broken = 3.5;
    private const double Longest = 60;

    // At the very start of the film Whisper can write the first words over the logos, a minute or two before.
    private const double LongestAtStart = 300;
    private const double OverLogos = 20;
    private const double FirstSeconds = 8;

    /// <summary>
    /// Puts together a sentence Whisper split between two moments of the film ("Era di mio" … "padre, hai il
    /// sigillo", "l'80% dell'ultimo" … "raccolto,"): the shorter half goes beside the longer one. Only when the first
    /// half has no mark at its end, not even a comma, the second goes on with a small letter, and one of the two is a
    /// few words long. When only one of the two is where there is voice, that one is right whatever its length: at the
    /// start of a film Whisper can write the first words seconds before anybody speaks.
    /// </summary>
    private static List<Word> Whole(List<Word> list, bool[]? voice, ref int moved)
    {
        for (var i = 1; i < list.Count; i++)
        {
            var gap = list[i].Start - list[i - 1].End;
            if (gap < Broken || gap > (i <= 8 ? LongestAtStart : Longest) || !char.IsLetter(list[i - 1].Text[^1]) || !(list[i].Text.FirstOrDefault(char.IsLetter) is var c && char.IsLower(c)))
            {
                continue;
            }

            // The second half: up to the first mark, or the next silence. The first: back to the start of its sentence.
            var last = i;
            while (last + 1 < list.Count && last - i < 5 && !Mark(list[last].Text) && list[last + 1].Start - list[last].End < 1)
            {
                last++;
            }

            var first = i - 1;
            while (first > 0 && i - first < 6 && !EndsSentence(list[first - 1].Text) && list[first].Start - list[first - 1].End < 1)
            {
                first--;
            }

            // Written over the logos they can be far apart from each other too: the pauses among them say nothing.
            var logos = gap > OverLogos && list[0].Start < FirstSeconds && !list.Take(i).Any(w => EndsSentence(w.Text));
            first = logos ? 0 : first;

            var tail = last - i + 1;
            var head = i - first;
            var headVoice = voice is null ? 0.3 : Share(voice, list[first].Start, list[i - 1].End);
            var tailVoice = voice is null ? 0.3 : Share(voice, list[i].Start, list[last].End);
            var headLost = (headVoice < 0.2 && tailVoice >= 0.5) || (first == 0 && logos);
            if (gap > Longest && !(headLost && first == 0))
            {
                continue;
            }

            // Both where the sound says, and somebody speaks in both places: a pause like that is the actor's.
            if (voice is not null && list[i - 1].Exact && list[i].Exact && headVoice >= 0.2 && tailVoice >= 0.2)
            {
                continue;
            }

            // The music of the logos is as loud as a voice: a minute or more before, it says nothing either.
            var tailLost = tailVoice < 0.2 && headVoice >= 0.5 && !(logos && gap > Longest);
            if (!headLost && tail <= 2 && tail < head && (Mark(list[last].Text) || last + 1 == list.Count))
            {
                var t = list[i - 1].End + 0.05;
                for (var k = i; k <= last; k++)
                {
                    var d = Math.Min(WordTiming.Usual(list[k].Text), Math.Max(0.1, list[k].End - list[k].Start));
                    list[k] = list[k] with { Start = t, End = t + d };
                    t += d + 0.02;
                    moved++;
                }
            }
            else if (!tailLost && (headLost || (head <= 4 && head <= Math.Max(tail, 2))) && (first == 0 || EndsSentence(list[first - 1].Text) || list[first].Start - list[first - 1].End >= 1))
            {
                var t = list[i].Start - 0.05;
                for (var k = i - 1; k >= first; k--)
                {
                    var d = Math.Min(WordTiming.Usual(list[k].Text), Math.Max(0.1, list[k].End - list[k].Start));
                    list[k] = list[k] with { Start = t - d, End = t };
                    t -= d + 0.02;
                    moved++;
                }
            }
        }

        return list;
    }

    private static bool Mark(string text) => !char.IsLetterOrDigit(text.TrimEnd('"', '»', '”', ')', '\'')[^1..].FirstOrDefault('.'));

    private static bool EndsSentence(string text)
    {
        var t = text.TrimEnd('"', '»', '”', ')', '\'');
        return t.EndsWith('.') || t.EndsWith('!') || t.EndsWith('?') || t.EndsWith('…');
    }

    // Frames with voice: clearly louder than the film's usual level in the dialogue audio.
    private static bool[] VoiceFrames(float[] energy)
    {
        var sorted = energy.OrderBy(e => e).ToArray();
        var median = sorted[sorted.Length / 2];
        var high = sorted[(int)(sorted.Length * 0.9)];
        var threshold = Math.Max(0.01, median + ((high - median) * 0.25));
        return energy.Select(e => e > threshold).ToArray();
    }

    private static double Share(bool[] voice, double from, double to)
    {
        var a = Math.Max(0, (int)(from / Frame));
        var b = Math.Min(voice.Length, (int)Math.Ceiling(to / Frame));
        if (b <= a)
        {
            return 0;
        }

        var n = 0;
        for (var i = a; i < b; i++)
        {
            if (voice[i])
            {
                n++;
            }
        }

        return (double)n / (b - a);
    }
}
