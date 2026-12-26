using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Which words go together in a language, from how often people say two or three in a row in film subtitles: "grazie per la
/// cena" and not "per la scena". The table holds counts only, made by <c>engine/phrases/phrases.cpp</c>, which says how it is
/// written.
/// </summary>
public sealed class Phrases
{
    /// <summary>The end of a sentence, as a word.</summary>
    public const string End = ".";

    private const ulong Offset = 0xcbf29ce484222325;
    private const ulong Prime = 0x100000001b3;

    // What a word costs when nobody was heard saying it after the two before it: on the words before, one fewer.
    private const double Film = 0.1;
    private static readonly double Unheard = Math.Log(0.4);

    // Two words that by chance alone would stand together this many times, and never do, don't go together. The table has
    // none said fewer than five times or so.
    private const double ByChance = 20;

    private readonly uint[] _slots;
    private readonly double _total;

    private Phrases(uint[] slots, double total)
    {
        _slots = slots;
        _total = total;
    }

    /// <summary>Reads a table.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The table.</returns>
    public static Phrases Load(string path)
    {
        using var f = File.OpenRead(path);
        var head = new byte[16];
        f.ReadExactly(head);
        var slots = BitConverter.ToUInt32(head, 12);
        if (Encoding.ASCII.GetString(head, 0, 4) != "PHR1" || slots == 0 || f.Length != 16 + (4L * slots))
        {
            throw new InvalidDataException("not a table of phrases: " + Path.GetFileName(path));
        }

        var table = new uint[slots];
        f.ReadExactly(MemoryMarshal.AsBytes(table.AsSpan()));
        return new Phrases(table, BitConverter.ToUInt64(head, 4));
    }

    /// <summary>The words of a text as the table has them: small letters, an apostrophe closing its word ("l'" "ha"), any
    /// number as "#", the end of a sentence as ".".</summary>
    /// <param name="text">The text.</param>
    /// <returns>The words.</returns>
    public static List<string> Words(string text)
    {
        var words = new List<string>();
        var w = new StringBuilder();
        var number = false;
        void Close()
        {
            if (w.Length > 0)
            {
                words.Add(number ? "#" : w.ToString());
                w.Clear();
                number = false;
            }
        }

        foreach (var c in text)
        {
            if (char.IsAsciiDigit(c))
            {
                if (!number)
                {
                    Close();
                }

                number = true;
                w.Append(c);
            }
            else if (char.IsLetter(c))
            {
                if (number)
                {
                    Close();
                }

                w.Append(char.ToLowerInvariant(c));
            }
            else if (c is '\'' or '’')
            {
                if (w.Length > 0 && !number)
                {
                    w.Append('\'');
                }

                Close();
            }
            else
            {
                Close();
                if (c is '.' or '!' or '?' or '…' or ';' or ':' && (words.Count == 0 || words[^1] != End))
                {
                    words.Add(End);
                }
            }
        }

        Close();
        return words;
    }

    /// <summary>How likely some words are where they are: the logarithm, the higher the likelier.</summary>
    /// <param name="before">The words before, as <see cref="Words"/> gives them.</param>
    /// <param name="words">The words.</param>
    /// <param name="after">The words after them: the first two depend on these.</param>
    /// <param name="film">How much of what is said in this film each word is, if known: names, and what people talk about.</param>
    /// <returns>The sum of the logarithms.</returns>
    public double Likely(IReadOnlyList<string> before, IReadOnlyList<string> words, IReadOnlyList<string> after, IReadOnlyDictionary<string, double>? film = null)
    {
        var all = before.Skip(Math.Max(0, before.Count - 2)).ToList();
        var from = all.Count;
        all.AddRange(words);
        all.AddRange(after.Take(2));
        double sum = 0;
        for (var i = from; i < all.Count; i++)
        {
            var one = Likely(i > 1 ? all[i - 2] : null, i > 0 ? all[i - 1] : null, all[i]);
            sum += film is null ? one : Math.Log(((1 - Film) * Math.Exp(one)) + (Film * film.GetValueOrDefault(all[i])));
        }

        return sum;
    }

    /// <summary>How many times some words are said in a row in all the subtitles read, about.</summary>
    /// <param name="words">One, two or three words.</param>
    /// <returns>The times, 0 when never or hardly ever.</returns>
    public double Times(params ReadOnlySpan<string> words)
    {
        var h = Hash(words[0]);
        for (var i = 1; i < words.Length; i++)
        {
            h = Join(h, Hash(words[i]));
        }

        return Count(h);
    }

    /// <summary>Whether a word can't be the one said in a place: next to the word before it or the one after, by chance alone
    /// it would have been said many times, and it never was ("al cerco", "le classe").</summary>
    /// <param name="before">The word before, or null at the start.</param>
    /// <param name="word">The word.</param>
    /// <param name="after">The word after, or null at the end.</param>
    /// <returns>True if so; false also when there is nothing beside it to tell.</returns>
    public bool Never(string? before, string word, string? after)
    {
        var own = Words(word).Where(x => x != End).ToList();
        var w = own.LastOrDefault();
        var left = own.Count > 1 ? own[^2] : before is null || SentenceMarks.Ends(before) ? null : Words(before).LastOrDefault();
        var right = after is null || SentenceMarks.Ends(word) ? null : Words(after).FirstOrDefault();
        bool Apart(string a, string b) => Times(a, b) <= 0 && Times(a) * Times(b) / _total >= ByChance;
        return w is not null && ((left is not null && Apart(left, w)) || (right is not null && Apart(w, right)));
    }

    // How likely a word is after the two before it; when these three were never said in a row, after the one before it.
    private double Likely(string? two, string? one, string word)
    {
        var w = Hash(word);
        var alone = Count(w);
        var rare = Math.Log(Math.Max(alone, 0.5) / _total);
        if (one is null)
        {
            return rare;
        }

        double less = 0;
        var b = Hash(one);
        if (two is not null)
        {
            var pair = Join(Hash(two), b);
            if (Count(pair) is var pairs and > 0 && Count(Join(pair, w)) is var three and > 0)
            {
                return Math.Log(Math.Min(1, three / pairs));
            }

            less = Unheard;
        }

        return alone > 0 && Count(b) is var ones and > 0 && Count(Join(b, w)) is var both and > 0 ? less + Math.Log(Math.Min(1, both / ones)) : less + Unheard + rare;
    }

    private double Count(ulong hash)
    {
        var at = (uint)Math.BigMul(hash, (ulong)_slots.Length, out _);
        var mark = (uint)(hash & 0xffffff);
        mark = mark == 0 ? 1 : mark;
        while (_slots[at] is var v and not 0)
        {
            if (v >> 8 == mark)
            {
                return Math.Pow(2, ((v & 255) - 1) / 8.0);
            }

            at = at + 1 == _slots.Length ? 0 : at + 1;
        }

        return 0;
    }

    private static ulong Hash(string word)
    {
        var h = Offset;
        foreach (var c in Encoding.UTF8.GetBytes(word))
        {
            h = unchecked((h ^ c) * Prime);
        }

        return Mix(h);
    }

    private static ulong Join(ulong a, ulong b) => Mix(unchecked((a * 3) + (b * 0x9e3779b97f4a7c15) + 1));

    private static ulong Mix(ulong x)
    {
        unchecked
        {
            x ^= x >> 30;
            x *= 0xbf58476d1ce4e5b9;
            x ^= x >> 27;
            x *= 0x94d049bb133111eb;
            return x ^ (x >> 31);
        }
    }
}
