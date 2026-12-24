using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Which letters follow which in a language, learnt from its word list: a word no list has can still look like one of
/// the language ("murmurano", "decalitri") or not at all ("Kharjipfung", "Qovedji").
/// </summary>
public sealed class LetterPattern
{
    private const double Smooth = 0.1;
    private const double Alphabet = 30;

    // One ordinary word in eight looks less like its own language than this: foreign words are in every list.
    private const double Odd = 0.125;

    private readonly Dictionary<(char, char, char), int> _threes = new();
    private readonly Dictionary<(char, char), int> _twos = new();
    private readonly double _least;

    /// <summary>Initializes a new instance of the <see cref="LetterPattern"/> class.</summary>
    /// <param name="known">The words of the language and how often subtitles use them.</param>
    /// <param name="common">From how many times on a word teaches the pattern.</param>
    /// <param name="ordinary">From how many times on a word is an ordinary one.</param>
    public LetterPattern(IReadOnlyDictionary<string, int> known, double common, double ordinary)
    {
        foreach (var word in known.Where(k => k.Value >= common).Select(k => k.Key).Where(Letters))
        {
            foreach (var (a, b, c) in Threes(word))
            {
                _threes[(a, b, c)] = _threes.GetValueOrDefault((a, b, c)) + 1;
                _twos[(a, b)] = _twos.GetValueOrDefault((a, b)) + 1;
            }
        }

        var scores = known.Where(k => k.Value >= ordinary && k.Value < common).Select(k => k.Key).Where(w => w.Length >= 4 && Letters(w)).Select(Score).Order().ToList();
        _least = scores.Count < 1000 ? double.NegativeInfinity : scores[(int)(scores.Count * Odd)];
    }

    /// <summary>Whether a word could be one of the language, by its letters.</summary>
    /// <param name="word">The word, in small letters.</param>
    /// <returns>True if so, and when there are too few words to tell.</returns>
    public bool Fits(string word) => Score(word) >= _least;

    private static bool Letters(string word) => word.Length > 1 && word.All(char.IsLetter);

    private static IEnumerable<(char A, char B, char C)> Threes(string word)
    {
        char a = '^', b = '^';
        foreach (var c in word.Append('$'))
        {
            yield return (a, b, c);
            (a, b) = (b, c);
        }
    }

    // How likely its letters are one after the other, on average.
    private double Score(string word)
    {
        double sum = 0;
        var n = 0;
        foreach (var (a, b, c) in Threes(word))
        {
            sum += Math.Log2((_threes.GetValueOrDefault((a, b, c)) + Smooth) / (_twos.GetValueOrDefault((a, b)) + (Smooth * Alphabet)));
            n++;
        }

        return sum / n;
    }
}
