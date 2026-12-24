using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Scribe.Dossier;
using Jellyfin.Plugin.Scribe.Engines;
using Jellyfin.Plugin.Scribe.Text;

/// <summary>What Scribe does with the text alone, no engine needed: "ScribeProbe text".</summary>
public static class TextChecks
{
    private static bool _ok = true;

    // Ordinary Italian words with counts as in the real list; the filler makes the list as big as a real one.
    private static readonly Dictionary<string, int> Italian = new()
    {
        ["filler"] = 250_000_000 - 9_000_000,
        ["non"] = 3_000_000, ["è"] = 2_500_000, ["il"] = 1_500_000, ["la"] = 1_500_000, ["di"] = 1_400_000, ["dove"] = 300_000, ["andare"] = 200_000, ["dobbiamo"] = 120_000, ["sud"] = 9000,
        ["ho"] = 900_000, ["visto"] = 150_000, ["ieri"] = 60_000, ["sera"] = 90_000, ["lo"] = 900_000, ["sa"] = 200_000, ["nessuno"] = 100_000, ["resta"] = 50_000, ["parte"] = 90_000, ["me"] = 700_000,
        ["barone"] = 2329, ["reverenda"] = 110, ["madre"] = 80_000, ["fuoco"] = 40_000, ["mio"] = 500_000, ["padre"] = 150_000, ["perderà"] = 1500, ["trono"] = 2600, ["credi"] = 60_000, ["cosa"] = 700_000, ["che"] = 2_900_000,
        ["voglia"] = 30_000, ["fare"] = 400_000, ["vieni"] = 100_000, ["qui"] = 500_000, ["bene"] = 900_000, ["sto"] = 200_000, ["altro"] = 150_000, ["chiedo"] = 30_000, ["to"] = 10_402, ["the"] = 43_070, ["you"] = 13_405,
        ["dell'"] = 238_490, ["acqua"] = 58_651, ["siete"] = 150_000, ["credenti"] = 900, ["noi"] = 250_000, ["no"] = 1_400_000, ["un"] = 1_000_000, ["uomo"] = 150_000,
    };

    /// <summary>Runs every check.</summary>
    /// <returns>Whether all of them hold.</returns>
    public static bool Run()
    {
        Doubtful();
        Languages();
        Names();
        Cleaning();
        Silences();
        Articles();
        Encodings();
        Console.WriteLine(_ok ? "TEXT OK" : "TEXT FAILED");
        return _ok;
    }

    private static void Expect(string what, bool holds, string detail = "")
    {
        Console.WriteLine((holds ? "PASS " : "FAIL ") + what + (detail.Length > 0 ? "  (" + detail + ")" : string.Empty));
        _ok &= holds;
    }

    private static List<Word> Say(double t, string text, double p = 0.9) => text.Split(' ').Select((w, i) => new Word(t + (i * 0.4), t + (i * 0.4) + 0.35, w, p)).ToList();

    private static string Text(IEnumerable<Word>? words) => words is null ? "-" : string.Join(' ', words.Select(w => w.Text));

    // A stretch heard again: kept, changed, marked as another language or taken out.
    private static void Doubtful()
    {
        var v = new Vocabulary(Italian, ["Stilgar", "Lisan al-Gaib"]);
        (string Verdict, string Words) Case(string had, double sure, bool ours, double p, string one, double p1, string two, double p2)
        {
            var words = Say(100, had, sure);
            var q = new LanguageCheck.Question(100, words[^1].End, words, "it", v, 500);
            List<Word> Heard(string t, double x) => t.Length == 0 ? [] : Say(100, t, x);
            var r = LanguageCheck.Settle(q, ours, p, Heard(one, p1), null, "it", v) ?? LanguageCheck.Settle(q, ours, p, Heard(one, p1), Heard(two, p2), "it", v);
            return (r!.Value.Verdict.ToString(), Text(r.Value.Words));
        }

        void Is(string what, (string, string) got, string verdict, string words = "-") => Expect(what, got == (verdict, words), got.ToString());
        Is("dragged along, then clear", Case("Je ne sais pas où aller", 0.9, true, 0.95, "Non lo sa nessuno.", 0.85, "", 0), "Replace", "Non lo sa nessuno.");
        Is("shouted, the same twice: kept though unsure", Case("Nesuno rista aparte mé fashur", 0.4, true, 0.6, "Nessuno resta a parte me!", 0.55, "Nessuno resta a parte me!", 0.5), "Replace", "Nessuno resta a parte me!");
        Is("the audio is wrong about the language, the words are not", Case("Nesuno rista aparte mé fashur", 0.4, false, 0.85, "Nessuno resta a parte me!", 0.6, "Nessuno resta a parte me.", 0.6), "Replace", "Nessuno resta a parte me!");
        Is("an invented language", Case("Ki rassi astilgoi zuluto", 0.6, false, 0.6, "Che rassi stil goi.", 0.5, "Kira si asti golu.", 0.5), "Foreign");
        Is("an invented language the audio takes for Italian", Case("Ki rassi astilgoi zuluto", 0.6, true, 0.6, "Vieni qui, bene.", 0.6, "Il padre di un uomo.", 0.6), "Foreign");
        Is("a real line in the middle of an invented one", Case("Ki rassi astilgoi zuluto fashur", 0.6, true, 0.6, "Kira sasti goi. Dobbiamo andare a sud.", 0.6, "Astil goi. Dobbiamo andare a sud.", 0.7), "Replace", "Dobbiamo andare a sud.");
        Is("a translation of its own over a language near the film's", Case("Dov'è la mia casa di", 0.45, false, 0.88, "Il padre di un uomo.", 0.5, "Il padre di un uomo.", 0.5), "Foreign");
        Is("an unknown language that sounds like the film's, the same twice", Case("Occhito ora nelanico qui di molle trappona", 0.8, false, 0.3, "Occhito ora nelanico qui di molle trappona", 0.8, "Occhito ora nelanico qui di molle trappona", 0.8), "Foreign");
        Is("many names, and the audio says Italian", Case("Ho visto Sachin Tendulkar e Dravid qui", 0.8, true, 0.95, "Ho visto Sachin Tendulkar e Dravid qui", 0.8, "", 0), "Keep");
        Is("a dialect, the same every time", Case("Uagliò addò vaje statte accuorto", 0.6, true, 0.9, "Uagliò addò vaje statte accuorto", 0.6, "Uagliò addò vaje statt'accuorto", 0.6), "Keep");
        Is("made up over noise: nothing there", Case("Zhu grahla menti ostro", 0.4, true, 0.6, "", 0, "", 0), "Drop");
        Is("real words, unsure, the same again", Case("Dobbiamo andare a sud.", 0.45, true, 0.9, "Dobbiamo andare a sud.", 0.6, "", 0), "Replace", "Dobbiamo andare a sud.");
        Is("real words, unsure, corrected by two others", Case("Non siete credi noi", 0.45, true, 0.9, "Non siete credenti? Noi no.", 0.6, "Non siete credenti? Noi no.", 0.65), "Replace", "Non siete credenti? Noi no.");
        Is("real words, unsure, never the same: they stay", Case("Dobbiamo andare a sud.", 0.45, false, 0.6, "Il padre di me.", 0.45, "Un uomo qui.", 0.4), "Keep");
        Is("one word alone, never the same: made up", Case("Strati!", 0.4, true, 0.9, "Fuoco!", 0.4, "Bene.", 0.4), "Drop");
        Is("what Whisper says over silence is never the answer", Case("Ki rassi astilgoi zuluto", 0.6, true, 0.6, "Grazie a tutti.", 0.8, "Grazie a tutti.", 0.8), "Foreign");

        // The slice holds the end of the line before and the start of the one after: written once.
        var film = Say(95, "Cosa credi").Concat(Say(100, "zhu grahla menti ostro", 0.4)).Concat(Say(102, "Lo sa nessuno")).ToList();
        film = film.Select(w => w.Text == "credi" ? w with { Start = 99.4, End = 99.75 } : w.Text == "Cosa" ? w with { Start = 99, End = 99.35 } : w).ToList();
        var question = new LanguageCheck.Question(100, 101.55, film, "it", v, 500);
        var fit = LanguageCheck.Fit(Say(99.4, "credi che voglia fare? Lo sa").Select((w, i) => w with { Start = 99.4 + (i * 0.45), End = 99.8 + (i * 0.45) }).ToList(), question, film);
        Expect("no word written twice at the edges", Text(fit) == "che voglia fare?" && fit.All(w => w.Start >= 99.75 && w.End <= 102), Text(fit) + " " + string.Join(",", fit.Select(w => $"{w.Start:0.0}")));
    }

    private static void Languages()
    {
        var v = new Vocabulary(Italian, ["Stilgar", "Lisan al-Gaib", "Muad'Dib"]);
        bool Odd(string t, double p = 0.6)
        {
            var w = Say(10, t, p);
            return LanguageCheck.Suspicious(w, "it", v).Count > 0;
        }

        Expect("invented words with a real one among them", Odd("Ho rassi astilgoi zuluto kai.") && Odd("Gaffika, Dimana Niri, Glixifat."));
        Expect("names of the film are not another language", !Odd("Stilgar, Muad'Dib, Lisan al-Gaib!") && !Odd("Ho visto Stilgar."));
        Expect("unknown names heard clearly stay", !Odd("Marcovaldo, Ermengarda, Radegonda.", 0.95));
        Expect("a real language is still found", Odd("What do you want to do to the king?") && Odd("Je ne sais pas ce que vous faites."));
        Expect("little words shared with others don't make another language", !Odd("Dobbiamo andare a sud a me."));
        var mixed = Say(10, "Ki rassi astilgoi zuluto dobbiamo andare a sud", 0.6);
        var found = LanguageCheck.Suspicious(mixed, "it", v);
        Expect("the real half of a mixed line is left out of the stretch", found.Count == 1 && Math.Abs(found[0].End - mixed[3].End) < 0.01, string.Join(", ", found));
        var fai = LanguageCheck.Suspicious(Say(10, "Fai tur þeirra erum reistur og klær verba", 0.7), "it", v);
        Expect("a word or two before the invented ones go with them", fai.Count == 1 && Math.Abs(fai[0].Start - 10) < 0.01);
        Expect("names learnt from the film's own lines", v.NamesIn([["Ho", "visto", "Kynes", "ieri", "sera."], ["Non", "lo", "sa", "Kynes."]]).SequenceEqual(["Kynes"]));
    }

    private static void Names()
    {
        string[] terms = ["Baron", "Reverend", "Reverenda Madre", "Muad'Dib", "Kwisatz Haderach", "Feyd-Rautha", "Arrakis", "Arrakeen", "Maker", "Fremen"];
        var v = new Vocabulary(Italian, terms);
        string Fixed(string t) => Text(GlossaryFixer.Fix(Say(0, t), terms, out _, v));
        void Is(string from, string to) => Expect("names: " + from, Fixed(from) == to, Fixed(from));
        Is("Il Barone non lo sa.", "Il Barone non lo sa.");
        Is("Il Muadib è qui.", "Il Muad'Dib è qui.");
        Is("Ho visto Mwadib ieri.", "Ho visto Muad'Dib ieri.");
        Is("Quesad Saderach", "Kwisatz Haderach");
        Is("Reverend Madre, vieni.", "Reverenda Madre, vieni.");
        Is("Feyd, Routa è qui.", "Feyd-Rautha è qui.");
        Is("Vieni, Barone.", "Vieni, Barone.");
        Is("Ho visto Arrakin.", "Ho visto Arrakin."); // Arrakis or Arrakeen: can't be told
        Is("Ho visto Jacker.", "Ho visto Jacker."); // not Maker
        var same = GlossaryFixer.Unify(Say(0, "Nabarone qui. Nabarone, vieni. Vieni Nabarone. Il Naparone lo sa. Ho visto Marcovaldo."), v, out var n);
        Expect("one spelling for a name no list has", n == 1 && Text(same).Contains("Il Nabarone lo sa. Ho visto Marcovaldo.", StringComparison.Ordinal), Text(same));
    }

    private static void Cleaning()
    {
        var cue = new Cue { Lines = ["Infatti è del sud.", "Non hai notato l'accento."] };
        Expect("only the last full stop of a subtitle goes", FinalPeriod.Drop([cue])[0].Lines.SequenceEqual(["Infatti è del sud.", "Non hai notato l'accento"]) && FinalPeriod.Line("Aspetta...") == "Aspetta...");
        var asked = Segmenter.Build(Say(0, "Stai bene? Sì."), new SubtitleRules(), "it");
        Expect("a question and its answer on two lines", asked.Count == 1 && asked[0].Lines.SequenceEqual(["Stai bene?", "Sì."]), string.Join(" / ", asked[0].Lines));
        string Accented(string t) => Text(Accents.Fix(Say(0, t), "it", out _));
        Expect("accents put right", Accented("E' vero. Si, non puo. Si e' visto. Si sa.") == "È vero. Sì, non può. Si è visto. Si sa." && Accented("Sara e la meta.") == "Sara e la meta.", Accented("E' vero. Si, non puo. Si e' visto. Si sa."));
        Expect("other languages left alone", Text(Accents.Fix(Say(0, "Si, pero"), "es", out _)) == "Si, pero");
        string Kept(params (double At, string Text, double P)[] lines) => Text(Hallucinations.Remove(lines.SelectMany(l => Say(l.At, l.Text, l.P)).ToList()));
        Expect("rows of dots go", Kept((0, "Vieni qui.", 0.9), (3, "Grazie a tutti....", 0.95), (6, "Black........................", 0.9), (9, "Non lo sa.......", 0.9)) == "Vieni qui. Non lo sa...");
        Expect("a stray little word goes, a sentence going on stays", Kept((0, "Vieni qui.", 0.9), (6, "ma", 0.5), (12, "Non lo sa.", 0.9)) == "Vieni qui. Non lo sa." && Kept((0, "Lo sa", 0.9), (4, "nessuno", 0.5), (12, "Vieni.", 0.9)) == "Lo sa nessuno Vieni.");
    }

    private static void Encodings()
    {
        // Subtitles saved with the old Windows alphabets, and the Unicode ones.
        _ = SubtitleEncoding.Read([], null);
        foreach (var (lang, page, text) in new[] { ("it", 1252, "Perché no? Così è."), ("fr", 1252, "Où êtes-vous, cœur ?"), ("el", 1253, "Καλημέρα, τι κάνεις;"), ("ru", 1251, "Привет, как дела?"), ("sr", 1251, "Здраво, како си?"), ("sr", 1250, "Šta radiš, čoveče? Đavo te odneo."), ("pl", 1250, "Cześć, żółw i źdźbło"), ("tr", 1254, "Günaydın, nasılsın şimdi?"), ("lt", 1257, "Labas, ačiū už žuvį") })
        {
            var got = SubtitleEncoding.Read(System.Text.Encoding.GetEncoding(page).GetBytes(text), lang);
            Expect("an old file in " + lang + ", " + page, got == text, got);
        }

        Expect("Unicode files, with their mark or without", new[] { System.Text.Encoding.UTF8, System.Text.Encoding.Unicode }.All(e => SubtitleEncoding.Read([.. e.GetPreamble(), .. e.GetBytes("Così è")], "it") == "Così è") && SubtitleEncoding.Read(System.Text.Encoding.UTF8.GetBytes("Привет"), "it") == "Привет");
        var styled = SubtitleWriter.Ass([new Cue { Start = 1, End = 2, Lines = ["<i>Vieni</i>", "{\\an8}<font color=\"red\">qui</font> {bene}"] }], new SubtitleStyle(), "x").Split('\n').Last(l => l.StartsWith("Dialogue:", StringComparison.Ordinal));
        Expect("codes of others' subtitles in a copy in the look", styled.EndsWith(",,{\\an8}{\\i1}Vieni{\\i0}\\Nqui (bene)", StringComparison.Ordinal), styled);
    }

    private static void Silences()
    {
        // Sentences split between two moments come back together; a real pause with its mark doesn't move.
        string Placed(params (double At, string Text)[] said)
        {
            var w = WordPlacement.Fix(said.SelectMany(s => Say(s.At, s.Text)).ToList(), [], out _);
            return string.Join(" | ", w.Aggregate(new List<List<Word>>(), (all, x) =>
            {
                if (all.Count == 0 || x.Start - all[^1][^1].End > 1)
                {
                    all.Add([]);
                }

                all[^1].Add(x);
                return all;
            }).Select(Text));
        }

        Expect("the start of a sentence joins the rest", Placed((10, "Vieni qui."), (20, "Possa il tuo"), (26, "coltello scheggiarsi e spezzarsi.")) == "Vieni qui. | Possa il tuo coltello scheggiarsi e spezzarsi.");
        Expect("the end of a sentence joins the rest", Placed((10, "Abbiamo perso l'ottanta per cento dell'ultimo"), (55, "raccolto, mio signore, vieni.")) == "Abbiamo perso l'ottanta per cento dell'ultimo raccolto, | mio signore, vieni.", Placed((10, "Abbiamo perso l'ottanta per cento dell'ultimo"), (55, "raccolto, mio signore, vieni.")));
        Expect("a pause with its mark stays", Placed((10, "Io sono..."), (15, "tuo padre.")) == "Io sono... | tuo padre." && Placed((10, "Vieni qui"), (15, "Paul.")) == "Vieni qui | Paul.");

        // The first words written seconds before anybody speaks: the voice says which half is right, not the length.
        var spoken = Enumerable.Range(0, 200).Select(f => f is >= 89 and < 140 ? 0.2f : 0.001f).ToArray();
        var early = WordPlacement.Fix(Say(0, "Non appena usciti").Concat(Say(8.9, "dalla corrente, tornare a nuoto non è difficile.")).ToList(), spoken, out _);
        Expect("words written before anybody speaks go where they are said", early[0].Start > 7 && early[3].Start is > 8.8 and < 9 && early.Zip(early.Skip(1)).All(p => p.First.Start <= p.Second.Start), $"{early[0].Start:0.0}, {early[3].Start:0.0}");

        // Two hundred short holes among the lines and one long loud scene with no line: both get their turn.
        var words = new List<Word>();
        for (var t = 0.0; t < 2000; t += 10)
        {
            words.Add(new Word(t, t + 0.4, "Vieni."));
        }

        words.Add(new Word(2600, 2600.4, "Vieni."));
        var energy = Enumerable.Repeat(0.1f, 26100).ToArray();
        var gaps = GapFill.Gaps(words, energy, 0.1, 60);
        Expect("a line going round and round", GapFill.Repeats(Say(0, "Ora è stato un po' di più, e non è stato un po' di più, e non è stato un po' di più.")) && !GapFill.Repeats(Say(0, "Non lo so, non lo so, ma vieni qui e non dirlo.")));
        Expect("a long loud scene is heard again too", gaps.Count == 60 && gaps.Count(g => g.Start > 2000) >= 2 && gaps.Count(g => g.Start < 2000) >= 40, $"{gaps.Count(g => g.Start > 2000)} of {gaps.Count}");
    }

    private static void Articles()
    {
        const string Article = "Il film è diretto da Mario Rossi e prodotto da Studio Verde.\n\n== Trama ==\nLa Reverenda Madre incontra Paul su Arrakis, dove i Fremen lo credono il Lisan al-Gaib. Il popolo dell'Impero teme Muad’Dib e il Kwisatz Haderach. "
            + "Nel deserto Paul conosce Chani, che non crede al Lisan al-Gaib, e il vecchio Stilgar di Sietch Tabr. Il barone manda Feyd-Rautha a combattere. Paul beve l'Acqua della Vita e vede il futuro. La guerra comincia e i Fremen seguono Muad'Dib fino alla capitale.\n\n"
            + "=== Epilogo ===\nLa principessa Irulan sposa Paul.\n\n== Produzione ==\nLe riprese con Timothée Chalamet si sono svolte a Budapest.\n";
        var names = PlotNames.FromArticle(Article);
        string[] wanted = ["Lisan al-Gaib", "Muad'Dib", "Kwisatz Haderach", "Fremen", "Chani", "Stilgar", "Sietch Tabr", "Feyd-Rautha", "Irulan", "Acqua della Vita", "Impero"];
        Expect("names from the plot of an article", wanted.All(names.Contains), "missing: " + string.Join(", ", wanted.Except(names)));
        Expect("not from how the film was made", !names.Any(n => n.Contains("Chalamet", StringComparison.Ordinal) || n.Contains("Budapest", StringComparison.Ordinal)), string.Join(", ", names));
    }
}
