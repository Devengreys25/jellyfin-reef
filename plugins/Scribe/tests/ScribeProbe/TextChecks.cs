using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Jellyfin.Plugin.Scribe;
using Jellyfin.Plugin.Scribe.Dossier;
using Jellyfin.Plugin.Scribe.Engines;
using Jellyfin.Plugin.Scribe.Jobs;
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
        ["trema"] = 684, ["preda"] = 3134, ["veleno"] = 5942, ["manda"] = 9433, ["mandò"] = 424, ["mandà"] = 3, ["prevedo"] = 429, ["le"] = 1_200_000, ["cose"] = 200_000, ["corpo"] = 60_000, ["suo"] = 500_000, ["combatte"] = 3000, ["messaggio"] = 40_000, ["scampi"] = 700, ["nessuna"] = 60_000,
        ["così"] = 400_000, ["paura"] = 120_000, ["vero"] = 300_000, ["matto"] = 9000, ["saluto"] = 6000, ["ha"] = 1_600_000, ["tutto"] = 700_000, ["quindi"] = 200_000, ["deserto"] = 9000, ["tenda"] = 5000, ["e"] = 2_000_000, ["figli"] = 60_000, ["grazie"] = 500_000, ["a"] = 2_000_000, ["tutti"] = 400_000, ["miei"] = 100_000, ["i"] = 1_500_000, ["voi"] = 300_000, ["con"] = 1_000_000, ["state"] = 60_000, ["si"] = 900_000, ["mi"] = 1_500_000, ["ma"] = 1_500_000, ["ti"] = 1_000_000, ["fa"] = 300_000, ["una"] = 900_000, ["spaventata"] = 3000, ["sta"] = 200_000,
        ["dell'"] = 238_490, ["acqua"] = 58_651, ["siete"] = 150_000, ["credenti"] = 900, ["noi"] = 250_000, ["no"] = 1_400_000, ["un"] = 1_000_000, ["uomo"] = 150_000,
    };

    /// <summary>Runs every check.</summary>
    /// <returns>Whether all of them hold.</returns>
    public static bool Run()
    {
        Doubtful();
        Languages();
        Aliens();
        Names();
        Repairs();
        Cleaning();
        Silences();
        Articles();
        Encodings();
        Guides();
        Clips();
        SecondThoughts();
        Talk();
        OwnWords();
        Updates();
        SecondEar();
        NoSense();
        Together();
        ToCheck();
        WhenSaid();
        LitWords();
        Breath();
        ByHand();
        Machine();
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

    // A line at a time and how sure of it: "Faccio io.@0.96|Ti senti bene?@0.99".
    private static List<Word> Lines(double t, string text) => text.Split('|').Select(l => l.Split('@')).SelectMany(l =>
    {
        var said = Say(t, l[0], double.Parse(l[1], System.Globalization.CultureInfo.InvariantCulture));
        t = said[^1].End + 0.6;
        return said;
    }).ToList();

    // What a real film taught: lines said for real that went missing, and others that were nobody's.
    private static void SecondThoughts()
    {
        var words = new Dictionary<string, int>(Italian)
        {
            ["faccio"] = 90_000, ["io"] = 900_000, ["quanti"] = 30_000, ["danni"] = 5000, ["accadendo"] = 9000, ["potermi"] = 3853, ["da"] = 900_000, ["questi"] = 90_000, ["inetti"] = 120, ["stupidi"] = 9000, ["mondo"] = 90_000, ["un'"] = 200_000, ["altra"] = 90_000, ["terra"] = 50_000, ["ci"] = 700_000, ["siamo"] = 200_000,
            ["milioni"] = 20_000, ["buongiorno"] = 60_000, ["eccomi"] = 9000, ["senti"] = 60_000, ["ora"] = 300_000, ["puoi"] = 300_000, ["vedere"] = 200_000, ["nostro"] = 150_000, ["passato"] = 60_000, ["tuo"] = 400_000, ["futuro"] = 30_000, ["resto"] = 40_000,
            ["dare"] = 53_534, ["mai"] = 400_000, ["ascolto"] = 9000, ["ai"] = 200_000, ["jin"] = 2927, ["sussurrano"] = 60, ["notte"] = 90_000, ["wish"] = 266, ["not"] = 1183, ["see"] = 1234, ["god"] = 597, ["duca"] = 3000, ["era"] = 400_000, ["lì"] = 200_000, ["sono"] = 1_500_000, ["giro"] = 40_000, ["bella"] = 90_000, ["già"] = 200_000,
            ["abbiamo"] = 300_000, ["perso"] = 60_000, ["raccolto"] = 3000, ["più"] = 600_000, ["signore"] = 150_000, ["fremen"] = 62, ["campi"] = 5000, ["spezia"] = 239, ["ama"] = 20_000, ["so"] = 576_344, ["paghi"] = 4412, ["accadrà"] = 5000, ["mia"] = 500_000,
        };
        var v = new Vocabulary(words, ["Atreides", "Arrakis", "Duca", "Usul", "Fremen", "Bene Gesserit", "Sietch Tabr", "Muad'Dib"]);

        // Heard in a silence, and again.
        bool Kept(string first, string again)
        {
            var (a, b) = (Lines(0, first), Lines(0, again));
            return GapFill.KeepLines(b, v, 0.6, 0.6) is { Count: > 0 } l && l.Exists(x => GapFill.Confirmed(x, a, GapFill.Agreement(x, a), v));
        }

        Expect("two words, the very same again", Kept("Faccio io.@0.96", "Faccio io.@0.66") && Kept("Quanti danni!@0.94", "Quanti danni?@0.82"));
        Expect("not one, nor two that change, nor two unsure from the start", !Kept("Vieni!@0.91", "Vieni!@0.65") && !Kept("Faccio io.@0.96", "Faccio bene.@0.7") && !Kept("Faccio io.@0.8", "Faccio io.@0.7"));
        Expect("clear once, less so the other time", Kept("Che sta accadendo, madre?@0.83", "cosa sta accadendo madre?@0.68"));
        Expect("not with words that don't exist", !Kept("Che sta zhudendo, madre?@0.83", "cosa sta zhudendo madre?@0.68"));
        Expect("a long breath after a comma makes two lines of one", GapFill.KeepLines([.. Say(0, "Ora che puoi vedere il nostro passato,"), .. Say(9, "puoi vedere il tuo futuro,")], v).Count == 2);

        string Best(string before, string after) => Text(GapFill.Better(Lines(0, before), GapFill.KeepLines(Lines(0, after), null, 0, 0), v).SelectMany(l => l));
        void Is(string what, string got, string right) => Expect(what, got == right, got);
        Is("the marks of one hearing and the word of the other", Best("potermi da questi inetti e stupidi un altro mondo un'altra terra ci siamo@0.87", "Saldomi da questi inetti e stupidi un altro mondo, un'altra terra.@0.84|Ci siamo!@0.92"), "Potermi da questi inetti e stupidi un altro mondo, un'altra terra. Ci siamo!");
        Is("a last word cut short the second time", Best("38 milioni di decalitri@0.9", "38 milioni di decali@0.87"), "38 milioni di decalitri");
        Is("much the same, the clearer one", Best("Che sta accadendo, madre?@0.83", "cosa sta accadendo madre?@0.68"), "Che sta accadendo, madre?");
        Is("the start of the line, seconds before on its own, goes too", Text(GapFill.Together([.. Say(0, "Vieni qui."), new Word(22, 22.4, "38", 0.2), .. Say(34, "milioni di decalitri."), .. Say(46, "Nessuno lo sa.")], [Say(38, "38 milioni di decalitri", 0.9)])), "Vieni qui. 38 milioni di decalitri. Nessuno lo sa.");

        // Doubtful lines: what was written, the language of the audio, and what is heard the other times.
        (LanguageCheck.Verdict Verdict, string Text) Check(string had, string audio, double p, string one, string two, bool near = false)
        {
            var film = Lines(100, had);
            var q = new LanguageCheck.Question(film[0].Start, film[^1].End, film, "it", v, 500);
            var (a, b) = (one.Length == 0 ? [] : Lines(100, one), two.Length == 0 ? [] : Lines(100, two));
            var r = LanguageCheck.Settle(q, audio == "it", p, a, null, "it", v, near) ?? LanguageCheck.Settle(q, audio == "it", p, a, b, "it", v, near);
            return (r!.Value.Verdict, Text(r.Value.Words));
        }

        Expect("the clearer of two hearings", Check("Voi state con me, mh?@0.83|Resna.@0.44", "ru", 0.26, "Voi state con me, mhm, resta.@0.53", "Voi state con me.@0.85|Resto.@0.8") is (LanguageCheck.Verdict.Replace, "Voi state con me."), Check("Voi state con me, mh?@0.83|Resna.@0.44", "ru", 0.26, "Voi state con me, mhm, resta.@0.53", "Voi state con me.@0.85|Resto.@0.8").ToString());
        Expect("a name of the film, heard again as it sounds", Check("Usul…@0.48", "fr", 0.36, "Oshul@0.58", "").Verdict == LanguageCheck.Verdict.Keep && Check("Sietch Tabr!@0.48", "pt", 0.32, "Sì, che è il tabra.@0.58", "stai bene.@0.7").Verdict == LanguageCheck.Verdict.Keep);
        Expect("not one the other times know nothing of", Check("Usul…@0.48", "fr", 0.36, "Vieni.@0.58", "") is (LanguageCheck.Verdict.Drop, _));
        Expect("one word misheard in a line with a name", Check("Gliate una Bene Gesserit.@0.67", "en", 0.44, "una bella già assurita.@0.63", "vera già salita@0.61").Verdict == LanguageCheck.Verdict.Keep);
        Expect("but not where another language is spoken", Check("Gliate una Bene Gesserit.@0.67", "en", 0.44, "una bella già assurita.@0.63", "vera già salita@0.61", true).Verdict == LanguageCheck.Verdict.Foreign);
        Expect("crumbs of words that change every time", Check("Ma, è fa' ha ora, no, ci fa' i campi.@0.76", "ar", 0.4, "Vieni qui, nessuno lo sa.@0.5", "mi ha visto.@0.5").Verdict == LanguageCheck.Verdict.Foreign && Check("Ma, è fa' ha ora, no, ci fa' i campi.@0.76", "it", 0.7, "Vieni qui, nessuno lo sa.@0.5", "mi ha visto.@0.5").Verdict == LanguageCheck.Verdict.Drop
            && LanguageCheck.Suspicious(Say(0, "Ma, è fa' ha ora, no, ci fa' i campi.", 0.76), "it", v).Count == 1 && LanguageCheck.Suspicious(Say(0, "Sì, no, io lo so e non mi credi.", 0.76), "it", v).Count == 0);
        Expect("words that don't exist aren't a line because they come twice", Check("Nisha Shachosaborat Mershi!@0.74|Rukarali-sanal-ka-ib, Rukarai-kara-dekarama-ayka!@0.86", "en", 0.7, "cosa che ha fatto morat merci.@0.6|L'uco era lì, sono il giro.@0.67|L'uco era il giro.@0.91", "è lì!@0.6|Sì, è lì, è lì!@0.6|L'uco era lì, c'era il gai!@0.6|L'uco era lì, c'era lì!@0.6").Verdict == LanguageCheck.Verdict.Foreign);
        Expect("nor are two little ones between two lines of nonsense", Check("Cosacca Dramia, Madre.@0.8|Freyhar, hau, knu, Naccar.@0.76|So, so, Pagki.@0.85|Girasha, hau, Sae, Belana.@0.83", "ar", 0.62, "Cosa accadrà mia madre?@0.91|Fai hard ha o kuno laccar.@0.7|So, so paghi.@0.85|I rassi ha sai bilanar.@0.6", "accadrà mia madre?@0.8|Friar ha ognuno azzurro.@0.7|So, so paghi.@0.85|Girassah è sable.@0.6") is (LanguageCheck.Verdict.Replace, "Cosa accadrà mia madre?"));

        // Heard clearly, all but a word that doesn't exist.
        var film3 = Lines(80, "Vieni qui.@0.9|Mio padre ama la preba.@0.93|Ho visto i mareni.@0.95|I mareni sono qui.@0.95|Ho visto i mareni ieri sera.@0.95|Io andare...andare qui.@0.9|Il deserto è vivi.@0.9");
        var odd = LanguageCheck.Questions(film3, "it", v, 500);
        Expect("only the line with it is heard again, not a word the film says again and again", odd.Count == 1 && odd[0].Clearly && Text(odd[0].Words) == "Mio padre ama la preba.", string.Join(" / ", odd.Select(x => Text(x.Words))));
        string Mend(string one, string two)
        {
            var r = LanguageCheck.Settle(odd[0], true, 1, Lines(odd[0].From, one), null, "it", v) ?? LanguageCheck.Settle(odd[0], true, 1, Lines(odd[0].From, one), Lines(odd[0].From, two), "it", v);
            return r!.Value.Verdict == LanguageCheck.Verdict.Keep ? "stays" : Text(r.Value.Words);
        }

        Is("the real word, from the next hearing", Mend("Mio padre ama la preda.@0.9", "Vieni@0.5"), "Mio padre ama la preda.");
        Is("or from the one after", Mend("Mio padre ama la prevva.@0.7", "Mio padre ama la preda@0.85"), "Mio padre ama la preda");
        Is("the same again: it is a word of theirs", Mend("Mio padre ama la preba.@0.9", "Mio padre ama la preda.@0.9"), "stays");
        Is("another line altogether is no better", Mend("Grazie a tutti.@0.9", "Mio signore, vieni qui.@0.9"), "stays");

        // The whole of it: what stays of a stretch, in its place in the film.
        string After(string film, string had, string next, string audio, double p, string one, string two, out string notes)
        {
            var before = Lines(80, film);
            var middle = Lines(before[^1].End + 2, had);
            var all = before.Concat(middle).Concat(next.Length == 0 ? [] : Lines(middle[^1].End + 0.1, next)).ToList();
            var q = new LanguageCheck.Question(middle[0].Start, middle[^1].End, all, "it", v, 500);
            var log = new List<string>();
            List<Word> Heard(string s) => s.Length == 0 ? [] : LanguageCheck.Fit(Lines(middle[0].Start, s), q, all);
            var r = LanguageCheck.Decide(all, [q], [], [(audio, p)], new() { [0] = Heard(one) }, new() { [0] = Heard(two) }, "it", "it", true, log.Add, v);
            notes = string.Join(" ", log);
            return Text(r.Words) + (r.Foreign.Count > 0 ? " +" + r.Foreign.Count : string.Empty);
        }

        Is("the end of a sentence before another language stays", After("Sono Paul Muad'Dib@0.97", "Atreides, Duca di Arrakis, Eru di Dina Zhashidkiib Malaruk@0.84", string.Empty, "en", 0.7, "però di Dina Heshi Dani@0.8", "di Dina Heshi Naga@0.8", out _), "Sono Paul Muad'Dib Atreides, Duca di Arrakis. +1");
        Is("not when the sentence before is over", After("Sono Paul Muad'Dib.@0.97", "Atreides, Duca di Arrakis, Eru di Dina Zhashidkiib Malaruk@0.84", string.Empty, "en", 0.7, "però di Dina Heshi Dani@0.8", "di Dina Heshi Naga@0.8", out _), "Sono Paul Muad'Dib. +1");
        Is("nor the start of the other language, written as its end", After("Sono Paul Muad'Dib, Duca di Arrakis, Eru di Dina@0.86", "Zhashidkiib Malaruk Eshidani zhuvara nikolek@0.84", string.Empty, "en", 0.7, "però di Heshi Dani@0.8", "di Heshi Naga@0.8", out _), "Sono Paul Muad'Dib, Duca di Arrakis. +1");
        Is("the last word of the sentence before stays", After("Mio padre ama la@0.95", "preda.@0.95|Sai, zuhura hijilaha fada ejiamis.@0.7", string.Empty, "en", 0.7, "però di Heshi Dani@0.8", "di Heshi Naga@0.8", out _), "Mio padre ama la preda. +1");
        Is("a line full of names nobody lists, the rest the same every time", After("Vieni qui.@0.9", "Lhaka Singh ha visto il mio bhajan con Chapanbog zhuvara.@0.6", string.Empty, "it", 0.45, "La Kassi in Gaino ha perduto il mio Bhajan con Chappan Bog zhura.@0.66", "L'H Sing ha rivisto il mio Bhajan con Chappan Bog.@0.68", out _), "Vieni qui. Lhaka Singh ha visto il mio bhajan con Chapanbog zhuvara.");
        Is("what is left of a line must be one", After("Vieni qui.@0.9", "Zhevla ledu shistilga nahista.@0.4", string.Empty, "he", 0.3, "Sì, non è vero che si stirghza.@0.9", "Sì, non è vero che si stiazh.@0.78", out _), "Vieni qui. +1");
        Is("a tail in another language goes", After("Vieni qui.@0.9", "Sussurrano di notte.@0.9|I wish not they go.@0.64", "Ti senti bene?@0.9", "it", 0.91, "Sussurrano di notte, I wish not see God.@0.67", "Sussurrano di notte, I wish not@0.75", out _).Replace(" +1", string.Empty, StringComparison.Ordinal), "Vieni qui. Sussurrano di notte. Ti senti bene?");
        var film = Lines(80, "Vieni qui.@0.9|Gimbalan Harkonnen raccolto.@0.5|Mio signore, vieni.@0.9");
        var line = new LanguageCheck.Question(film[2].Start, film[4].End, film, "it", v, 500);
        Is("the first word of the next line, half heard, isn't written here", Text(LanguageCheck.Fit([.. Say(film[2].Start - 0.1, "Abbiamo perso il raccolto!"), new Word(film[2].Start + 1.5, film[2].Start + 1.6, "Più", 0.54)], line, film)), "Abbiamo perso il raccolto!");
        Is("two words heard as one, at the start of a line", Text(WordRepair.Before(Say(0, "Daremai ascolto ai Jin.", 0.66), [], "it", [], words, out _, out _)), "Dare mai ascolto ai Jin.");

        // A capital here and none there.
        string Case(string text, string lang = "it") => Text(Casing.Unify(Say(0, text), lang, v));
        Is("a word like the others loses its capital", Case("Ama la spezia. Ama la spezia. Ho visto la spezia. Dove è la Spezia? Spezia, ho visto i campi di Spezia."), "Ama la spezia. Ama la spezia. Ho visto la spezia. Dove è la spezia? Spezia, ho visto i campi di spezia.");
        Is("a name of the film gets it", Case("Sono un fremen. Tu sei un Fremen. Ama i Fremen."), "Sono un Fremen. Tu sei un Fremen. Ama i Fremen.");
        Is("not when it is mostly written without", Case("Ama i fremen. Tu sei un Fremen. Sono un fremen."), "Ama i fremen. Tu sei un Fremen. Sono un fremen.");
        Is("a name that is a word too keeps it", Case("Ho visto Spezia. Vieni, Spezia. La spezia è qui. Ama la spezia."), "Ho visto Spezia. Vieni, Spezia. La spezia è qui. Ama la spezia.");
    }

    // What a film that is all talk taught: people around a table, fast, one over the other, with the accent of their town.
    private static void Talk()
    {
        var words = new Dictionary<string, int>(Italian)
        {
            ["filler"] = 238_000_000, ["abbiamo"] = 200_000, ["avete"] = 60_000, ["litigato"] = 4835, ["ritirato"] = 2193, ["figurati"] = 5000, ["io"] = 900_000, ["neanche"] = 90_000, ["pin"] = 900, ["pepe"] = 1744, ["sale"] = 9000, ["rossa"] = 9100, ["mora"] = 1500, ["bionda"] = 9000,
            ["dimenticato"] = 24_007, ["telefono"] = 90_000, ["dentale"] = 456, ["tentare"] = 9000, ["tentarle"] = 16, ["deludere"] = 1866, ["tutte"] = 90_000, ["dispiace"] = 200_000, ["mi"] = 1_500_000, ["voglio"] = 300_000, ["se"] = 900_000, ["chiama"] = 90_000, ["quella"] = 200_000, ["col"] = 60_000, ["cane"] = 60_000,
            ["allergico"] = 1500, ["agli"] = 90_000, ["occhi"] = 90_000, ["rispondo"] = 5000, ["anche"] = 400_000, ["leggere"] = 40_000, ["dosi"] = 900, ["sulla"] = 200_000, ["confezione"] = 1500, ["deve"] = 200_000, ["vado"] = 100_000, ["da"] = 900_000, ["dormo"] = 9000, ["sono"] = 1_500_000, ["chicca"] = 176, ["stai"] = 200_000,
            ["scherzando"] = 9000, ["lato"] = 30_000, ["oscuro"] = 5000, ["canzone"] = 20_000, ["dark"] = 900, ["side"] = 700, ["moon"] = 800, ["come"] = 1_200_000, ["on"] = 6051, ["oh"] = 400_000, ["ma"] = 900_000, ["era"] = 400_000, ["una"] = 900_000, ["battuta"] = 9000, ["ridere"] = 9000, ["due"] = 300_000, ["birre"] = 5000,
            ["prendi"] = 40_000, ["tu"] = 900_000, ["perché"] = 700_000, ["cena"] = 40_000, ["amici"] = 90_000, ["con"] = 900_000, ["gli"] = 700_000, ["stasera"] = 60_000, ["simone"] = 1926, ["dice"] = 100_000, ["sfascerebbero"] = 4,
        };
        var v = new Vocabulary(words, ["Peppe", "Rosa", "Bianca"]);

        // One hearing beside the other.
        string Voted(string had, string one, string two, double p = 0.8) => Text(Hearings.Vote(Say(0, had, p), Say(0, one, p), two.Length == 0 ? null : Say(0, two, p + 0.05), v, out _));
        void So(string what, string got, string right) => Expect(what, got == right, got);
        So("a word that doesn't exist, from the time that has one", Voted("Avete ritigato?", "l'avete ritirato", "avete litigato."), "Avete litigato?");
        So("only that word", Voted("Figuredi, io non ho neanche il pin.", "Figurati io non ho neanche il", ""), "Figurati, io non ho neanche il pin.");
        So("two against one", Voted("Ho voglia di fare una cenna stasera.", "Ho voglia di fare una cena stasera.", "Ho voglia di fare una cena stasera."), "Ho voglia di fare una cena stasera.");
        So("not one against one", Voted("Dove andare con gli amici?", "Dove andate con gli amici?", ""), "Dove andare con gli amici?");
        So("nor for something else", Voted("Vieni zagheta qui.", "Vieni stasera qui.", ""), "Vieni zagheta qui.");
        Expect("the same three times is what they say", Hearings.Vote(Say(0, "Due sisone così", 0.8), Say(0, "due sisone così", 0.8), Say(0, "due sisone così", 0.8), v, out _)[1].P >= SpellFix.UnsureBelow);
        Expect("a line that lost its end", Hearings.Cut(Say(0, "non ho neanche il pin."), Say(0, "non ho neanche il"), "it") && !Hearings.Cut(Say(0, "non ho neanche il pin."), Say(0, "non ho neanche il pin"), "it"));

        // A moment heard badly in a film all in one language is no other language.
        string Decided(string line, double sure, string code, double p, string one, string two, out int marks)
        {
            List<Word> film = [.. Say(10, "Non lo sa nessuno."), .. Say(12.2, line, sure), .. Say(17, "Vieni qui.")];
            var asked = LanguageCheck.Questions(film, "it", v, 500);
            if (asked.Count != 1)
            {
                marks = -1;
                return asked.Count + " asked";
            }

            var r = LanguageCheck.Decide(film, asked, [], [(code, p)], new() { [0] = one.Length == 0 ? [] : Say(12.2, one, 0.6) }, new() { [0] = two.Length == 0 ? [] : Say(12.2, two, 0.5) }, "it", "it", true, null, v);
            marks = r.Foreign.Count;
            return Text(r.Words);
        }

        var alone = Decided("Ma non era una battuola?", 0.7, "id", 0.47, "crapeto che io lui", "la rapatia", out var none);
        Expect("all right but for a word: it stays, unmarked", none == 0 && alone.Contains("battuola", StringComparison.Ordinal), alone);
        alone = Decided("La pagli lardesse.", 0.5, "it", 0.3, "Pagli Landerso", "pallilate", out none);
        Expect("nothing of it right: it goes, unmarked", none == 0 && alone == "Non lo sa nessuno. Vieni qui.", alone);
        alone = Decided("The Dark Side of the Moon.", 0.75, "en", 0.78, "", "", out none);
        Expect("the title of a song is written as it is", none == 0 && alone.Contains("Moon", StringComparison.Ordinal), alone);

        // Names and the words like them.
        string Named(string t) => Text(GlossaryFixer.Fix(Say(0, t), ["Peppe", "Rosa", "Bianca"], out _, v));
        So("pepper is no Peppe", Named("Un sale e pepe"), "Un sale e pepe");
        So("red hair is no Rosa", Named("Mora, rossa, bionda?"), "Mora, rossa, bionda?");
        So("a short name with other consonants", Named("Vieni Rola"), "Vieni Rola");
        So("and with the same", Named("Dove andare, Pepo?"), "Dove andare, Peppe?");
        var often = Enumerable.Range(0, 9).SelectMany(i => Say(i * 10, "Vieni qui, Peppe.")).Concat(Say(100, "Vieni qui, Beppe.")).ToList();
        So("a sound away from a name said all the time", Text(GlossaryFixer.Unify(often, v, out _).TakeLast(3)), "Vieni qui, Peppe.");
        So("a name by the words beside it", Text(Casing.Unify([.. Say(0, "Ma vado da chicca."), .. Say(5, "Stasera dormo da chicca."), .. Say(10, "Ma sono di chicca.")], "it", v)), "Ma vado da Chicca. Stasera dormo da Chicca. Ma sono di Chicca.");

        // Letters.
        string Spelt(string t, double p = 0.8) => Text(SpellFix.Fix(Say(0, t, p), words, [], out _));
        So("two letters in a long word", Spelt("Ho dimensiato il telefono"), "Ho dimenticato il telefono");
        So("not when hardly heard", Spelt("Ho dimensiato il telefono", 0.5), "Ho dimensiato il telefono");
        So("a consonant for its twin", Spelt("Ma voglio dentarle tutte"), "Ma voglio tentarle tutte");
        So("the dialect stays", Spelt("Mi dispiace deluderve"), "Mi dispiace deluderve");
        So("the i that goes", Text(Accents.Fix(Say(0, "Si sfascierebbero, lascierò, mangierà, scierò, barbiere, arciere"), "it", out _)), "Si sfascerebbero, lascerò, mangerà, scierò, barbiere, arciere");

        // Round and round, then the same sentence again.
        So("the first try goes with the loop", Text(WordTiming.RemoveLoops(Say(0, "Anche io. Se chiama quella col cane allergico agli agli agli agli agli ag Anche io, se chiama quella col cane allergico agli occhi, rispondo."))), "Anche io. Anche io, se chiama quella col cane allergico agli occhi, rispondo.");
        So("a word repeated by somebody stays once", Text(WordTiming.RemoveLoops(Say(0, "Ma vieni qui no no no no perché non voglio."))), "Ma vieni qui no perché non voglio.");
        Expect("words written over the logos, a minute and a half early", WordPlacement.Fix([.. Say(2.4, "Deve leggere le dosi"), .. Say(93, "sulla confezione."), .. Say(98, "Vieni qui.")], [], out _)[0].Start > 90);
        Expect("little English over a sigh", GapFill.KeepLines(Say(0, "Oh, come on."), v).Count == 0 && GapFill.KeepLines(Say(0, "Oh, come sono."), v).Count == 1);

        // Fast talk: nobody reads two lines in less than a second.
        List<Word> fast = [];
        var t = 10.0;
        foreach (var (line, seconds) in new[] { ("Ma perché non vieni a cena con gli amici stasera?", 1.6), ("Perché non mi dispiace deludere tutti quanti.", 0.5), ("Ma dove andare?", 0.6), ("Non lo so, tu prendi due birre e vieni qui da me.", 1.4), ("No.", 0.3), ("Figurati se io vado da quella stasera con il cane!", 1.0) })
        {
            var said = line.Split(' ');
            fast.AddRange(said.Select((w, i) => new Word(t + (i * seconds / said.Length), t + ((i + 1) * seconds / said.Length) - 0.01, w, 0.9)));
            t += seconds + 0.05;
        }

        var cues = Segmenter.Build(fast, new SubtitleRules(), "it");
        var worst = cues.Max(c => c.Text.Length / (c.End - c.Start));
        Expect("the time is shared", worst < 36 && cues.Zip(cues.Skip(1)).All(c => c.Second.Start >= c.First.End) && cues.All(c => c.Lines.Count <= 2), $"{worst:0} characters a second at most: " + string.Join(" | ", cues.Select(c => $"{c.Start:0.0}-{c.End:0.0} {string.Join(" / ", c.Lines)}")));
        var calm = Segmenter.Build([.. Say(10, "Non lo sa nessuno."), .. Say(15, "Vieni qui.")], new SubtitleRules(), "it");
        Expect("with time for all nothing moves", calm.Count == 2 && calm[0].Start == 10 && calm[1].Start == 15);
    }

    // What the film says once well puts right what it says once badly.
    // The second engine: what it writes is read right, and where the two differ no word is made up.
    private static void SecondEar()
    {
        var heard = ParakeetEngine.Parse("""{"lang":"","text":" Ciao, come va?","timestamps":[0.4,0.64,0.72,0.96,1.2,1.36],"durations":[0.24,0.08,0.24,0.16,0.16,0.08],"tokens":["\u2581Ci","ao",",","\u2581come","\u2581va","?"],"ys_log_probs":[-0.1,-0.2,-2.0,-0.05,-0.7,-3.0]}""");
        Expect("what Parakeet writes becomes words", Text(heard) == "Ciao, come va?", Text(heard));
        Expect("with their times", Math.Abs(heard[0].Start - 0.4) < 0.01 && Math.Abs(heard[0].End - 0.72) < 0.01 && Math.Abs(heard[2].Start - 1.2) < 0.01, string.Join(' ', heard.Select(w => w.Start + "-" + w.End)));
        Expect("and how sure it is, marks aside", Math.Abs(heard[0].P - ((Math.Exp(-0.1) + Math.Exp(-0.2)) / 2)) < 0.01 && Math.Abs(heard[2].P - Math.Exp(-0.7)) < 0.01, string.Join(' ', heard.Select(w => w.P.ToString("0.00"))));
        var number = ParakeetEngine.Parse("""{"text":" Alle 10?","timestamps":[0.4,0.64,0.72,0.8,0.9],"durations":[0.2,0.05,0.08,0.08,0.05],"tokens":["\u2581Alle","\u2581","1","0","?"],"ys_log_probs":[-0.1,-0.1,-0.1,-0.1,-0.1]}""");
        Expect("a number is a word of its own", number.Count == 2 && Text(number) == "Alle 10?", Text(number));
        Expect("silence is no words", ParakeetEngine.Parse("""{"text":"","timestamps":[],"tokens":[]}""").Count == 0);
        Expect("the languages it knows", ParakeetEngine.Knows("it") && ParakeetEngine.Knows("uk") && !ParakeetEngine.Knows("ja") && !ParakeetEngine.Knows("tr") && !ParakeetEngine.Knows(null));

        List<Word> Sure(double t, params (string Text, double P)[] w) => w.Select((x, i) => new Word(t + (i * 0.4), t + (i * 0.4) + 0.35, x.Text, x.P)).ToList();
        var v = new Vocabulary(new Dictionary<string, int>(Italian), []);
        string Two(List<Word> a, List<Word> b) => Text(TwoEars.Join(a, b, v).Words);
        var one = Sure(1, ("Domani", 0.9), ("vado", 0.4), ("a", 0.9), ("casa.", 0.9));
        Expect("where they differ, the surer one", Two(one, Sure(1.1, ("Domani", 0.9), ("torno", 0.95), ("a", 0.9), ("casa.", 0.9))) == "Domani torno a casa.", Two(one, Sure(1.1, ("Domani", 0.9), ("torno", 0.95), ("a", 0.9), ("casa.", 0.9))));
        Expect("not the other one when it is no surer", Two(one, Sure(1.1, ("Domani", 0.9), ("torno", 0.45), ("a", 0.9), ("casa.", 0.9))) == "Domani vado a casa.");
        Expect("a word only the second heard, clearly", Two(Sure(1, ("Vado", 0.9), ("casa.", 0.9)), Sure(1, ("Vado", 0.9), ("a", 0.95), ("casa.", 0.9))) == "Vado a casa.");
        Expect("not when it wasn't sure", Two(Sure(1, ("Vado", 0.9), ("casa.", 0.9)), Sure(1, ("Vado", 0.9), ("a", 0.4), ("casa.", 0.9))) == "Vado casa.");
        Expect("what only the first heard stays", Two(Sure(1, ("Vado", 0.9), ("a", 0.5), ("casa.", 0.9)), Sure(1, ("Vado", 0.9), ("casa.", 0.9))) == "Vado a casa.");
        Expect("a silent second engine changes nothing", Two(one, []) == Text(one));
        var joined = TwoEars.Join(Sure(1, ("Vado", 0.5), ("a", 0.5), ("casa.", 0.5)), Sure(3, ("Vado", 0.6), ("a", 0.6), ("casa.", 0.6)), v);
        Expect("words both heard take the second one's time", joined.Same == 3 && Math.Abs(joined.Words[0].Start - 3) < 0.01, joined.Same + " " + joined.Words[0].Start);
        Expect("and nobody doubts them again", joined.Words.TrueForAll(w => w.P >= 0.72));
    }

    // Which words go together in five made-up sentences said 800 times each ("Grazie per la cena.", "La scena è bella.", "Vado al
    // mare.", "Ti cerco.", "Mi aiuti o no?"), as engine/phrases/phrases.cpp writes them.
    private const string Five = "UEhSMcBEAAAAAAAASQAAAE7cV+ZOCF5PTqouiE4GCPVOzRRTTqQEeE7vVNdORKXXTvXzv04OPDFOsvXQTmoNvE6S+sxOTVYDTv+LNU7LmUJOQxApTrcDUk4XVEFOX6uSTlyn8U43n49OH9tpThukpk5ojQtOgIuyTrSBrAAAAABOlIysTlKFxQAAAABOPgAsYXXoIk4AavpOeGbTAAAAAE7h0GEAAAAAAAAAAE4Lca1O5A39TlBEdE5O4LJO2q0uAAAAAAAAAABO6kr7Tt08X06/e7lO5xZ+AAAAAE7moLsAAAAATnKx8U7BdeROdl+eTh5saQAAAAAAAAAAVsG1L068VPZOZyb4ToGink6JYvoAAAAATvfctk5gfzJOW3UeTjTLW06BVEpO8FBVTnheBk7Vvec=";

    // A film where another language is spoken for minutes, heard by both engines: neither knows it, and each writes its own nonsense.
    private static void NoSense()
    {
        var words = new Dictionary<string, int>(Italian) { ["grazie"] = 90_000, ["cibo"] = 9000, ["spezia"] = 900, ["della"] = 300_000, ["nel"] = 300_000, ["c'"] = 900_000, ["sono"] = 900_000, ["un"] = 2_000_000, ["del"] = 500_000, ["ritardo"] = 9000, ["perché"] = 900_000, ["il"] = 2_000_000, ["chiede"] = 9000, ["chiedere"] = 9000, ["trentotto"] = 900, ["milioni"] = 9000, ["di"] = 3_000_000, ["ho"] = 900_000, ["trovato"] = 90_000, ["la"] = 2_000_000, ["mia"] = 500_000, ["via"] = 300_000, ["una"] = 900_000, ["siete"] = 200_000, ["bella"] = 90_000, ["manda"] = 90_000, ["messaggio"] = 20_000, ["cosa"] = 900_000, ["erediterà"] = 900, ["che"] = 3_000_000, ["tornerà"] = 9000, ["presto"] = 90_000, ["sta"] = 200_000, ["tranquilla"] = 20_000, ["destra"] = 20_000, ["dell'"] = 90_000, ["ultimo"] = 40_000, ["raccolto"] = 900, ["abbiamo"] = 300_000, ["perso"] = 60_000, ["qui"] = 900_000, ["vieni"] = 200_000, ["l'"] = 900_000 };
        var v = new Vocabulary(words, ["Sietch Tabr", "Sietch", "Tabr", "Arrakis", "Bene", "Gesserit"]);
        List<Word> Said(double t, double p, string text) => Say(t, text, p);
        string Two(List<Word> a, List<Word> b) => Text(TwoEars.Join(a, b, v).Words);
        void Is(string what, string got, string right) => Expect(what, got == right, got);

        // Where the two differ and nothing can be read in either, the first one's stays whole: it goes as another language.
        Is("nonsense for nonsense", Two([.. Said(0, 0.9, "Vieni qui."), .. Said(3, 0.5, "Roshashyaka! Roshbujjaka!")], [.. Said(0, 0.9, "Vieni qui."), .. Said(3, 0.8, "Rushaka! Ospuiaka!")]), "Vieni qui. Roshashyaka! Roshbujjaka!");
        Is("English for nonsense", Two([.. Said(0, 0.9, "Vieni qui."), .. Said(3, 0.4, "Tecanne netteche kuninnees")], [.. Said(0, 0.9, "Vieni qui."), .. Said(3, 0.8, "The kind of nation")]), "Vieni qui. Tecanne netteche kuninnees");
        Is("a word for a whole speech", Two([.. Said(0, 0.9, "Vieni qui."), .. Said(3, 0.4, "Biim nokin zegzumak junju huishi azulathak")], [.. Said(0, 0.9, "Vieni qui."), .. Said(3, 0.8, "Cosa")]), "Vieni qui. Biim nokin zegzumak junju huishi azulathak");
        Is("a real line in the place of nonsense is taken", Two([.. Said(0, 0.9, "Vieni qui."), .. Said(3, 0.4, "Gimbalan zniperat froome")], [.. Said(0, 0.9, "Vieni qui."), .. Said(3, 0.95, "Abbiamo perso l'ultimo raccolto")]), "Vieni qui. Abbiamo perso l'ultimo raccolto");

        // Names.
        Is("a name isn't lost for words that sound like it", Two(Said(0, 0.7, "Sono del Sietch Tabr."), Said(0, 0.97, "Sono del Sit Tab.")), "Sono del Sietch Tabr.");
        Is("nor one said well elsewhere, here without its end", Two([.. Said(0, 0.9, "Vieni qui Chani."), .. Said(5, 0.53, "Vieni Chan.")], [.. Said(0, 0.9, "Vieni qui Chani."), .. Said(5, 0.71, "Vieni ciao.")]), "Vieni qui Chani. Vieni Chan.");
        Is("nor does it get a vowel before it", Two([.. Said(0, 0.9, "Che erediterà"), new Word(1.2, 1.6, "Arrakis.", 0.9)], [.. Said(0, 0.9, "Che erediterà"), new Word(0.9, 1, "a", 0.97), new Word(1.2, 1.6, "Arrakis.", 0.9)]), "Che erediterà Arrakis.");

        // Once what is said once.
        var early = TwoEars.Join([.. Said(0, 0.8, "Ho trovato la mia via."), .. Said(50, 0.9, "Vieni qui.")], [.. Said(30, 0.95, "ho trovato la mia via."), .. Said(50, 0.9, "Vieni qui.")], v);
        Expect("a line with a time by guess, heard by the other half a minute later", Text(early.Words) == "Ho trovato la mia via. Vieni qui." && early.Words[0].Start > 29, Text(early.Words) + " " + early.Words[0].Start);
        Is("a sentence the first says again at once and the second hears once", Two(Said(0, 0.85, "Chiede il perché del ritardo. Chiedere il perché del ritardo."), [Said(0, 0.9, "Chiede")[0], .. Said(2.4, 0.9, "il perché del ritardo.")]), "Chiede il perché del ritardo.");
        Is("a sentence that starts from nothing gets its first word", Two([.. Said(0, 0.9, "Vieni qui."), .. Said(20, 0.9, "milioni di")], [.. Said(0, 0.9, "Vieni qui."), new Word(19.6, 19.9, "Trentotto", 0.93), .. Said(20, 0.9, "milioni di")]), "Vieni qui. Trentotto milioni di");
        Is("an accent no word has", Two(Said(0, 0.95, "Mandà un messaggio."), Said(0, 0.95, "Manda un messaggio.")), "Manda un messaggio.");

        // A word that doesn't exist, and the same real one in its place both other times.
        Is("the same word in its place, though it sounds unlike it", Text(Hearings.Vote(Said(0, 0.67, "Gliate una Bene Gesserit."), Said(0, 0.8, "Siete una bella Gesserit."), Said(0, 0.65, "Siete una bella già salita."), v, out _)), "Siete una Bene Gesserit.");
        Is("not when the two don't agree", Text(Hearings.Vote(Said(0, 0.67, "Gliate una Bene Gesserit."), Said(0, 0.8, "Siete una bella Gesserit."), Said(0, 0.65, "Grazie una bella già salita."), v, out _)), "Gliate una Bene Gesserit.");

        // In the silences: what the second engine wrote decides where Whisper listens.
        Expect("a line of the language", LanguageCheck.Readable(Said(0, 0.6, "Sate strangoli tornerà presto. Sta tranquilla."), "it", v) && LanguageCheck.Readable(Said(0, 0.9, "Cosa c'è?"), "it", v));
        Expect("not English, nor nonsense, nor a sigh", !LanguageCheck.Readable(Said(0, 0.6, "So you can't get the shast."), "it", v) && !LanguageCheck.Readable(Said(0, 0.7, "Kruchali jak wtorysza."), "it", v) && !LanguageCheck.Readable(Said(0, 0.87, "Mm-hmm."), "it", v) && !LanguageCheck.Readable([], "it", v));
        Is("the part both wrote", Text(GapFill.Shared(Said(0, 0.63, "se la destra con il freno tornerà presto sta tranquilla"), Said(0, 0.86, "Sate strangoli tornerà presto. Sta tranquilla."))), "tornerà presto sta tranquilla");
        Is("a short line both wrote just so", Text(GapFill.Shared(Said(0, 0.71, "Cosa c'è?"), Said(0, 0.88, "Cosa c'è?"))) + "|" + Text(GapFill.Shared(Said(0, 0.9, "Sì."), Said(0, 0.9, "Sì."))) + "|" + Text(GapFill.Shared(Said(0, 0.9, "Vieni qui."), Said(0, 0.9, "Vieni."))), "Cosa c'è?||");
        Is("a line found in its place, and the one written by guess before it goes", Text(GapFill.Together([.. Said(0, 0.95, "Grazie a te.").ConvertAll(w => w with { Text = w.Text }), .. Said(60, 0.9, "Vieni qui.").ConvertAll(w => w with { Exact = true })], [Said(30, 0.9, "Grazie a te.")])), "Grazie a te. Vieni qui.");

        // Heard again once: enough where the second engine wrote nothing of the language either.
        string Once(string had, double p, bool deaf, string one, string audio)
        {
            var film = Said(20, p, had);
            var q = new LanguageCheck.Question(film[0].Start, film[^1].End, film, "it", v, 500) { Deaf = deaf };
            return LanguageCheck.Settle(q, audio == "it", 0.4, one.Length == 0 ? [] : Said(20, 0.6, one), null, "it", v)?.Verdict.ToString() ?? "again";
        }

        Is("nonsense for both is another language at once", Once("Dirashi dihvaracho kizlah", 0.87, true, "di lascivare di varaco e zemi", "it") + " " + Once("Dirashi dihvaracho kizlah", 0.87, false, "di lascivare di varaco e zemi", "it"), "Foreign again");
        Is("a word hardly heard that neither writes again is nobody's", Once("Sì!", 0.25, true, string.Empty, "en") + " " + Once("Sì!", 0.25, false, string.Empty, "en"), "Drop again");
        Is("a real line in it is heard once more", Once("Zhosacca dramia fhadre kizlah", 0.8, true, "Cosa tornerà presto?", "en"), "again");

        // The language comes with what is heard, from Scribe's own whisper.cpp.
        const string Json = """{"result":{"language":"it","heard":"haw","heard_p":0.71},"transcription":[{"text":" ciao","offsets":{"from":0,"to":400},"tokens":[{"text":" ciao","p":0.9}]}]}""";
        Expect("which language is in the sound", WhisperCppEngine.Parse(Json).Spoken is ("haw", > 0.7) && WhisperCppEngine.Parse(Json.Replace(",\"heard\":\"haw\",\"heard_p\":0.71", string.Empty)).Spoken is null);
    }

    // Two hearings put together: what a real film with both engines taught.
    private static void Together()
    {
        var file = Path.Combine(Path.GetTempPath(), "scribe-phrases-" + Guid.NewGuid().ToString("N") + ".bin");
        File.WriteAllBytes(file, Convert.FromBase64String(Five));
        var phrases = Phrases.Load(file);
        File.WriteAllBytes(file, [1, 2, 3]);
        var refused = false;
        try
        {
            Phrases.Load(file);
        }
        catch (Exception e) when (e is InvalidDataException or EndOfStreamException)
        {
            refused = true;
        }

        File.Delete(file);
        Expect("a table of phrases, read as it was written", Math.Abs(phrases.Times("cena") - 800) < 40 && Math.Abs(phrases.Times("per", "la", "cena") - 800) < 40 && phrases.Times("la", "mare") == 0 && refused, phrases.Times("cena") + " " + phrases.Times("per", "la", "cena"));
        Expect("the words it is asked about", string.Join('|', Phrases.Words("L'ho detto: 10,5 euro! È perché...")) == "l'|ho|detto|.|#|#|euro|.|è|perché|.", string.Join('|', Phrases.Words("L'ho detto: 10,5 euro! È perché...")));
        Expect("what nobody says", phrases.Never("al", "cerco,", "quanti") && !phrases.Never("al", "mare", null) && !phrases.Never("Ti", "cerco", null) && !phrases.Never(null, "cerco", null) && !phrases.Never("al", "capperi", null) && !phrases.Never("bella.", "Ti", "cerco"));

        var words = new Dictionary<string, int>(Italian) { ["per"] = 1_500_000, ["cena"] = 30_000, ["scena"] = 25_000, ["mi"] = 2_000_000, ["aiuti"] = 9000, ["o"] = 400_000, ["ti"] = 1_500_000, ["mamma"] = 90_000, ["al"] = 600_000, ["cerco"] = 9000, ["ma"] = 900_000, ["dici"] = 60_000, ["oh"] = 90_000, ["palle"] = 9000, ["una"] = 900_000, ["presenta"] = 2000, ["glielo"] = 26_000, ["casa"] = 200_000, ["leggere"] = 9000, ["deve"] = 90_000, ["basi"] = 900, ["sulla"] = 90_000, ["confezione"] = 300 };
        var v = new Vocabulary(words, ["Lele", "Eva"]);
        List<Word> Said(double t, double p, string text) => Say(t, text, p);
        string Two(List<Word> a, List<Word> b, Phrases? table = null) => Text(TwoEars.Join(a, b, v, null, table).Words);
        void Is(string what, string got, string right) => Expect(what, got == right, got);

        var supper = Said(0, 0.7, "Grazie per la cena.");
        var scene = supper.Select(w => w.Text == "cena." ? w with { Text = "scena.", P = 0.85 } : w).ToList();
        Is("the surer one, when nothing says which makes sense", Two(supper, scene), "Grazie per la scena.");
        Is("the one that makes sense", Two(supper, scene, phrases), "Grazie per la cena.");
        Is("not when it was hardly heard", Two(supper.Select(w => w.Text == "cena." ? w with { P = 0.1 } : w).ToList(), scene.Select(w => w.Text == "scena." ? w with { P = 0.99 } : w).ToList(), phrases), "Grazie per la scena.");
        Is("a long line heard well is not lost for a little doubt on each word", Two(Said(0, 0.6, "L'app."), Said(0, 0.97, "Buongiorno, volevo fare un'operazione dal telefono, mi esce un messaggio e poi si ferma tutto."), phrases), "Buongiorno, volevo fare un'operazione dal telefono, mi esce un messaggio e poi si ferma tutto.");
        Is("words only the second heard", Two(supper, [.. supper, new Word(2, 2.4, "Lele.", 0.95)]), "Grazie per la cena. Lele.");
        Is("a name of the film is not lost for a common word", Two([.. Said(0, 0.75, "Senti"), new Word(0.5, 0.8, "Lele,", 0.8), .. Said(1, 0.9, "vieni qui.")], [.. Said(0, 0.75, "Senti"), new Word(0.5, 0.8, "lei", 0.95), .. Said(1, 0.9, "vieni qui.")], phrases), "Senti Lele, vieni qui.");

        // Marks and capitals where the words pass from one to the other.
        Is("no capital after a word put before", Two(Said(0.4, 0.9, "Che palle!"), [new Word(0, 0.3, "Oh,", 0.95), .. Said(0.4, 0.9, "che palle!")]), "Oh, che palle!");
        Is("nor a full stop in the middle", Two([new Word(0, 0.3, "Vero.", 0.9), .. Said(0.8, 0.9, "Che dici?")], [new Word(0, 0.3, "Vero.", 0.9), new Word(0.4, 0.7, "Ma", 0.95), .. Said(0.8, 0.9, "che dici?")]), "Vero. Ma che dici?");
        Is("a name keeps its capital", Two(Said(0.4, 0.9, "Eva vieni qui."), [new Word(0, 0.3, "Oh,", 0.95), .. Said(0.4, 0.9, "Eva vieni qui.")]), "Oh, Eva vieni qui.");
        Is("a word cut short is no better than the whole one", Two(Said(0, 0.5, "Così mi dici?"), Said(0, 0.99, "Cos mi dici?")), "Così mi dici?");
        Is("nor is a letter on its own a word", Two(Said(0.4, 0.9, "Le cose."), [new Word(0, 0.3, "S", 0.99), .. Said(0.4, 0.9, "le cose.")]), "Le cose.");
        Is("a word said once is not written twice", Two(Said(0, 0.9, "è una cosa."), [new Word(0, 0.1, "è", 0.9), new Word(0.15, 0.3, "è", 0.9), new Word(0.4, 0.6, "una", 0.9), new Word(0.8, 1, "cosa.", 0.9)]), "è una cosa.");
        var late = TwoEars.Join([.. Say(2, "Deve leggere le basi", 0.8), .. Say(94, "sulla confezione. Che cosa?")], [.. Say(92.4, "Deve leggere le basi sulla confezione. Che cosa?")], v);
        Expect("a line written a minute and a half early, once and in its place", Text(late.Words) == "Deve leggere le basi sulla confezione. Che cosa?" && late.Words[0].Start > 90 && late.Added == 0, Text(late.Words) + " " + late.Words[0].Start);

        // What both wrote is not doubted, nor lost when a line is heard once more.
        var both = Say(0, "Vieni, mamma, mi aiuti qui?").Select(w => w with { Both = true }).ToList();
        Is("words both wrote stay", Text(TwoEars.Keep(both.Select((w, i) => i == 1 ? w with { Both = false } : w).ToList(), Say(0, "Vieni, Lele, ti aiuti lì?"))), "Vieni, Lele, mi aiuti qui?");
        Is("with one engine the new line is taken whole", Text(TwoEars.Keep(Say(0, "Vieni, mamma."), Say(0, "Vieni, Lele."))), "Vieni, Lele.");
        Is("a word heard again doesn't outvote two engines", Text(Hearings.Vote(both, Say(0, "Vieni, mamma, mi aiuto qui?"), Say(0, "Vieni, mamma, mi aiuto qui?"), v, out var votes)), "Vieni, mamma, mi aiuti qui?");
        var odd = Say(0, "Ho visto una mattizzata ieri sera.", 0.95);
        Expect("nor is a word both wrote asked about, even one that doesn't exist", LanguageCheck.Questions(odd, "it", v, 60).Count == 1 && LanguageCheck.Questions(odd.Select(w => w with { Both = true }).ToList(), "it", v, 60).Count == 0 && votes == 0);
        List<Word> chant = [.. Say(0, "Hanno offerto ai piedi di", 0.95), .. Say(3.3, "Shri Shiam Ibaian,", 0.6), .. Say(6, "ovvero dei canti di devozione.", 0.95)];
        var more = new Vocabulary(words.Concat(new[] { "hanno", "offerto", "ai", "piedi", "di", "ovvero", "dei", "canti", "devozione" }.Where(w => !words.ContainsKey(w)).Select(w => KeyValuePair.Create(w, 50_000))).ToDictionary(), []);
        var name = LanguageCheck.Questions(chant, "it", more, 60).Find(q => q.Words[0].Text == "Shri")!;
        Expect("a name nobody lists in the middle of a sentence is not taken out", LanguageCheck.Inside(name, chant)
            && !LanguageCheck.Inside(name, chant.ConvertAll(w => w.Text == "di" && w.Start < 3 ? w with { Text = "Dio." } : w)) && !LanguageCheck.Inside(name, chant.ConvertAll(w => w.Start < 3 ? w with { P = 0.5 } : w)));
        Expect("a verb with two pronouns is a word", v.Strange("presentacela") == 0 && v.Strange("zumpacela") == 1);

        // A word of the film put in the place of one that doesn't exist, only where people say it.
        Is("not a word nobody says there", Text(FilmWords.Fix([.. Say(0, "Ti cerco qui."), .. Say(9, "Vieni al cerceo")], v, words, out _, null, phrases)), "Ti cerco qui. Vieni al cerceo");
        Is("the verb to give has its accent", Text(Accents.Fix(Say(0, "Mi da la cosa da fare."), "it", out _)), "Mi dà la cosa da fare.");
    }

    // What Scribe isn't sure of: asked in the window where the lines are corrected.
    private static void ToCheck()
    {
        void Is(string what, string got, string right) => Expect(what, got == right, got);
        static string Asked(IEnumerable<Cue> l) => string.Join(" | ", l.SelectMany(c => (c.Asks ?? []).Select(a => a.From.Replace("\n", "/", StringComparison.Ordinal) + ">" + (a.To ?? "?"))));
        List<Cue> Lines() => [new Cue { Start = 1, End = 3, Lines = ["Grazie per la scena.", "Ci vediamo domani."] }, new Cue { Start = 4, End = 6, Lines = ["Beh, vieni con me."] }, new Cue { Start = 7, End = 9, Lines = ["Sei un amante,", "lo so."] }];

        var cues = Lines();
        Doubts.Place(cues, [new Doubt(1.8, 2, "scena.", "cena.", 0.2), new Doubt(4, 4.2, "Beh,", string.Empty, 0.1), new Doubt(7, 8, "sei un", "se hai un", 0.05), new Doubt(8.1, 8.5, "so.", "so", 0), new Doubt(8.1, 8.5, "zanzara", "altro", 0), new Doubt(1, 1.4, "Grazie", null, 0.3)]);
        Is("each doubt in its line, without the marks, with the capital the place wants", Asked(cues), "scena>cena | Grazie>? | Beh> | Sei un>Se hai un");
        cues = Lines();
        Doubts.Place(cues, [new Doubt(1.8, 2, "scena.", "cena.", 0.2), new Doubt(4, 4.2, "Beh,", string.Empty, 0.1), new Doubt(7, 8, "sei un", "se hai un", 0.05)], 2);
        Is("only the closest calls", Asked(cues), "Beh> | Sei un>Se hai un");
        Is("words over two lines", Asked(((Func<List<Cue>>)(() => { var l = Lines(); Doubts.Place(l, [new Doubt(7.5, 8.5, "amante, lo", "amate lo", 0)]); return l; }))()), "amante,/lo>amate lo");
        Is("they follow the line without its full stop", Asked(FinalPeriod.Drop([new Cue { Start = 1, End = 2, Lines = ["La scena."], Asks = [new Ask("scena", "cena", 0)] }])), "scena>cena");
        Is("and go when the words do", Asked(LineEdits.Fix([new Cue { Start = 1, End = 2, Lines = ["La scena."], Asks = [new Ask("scena", "cena", 0)] }], [new WordFix { From = "scena", To = "cena" }], new SubtitleRules(), "it", out _)), string.Empty);
        Expect("whole words only", Doubts.Find("Lo sanno tutti", "sa") is null && Doubts.Find("L'amore è, dice, cieco", "dice") is (11, 4));

        var hardly = Doubts.Unsure([new Word(0, 0.4, "Vado", 0.9), new Word(0.4, 0.8, "al", 0.3), new Word(0.8, 1.3, "mulino", 0.35), new Word(1.3, 1.6, "ora.", 0.4), new Word(3, 3.4, "bella", 0.2) { Both = true }, new Word(4, 4.2, "eh", 0.1)]);
        Expect("words hardly heard, not the little ones nor those both engines wrote", hardly is [{ Said: "al mulino ora.", Other: null }], string.Join(" | ", hardly.Select(d => d.Said)));

        // Said to be right by whoever listened: remembered, and not asked again.
        List<LineEdit> kept = [];
        LineEdits.Keep(kept, new LineEdit { Start = 1, Was = "Grazie per la scena.", Now = "Grazie per la scena.", Sure = true });
        LineEdits.Keep(kept, new LineEdit { Start = 1, Was = "Grazie per la scena.", Now = "Grazie per la scena.", Sure = true });
        List<Cue> again = [new Cue { Start = 1.1, End = 3, Lines = ["Grazie per la cena."], Asks = [new Ask("cena", "scena", 0)] }];
        var back = LineEdits.Apply(again, kept, out _);
        Expect("a line said to be right stays so when the subtitles are made again", kept.Count == 1 && LineEdits.Said(back[0]) == "Grazie per la scena." && back[0].Asks is null, LineEdits.Said(back[0]));
        back = LineEdits.Apply([new Cue { Start = 1.1, End = 3, Lines = ["Grazie per la scena."], Asks = [new Ask("scena", "cena", 0)] }], kept, out _);
        Expect("and isn't asked about again", back[0].Asks is null && LineEdits.Said(back[0]) == "Grazie per la scena.");

        var folder = Path.Combine(Path.GetTempPath(), "scribe-asks-" + Guid.NewGuid().ToString("N"));
        var words = new WordTimes(folder);
        var title = Guid.NewGuid();
        words.Save(title, "it", [new Cue { Start = 1, End = 3, Lines = ["Grazie per la scena"], Moments = [new(1, 1.4), new(1.4, 1.6), new(1.6, 1.8), new(1.8, 2.2)], Asks = [new Ask("scena", "cena", 0.12), new Ask("Grazie", null, 0.3)] }]);
        List<Cue> read = [new Cue { Start = 1, End = 3, Lines = ["Grazie per la scena"] }];
        words.Fill(title, "it", read);
        Directory.Delete(folder, true);
        Is("kept beside the times of the words", Asked(read) + " " + read[0].Moments?.Count, "scena>cena | Grazie>? 4");

        // In a silence: what two engines write is said.
        Expect("a line both engines hear in a silence", GapFill.Told(Say(0, "Perché non mi hai detto nulla?", 0.5), Say(0.2, "perché non mi ha detto nulla", 0.6)) && !GapFill.Told(Say(0, "Grazie a tutti", 0.9), Say(0, "vieni qui", 0.9)) && !GapFill.Told(Say(0, "Sì.", 0.9), Say(0, "sì", 0.9)));
    }

    // When each word is said: from where Whisper's attention goes, and not from its guess.
    private static void WhenSaid()
    {
        static string Seg(double from, double to, params (string Text, double At)[] pieces) => $$"""{"text":"{{string.Concat(pieces.Select(p => p.Text))}}","offsets":{"from":{{from * 1000:0}},"to":{{to * 1000:0}}},"tokens":[{{string.Join(",", pieces.Select(p => $$"""{"text":"{{p.Text}}","p":0.9,"t_dtw":{{(p.At < 0 ? "-1" : (p.At * 100).ToString("0", System.Globalization.CultureInfo.InvariantCulture))}}}"""))}}]}""";
        static string Json(params string[] segs) => $$"""{"result":{"language":"it"},"transcription":[{{string.Join(",", segs)}}]}""";
        static string Times(IEnumerable<Word> l) => string.Join(' ', l.Select(w => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{w.Start:0.00}-{w.End:0.00}")));

        // "Vieni qui." said from 5 s, "Subito" after a pause; guessed from the start.
        var said = Json(Seg(0, 1.2, (" V", 5.1), ("ieni", 5.4)), Seg(1.2, 2, (" qui", 5.65), (".", 7.9)), Seg(2, 6, (" Sub", 8.3), ("ito", 8.6)));
        var words = WhisperCppEngine.Parse(said).Words;
        Expect("each word when it is said, the marks left out", Times(words) == "5.04-5.40 5.47-5.65 8.16-8.60" && words.All(w => w.Exact), Times(words));
        Expect("a model that looks later, by as much", Times(WhisperCppEngine.Parse(said, 0.1).Words) == "4.94-5.30 5.37-5.55 8.06-8.50");
        words = WhisperCppEngine.Parse(Json(Seg(0, 1.2, (" Vieni", -1)), Seg(1.2, 2, (" qui", -1)))).Words;
        Expect("not asked for: as it guesses", Times(words) == "0.00-1.20 1.20-2.00" && !words.Any(w => w.Exact), Times(words));
        words = WhisperCppEngine.Parse(Json(Seg(0, 1, (" Vieni", 5.4)), Seg(1, 1.1, (" -", 5.6)), Seg(1.2, 2, (" qui", 5.9)))).Words;
        Expect("a mark on its own keeps its place", words.Zip(words.Skip(1)).All(z => z.First.Start < z.Second.Start && z.First.End <= z.Second.End), Times(words));
        Expect("they stay with the words when kept", System.Text.Json.JsonSerializer.Deserialize<List<Word>>(System.Text.Json.JsonSerializer.Serialize(words))!.All(w => w.Exact)
            && !System.Text.Json.JsonSerializer.Serialize(new Word(1, 2, "sì")).Contains("Exact", StringComparison.Ordinal));
        Expect("the name of each model", string.Join(' ', new[] { "ggml-large-v3-turbo-q5_0.bin", "ggml-large-v3-q5_0.bin", "ggml-medium-q5_0.bin", "ggml-small-q5_1.bin", "ggml-base.bin", "ggml-tiny.en.bin", "ggml-distil-large-v3.bin", "mio.bin", "turbo.bin" }.Select(m => WhisperCppEngine.Follows("/a/" + m) ?? "-"))
            == "large.v3.turbo large.v3 medium small base tiny.en - - large.v3.turbo");

        // Two engines: words only Whisper has, timed by guess, go between the ones around them.
        List<Word> first = [new(1, 2, "Non", 0.9), new(2, 3, "so", 0.9), new(3.2, 3.4, "proprio", 0.9), new(3.4, 4, "cosa", 0.9), new(4, 5, "dire", 0.9)];
        List<Word> second = [new(1.5, 1.7, "Non", 0.9), new(1.8, 2, "so", 0.9), new(2.6, 2.9, "cosa", 0.9), new(3, 3.4, "dire", 0.9)];
        var joined = TwoEars.Join(first, second, null).Words;
        Expect("a word only one has goes between the ones around it", Hears(joined, "Non so proprio cosa dire") && joined[2] is { Start: >= 2, End: <= 2.61 } && joined[3].Start == 2.6, Times(joined));
        joined = TwoEars.Join([new(1, 1.3, "Euro,", 0.9), new(1.3, 1.5, "io", 0.9), new(1.5, 1.6, "li", 0.9), new(1.6, 2, "voglio.", 0.9)], [new(1, 1.4, "Euro,", 0.9), new(4, 4.4, "voglio.", 0.9)], null).Words;
        Expect("beside the word it leads to", Hears(joined, "Euro, io li voglio.") && joined[1].Start > 3.5 && joined[2].End <= 4.01, Times(joined));
        joined = TwoEars.Join(first.ConvertAll(w => w with { Exact = true }), second, null).Words;
        Expect("times from the sound stay", joined[3].Start == 3.4 && joined[0].Start == 1, Times(joined));
        static bool Hears(List<Word> l, string text) => string.Join(' ', l.Select(w => w.Text)) == text;
    }

    // The word being said: its time follows it wherever it goes.
    private static void LitWords()
    {
        static string Times(List<Moment>? m) => m is null ? "-" : string.Join(' ', m.Select(x => FormattableString.Invariant($"{x.Start:0.0#}-{x.End:0.0#}")));
        var rules = new SubtitleRules();
        var cues = Segmenter.Build([new Word(1, 1.4, "Se"), new Word(1.4, 2, "partiamo"), new Word(2, 2.6, "stanotte,"), new Word(2.6, 3.4, "arriveremo"), new Word(3.4, 3.5, "a"), new Word(3.5, 4, "Grande"), new Word(4, 4.6, "Inverno"), new Word(4.6, 5, "prima"), new Word(5, 5.2, "della"), new Word(5.2, 5.8, "neve.")], rules, "it");
        Expect("each word on screen has its time", cues.Count == 1 && cues[0].Lines.Count == 2 && cues[0].Moments!.Count == 10 && Math.Abs(cues[0].Moments![9].Start - 5.2) < 0.01, cues.Count + " " + Times(cues[0].Moments));
        Expect("glued or split words too", Times(Moments.Of([new Word(1, 2, "vaben"), new Word(2, 2.4, "?"), new Word(3, 4, "Un"), new Word(4, 5, "po'")], ["va", "ben? Un po'"])) == "1.0-1.4 1.4-2.0 3.0-4.0 4.0-5.0", Times(Moments.Of([new Word(1, 2, "vaben"), new Word(2, 2.4, "?"), new Word(3, 4, "Un"), new Word(4, 5, "po'")], ["va", "ben? Un po'"])));

        var one = new Cue { Start = 1, End = 4, Lines = ["Senti Morizio, vieni."], Moments = [new(1, 1.5), new(1.5, 2.5), new(2.5, 3)] };
        Expect("a name put right keeps its time", Times(Moments.Carry(one.Lines, one.Moments, ["Senti", "Maurizio, vieni."])) == "1.0-1.5 1.5-2.5 2.5-3.0");
        Expect("one word become two share it", Times(Moments.Carry(one.Lines, one.Moments, ["Senti De Marco, vieni."])) == "1.0-1.5 1.5-1.79 1.79-2.5 2.5-3.0", Times(Moments.Carry(one.Lines, one.Moments, ["Senti De Marco, vieni."])));
        Expect("words added at the end share the last one's", Times(Moments.Carry(one.Lines, one.Moments, ["Senti Morizio, vieni", "a casa."])) == "1.0-1.5 1.5-2.5 2.5-2.75 2.75-2.8 2.8-3.0", Times(Moments.Carry(one.Lines, one.Moments, ["Senti Morizio, vieni", "a casa."])));
        Expect("and at the start the first one's", Moments.Carry(["Vieni qui."], [new(1, 1.5), new(1.5, 2)], ["Dai, vieni qui."]) is [{ Start: 1, End: < 1.3 }, { Start: > 1.1, End: 1.5 }, { Start: 1.5, End: 2 }], Times(Moments.Carry(["Vieni qui."], [new(1, 1.5), new(1.5, 2)], ["Dai, vieni qui."])));
        Expect("a word taken away takes its time with it", Times(Moments.Carry(one.Lines, one.Moments, ["Senti, vieni."])) == "1.0-1.5 2.5-3.0");
        Expect("without times there are none to give", Moments.Carry(["Ciao"], null, ["Ciao."]) is null && Moments.Lit(new Cue { Lines = ["Ciao"] }) is null);
        var dropped = FinalPeriod.Drop([one])[0];
        Expect("the final full stop goes, the times stay", dropped.Lines[0].EndsWith("vieni", StringComparison.Ordinal) && Times(dropped.Moments) == Times(one.Moments));
        Expect("a word put right everywhere keeps the times", Times(LineEdits.Fix([one], [new WordFix { From = "Morizio", To = "Maurizio" }], rules, "it", out _)[0].Moments) == Times(one.Moments));
        Expect("a line put right by hand too", Times(LineEdits.Apply([one], [new LineEdit { Start = 1, Was = "Senti Morizio, vieni.", Now = "Senti Maurizio,\nvieni." }], out _)[0].Moments) == Times(one.Moments));

        var talk = new Cue { Start = 1, End = 5, Lines = ["- Andiamo?", "- Sì"], Moments = [new(1, 1), new(1, 1.6), new(1.6, 1.6), new(1.8, 2.2)] };
        Expect("a word stays lit to the next, a dash never is", Times(Moments.Lit(talk)) == "1.0-1.0 1.0-1.8 1.6-1.6 1.8-2.55", Times(Moments.Lit(talk)));

        var ass = SubtitleWriter.Ass([talk], new SubtitleStyle(), "Film", new WordLight("#FFD23F"));
        var line = ass.Split('\n').First(l => l.StartsWith("Dialogue", StringComparison.Ordinal));
        Expect("in an .ass file each word changes colour when it is said", line.EndsWith(@"{\1c&HFFFFFF&}- {\1c&H3FD2FF&\t(800,801,\1c&HFFFFFF&)}Andiamo?\N{\1c&HFFFFFF&}- {\1c&HFFFFFF&\t(800,801,\1c&H3FD2FF&)\t(1550,1551,\1c&HFFFFFF&)}Sì", StringComparison.Ordinal), line);
        Expect("and reads back as it was", string.Join('|', SubtitleWriter.ReadAss(ass)[0].Lines) == "- Andiamo?|- Sì", string.Join('|', SubtitleWriter.ReadAss(ass)[0].Lines));
        var boxed = SubtitleWriter.Ass([talk, one], new SubtitleStyle(), "Film", new WordLight("#FFD23F", true, "#111111"));
        var pieces = boxed.Split('\n').Where(l => l.StartsWith("Dialogue", StringComparison.Ordinal)).ToList();
        Expect("or it gets a box: the line written again for each word, one after the other", pieces.Count == 7 && pieces[0] == @"Dialogue: 0,0:00:01.00,0:00:01.80,Default,,0,0,0,,- {\rWord}Andiamo?{\r}\N- Sì" && pieces[1] == @"Dialogue: 0,0:00:01.80,0:00:02.55,Default,,0,0,0,,- Andiamo?\N- {\rWord}Sì{\r}" && pieces[2] == @"Dialogue: 0,0:00:02.55,0:00:05.00,Default,,0,0,0,,- Andiamo?\N- Sì", string.Join(" | ", pieces));
        Expect("with the look of the word beside the other", boxed.Contains("Style: Word,Arial,49.68,&H00111111,&H000000FF,&H003FD2FF,&H003FD2FF,0,0,0,0,100,100,0,0,3,3.24,0,2,", StringComparison.Ordinal), boxed.Split('\n').First(l => l.StartsWith("Style: Word", StringComparison.Ordinal)));
        var again = SubtitleWriter.ReadAss(boxed);
        Expect("read back it is one subtitle, not a piece for each word", again.Count == 2 && again[0].Start == 1 && Math.Abs(again[0].End - 5) < 0.01 && again[1].Text == one.Text && Math.Abs(again[1].End - 4) < 0.01, string.Join(" | ", again.Select(c => c.Start + "-" + c.End + " " + c.Text)));
        Expect("two lines with the same words and a gap stay two", SubtitleWriter.Whole([new Cue { Start = 1, End = 2, Lines = ["Sì"] }, new Cue { Start = 2.08, End = 3, Lines = ["Sì"] }]).Count == 2);
        Expect("not when it isn't asked for", !SubtitleWriter.Ass([talk], new SubtitleStyle(), "Film").Contains(@"\1c", StringComparison.Ordinal));

        var folder = Path.Combine(Path.GetTempPath(), "scribe-words-" + Guid.NewGuid().ToString("N"));
        try
        {
            var kept = new WordTimes(folder);
            var id = Guid.NewGuid();
            kept.Save(id, "it", [one, talk]);
            var back = SubtitleWriter.ReadSrt(SubtitleWriter.Srt([one, talk]));
            kept.Fill(id, "it", back);
            Expect("the times come back for a file read again", Times(back[0].Moments) == Times(one.Moments) && Times(back[1].Moments) == Times(talk.Moments), Times(back[0].Moments));
            back = [new Cue { Start = 1, End = 4, Lines = ["Altro testo."] }];
            kept.Fill(id, "it", back);
            Expect("not for other words", back[0].Moments is null && kept.Load(id, "en").Count == 0);
            kept.Save(id, "it", back);
            Expect("subtitles without times leave none behind", kept.Load(id, "it").Count == 0);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private static void OwnWords()
    {
        var words = new Dictionary<string, int>(Italian)
        {
            ["ginevra"] = 1270, ["maurizio"] = 173, ["sfasciamo"] = 17, ["almeno"] = 90_000, ["una"] = 900_000, ["famiglia"] = 90_000, ["era"] = 400_000, ["un"] = 1_000_000, ["po'"] = 300_000, ["senti"] = 90_000, ["scusa"] = 90_000, ["pronto"] = 60_000,
            ["polpettone"] = 300, ["polpettine"] = 53, ["passa"] = 40_000, ["due"] = 400_000, ["dicevo"] = 9000, ["recarsi"] = 555, ["legarsi"] = 149, ["possa"] = 60_000, ["presentamela"] = 40, ["presentarla"] = 90, ["lucilla"] = 90, ["mi"] = 1_500_000, ["luna"] = 17_258,
        };
        var v = new Vocabulary(words, ["Peppe"]);
        string Own(params string[] lines) => Text(FilmWords.Fix(lines.SelectMany((l, i) => Say(i * 20, l, 0.95)).ToList(), v, words, out _));
        void So(string what, string got, string right) => Expect(what, got == right, got);
        So("a name said right elsewhere", Own("Era un po' Ginevra.", "Lo sa il Cinevra."), "Era un po' Ginevra. Lo sa il Ginevra.");
        So("with other vowels too", Own("Senti, Maurizio, vieni.", "Scusa, Morizio, vieni."), "Senti, Maurizio, vieni. Scusa, Maurizio, vieni.");
        So("not a name with other consonants", Own("Senti, Maurizio, vieni.", "Scusa, Patrizio, vieni."), "Senti, Maurizio, vieni. Scusa, Patrizio, vieni.");
        So("nor one said more often", Own("Era un po' Ginevra.", "Lo sa Cinevra.", "Vieni, Cinevra."), "Era un po' Ginevra. Lo sa Cinevra. Vieni, Cinevra.");
        So("a word said right elsewhere", Own("Almeno non ci sfasciamo.", "Per me spasciamo una famiglia."), "Almeno non ci sfasciamo. Per me sfasciamo una famiglia.");
        So("or another ending of it", Own("Pronto il polpettone.", "Mi passa due colpettine?"), "Pronto il polpettone. Mi passa due polpettine?");
        So("a word nobody says in the film is not guessed", Own("Mi passa due colpettine?"), "Mi passa due colpettine?");
        So("a verb with its pronouns stays", Own("Ho voglia di presentarla.", "Dicevo a te.", "Senti, presentacela.", "Scusa, dicelo."), "Ho voglia di presentarla. Dicevo a te. Senti, presentacela. Scusa, dicelo.");
        So("two words as near: none", Text(SpellFix.Fix(Say(0, "Non possa regarsi qui", 0.8), words, [], out _)), "Non possa regarsi qui");
        So("vabbe", Text(Accents.Fix(Say(0, "Vabbe, vabbe' vieni"), "it", out _)), "Vabbè, vabbè vieni");

        // The first words of the film, written over the logos with silences among them, and music as loud as a voice there.
        List<Word> start = [new(2.4, 2.8, "Deve", 0.8), new(4.2, 4.5, "leggere", 0.8), new(4.6, 4.7, "le", 0.8), new(6.05, 6.1, "dosi", 0.8), .. Say(93.1, "sulla confezione."), .. Say(98, "Vieni qui.")];
        var loud = Enumerable.Range(0, 1000).Select(i => i is < 70 or > 975 ? 0.5f : 0.01f).ToArray();
        Expect("the first words go to their scene", WordPlacement.Fix(start, [], out _)[0].Start > 90 && WordPlacement.Fix(start, loud, out _)[0].Start > 90);
        var said = WordPlacement.Fix([.. Say(2.4, "Non lo sa nessuno."), .. Say(93.1, "sulla confezione."), .. Say(98, "Vieni qui.")], loud, out _);
        Expect("a sentence of its own stays where it is", said[0].Start < 3);

        // A comma, then nothing.
        string Lines(params (double At, string Text)[] lines) => string.Join(" | ", FinalPeriod.Drop(Segmenter.Build(lines.SelectMany(l => Say(l.At, l.Text)).ToList(), new SubtitleRules(), "it")).Select(c => c.Text));
        So("a comma left hanging", Lines((0, "Vieni,"), (20, "Dove andare?"), (40, "Non lo sa,"), (53, "Ginevra, vieni.")), "Vieni | Dove andare? | Non lo sa | Ginevra, vieni");
        So("one with something after it stays", Lines((0, "Se non vieni,"), (5, "resta qui.")), "Se non vieni, resta qui");

        // The moon is no character.
        var plot = PlotNames.Find("Una sera di eclissi di Luna, Peppe e Cosimo cenano a casa di Rocco. Vanno nella Terra di Mezzo.", 1).ToList();
        Expect("a common word with a capital is no name", !plot.Contains("Luna") && plot.Contains("Peppe") && plot.Contains("Rocco") && plot.Contains("Terra di Mezzo"), string.Join(", ", plot));
    }

    // Jellyfin goes on with the old version until it is restarted.
    private static void Updates()
    {
        var plugins = Path.Combine(Path.GetTempPath(), "scribe-updates-" + Guid.NewGuid().ToString("N")[..8]);
        void Put(string name, bool file = true)
        {
            Directory.CreateDirectory(Path.Combine(plugins, name));
            if (file)
            {
                File.WriteAllText(Path.Combine(plugins, name, "S.dll"), string.Empty);
            }
        }

        string? Waiting(string running) => Installed.Newer(Path.Combine(plugins, "Scribe_" + running + ".0"), "S.dll", Version.Parse(running + ".0"));
        Put("Scribe_1.0.9.0");
        Put("Scribe_1.0.27.0");
        Put("Scribe_1.0.30.0", false);
        Put("What's Next_2.6.6.0");
        Expect("nothing newer", Waiting("1.0.27") is null);
        Put("Scribe_1.0.28.0");
        Expect("a newer one waits for a restart", Waiting("1.0.27") == "1.0.28" && Waiting("1.0.28") is null, Waiting("1.0.27") ?? "none");
        Expect("a folder that isn't there says nothing", Installed.Newer("/nowhere/Scribe_1.0.0.0", "S.dll", new Version(1, 0, 0, 0)) is null && Installed.Newer(null, "S.dll", new Version(1, 0, 0, 0)) is null);
        Directory.Delete(plugins, true);
    }

    // A whisper has no tone for the voice detection to hear; it is told by its breath.
    private static void Breath()
    {
        const int Rate = 16000;
        var random = new Random(5);
        double Noise() => (random.NextDouble() * 2) - 1;
        double[] Sound(Func<double, double> loud) => Enumerable.Range(0, Rate * 12).Select(i => i / (double)Rate).Select(t => Noise() * loud(t)).ToArray();
        List<Stretch> Heard(double[] x)
        {
            var file = Path.Combine(Path.GetTempPath(), "scribe-breath-" + Guid.NewGuid().ToString("N")[..8] + ".wav");
            var pcm = x.SelectMany(s => BitConverter.GetBytes((short)(Math.Clamp(s, -1, 1) * 32767))).ToArray();
            using (var f = new BinaryWriter(File.Create(file)))
            {
                f.Write("RIFF"u8); f.Write(36 + pcm.Length); f.Write("WAVEfmt "u8); f.Write(16); f.Write((short)1); f.Write((short)1); f.Write(Rate); f.Write(Rate * 2); f.Write((short)2); f.Write((short)16); f.Write("data"u8); f.Write(pcm.Length); f.Write(pcm);
            }

            var found = Whispers.Find(file);
            File.Delete(file);
            return found;
        }

        // Four syllables a second, from the third to the eighth second, a hundred times quieter than a voice.
        double Syllables(double t) => t is > 3 and < 8 ? 0.004 * Math.Pow(Math.Sin(Math.PI * 4 * t), 2) : 0;
        var whisper = Heard(Sound(t => 0.0002 + Syllables(t)));
        Expect("a whisper is heard by its breath", whisper.Count == 1 && whisper[0].Start is >= 1.5 and <= 3.5 && whisper[0].End is >= 7.5 and <= 9.5, string.Join(", ", whisper));
        var hum = Sound(t => 0.0002 + Syllables(t)).Select((s, i) => s + (0.01 * Math.Sin(2 * Math.PI * 110 * i / Rate))).ToArray();
        Expect("also under a hum", Heard(hum).Count == 1);
        Expect("wind, hiss and slow blows aren't one", Heard(Sound(t => 0.004)).Count == 0 && Heard(Sound(t => 0.004 * (1.3 + Math.Sin(t)))).Count == 0 && Heard(Sound(t => 0.02 * Math.Exp(-8 * (t % 1.2)))).Count == 0);

        // Three silences with nothing for the voice detection: too low, but breathed; too low; loud.
        var words = new List<Word> { new(0, 0.4, "Vieni."), new(20, 20.4, "Vieni."), new(40, 40.4, "Vieni."), new(60, 60.4, "Vieni.") };
        var energy = Enumerable.Range(0, 605).Select(i => i is >= 420 and < 580 ? 0.1f : 0.006f).ToArray();
        var gaps = GapFill.Gaps(words, energy, 0.1, 10, [], whispers: [new Stretch(5, 11)]);
        Expect("a silence with a whisper is heard again, however low", gaps.Count == 2 && gaps[0].Start is > 4 and < 6 && gaps[1].Start > 40, string.Join(", ", gaps));
    }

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
        Is("little words that mean nothing, over another language", Case("Zhila zhila vadzih", 0.6, false, 0.4, "C'è la, c'è la va di sì.", 0.6, "C'è la va di sì.", 0.6), "Foreign");
        Is("nor the same words going round", Case("Oshayda sikaha fadlihi", 0.4, false, 0.6, "e il suo padre è il suo padre", 0.67, "suo padre è il suo padre", 0.68), "Foreign");
        Is("words that don't exist, never the same", Case("Ma io so mosmeseci", 0.43, false, 0.4, "Non mi asciuglo", 0.7, "Ti mostro", 0.6), "Foreign");
        Is("one sentence in another language where the audio says the film's", Case("Non lo sa nessuno. I wish they would not go.", 0.76, true, 0.91, "Non lo sa nessuno. I wish they would not go", 0.74, "Non lo sa nessuno, I wish they would not go", 0.63), "Replace", "Non lo sa nessuno.");
        Is("what Whisper says over silence is never the answer", Case("Ki rassi astilgoi zuluto", 0.6, true, 0.6, "Grazie a tutti.", 0.8, "Grazie a tutti.", 0.8), "Foreign");

        // Whisper going round over what it doesn't know, and words that don't exist beside real ones.
        Is("the same words going round, with a stop between", Case("Zhila shalatbe. Zhu ostro soretti.", 0.5, false, 0.5, "Il matto è saluto. Il matto è saluto.", 0.9, "Il matto è saluto. Il matto è", 0.9), "Foreign");
        Is("three times the same", Case("Oshayda sikaha fadlihi", 0.4, true, 0.6, "Non è il suo figlio. Non è il suo. Non è il suo.", 0.8, "Non è il suo figlio.", 0.8), "Foreign");
        Is("two people who say the same", Case("Oshayda sikaha fadlihi", 0.4, true, 0.95, "Non lo sa nessuno! Non lo sa nessuno!", 0.8, "Non lo sa nessuno! Non lo sa nessuno!", 0.8), "Replace", "Non lo sa nessuno! Non lo sa nessuno!");
        Is("the odd word at the end stays out", Case("Voi state con me, mhz? Zhesna fadlihi.", 0.6, false, 0.3, "Voi state con me, raffrezzate.", 0.7, "Voi state con me. Zhesto.", 0.9), "Replace", "Voi state con me.");
        Is("a piece of a line, never the same", Case("e così ma", 0.45, false, 0.6, "Di me a te!", 0.7, "Un uomo.", 0.7), "Drop");
        Is("one word, the same twice, not for sure", Case("lo sa,", 0.35, false, 0.3, "Dura.", 0.57, "Dura", 0.58), "Drop");
        Expect("nothing readable in another language: once is enough", LanguageCheck.Settle(new LanguageCheck.Question(100, 102, Say(100, "Ki rassi astilgoi zuluto", 0.6), "it", v, 500), false, 0.6, Say(100, "Che rassi stil goi.", 0.5), null, "it", v) is { Verdict: LanguageCheck.Verdict.Foreign });

        // The decisions together: neighbours, the same line again, the first word the clip lost, the end marks.
        string Decided(List<Word> film, params (string Code, double P, string One, double P1, string Two, double P2)[] answers)
        {
            var asked = LanguageCheck.Questions(film, "it", v, 500);
            if (asked.Count != answers.Length)
            {
                return $"{asked.Count} asked: " + string.Join(" / ", asked.Select(q => Text(q.Words)));
            }

            Dictionary<int, List<Word>> Heard(Func<(string Code, double P, string One, double P1, string Two, double P2), (string, double)> which) => asked.Select((q, i) => (i, q, h: which(answers[i]))).ToDictionary(x => x.i, x => x.h.Item1.Length == 0 ? new List<Word>() : Say(x.q.From, x.h.Item1, x.h.Item2));
            var r = LanguageCheck.Decide(film, asked, [], answers.Select(a => (a.Code, a.P)).ToList(), Heard(a => (a.One, a.P1)), Heard(a => (a.Two, a.P2)), "it", "it", true, null, v);
            return Text(r.Words) + " | " + string.Join(", ", r.Foreign.Select(f => $"{f.Start:0}"));
        }

        void So(string what, string got, string right) => Expect(what, got == right, got);
        So("the same line again, heard clearly, is the same language", Decided([.. Say(10, "Non lo sa nessuno."), .. Say(20, "Ki rassi zuluto. Si vestanto.", 0.5), .. Say(28, "Si vestanto.", 1), .. Say(40, "Vieni qui.")], ("en", 0.5, "Che rassi.", 0.5, "Zuta.", 0.5)), "Non lo sa nessuno. Vieni qui. | 20");
        So("the first word the clip lost, and the mark", Decided([.. Say(10, "È spaventata, mazhde.", 0.6), .. Say(20, "Vieni qui.")], ("it", 0.8, "spaventata, ma sta", 0.8, "", 0)), "È spaventata, ma sta. Vieni qui. | ");
        So("the start of a sentence that goes on isn't asked about", Decided([.. Say(10, "Vieni qui."), .. Say(20, "Ho visto", 0.4), .. Say(24, "il suo padre.", 0.95)]), "Vieni qui. Ho visto il suo padre. | ");
        So("a sentence that lost its start goes with it", Decided([.. Say(10, "Vieni qui."), .. Say(20, "non", 0.4), .. Say(24, "lo sa.", 0.8), .. Say(40, "Vieni.")], ("en", 0.8, "Fuoco", 0.6, "Bene", 0.3)), "Vieni qui. Vieni. | ");

        // The slice holds the end of the line before and the start of the one after: written once.
        var film = Say(95, "Cosa credi").Concat(Say(100, "zhu grahla menti ostro", 0.4)).Concat(Say(102, "Lo sa nessuno")).ToList();
        film = film.Select(w => w.Text == "credi" ? w with { Start = 99.4, End = 99.75 } : w.Text == "Cosa" ? w with { Start = 99, End = 99.35 } : w).ToList();
        var question = new LanguageCheck.Question(100, 101.55, film, "it", v, 500);
        var fit = LanguageCheck.Fit(Say(99.4, "credi che voglia fare? Lo sa").Select((w, i) => w with { Start = 99.4 + (i * 0.45), End = 99.8 + (i * 0.45) }).ToList(), question, film);
        Expect("no word written twice at the edges", Text(fit) == "che voglia fare?" && fit.All(w => w.Start >= 99.75 && w.End <= 102), Text(fit) + " " + string.Join(",", fit.Select(w => $"{w.Start:0.0}")));
    }

    private static void Languages()
    {
        Expect("Greek, however Jellyfin writes it", new[] { "el", "gre", "ell", "Greek", "Greek, Modern (1453-)" }.All(c => Jellyfin.Plugin.Scribe.Text.Languages.Find(c)?.Code == "el") && Jellyfin.Plugin.Scribe.Text.Languages.Find("pt-br")?.Code == "pt");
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

    // Words heard clearly, with a capital or alone, that can't be of the language: names, or another language?
    private static void Aliens()
    {
        // The shape of the language's words comes from its list: here one made of Italian syllables.
        string[] first = ["ca", "re", "mo", "ti", "par", "len", "fi", "sco", "ve", "do", "gra", "lu", "ma"], last = ["to", "re", "ne", "ta", "va", "no", "li", "ce", "do", "zio", "ro", "sa"];
        var words = first.SelectMany(a => first.SelectMany(b => last.Select(c => a + b + c))).Distinct().Select((w, i) => (w, n: i % 3 == 0 ? 900 : 90)).ToDictionary(x => x.w, x => x.n);
        foreach (var (w, n) in Italian)
        {
            words[w] = n;
        }

        var v = new Vocabulary(words, ["Stilgar", "Fedaykin"]);
        List<(double Start, double End)> Asked(params string[] lines) => LanguageCheck.Suspicious(lines.SelectMany((l, i) => Say(10 + (i * 5), l, 0.95)).ToList(), "it", v);
        Expect("one word that can't be of the language is asked about, also with a capital", Asked("Vieni qui, padre mio.", "Qovedjh!", "Non lo sa nessuno.") is [{ Start: 15 }] && Asked("Vieni qui, padre mio.", "Qasdjha Fedaykin!") is [{ Start: 15 }], string.Join(", ", Asked("Vieni qui, padre mio.", "Qovedjh!", "Non lo sa nessuno.")));
        Expect("a rare word that looks like one of the language isn't", Asked("Vieni qui, padre mio.", "Parmota!", "Stilgar! Fedaykin!").Count == 0 && v.Alien(["Parmota"]) == 0 && v.Alien(["Stilgar,", "Fedaykin!"]) == 0);
        Expect("nor the foreign name of a dish in a real sentence", Asked("Vieni qui, padre mio.", "Lo sa Stilgar che ho visto bene il Bhajhan per Chhappan Bhogh?").Count == 0);
        Expect("a real line beside it isn't dragged along", LanguageCheck.Suspicious(Say(10, "Vieni qui, padre.").Concat(Say(11.6, "Qovedjh!", 0.95)).ToList(), "it", v) is [{ Start: 11.6 }]);
        var beside = LanguageCheck.Suspicious(Say(10, "Qovedjh ruszkhlata zahkj!", 0.95).Concat(Say(11.5, "Mi credi ho dejh.", 0.95)).Concat(Say(20, "Mi credi ho dejh.", 0.95)).ToList(), "it", v);
        Expect("little words with one that doesn't exist go with the other language beside them, not by themselves", beside is [{ Start: 10, End: > 12.5 and < 14 }], string.Join(", ", beside));
        string Case(string had, bool ours, double p, string one, string two, bool near)
        {
            var w = Say(100, had, 0.9);
            var q = new LanguageCheck.Question(100, w[^1].End, w, "it", v, 500);
            List<Word> Heard(string t) => t.Length == 0 ? [] : Say(100, t, 0.85);
            var r = LanguageCheck.Settle(q, ours, p, Heard(one), null, "it", v) ?? LanguageCheck.Settle(q, ours, p, Heard(one), Heard(two), "it", v, near);
            return r!.Value.Verdict + " " + Text(r.Value.Words);
        }

        Expect("a name with spaces inside is still a name", v.With(["Lisan al-Gaib"]).Alien(["Lisan al-Gaib!"]) == 0 && v.With(["Lisan al-Gaib"]).Strange("Lisan al-Gaib!") == 0);
        void Is(string what, string got, string right) => Expect(what, got == right, got);
        Is("a name nobody lists, alone, the same twice", Case("Qovedjh!", false, 0.4, "Qovedjh!", "Qovedjh!", false), "Keep -");
        Is("nor when it is spelled a little differently", Case("Sihajhya!", false, 0.4, "Sihajhia.", "Siahjhia.", false), "Keep -");
        Is("the same in a scene in another language", Case("Qovedjh!", false, 0.4, "Qovedjh!", "Qovedjh!", true), "Foreign -");
        Is("the same, and the audio is sure of the film's language", Case("Qovedjh!", true, 0.9, "Qovedjh!", "Qovedjh!", true), "Keep -");
        Is("never the same twice", Case("Qovedjh!", false, 0.4, "Fjhurk!", "Zahkj!", false), "Drop -");
        Is("a whole line of them", Case("Qovedjh ruszkhlata zahkj", false, 0.4, "Qovedjh ruszkhlata zahkj", "Qovedjh ruszkhlata zahkj", false), "Foreign -");
        Is("a real line, heard right this time", Case("Qovedjh ruszkhlata zahkj", true, 0.7, "Non lo sa nessuno.", "", false), "Replace Non lo sa nessuno.");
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
        Is("Ho visto Arrakin.", "Ho visto Arrakeen."); // not Arrakis: "ee" sounds like "i"
        Is("Ho visto Arrakir.", "Ho visto Arrakir."); // Arrakis or Arrakeen: can't be told
        Is("Ho visto un fremen.", "Ho visto un Fremen.");
        Is("Ho visto Moadeep.", "Ho visto Muad'Dib.");
        Is("Il trono, padre, è di Feyd-Rauth a mio padre.", "Il trono, padre, è di Feyd-Rautha mio padre.");
        Is("Ma Zib, i Sadak, Zhih, Shavikuzu, i Sadak!", "Ma Zib, i Sadak, Zhih, Shavikuzu, i Sadak!"); // a rough likeness among invented words
        Is("Ho visto Jacker.", "Ho visto Jacker."); // not Maker
        List<string> sands = ["Lisan al-Gaib", "Bene Gesserit", "Feyd-Rautha Harkonnen", "Paul Atreides", "Alia Atreides", "Duca Leto Atreides", "Chani"];
        void Sand(string heard, string right)
        {
            var got = Text(GlossaryFixer.Fix(Say(0, heard), sands, out _, new Vocabulary(Italian, sands)));
            Expect("names: " + heard, got == right, got);
        }

        Sand("La madre dell'Issan Al-Ghaib sarà qui.", "La madre del Lisan al-Gaib sarà qui.");
        Sand("La madre dell'Isan al-Ghaib sarà qui.", "La madre del Lisan al-Gaib sarà qui.");
        Sand("Non lo sa, gli Atreides non lo sa.", "Non lo sa, gli Atreides non lo sa."); // not "Alia Atreides"
        Sand("Il padre di Leto Atreides.", "Il padre di Leto Atreides."); // not "Duca Leto Atreides"
        Sand("Il ducaleto Atreides è qui.", "Il Duca Leto Atreides è qui.");
        Sand("Tsani, vieni qui.", "Chani, vieni qui.");
        Sand("Lo credi l'Issan al-Kaib.", "Lo credi Lisan al-Gaib.");
        Sand("Non hai lì sana al gaib?", "Non hai Lisan al-Gaib?");
        Sand("Siamo bene, Gesserit.", "Siamo Bene Gesserit.");
        Sand("Sto bene, mio padre.", "Sto bene, mio padre.");
        Sand("Feyd-Rautha, Harkonnen!", "Feyd-Rautha Harkonnen!");
        Sand("L'acqua dell'uomo.", "L'acqua dell'uomo.");
        var same = GlossaryFixer.Unify(Say(0, "Nabarone qui. Nabarone, vieni. Vieni Nabarone. Il Naparone lo sa. Ho visto Marcovaldo."), v, out var n);
        var chan = Text(GlossaryFixer.Unify(Say(0, string.Concat(Enumerable.Repeat("Chani, vieni qui. ", 8)) + "Non lo sa Chan."), new Vocabulary(Italian, ["Chani"]), out var lost));
        Expect("a name said many times that lost its last letter once", lost == 1 && chan.EndsWith("Non lo sa Chani.", StringComparison.Ordinal), chan);
        Expect("one spelling for a name no list has", n == 1 && Text(same).Contains("Il Nabarone lo sa. Ho visto Marcovaldo.", StringComparison.Ordinal), Text(same));
    }

    private static void Repairs()
    {
        // Letters.
        string Spelt(string t, double p = 0.85) => Text(SpellFix.Fix(Say(0, t, p), Italian, [], out _));
        Expect("a letter wrong is fixed when only one word is near", Spelt("Il suo corpo combatte il vileno.") == "Il suo corpo combatte il veleno.");
        Expect("not when the first letter may be the wrong one", Spelt("Nessuna treda.") == "Nessuna treda.", Spelt("Nessuna treda."));
        Expect("an accent that isn't there", Spelt("Mandà un messaggio qui.") == "Manda un messaggio qui." && Spelt("Il re mandò un uomo.") == "Il re mandò un uomo.", Spelt("Mandà un messaggio qui."));
        Expect("a first word with a letter wrong", Spelt("Prevido le cose.") == "Prevedo le cose.", Spelt("Prevido le cose."));

        // Full stops Whisper left out.
        var v = new Vocabulary(Italian, ["Stilgar", "Chani"]);
        void Marked(string from, string to) => Expect("full stops: " + from, Text(SentenceMarks.Fix(Say(0, from), "it", v)) == to, Text(SentenceMarks.Fix(Say(0, from), "it", v)));
        Marked("Sto nel deserto Quindi ecco una tenda.", "Sto nel deserto. Quindi ecco una tenda.");
        Marked("Zhih Nok-Jung Ha paura del deserto", "Zhih Nok-Jung. Ha paura del deserto");
        Marked("Ho visto Il Signore Degli Anelli ieri", "Ho visto Il Signore Degli Anelli ieri");
        Marked("Vieni dal Barone, Stilgar E Chani", "Vieni dal Barone, Stilgar. E Chani");
        Marked("Non lo sa, Tutto è vero", "Non lo sa, Tutto è vero");
        Expect("a line heard again ends as the other did, or before a new sentence", Text(SentenceMarks.Close(Say(0, "vecchio stampo"), new Word(0, 1, "stampo!"), null)) == "vecchio stampo!" && Text(SentenceMarks.Close(Say(0, "vecchio stampo,"), null, new Word(2, 3, "Vieni."))) == "vecchio stampo."
            && Text(SentenceMarks.Close(Say(0, "vecchio stampo"), null, new Word(1, 2, "di")) ) == "vecchio stampo");

        // Before the check: what is only misspelt is no other language.
        var before = WordRepair.Before(Say(0, "Tsani, il suo corpo combatte il vileno.", 0.85).Concat(Say(10, "ragia vileno.")).ToList(), [], "it", ["Chani"], Italian, out _, out var names);
        Expect("names and letters are put right before asking what is in doubt", Text(before) == "Chani, il suo corpo combatte il veleno. ragia vileno." && names == 1, Text(before));

        // Repeats nobody says.
        string Rid(string t, double p = 0.6) => Text(Hallucinations.Remove(Say(0, "Vieni qui.", 0.9).Concat(Say(5, t, p)).ToList()));
        Expect("a phrase going round and round goes", Rid("Grazie a tutti i miei figli, Grazie a tutti i miei figli, Grazie a tutti i miei figli, Grazie a tutti i miei figli,") == "Vieni qui.", Rid("Grazie a tutti i miei figli, Grazie a tutti i miei figli, Grazie a tutti i miei figli, Grazie a tutti i miei figli,"));
        Expect("with what is left of its sentence", Rid("La rafa rafa rafa rafa rafa rafa rafa rafa rafa.") == "Vieni qui." && Rid("Dove andare, vieni vieni vieni vieni!") == "Vieni qui. Dove andare, vieni!", Rid("La rafa rafa rafa rafa rafa rafa rafa rafa rafa."));
        Expect("a laugh is no line", Rid("Ha ha ha ha.") == "Vieni qui." && Rid("Ah!", 0.9) == "Vieni qui. Ah!");
    }

    private static void Cleaning()
    {
        var cue = new Cue { Lines = ["Infatti è del sud.", "Non hai notato l'accento."] };
        Expect("only the last full stop of a subtitle goes", FinalPeriod.Drop([cue])[0].Lines.SequenceEqual(["Infatti è del sud.", "Non hai notato l'accento"]) && FinalPeriod.Line("Aspetta...") == "Aspetta...");
        var asked = Segmenter.Build(Say(0, "Stai bene? Sì."), new SubtitleRules(), "it");
        string Cut(params (double At, string Text)[] said) => string.Join(" | ", Segmenter.Build(said.SelectMany(s => Say(s.At, s.Text)).ToList(), new SubtitleRules(), "it").Select(c => string.Join(' ', c.Lines)));
        void Cues(string what, string right, params (double At, string Text)[] said) => Expect(what, Cut(said) == right, Cut(said));
        Cues("three dots end a sentence when another one starts", "Stai bene... Non rigettare... | Non rigettare... Sto bene...", (0, "Stai bene... Non rigettare... Non rigettare... Sto bene..."));
        Cues("three dots in the middle of one don't", "Altri... un falso profeta.", (0, "Altri... un falso profeta."));
        Cues("an article goes with what follows the breath", "Quando avremo abbastanza acqua, | il Lisan al-Gaib cambierà tutto.", (0, "Quando avremo abbastanza acqua, il"), (4.5, "Lisan al-Gaib cambierà tutto."));
        Cues("a new sentence starts with a capital", "Tutti morti. | E l'imperatore? | Si fa, ecc. e poi altro.", (0, "Tutti morti."), (5, "e l'imperatore?"), (9, "si fa, ecc. e poi altro."));
        Cues("the first words of a sentence go with the rest of it", "Cosa c'è? | C'è della spezia nel cibo.", (0, "Cosa c'è? C'è della"), (3.9, "spezia nel cibo."));
        void Split(string lang, string text, string right) => Expect("two lines: " + right, string.Join(" / ", LineBreaker.Break(text, 42, 2, lang)!) == right, string.Join(" / ", LineBreaker.Break(text, 42, 2, lang)!));
        Split("it", "Rabban Harkonnen ha massacrato la mia famiglia", "Rabban Harkonnen / ha massacrato la mia famiglia");
        Split("it", "Che cosa farai quando ne sentirai il fiato sul collo?", "Che cosa farai / quando ne sentirai il fiato sul collo?");
        Split("it", "Devi fare come me. Devi bere l'acqua della vita", "Devi fare come me. / Devi bere l'acqua della vita");
        Split("en", "The Emperor himself has destroyed my whole family", "The Emperor himself / has destroyed my whole family");
        Cues("no word or two left for the next subtitle", "Che i Sardaukar stanno attaccando tutto Arrakis adesso | e che il loro futuro è appeso a un filo.", (0, "Che i Sardaukar stanno attaccando tutto Arrakis adesso e che il loro futuro è appeso a un filo."));
        var slow = Segmenter.Build([.. "La trasmutazione del veleno è un'abilità Bene Gesserit avanzata.".Split(' ').Select((w, i) => new Word(i * 1.0, (i * 1.0) + 0.8, w))], new SubtitleRules(), "it");
        Expect("a sentence said slowly stays whole", slow.Count == 1 && slow[0].End - slow[0].Start is > 8 and < 10, string.Join(" | ", slow.Select(c => c.Text)));
        Cues("one set of dots where two sentences trail off", "Dal passo... o vecchio.", (0, "Dal passo... ...o vecchio."));
        Expect("a question and its answer on two lines", asked.Count == 1 && asked[0].Lines.SequenceEqual(["Stai bene?", "Sì."]), string.Join(" / ", asked[0].Lines));
        string Accented(string t) => Text(Accents.Fix(Say(0, t), "it", out _));
        Expect("accents put right", Accented("E' vero. Si, non puo. Si e' visto. Si sa.") == "È vero. Sì, non può. Si è visto. Si sa." && Accented("Sara e la meta.") == "Sara e la meta.", Accented("E' vero. Si, non puo. Si e' visto. Si sa."));
        Expect("other languages left alone", Text(Accents.Fix(Say(0, "Si, pero"), "es", out _)) == "Si, pero");
        string Kept(params (double At, string Text, double P)[] lines) => Text(Hallucinations.Remove(lines.SelectMany(l => Say(l.At, l.Text, l.P)).ToList()));
        Expect("rows of dots go", Kept((0, "Vieni qui.", 0.9), (3, "Grazie a tutti....", 0.95), (6, "Black........................", 0.9), (9, "Non lo sa.......", 0.9)) == "Vieni qui. Non lo sa...");
        Expect("a silence phrase after a pause and before a long silence goes", Kept((0, "Vieni con me.", 0.9), (5, "Grazie a tutti.", 0.8), (30, "Vieni.", 0.9)) == "Vieni con me. Vieni." && Kept((0, "Vieni con me.", 0.9), (1.5, "Grazie a tutti.", 0.8), (30, "Vieni.", 0.9)).Contains("Grazie", StringComparison.Ordinal));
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

    // Other subtitles of the film tell where somebody speaks, only if they are in time with it.
    private static void Guides()
    {
        // A hundred lines of three seconds, one every eight or so; the words of the lines, but for the 10th, the 20th and the 21st.
        double At(int i) => (i * 8) + (i % 10 == 0 || i == 21 ? 0 : i * 37 % 40 / 10.0);
        var cues = Enumerable.Range(0, 100).Select(i => new Cue { Start = At(i), End = At(i) + 3, Lines = ["Something said"] }).ToList();
        var words = Enumerable.Range(0, 100).Where(i => i is not (10 or 20 or 21)).SelectMany(i => Say(At(i) + 0.5, "a b c d e")).ToList();
        var lines = SubtitleGuide.FromCues(cues.Append(new Cue { Start = 84, End = 86, Lines = ["[door closes]"] }).Append(new Cue { Start = 163.2, End = 164.8, Lines = ["\u266a la la la \u266a"] }).Append(new Cue { Start = 804, End = 806, Lines = ["(sighs)", "<i>[music]</i>"] }));
        Expect("sounds and music aren't lines", lines.Count == 100, lines.Count.ToString());
        var fits = SubtitleGuide.Fits(lines, words, out var share);
        var late = SubtitleGuide.Fits(lines.Select(l => new Stretch(l.Start + 4.5, l.End + 4.5)).ToList(), words, out var off);
        Expect("lines in time with the film are trusted, others aren't", fits && share > 0.98 && !late, $"{share:0%}, {off:0%}");
        Expect("nor a handful of them (signs, another language)", !SubtitleGuide.Fits(lines.Take(12).ToList(), words, out _));
        var missing = SubtitleGuide.Missing(lines, words);
        Expect("lines with nothing written", missing.Count == 3 && missing[0] == new Stretch(79.5, 83.5) && missing[1].Start == 159.5 && missing[2].End == 171.5, string.Join(", ", missing));

        // They are heard again first, however short the silence; the rest of the silences gets few places.
        var energy = Enumerable.Repeat(0.05f, 8000).ToArray();
        var gaps = GapFill.Gaps(words.Where(w => w.Start is < 400 or > 700).ToList(), energy, 0.1, 10, null, null, [new Stretch(79.5, 83.5), new Stretch(300.2, 302)]);
        Expect("and they are heard again first", gaps.Contains((79.5, 83.5)) && gaps.Contains((300.2, 302)) && gaps.Count == 4, string.Join(", ", gaps));

        // Pictures (Blu-ray): on at 10 s, off at 12.5, another at 20 straight after one at 18.
        byte[] Part(double at, byte kind, byte[] what)
        {
            var t = (uint)(at * 90000);
            return [(byte)'P', (byte)'G', (byte)(t >> 24), (byte)(t >> 16), (byte)(t >> 8), (byte)t, 0, 0, 0, 0, kind, (byte)(what.Length >> 8), (byte)what.Length, .. what];
        }

        byte[] Screen(double at, byte pictures) => [.. Part(at, 0x16, [7, 128, 4, 56, 16, 0, 1, 0x80, 0, 0, pictures, .. new byte[pictures * 8]]), .. Part(at, 0x17, new byte[10]), .. Part(at, 0x80, [])];
        var sup = SubtitleGuide.FromSup([.. Screen(10, 1), .. Screen(12.5, 0), .. Screen(18, 2), .. Screen(20, 1), .. Screen(21, 0)]);
        Expect("times of picture subtitles", sup.SequenceEqual([new Stretch(10, 12.5), new Stretch(18, 20), new Stretch(20, 21)]), string.Join(", ", sup));
        Expect("a broken file has no lines", SubtitleGuide.FromSup([1, 2, 3]).Count == 0 && SubtitleGuide.FromSup("PG"u8).Count == 0);
    }

    // What was heard in a clip is told again without hearing it, only for the same clip heard the same way.
    private static void Clips()
    {
        var folder = Directory.CreateTempSubdirectory("scribe-clips-").FullName;
        var clip = Path.Combine(folder, "a.wav");
        var path = Path.Combine(folder, "again.json");
        File.WriteAllBytes(clip, [1, 2, 3, 4]);
        var key = ClipMemory.Key(clip, "turbo|it");
        var memory = new ClipMemory(path);
        memory.Put(key, new Transcript("it", Say(1, "Il deserto, è vivo.", 0.8)));
        memory.Put(ClipMemory.Key(clip, "which language"), "it", 0.93);
        memory.Save();
        var later = new ClipMemory(path);
        var same = later.Heard(key);
        Expect("a clip heard before", Text(same?.Words) == "Il deserto, è vivo." && same!.Words[0] is { Start: 1, P: 0.8 } && later.Language(ClipMemory.Key(clip, "which language")) is ("it", 0.93));
        var other = ClipMemory.Key(clip, "large|it");
        File.WriteAllBytes(clip, [1, 2, 3, 5]);
        Expect("not with another model, nor another clip", later.Heard(other) is null && later.Heard(ClipMemory.Key(clip, "turbo|it")) is null && later.Language(key) is null);
        later = new ClipMemory(path);
        later.Heard(key);
        later.Save(true);
        var kept = new ClipMemory(path).Count;
        File.WriteAllText(path, "{ broken");
        Expect("what a job didn't need goes, a broken file is an empty one", kept == 1 && new ClipMemory(path).Count == 0, kept.ToString());
        Directory.Delete(folder, true);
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

        // A long pause in the middle of a sentence, each word where the sound says and a voice in both places: the actor's.
        List<Word> pause = [.. Say(10, "Tu sei"), .. Say(15, "mio figlio.")];
        var two = Enumerable.Range(0, 300).Select(f => f is (>= 100 and < 108) or (>= 150 and < 158) ? 0.2f : 0.001f).ToArray();
        Expect("a pause in the middle of a sentence is left, when the sound tells it", WordPlacement.Fix(pause.ConvertAll(w => w with { Exact = true }), two, out var none)[2].Start == 15 && none == 0 && WordPlacement.Fix(pause, two, out var some)[1].End > 14 && some == 2);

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

        // A voice with nothing written comes before any noise, however low it is; a low noise is left alone.
        var whispers = energy.Select((e, f) => f is < 19950 or >= 26000 ? e : f is (>= 21000 and < 21300) or (>= 22000 and < 22300) ? 0.008f : 0.001f).ToArray();
        var notes = new List<string>();

        var heardThere = GapFill.Gaps(words, whispers, 0.1, 60, [new Stretch(2100, 2130)], notes.Add);
        Expect("a whisper with nothing written is heard again, a low noise isn't", heardThere.Count == 60 && heardThere.Any(g => g.Start is > 2050 and < 2101) && heardThere.Any(g => g.End > 2125) && !heardThere.Any(g => g.Start > 2190) && notes.Any(n => n.Contains("already many", StringComparison.Ordinal)), string.Join(", ", heardThere.Where(g => g.Start > 2000)));
        Expect("nor without knowing where the voices are", !GapFill.Gaps(words, whispers, 0.1, 60).Any(g => g.Start > 2010));

        // What a silence gives back is written once, in the better of its two forms, and ends its sentence.
        string Once(string film, params (double At, string Text, double P)[] lines) => Text(GapFill.Together(film.Split('|').Select(l => l.Split('@')).SelectMany(l => Say(double.Parse(l[0], System.Globalization.CultureInfo.InvariantCulture), l[2], double.Parse(l[1], System.Globalization.CultureInfo.InvariantCulture))).ToList(), lines.Select(l => Say(l.At, l.Text, l.P)).ToList()));
        void Written(string what, string got, string right) => Expect(what, got == right, got);
        Written("the end of a line written before the line itself", Once("0@0.9@Vieni qui.|22@0.6@38 milioni di decalitri.|46@0.9@Nessuno lo sa.", (38, "38 milioni di decalitri", 0.9)), "Vieni qui. 38 milioni di decalitri. Nessuno lo sa.");
        Written("the same line, first written at the start of the film", Once("3@0.6@Diario Imperiale.|55@0.9@Anno 10191.", (51, "Diario imperiale", 0.87)), "Diario imperiale. Anno 10191.");
        Written("a line really said twice", Once("3@0.95@Muad'Dib Usul.|55@0.9@Vieni.", (12, "Muad'Dib Usul.", 0.9)), "Muad'Dib Usul. Muad'Dib Usul. Vieni.");
        Written("half of a line, badly placed", Once("0@0.9@Vieni qui.|10@0.75@...dentro altri piani.|40@0.9@Vieni.", (13, "Perché non lo sa? Piani dentro altri piani?", 0.9)), "Vieni qui. Perché non lo sa? Piani dentro altri piani? Vieni.");
        Written("a new line leaves the others alone", Once("0@0.9@Vieni qui.|40@0.6@Lo sa nessuno.", (13, "Il deserto è vivo", 0.9)), "Vieni qui. Il deserto è vivo. Lo sa nessuno.");
        var real = new Vocabulary(Italian);
        Expect("of a line heard twice, the one with real words", Text(GapFill.Better(Say(0, "Fa così, con il messaggio e il deserto."), [Say(0, "Fha cosji con il messaggio e il deserto")], real)[0]) == "Fa così, con il messaggio e il deserto." && Text(GapFill.Better(Say(0, "Fha così con il messaggio"), [Say(0, "Fa così, con il messaggio.")], real)[0]) == "Fa così, con il messaggio.");

        // A deep chant over a thin voice: the chant goes, the voice stays and is as loud as it can be.
        var file = Path.Combine(Path.GetTempPath(), "scribe-thin-" + Guid.NewGuid().ToString("N")[..8] + ".wav");
        double[] Tones(double deep, double thin) => Enumerable.Range(0, 32000).Select(k => (deep * Math.Sin(2 * Math.PI * 150 * k / 16000)) + (thin * Math.Sin(2 * Math.PI * 3000 * k / 16000))).ToArray();
        void Write(IEnumerable<double> samples)
        {
            var pcm = samples.SelectMany(x => BitConverter.GetBytes((short)(x * 32767))).ToArray();
            using var f = new BinaryWriter(File.Create(file));
            f.Write("RIFF"u8); f.Write(36 + pcm.Length); f.Write("WAVEfmt "u8); f.Write(16); f.Write((short)1); f.Write((short)1); f.Write(16000); f.Write(32000); f.Write((short)2); f.Write((short)16); f.Write("data"u8); f.Write(pcm.Length); f.Write(pcm);
        }

        // A shout, then a whisper twenty times lower: at the end three times, and silence stays silence.
        Write([.. Tones(0, 0.4), .. Tones(0, 0.02), .. Tones(0, 0)]);
        WavAudio.Level(file, file + "2");
        var even = WavAudio.Energy(file + "2", WavAudio.Read(file + "2"));
        File.Delete(file + "2");
        Expect("a whisper beside a shout is brought nearer to it", even.Length == 60 && even[10] / even[35] is > 2.5f and < 4 && even[35] > 0.05f && even[10] < 0.4f && even[55] == 0, $"{even[10]:0.000}, {even[35]:0.000}, {even[55]:0.000}");

        Write(Tones(0.4, 0.04));
        var (share, stays) = WavAudio.Deep(file, WavAudio.Read(file), 0, 2, 0.1);
        WavAudio.WithoutDeep(file);
        var after = WavAudio.Deep(file, WavAudio.Read(file), 0, 2, 0.1);
        var loudness = WavAudio.Energy(file, WavAudio.Read(file));
        File.Delete(file);
        Expect("without the deep sounds a thin voice stays", share > 0.95 && stays.Length == 20 && stays[10] is > 0.02f and < 0.05f && after.Deep < 0.3 && loudness.Length == 20 && loudness[10] > 0.3f, $"{share:0.00}, {stays[10]:0.000}, {after.Deep:0.00}, {loudness[10]:0.00}");
        Expect("a long loud scene is heard again too", gaps.Count == 60 && gaps.Count(g => g.Start > 2000) >= 2 && gaps.Count(g => g.Start < 2000) >= 40, $"{gaps.Count(g => g.Start > 2000)} of {gaps.Count}");
    }

    private static void ByHand()
    {
        var rules = new SubtitleRules();
        Cue At(double t, string text) => new() { Start = t, End = t + 2, Lines = [.. text.Split('\n')] };
        string Said(IEnumerable<Cue> cues) => string.Join(" | ", cues.Select(LineEdits.Said));
        LineEdit To(double t, string was, string now) => new() { Start = t, Was = was, Now = now };

        List<Cue> made = [At(10, "Sparte solo quando spara"), At(20, "Vieni qui"), At(30, "Kavadon è vicina\ne nessuno lo sa"), At(40, "Che cos'è? Bevele!"), At(41.5, "Sì"), At(43, "Sì")];
        List<LineEdit> edits = [To(10, "Sparte solo quando spara", "Spara solo quando ti sparo"), To(20, "Vieni qua", "Vai via"), To(40, "Che cos'è? Bevele!", ""), To(43, "Sì", "No"), To(300, "Una riga che non c'è più", "Un'altra")];
        var put = LineEdits.Apply(made, edits, out var done);
        Expect("lines put right by hand are put back", done == 4 && Said(put) == "Spara solo quando ti sparo | Vai via | Kavadon è vicina\ne nessuno lo sa | Sì | No", $"{done}: {Said(put)}");
        var later = LineEdits.Apply([At(11, "Sparte solo quando spara?"), At(10.2, "Tutt'altra frase in questo punto"), At(40.1, "Bevila")], edits, out done);
        Expect("even heard a little otherwise, but only the same line", done == 1 && Said(later) == "Spara solo quando ti sparo | Tutt'altra frase in questo punto | Bevila", Said(later));
        LineEdits.Apply([At(10, "Spara solo quando ti sparo"), At(20, "Vai via!")], edits, out done);
        Expect("a line heard right this time stays as it is", done == 0);

        var kept = new List<LineEdit>();
        LineEdits.Keep(kept, To(5, "Uno", "Due"));
        LineEdits.Keep(kept, To(5, "Due", "Tre"));
        LineEdits.Keep(kept, To(9, "Qui", "Qua"));
        LineEdits.Keep(kept, To(9, "Qua", "Qui"));
        Expect("a correction corrected is one, and undone is none", kept is [{ Was: "Uno", Now: "Tre" }]);

        List<WordFix> fixes = [new() { From = "Kavadon", To = "Kaladan" }, new() { From = "Setti Cituffi", To = "Sietch Tuek" }];
        var fixedUp = LineEdits.Fix([At(1, "Su Kavadon, l'altra Kavadon"), At(2, "I Kavadoniani di kavadon"), At(3, "Era a Setti\nCituffi"), At(4, "- Kavadon?\n- Sì, Kavadon")], fixes, rules, "it", out var words);
        Expect("a name put right wherever it is, whole", words == 5 && Said(fixedUp) == "Su Kaladan, l'altra Kaladan | I Kavadoniani di kavadon | Era a Sietch Tuek | - Kaladan?\n- Sì, Kaladan", $"{words}: {Said(fixedUp)}");
        var longer = LineEdits.Fix([At(1, "Portatemi subito da Leto adesso")], [new() { From = "Leto", To = "Sua Grazia il Duca Leto Atreides" }], rules, "it", out _);
        Expect("and cut again when a line gets too long", longer[0].Lines.Count == 2 && longer[0].Lines.All(l => l.Length <= rules.MaxCharsPerLine) && longer[0].Text == "Portatemi subito da Sua Grazia il Duca Leto Atreides adesso", Said(longer));
        Expect("what can't be put right everywhere", !LineEdits.Sound(new WordFix { From = "a", To = "b" }) && !LineEdits.Sound(new WordFix { From = "Leto", To = "Leto " }) && !LineEdits.Sound(new WordFix { From = "Leto", To = "Le\nto" }) && LineEdits.Sound(new WordFix { From = "Letto", To = "Leto" }));
        string Typed(string text) => string.Join('\n', LineEdits.Lines(text, rules, "it"));
        Expect("what is typed can't break the file", Typed("  Ciao \r\n\r\n a  tutti ") == "Ciao\na tutti" && Typed("00:01 --> 00:02") == "00:01 \u2192 00:02" && Typed("\n \n") == string.Empty && Typed("uno\ndue\ntre\nquattro") == "uno\ndue\ntre quattro" && LineEdits.Lines(new string('a', 900), rules, "it").Sum(l => l.Length) == 250);

        // What is written can be read back, in both formats.
        List<Cue> both = [new() { Start = 3.25, End = 5.5, Lines = ["Prima riga,", "seconda, riga"] }, new() { Start = 3725.4, End = 3727, Lines = ["Da sola"] }];
        var ass = SubtitleWriter.ReadAss(SubtitleWriter.Ass(both, new SubtitleStyle(), "Prova"));
        var srt = SubtitleWriter.ReadSrt(SubtitleWriter.Srt(both));
        bool Same(List<Cue> x) => x.Count == 2 && x.Zip(both).All(p => LineEdits.Said(p.First) == LineEdits.Said(p.Second) && Math.Abs(p.First.Start - p.Second.Start) < 0.011 && Math.Abs(p.First.End - p.Second.End) < 0.011);
        Expect("a file of Scribe's read back", Same(ass) && Same(srt), Said(ass));
    }

    // Writing, room on the disk, and which of the two engines is faster.
    private static void Machine()
    {
        var folder = Path.Combine(Path.GetTempPath(), "scribe-disk-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "Film.it.scribe.srt");
        Disk.Save(file, "uno");
        Disk.Save(file, "così");
        var whole = File.ReadAllBytes(file).SequenceEqual(System.Text.Encoding.UTF8.GetBytes("così")) && Directory.GetFiles(folder).Length == 1;

        // A folder in the place of the new file: it can't be written, like on a full disk.
        Directory.CreateDirectory(file + ".part");
        var failed = false;
        try
        {
            Disk.Save(file, "tre");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            failed = true;
        }

        Expect("a file that can't be written leaves the older one as it was", whole && failed && File.ReadAllText(file) == "così");
        Expect("room on the disk", Disk.HasRoom(folder, 1000, out var free) && free > 0 && !Disk.HasRoom(folder, long.MaxValue / 2, out _) && Disk.NoRoom(300_000_000, 104_857_600) == "no_space:487:100", Disk.NoRoom(300_000_000, 104_857_600));
        Directory.Delete(folder, true);

        const string Log = "whisper_print_timings:      mel time =     8.30 ms\nwhisper_print_timings:   encode time =  1780.63 ms /     2 runs (   890.31 ms per run)\nwhisper_print_timings:   decode time =     0.00 ms /     1 runs";
        Expect("the speed whisper.cpp tells", WhisperCppEngine.Encoding(Log) is > 0.89 and < 0.891 && WhisperCppEngine.Encoding("nothing") is null && WhisperCppEngine.Encoding(Log.Replace("1780.63", "0.00", StringComparison.Ordinal)) is null);
        Expect("the processor only when clearly faster", WhisperCppEngine.ProcessorWins(10, 20) && !WhisperCppEngine.ProcessorWins(17, 20) && !WhisperCppEngine.ProcessorWins(30, 20));
    }

    private static void Articles()
    {
        const string Article = "Il film è diretto da Mario Rossi e prodotto da Studio Verde.\n\n== Trama ==\nLa Reverenda Madre incontra Paul su Arrakis, dove i Fremen lo credono il Lisan al-Gaib. Il popolo dell'Impero teme Muad’Dib e il Kwisatz Haderach. "
            + "Nel deserto Paul conosce Chani, che non crede al Lisan al-Gaib, e il vecchio Stilgar di Sietch Tabr. Il barone manda Feyd-Rautha a combattere. Paul beve l'Acqua della Vita e vede il futuro. La guerra comincia e i Fremen seguono Muad'Dib fino alla capitale.\n\n"
            + "=== Epilogo ===\nLa principessa Irulan sposa Paul.\n\n== Produzione ==\nLe riprese con Timothée Chalamet si sono svolte a Budapest.\n";
        var names = PlotNames.FromArticle(Article);
        string[] wanted = ["Lisan al-Gaib", "Muad'Dib", "Kwisatz Haderach", "Fremen", "Chani", "Stilgar", "Sietch Tabr", "Feyd-Rautha", "Irulan", "Acqua della Vita", "Impero"];
        Expect("names from the plot of an article", wanted.All(names.Contains), "missing: " + string.Join(", ", wanted.Except(names)));
        const string Cast = "== Personaggi ==\nPaul Atreides (Timothée Chalamet), erede di Casa Atreides. Chani, interpretata da Zendaya Coleman, doppiata da Emanuela Ionica: una guerriera dei Fremen. "
            + "Stilgar, interpretato da Javier Bardem e doppiato da Roberto Pedicini, guida il Sietch Tabr e crede a Paul. Il barone Vladimir Harkonnen vuole Arrakis, e con lui il nipote Feyd-Rautha; la principessa Irulan scrive il diario. Il contrabbandiere torna da Paul, con le armi di Casa Atreides e una promessa. Nel deserto, tra le dune e le tempeste di sabbia che nessuno attraversa, vive Shai-Hulud, il verme che i Fremen cavalcano e che tutti gli altri temono.\nGurney Halleck, interpretato da Josh Brolin: maestro d'armi.\nLady Jessica (Rebecca Ferguson)\n";
        var played = PlotNames.FromArticle(Cast);
        Expect("nor who plays and dubs the characters", new[] { "Atreides", "Fremen", "Sietch Tabr", "Gurney Halleck", "Lady Jessica", "Feyd-Rautha" }.All(n => played.Any(p => p.Contains(n, StringComparison.Ordinal))) && !played.Any(n => new[] { "Chalamet", "Coleman", "Ionica", "Bardem", "Pedicini", "Brolin", "Ferguson" }.Any(n.Contains)), "missing: " + string.Join(", ", new[] { "Atreides", "Fremen", "Sietch Tabr", "Gurney Halleck", "Lady Jessica", "Feyd-Rautha" }.Where(n => !played.Any(p => p.Contains(n, StringComparison.Ordinal)))) + "; " + string.Join(", ", played));
        Expect("a cast list in English, for a film in another language", PlotNames.Spoken(["Young Fremen Patrol", "Princess Irulan", "Watermaster", "Bene Gesserit Sister", "Guard #2", "Paul Atreides"], "it").SequenceEqual(["Fremen", "Irulan", "Bene Gesserit", "Paul Atreides"]) && PlotNames.Spoken(["Princess Irulan"], "en").Single() == "Princess Irulan");
        var sequel = PlotNames.FromArticle("== Trama ==\n" + string.Concat(Enumerable.Repeat("Il giovane Paul arriva ad Arrakeen con il padre Leto e il fedele Duncan. ", 6)) + "Alla fine Paul incontra Jamis.", 2);
        Expect("of a film before, only what it names more than once", sequel.Contains("Arrakeen") && sequel.Contains("Duncan") && !sequel.Contains("Jamis"), string.Join(", ", sequel));
        var prompt = PlotNames.Prompt("Dune", ["Paul Atreides", "Paul", "Chani", "atreides", "Sietch Tabr", "Tabr", .. Enumerable.Range(1, 200).Select(i => "Nome" + i)]);
        Expect("the names told to the engine, each once and none cut", prompt.StartsWith("Dune. Paul Atreides, Chani, Sietch Tabr, Nome1, ", StringComparison.Ordinal) && prompt.Length <= 600 && prompt.EndsWith("Nome42.", StringComparison.Ordinal) && PlotNames.Prompt("Dune", []) == "Dune.", prompt[^40..]);
        Expect("not from how the film was made", !names.Any(n => n.Contains("Chalamet", StringComparison.Ordinal) || n.Contains("Budapest", StringComparison.Ordinal)), string.Join(", ", names));
    }
}
