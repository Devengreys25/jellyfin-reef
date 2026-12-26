using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>
/// Italian accents Whisper leaves out or writes with an apostrophe: "E' vero" is "È vero", "piu" is "più", and an
/// answer "Si!" is "Sì!". Only words that can't be anything else: "sara" may be a name, "da" and "si" are words.
/// </summary>
public static partial class Accents
{
    [System.Text.RegularExpressions.GeneratedRegex("^.+[cg](?<i>i)er(ò|à|ai|emo|ete|anno|ei|esti|ebbe|emmo|este|ebbero)$")]
    private static partial System.Text.RegularExpressions.Regex Useless();

    [System.Text.RegularExpressions.GeneratedRegex("^(mi|ti|gli|ci|vi|si)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex Giver();

    private static readonly Dictionary<string, string> Italian = new(StringComparer.Ordinal)
    {
        ["e'"] = "è", ["cos'e'"] = "cos'è", ["c'e'"] = "c'è", ["dov'e'"] = "dov'è", ["com'e'"] = "com'è", ["cioe"] = "cioè", ["cioe'"] = "cioè",
        ["perche"] = "perché", ["perche'"] = "perché", ["perchè"] = "perché", ["poiche"] = "poiché", ["poiche'"] = "poiché", ["finche"] = "finché", ["finche'"] = "finché",
        ["affinche"] = "affinché", ["affinche'"] = "affinché", ["benche"] = "benché", ["benche'"] = "benché", ["anziche"] = "anziché", ["anziche'"] = "anziché", ["purche"] = "purché", ["purche'"] = "purché",
        ["ne'"] = "né", ["piu"] = "più", ["piu'"] = "più", ["puo"] = "può", ["puo'"] = "può", ["cosi"] = "così", ["cosi'"] = "così", ["gia"] = "già", ["gia'"] = "già",
        ["cio"] = "ciò", ["cio'"] = "ciò", ["pero'"] = "però", ["giu"] = "giù", ["giu'"] = "giù", ["laggiu"] = "laggiù", ["laggiu'"] = "laggiù", ["lassu"] = "lassù", ["lassu'"] = "lassù", ["quaggiu"] = "quaggiù", ["quassu"] = "quassù",
        ["citta"] = "città", ["citta'"] = "città", ["verita"] = "verità", ["verita'"] = "verità", ["liberta"] = "libertà", ["liberta'"] = "libertà", ["meta'"] = "metà", ["eta'"] = "età", ["pieta'"] = "pietà", ["papa'"] = "papà",
        ["sara'"] = "sarà", ["saro'"] = "sarò", ["avra'"] = "avrà", ["avro'"] = "avrò", ["potra'"] = "potrà", ["potro'"] = "potrò", ["dovra'"] = "dovrà", ["dovro'"] = "dovrò", ["fara'"] = "farà", ["faro'"] = "farò", ["andra'"] = "andrà", ["verra'"] = "verrà",
        ["lunedi"] = "lunedì", ["martedi"] = "martedì", ["mercoledi"] = "mercoledì", ["giovedi"] = "giovedì", ["venerdi"] = "venerdì",
        ["vabbe"] = "vabbè", ["vabbe'"] = "vabbè", ["qual'è"] = "qual è", ["qual'e'"] = "qual è", ["pò"] = "po'",
    };

    /// <summary>The words with their accents.</summary>
    /// <param name="words">The words.</param>
    /// <param name="lang">Their language.</param>
    /// <param name="fixes">How many were changed.</param>
    /// <returns>The words.</returns>
    public static List<Word> Fix(IReadOnlyList<Word> words, string lang, out int fixes)
    {
        fixes = 0;
        var list = words.ToList();
        if (lang != "it")
        {
            return list;
        }

        for (var i = 0; i < list.Count; i++)
        {
            var text = list[i].Text.Replace('’', '\'');
            var start = 0;
            while (start < text.Length && !char.IsLetter(text[start]))
            {
                start++;
            }

            var end = text.Length;
            while (end > start && !char.IsLetter(text[end - 1]) && text[end - 1] != '\'')
            {
                end--;
            }

            if (end <= start)
            {
                continue;
            }

            var core = text[start..end];
            var lower = core.ToLowerInvariant();
            string? right = null;
            if (Italian.TryGetValue(lower, out var known) && !Quoted(list, i, lower))
            {
                right = char.IsUpper(core[0]) ? char.ToUpperInvariant(known[0]) + known[1..] : known;
            }
            else if (lower == "da" && i > 0 && Giver().IsMatch(list[i - 1].Text))
            {
                // "Mi da fastidio", "gli da retta": after those it is always the verb.
                right = "dà";
            }
            else if (Useless().Match(lower) is { Success: true } verb && !lower.StartsWith("scier", StringComparison.Ordinal))
            {
                // "Mangierà", "lascierebbero": before that ending the i of "mangiare" and "lasciare" goes.
                right = core[..verb.Groups["i"].Index] + core[(verb.Groups["i"].Index + 1)..];
            }
            else if (lower == "si" && char.IsUpper(core[0]) && (i == 0 || Ends(list[i - 1].Text)) && text[end..] is var tail && tail.Length > 0 && tail[0] is '.' or '!' or '?' or ',' or '…')
            {
                // "Si!" on its own, or before a comma, is a yes: "si" (oneself) never stands there.
                right = core == "SI" ? "SÌ" : "Sì";
            }

            if (right is not null && right != core)
            {
                list[i] = list[i] with { Text = text[..start] + right + text[end..] };
                fixes++;
            }
        }

        return list;
    }

    // 'E' as a quoted letter, or a quotation closing on the word ("disse 'la città e'"): not an accent.
    private static bool Quoted(List<Word> words, int i, string lower)
    {
        if (!lower.EndsWith('\''))
        {
            return false;
        }

        for (var k = i; k >= Math.Max(0, i - 12); k--)
        {
            var t = words[k].Text.TrimStart('"', '«', '“', '(');
            if (t.StartsWith('\''))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Ends(string text) => text.TrimEnd('"', '»', '”', ')') is var t && (t.EndsWith('.') || t.EndsWith('!') || t.EndsWith('?') || t.EndsWith('…'));
}
