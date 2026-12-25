using System;
using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Scribe.Text;

/// <summary>A European language Scribe can write subtitles in.</summary>
/// <param name="Code">ISO 639-1 code, as Whisper and subtitle file names use it.</param>
/// <param name="Iso3">ISO 639-2 codes Jellyfin may give to audio tracks.</param>
/// <param name="NameEn">English name.</param>
/// <param name="NameIt">Italian name.</param>
/// <param name="Native">Name in the language itself.</param>
/// <param name="DeepL">DeepL target code, or empty if DeepL doesn't support it.</param>
public sealed record Language(string Code, string[] Iso3, string NameEn, string NameIt, string Native, string DeepL);

/// <summary>The European languages Scribe knows, and the words that matter for line breaks.</summary>
public static class Languages
{
    /// <summary>Gets every language, in a sensible order.</summary>
    public static readonly IReadOnlyList<Language> All = new List<Language>
    {
        new("it", ["ita"], "Italian", "Italiano", "Italiano", "IT"),
        new("en", ["eng"], "English", "Inglese", "English", "EN-GB"),
        new("fr", ["fre", "fra"], "French", "Francese", "Français", "FR"),
        new("de", ["ger", "deu"], "German", "Tedesco", "Deutsch", "DE"),
        new("es", ["spa"], "Spanish", "Spagnolo", "Español", "ES"),
        new("pt", ["por"], "Portuguese", "Portoghese", "Português", "PT-PT"),
        new("nl", ["dut", "nld"], "Dutch", "Olandese", "Nederlands", "NL"),
        new("pl", ["pol"], "Polish", "Polacco", "Polski", "PL"),
        new("sv", ["swe"], "Swedish", "Svedese", "Svenska", "SV"),
        new("da", ["dan"], "Danish", "Danese", "Dansk", "DA"),
        new("no", ["nor", "nob", "nno"], "Norwegian", "Norvegese", "Norsk", "NB"),
        new("fi", ["fin"], "Finnish", "Finlandese", "Suomi", "FI"),
        new("is", ["ice", "isl"], "Icelandic", "Islandese", "Íslenska", ""),
        new("cs", ["cze", "ces"], "Czech", "Ceco", "Čeština", "CS"),
        new("sk", ["slo", "slk"], "Slovak", "Slovacco", "Slovenčina", "SK"),
        new("sl", ["slv"], "Slovenian", "Sloveno", "Slovenščina", "SL"),
        new("hr", ["hrv"], "Croatian", "Croato", "Hrvatski", ""),
        new("sr", ["srp"], "Serbian", "Serbo", "Српски", ""),
        new("bs", ["bos"], "Bosnian", "Bosniaco", "Bosanski", ""),
        new("mk", ["mac", "mkd"], "Macedonian", "Macedone", "Македонски", ""),
        new("sq", ["alb", "sqi"], "Albanian", "Albanese", "Shqip", ""),
        new("ro", ["rum", "ron"], "Romanian", "Rumeno", "Română", "RO"),
        new("hu", ["hun"], "Hungarian", "Ungherese", "Magyar", "HU"),
        new("el", ["gre", "ell"], "Greek", "Greco", "Ελληνικά", "EL"),
        new("bg", ["bul"], "Bulgarian", "Bulgaro", "Български", "BG"),
        new("uk", ["ukr"], "Ukrainian", "Ucraino", "Українська", "UK"),
        new("ru", ["rus"], "Russian", "Russo", "Русский", "RU"),
        new("be", ["bel"], "Belarusian", "Bielorusso", "Беларуская", ""),
        new("et", ["est"], "Estonian", "Estone", "Eesti", "ET"),
        new("lv", ["lav"], "Latvian", "Lettone", "Latviešu", "LV"),
        new("lt", ["lit"], "Lithuanian", "Lituano", "Lietuvių", "LT"),
        new("ca", ["cat"], "Catalan", "Catalano", "Català", ""),
        new("gl", ["glg"], "Galician", "Galiziano", "Galego", ""),
        new("eu", ["baq", "eus"], "Basque", "Basco", "Euskara", ""),
        new("cy", ["wel", "cym"], "Welsh", "Gallese", "Cymraeg", ""),
        new("lb", ["ltz"], "Luxembourgish", "Lussemburghese", "Lëtzebuergesch", ""),
        new("mt", ["mlt"], "Maltese", "Maltese", "Malti", ""),
    };

    // Words a line should not end with (articles, prepositions, determiners).
    private static readonly Dictionary<string, HashSet<string>> NoBreakAfter = new()
    {
        ["it"] = Set("il lo la i gli le l' un uno una un' di a da in con su per tra fra del dello della dei degli delle al allo alla ai agli alle dal dallo dalla dai dagli dalle nel nello nella nei negli nelle sul sullo sulla sui sugli sulle mio mia miei mie tuo tua tuoi tue suo sua suoi sue nostro nostra nostri nostre vostro vostra vostri vostre loro questo questa questi queste quel quello quella quei quegli quelle ogni non mi ti si ci vi ne me te se ce ve"),
        ["en"] = Set("the a an of to in on at for with from by my your his her its our their this that these those not and or but very no every some any i we they he she"),
        ["fr"] = Set("le la les l' un une des du de d' à au aux en dans sur pour par avec sans mon ma mes ton ta tes son sa ses notre nos votre vos leur leurs ce cet cette ces ne me te se je tu il elle on nous vous ils elles"),
        ["de"] = Set("der die das den dem des ein eine einen einem einer eines zu zum zur im am vom mit von für auf aus bei nach in an mein meine meinen dein deine deinen sein seine seinen ihr ihre unser unsere kein keine diese dieser dieses nicht"),
        ["es"] = Set("el la los las un una unos unas de del a al en con por para sin sobre mi tu su mis tus sus nuestro nuestra nuestros nuestras este esta estos estas ese esa esos esas no me te se nos lo le les cada"),
        ["pt"] = Set("o a os as um uma uns umas de do da dos das em no na nos nas com por para sem meu minha teu tua seu sua nosso nossa nossos nossas este esta estes estas esse essa esses essas não me te se lhe cada"),
        ["nl"] = Set("de het een van in op aan met voor naar bij uit mijn jouw zijn haar dit dat deze die niet ik je we ze hij onze geen elke"),
    };

    // Words that go with the one after them, though not as closely: the verbs that help another ("ha | massacrato").
    private static readonly Dictionary<string, HashSet<string>> Helpers = new()
    {
        ["it"] = Set("ho hai ha abbiamo avete hanno avevo aveva avevano avrà avrei avrebbe è sono sei siamo siete era erano sarà saranno sarei sarebbe sta stai stanno stava posso puoi può possiamo potete possono potrei potresti potrebbe devo devi deve dobbiamo dovete devono dovrei dovresti dovrebbe voglio vuoi vuole vogliono più molto così tanto troppo due tre quattro cinque dieci cento mille"),
        ["en"] = Set("is are was were be been am have has had will would can could should must may might do does did don't doesn't didn't won't can't i'm you're we're they're i'll you'll he's she's it's more most so too two three four five ten hundred thousand"),
        ["fr"] = Set("ai as a avons avez ont avait avaient suis es est sommes êtes sont était étaient sera peux peut pouvez peuvent dois doit devez veux veut voulez plus très trop si deux trois quatre cinq dix cent mille"),
        ["de"] = Set("habe hast hat haben habt hatte hatten bin bist ist sind seid war waren wird werden wirst werde kann kannst können muss musst müssen will willst wollen soll sollte sehr zu so zwei drei vier fünf zehn hundert tausend"),
        ["es"] = Set("he has ha hemos habéis han había habían es son era eran está están estaba será puedo puedes puede podemos pueden debo debes debe deben quiero quieres quiere más muy tan dos tres cuatro cinco diez cien mil"),
        ["pt"] = Set("é são era eram está estão estava foi foram tem têm tinha tinham será posso pode podemos podem devo deve devem quero quer mais muito tão dois duas três quatro cinco dez cem mil"),
        ["nl"] = Set("is zijn was waren ben bent heb hebt heeft hebben had hadden zal zullen zou kan kunnen moet moeten wil willen meer zeer zo twee drie vier vijf tien honderd duizend"),
    };

    // Words a new line can start with nicely (conjunctions, relative pronouns).
    private static readonly Dictionary<string, HashSet<string>> GoodBreakBefore = new()
    {
        ["it"] = Set("e ed ma però perché perche che quando se mentre oppure o anche poi così quindi dove come prima dopo finché affinché senza appena"),
        ["en"] = Set("and but because that which who when if while or so then where as before after until unless since"),
        ["fr"] = Set("et mais parce que qui quand si pendant ou donc alors où comme avant après jusqu sans"),
        ["de"] = Set("und aber weil dass die der wenn als ob oder also dann wo wie bevor nachdem bis damit"),
        ["es"] = Set("y e pero porque que quien cuando si mientras o entonces donde como antes después hasta sin"),
        ["pt"] = Set("e mas porque que quem quando se enquanto ou então onde como"),
        ["nl"] = Set("en maar omdat dat die wie wanneer als terwijl of dus dan waar"),
    };

    private static HashSet<string> Set(string words) => new(words.Split(' ', StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);

    /// <summary>Finds a language by its two- or three-letter code.</summary>
    /// <param name="code">The code.</param>
    /// <returns>The language, or null.</returns>
    public static Language? Find(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var c = code.Trim().ToLowerInvariant();
        if (c.StartsWith("greek", StringComparison.Ordinal))
        {
            // For a subtitle beside the film Jellyfin writes Greek by name: "Greek, Modern (1453-)".
            c = "el";
        }
        else if (c.Length > 3 && c.Contains('-', StringComparison.Ordinal))
        {
            c = c[..c.IndexOf('-', StringComparison.Ordinal)];
        }

        return All.FirstOrDefault(l => l.Code == c || l.Iso3.Contains(c) || string.Equals(l.NameEn, code, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Gets a value indicating whether a line should not end with this word.</summary>
    /// <param name="lang">Language code.</param>
    /// <param name="word">The word.</param>
    /// <returns>True for articles, prepositions and the like, with no mark after them ("come me." ends well).</returns>
    public static bool IsWeakEnd(string lang, string word)
    {
        if (word.Length == 0 || !(char.IsLetter(word[^1]) || word[^1] is '\'' or '’'))
        {
            return false;
        }

        var w = Bare(word);
        return NoBreakAfter.TryGetValue(lang, out var set) && (set.Contains(w) || (w.EndsWith('\'') && set.Contains(w)));
    }

    /// <summary>Gets a value indicating whether a word goes with the one after it, though a line can end with it if it must.</summary>
    /// <param name="lang">Language code.</param>
    /// <param name="word">The word.</param>
    /// <returns>True for "has", "can", "more" and the like, with no mark after them.</returns>
    public static bool Helps(string lang, string word) => word.Length > 0 && char.IsLetter(word[^1]) && Helpers.TryGetValue(lang, out var set) && set.Contains(Bare(word));

    /// <summary>Gets a value indicating whether a line can nicely start with this word.</summary>
    /// <param name="lang">Language code.</param>
    /// <param name="word">The word.</param>
    /// <returns>True for conjunctions and relative pronouns.</returns>
    public static bool IsGoodStart(string lang, string word) => GoodBreakBefore.TryGetValue(lang, out var set) && set.Contains(Bare(word));

    private static string Bare(string word) => word.Trim().Trim('"', '«', '»', '“', '”', '(', ')', '¿', '¡', ',', '.', ';', ':', '!', '?', '…').ToLowerInvariant();
}
