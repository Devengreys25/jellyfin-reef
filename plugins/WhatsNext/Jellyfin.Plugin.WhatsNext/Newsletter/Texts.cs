using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.WhatsNext.Newsletter;

/// <summary>
/// All the text the server produces (emails, task names, errors), in each supported language.
/// To add a language: add an instance below and a case in <see cref="For"/>, then the same keys in Web/config.js.
/// </summary>
public sealed class Texts
{
    public static readonly Texts English = new()
    {
        Lang = "en",
        Months =
        [
            "January", "February", "March", "April", "May", "June", "July",
            "August", "September", "October", "November", "December",
        ],
        DecimalSeparator = '.',
        SubjectWeek = "Your week on Jellyfin",
        SubjectWeeks = "Your last few weeks on Jellyfin",
        SubjectMonth = "Your month on Jellyfin",
        HeadingWeek = "Your week on screen",
        HeadingWeeks = "Your last few weeks on screen",
        HeadingMonth = "Your month on screen",
        NoWatchWeek = "Nothing watched this week",
        NoWatchWeeks = "Nothing watched in the last few weeks",
        NoWatchMonth = "Nothing watched this month",
        NoWatchSuffix = ": these picks are based on the month before.",
        Kicker = "Your Jellyfin picks",
        WhatYouWatched = "What you watched",
        Episodes = "{0} episodes",
        OneEpisode = "1 episode",
        Movie = "Movie",
        Series = "TV series",
        PicksTitle = "Up next, already in your library",
        PicksIntro = "Titles you haven't seen yet, picked from what you watch.",
        NoPicks = "Nothing new to recommend for now.",
        OpenInJellyfin = "Open in Jellyfin",
        Footer = "Sent by your Jellyfin server",
        ReasonSimilar = "Similar to “{0}”",
        ReasonDirector = "Same director as “{0}”: {1}",
        ReasonActor = "Stars {1}, whom you saw in “{0}”",
        ReasonTopRated = "One of the best-rated titles in your library you haven't seen yet",
        ReasonWriter = "Written by {1}, like “{0}”",
        ReasonGenres1 = "{0}, a genre you watch a lot",
        ReasonGenres2 = "{0} and {1}, genres you watch a lot",
        ReasonPeers = "Watched by people on this server with taste like yours",
        ReasonNew = "Just added to your library",
        ReasonSwiped = "You liked it in Popcorn Match",
        TaskName = "Send What's Next emails",
        TaskDescription = "Emails each recipient the titles to watch next. Runs by itself on the schedule set in the plugin settings, also catching up after the server was off; run it here to send right away.",
        ErrNoSmtp = "SMTP server not configured",
        ErrNoEmail = "Email address missing",
        ErrNothingSent = "No email was sent: check the SMTP settings and the server log.",
        ErrSomeNotSent = "Not sent to {0}: another try in an hour, only for them. The reason is in the server log.",
        ErrSmtpTimeout = "The mail server didn't answer in time.",
        Rewatch = "Worth a rewatch",
        PlaylistName = "What's Next",
        ErrNoChannel = "This recipient has no email address and no channel switched on.",
        ErrNoTelegramToken = "Telegram bot token missing",
        FeedNo = "Not interested",
        FeedSeen = "Already seen",
        FeedNoAsk = "Not interested in \"{0}\"? It won't be suggested again, and it counts for the next picks.",
        FeedSeenAsk = "Have you already seen \"{0}\"? It won't be suggested again.",
        FeedConfirm = "Confirm",
        FeedDone = "Done: \"{0}\" won't be suggested again.",
        FeedUndo = "Undo",
        FeedUndone = "Done: \"{0}\" can be suggested again.",
        UnsubLine = "Don't want these emails any more?",
        UnsubLink = "Unsubscribe",
        UnsubNoLink = "To stop receiving these emails, reply to this message.",
        UnsubPageTitle = "Unsubscribe from What's Next",
        UnsubConfirm = "Stop sending the What's Next emails to {0}?",
        UnsubButton = "Unsubscribe",
        UnsubDone = "Done: {0} won't receive these emails any more.",
        UnsubInvalid = "This link is not valid or has expired.",
        AdminUnsubSubject = "What's Next: {0} unsubscribed",
        AdminUnsubBody = "{0} ({1}) unsubscribed from the What's Next emails on {2}.\n\nYou can add them back in the plugin settings, under Recipients.",
        CustomIntro = "For the occasion, from your library.",
        ContinueTitle = "To finish",
        ContinueIntro = "Left halfway: pick up where you stopped.",
        RadarTitle = "Your series",
        RadarIntro = "What came out and what's coming, from Series Radar.",
        RadarNewOne = "New: {0} · {1}",
        RadarNewMany = "New: {0} · {1}",
        RadarReadyOne = "ready to watch",
        RadarReadyMany = "ready to watch",
        RadarMissing = "not in your library yet",
        RadarSeason = "Season {0} from {1}",
        RadarSeasonTba = "Season {0} announced",
        RadarEpisode = "{0} on {1}",
        NextEpisode = "Next: {0}",
        StoppedAt = "Stopped at {0}",
        StoppedAtOf = "Stopped at {0} of {1}",
        StatsMonth = "Your {0} in numbers",
        StatsYear = "Your {0} on Jellyfin",
        StatsPeriod = "Your period in numbers",
        StatMovies = "films",
        StatEpisodes = "episodes",
        StatHours = "hours",
        StatGenres = "Favourite genres",
        StatSeries = "Most watched series",
        AnniversariesTitle = "Anniversaries",
        AnniversariesIntro = "Films in your library that turn a round number of years before the next email.",
        AnniversaryPill = "{0} years · released {1}",
        PreviewPicks = "Picked for you: {0}",
        Occasions = new Dictionary<string, (string Title, string Intro, string Pill)>
        {
            ["groundhog"] = ("Groundhog Day is coming", "2 February is Groundhog Day: the perfect day to live it again… and again.", "Groundhog Day"),
            ["starwars"] = ("May the 4th be with you", "4 May is Star Wars Day: a good excuse for a trip to a galaxy far, far away.", "Star Wars Day"),
            ["ghostbusters"] = ("Who you gonna call?", "8 June is Ghostbusters Day, the anniversary of the 1984 film.", "Ghostbusters Day"),
            ["hogwarts"] = ("Back to Hogwarts", "On 1 September the Hogwarts Express leaves from platform 9¾.", "Back to Hogwarts"),
            ["hobbit"] = ("Hobbit Day", "22 September is Bilbo and Frodo's birthday: time for an unexpected journey.", "Hobbit Day"),
            ["backtothefuture"] = ("Back to the Future Day", "21 October is the day Marty McFly arrives in the future.", "Back to the Future Day"),
            ["valentine"] = ("For Valentine's Day", "Something romantic from your library, for 14 February.", "Valentine's Day"),
            ["halloween"] = ("Halloween is coming", "Something spooky from your library, for 31 October.", "Halloween"),
            ["christmas"] = ("Films for the holidays", "Christmas films from your library.", "Christmas"),
        },
    };

    public static readonly Texts Italian = new()
    {
        Lang = "it",
        Months =
        [
            "gennaio", "febbraio", "marzo", "aprile", "maggio", "giugno", "luglio",
            "agosto", "settembre", "ottobre", "novembre", "dicembre",
        ],
        DecimalSeparator = ',',
        SubjectWeek = "La tua settimana su Jellyfin",
        SubjectWeeks = "Le tue ultime settimane su Jellyfin",
        SubjectMonth = "Il tuo mese su Jellyfin",
        HeadingWeek = "La tua settimana sullo schermo",
        HeadingWeeks = "Le tue ultime settimane sullo schermo",
        HeadingMonth = "Il tuo mese sullo schermo",
        NoWatchWeek = "Questa settimana niente visioni",
        NoWatchWeeks = "In queste settimane niente visioni",
        NoWatchMonth = "Questo mese niente visioni",
        NoWatchSuffix = ": i consigli si basano sul mese precedente.",
        Kicker = "I consigli del tuo Jellyfin",
        WhatYouWatched = "Cosa hai guardato",
        Episodes = "{0} episodi",
        OneEpisode = "1 episodio",
        Movie = "Film",
        Series = "Serie TV",
        PicksTitle = "Da vedere, già nella tua libreria",
        PicksIntro = "Titoli che non hai ancora visto, scelti in base a quello che guardi.",
        NoPicks = "Per ora nessun titolo nuovo da consigliare.",
        OpenInJellyfin = "Apri in Jellyfin",
        Footer = "Inviata dal tuo server Jellyfin",
        ReasonSimilar = "Simile a «{0}»",
        ReasonDirector = "Stesso regista di «{0}»: {1}",
        ReasonActor = "C'è {1}, che hai visto in «{0}»",
        ReasonTopRated = "Tra i titoli più apprezzati della tua libreria che non hai ancora visto",
        ReasonWriter = "Scritto da {1}, come «{0}»",
        ReasonGenres1 = "{0}, un genere che guardi spesso",
        ReasonGenres2 = "{0} e {1}, generi che guardi spesso",
        ReasonPeers = "Visto da chi su questo server ha gusti simili ai tuoi",
        ReasonNew = "Appena arrivato nella tua libreria",
        ReasonSwiped = "Ti era piaciuto in Popcorn Match",
        TaskName = "Invia le email di What's Next",
        TaskDescription = "Manda a ogni destinatario i titoli da vedere. Parte da sola secondo le impostazioni del plugin, recuperando anche gli invii persi a server spento; avviala da qui per inviare subito.",
        ErrNoSmtp = "Server SMTP non configurato",
        ErrNoEmail = "Indirizzo email mancante",
        ErrNothingSent = "Nessuna email inviata: controlla le impostazioni SMTP e il log del server.",
        ErrSomeNotSent = "Non inviata a {0}: nuovo tentativo tra un'ora, solo per loro. Il motivo è nel log del server.",
        ErrSmtpTimeout = "Il server di posta non ha risposto in tempo.",
        Rewatch = "Da rivedere",
        PlaylistName = "Da vedere",
        ErrNoChannel = "Questo destinatario non ha né un indirizzo email né un canale attivo.",
        ErrNoTelegramToken = "Manca il token del bot Telegram",
        FeedNo = "Non mi interessa",
        FeedSeen = "Già visto",
        FeedNoAsk = "«{0}» non ti interessa? Non te lo proporremo più e ne terremo conto nei prossimi consigli.",
        FeedSeenAsk = "Hai già visto «{0}»? Non te lo proporremo più.",
        FeedConfirm = "Conferma",
        FeedDone = "Fatto: «{0}» non ti sarà più proposto.",
        FeedUndo = "Annulla",
        FeedUndone = "Fatto: «{0}» può essere proposto di nuovo.",
        UnsubLine = "Non vuoi più ricevere queste email?",
        UnsubLink = "Annulla l'iscrizione",
        UnsubNoLink = "Per non ricevere più queste email, rispondi a questo messaggio.",
        UnsubPageTitle = "Annulla l'iscrizione a What's Next",
        UnsubConfirm = "Non inviare più le email di What's Next a {0}?",
        UnsubButton = "Annulla l'iscrizione",
        UnsubDone = "Fatto: {0} non riceverà più queste email.",
        UnsubInvalid = "Questo link non è valido o è scaduto.",
        AdminUnsubSubject = "What's Next: {0} ha annullato l'iscrizione",
        AdminUnsubBody = "{0} ({1}) ha annullato l'iscrizione alle email di What's Next il {2}.\n\nPuoi riattivarlo nelle impostazioni del plugin, alla voce Destinatari.",
        CustomIntro = "Per l'occasione, dalla tua libreria.",
        ContinueTitle = "Da finire",
        ContinueIntro = "Lasciati a metà: riprendi da dove eri rimasto.",
        RadarTitle = "Le tue serie",
        RadarIntro = "Cosa è uscito e cosa sta per arrivare, da Series Radar.",
        RadarNewOne = "Nuovo: {0} · {1}",
        RadarNewMany = "Nuovi: {0} · {1}",
        RadarReadyOne = "pronto da guardare",
        RadarReadyMany = "pronti da guardare",
        RadarMissing = "non ancora nella tua libreria",
        RadarSeason = "Stagione {0} dal {1}",
        RadarSeasonTba = "Stagione {0} annunciata",
        RadarEpisode = "{0} il {1}",
        NextEpisode = "Prossimo: {0}",
        StoppedAt = "Fermo a {0}",
        StoppedAtOf = "Fermo a {0} su {1}",
        StatsMonth = "Il tuo {0} in numeri",
        StatsYear = "Il tuo {0} su Jellyfin",
        StatsPeriod = "Il tuo periodo in numeri",
        StatMovies = "film",
        StatEpisodes = "episodi",
        StatHours = "ore",
        StatGenres = "Generi preferiti",
        StatSeries = "Serie più viste",
        AnniversariesTitle = "Anniversari",
        AnniversariesIntro = "Film della tua libreria che compiono gli anni prima della prossima email.",
        AnniversaryPill = "{0} anni · uscito il {1}",
        PreviewPicks = "Scelti per te: {0}",
        Occasions = new Dictionary<string, (string Title, string Intro, string Pill)>
        {
            ["groundhog"] = ("Arriva il Giorno della Marmotta", "Il 2 febbraio è il Giorno della Marmotta: il giorno perfetto per riviverlo… e riviverlo.", "Giorno della Marmotta"),
            ["starwars"] = ("May the 4th be with you", "Il 4 maggio è lo Star Wars Day: una buona scusa per un viaggio in una galassia lontana lontana.", "Star Wars Day"),
            ["ghostbusters"] = ("Chi chiamerai?", "L'8 giugno è il Ghostbusters Day, l'anniversario del film del 1984.", "Ghostbusters Day"),
            ["hogwarts"] = ("Si torna a Hogwarts", "Il 1° settembre l'Espresso per Hogwarts parte dal binario 9¾.", "Ritorno a Hogwarts"),
            ["hobbit"] = ("Il giorno degli Hobbit", "Il 22 settembre è il compleanno di Bilbo e Frodo: ora di un viaggio inaspettato.", "Hobbit Day"),
            ["backtothefuture"] = ("Il giorno di Ritorno al futuro", "Il 21 ottobre è il giorno in cui Marty McFly arriva nel futuro.", "Ritorno al futuro"),
            ["valentine"] = ("Per San Valentino", "Qualcosa di romantico dalla tua libreria, per il 14 febbraio.", "San Valentino"),
            ["halloween"] = ("Aspettando Halloween", "Qualcosa da brividi dalla tua libreria, per il 31 ottobre.", "Halloween"),
            ["christmas"] = ("Film per le feste", "I film di Natale della tua libreria.", "Natale"),
        },
    };

    public required string Lang { get; init; }

    public required string[] Months { get; init; }

    public required char DecimalSeparator { get; init; }

    public required string SubjectWeek { get; init; }

    public required string SubjectWeeks { get; init; }

    public required string SubjectMonth { get; init; }

    public required string HeadingWeek { get; init; }

    public required string HeadingWeeks { get; init; }

    public required string HeadingMonth { get; init; }

    public required string NoWatchWeek { get; init; }

    public required string NoWatchWeeks { get; init; }

    public required string NoWatchMonth { get; init; }

    public required string NoWatchSuffix { get; init; }

    public required string Kicker { get; init; }

    /// <summary>Gets the line mail apps show next to the subject in the inbox, with the first titles recommended.</summary>
    public required string PreviewPicks { get; init; }

    public required string WhatYouWatched { get; init; }

    public required string Episodes { get; init; }

    public required string OneEpisode { get; init; }

    public required string Movie { get; init; }

    public required string Series { get; init; }

    public required string PicksTitle { get; init; }

    public required string PicksIntro { get; init; }

    public required string NoPicks { get; init; }

    public required string OpenInJellyfin { get; init; }

    public required string Footer { get; init; }

    /// <summary>Gets the reason text; {0} = the watched title.</summary>
    public required string ReasonSimilar { get; init; }

    /// <summary>Gets the reason text; {0} = the watched title, {1} = the director.</summary>
    public required string ReasonDirector { get; init; }

    /// <summary>Gets the reason text; {0} = the watched title, {1} = the actor.</summary>
    public required string ReasonActor { get; init; }

    /// <summary>Gets the title of the "Your series" section.</summary>
    public required string RadarTitle { get; init; }

    /// <summary>Gets the line under it.</summary>
    public required string RadarIntro { get; init; }

    /// <summary>Gets one new episode: {0} = the episode, {1} = ready or missing.</summary>
    public required string RadarNewOne { get; init; }

    /// <summary>Gets several new episodes: {0} = the range, {1} = ready or missing.</summary>
    public required string RadarNewMany { get; init; }

    /// <summary>Gets one new episode the user has.</summary>
    public required string RadarReadyOne { get; init; }

    /// <summary>Gets new episodes the user has.</summary>
    public required string RadarReadyMany { get; init; }

    /// <summary>Gets new episodes not in the library yet.</summary>
    public required string RadarMissing { get; init; }

    /// <summary>Gets a season coming: {0} = number, {1} = date.</summary>
    public required string RadarSeason { get; init; }

    /// <summary>Gets a season announced without a date: {0} = number.</summary>
    public required string RadarSeasonTba { get; init; }

    /// <summary>Gets an episode coming: {0} = the episode, {1} = date.</summary>
    public required string RadarEpisode { get; init; }

    /// <summary>Gets the reason for a title by a writer the user likes: {0} = a title they watched, {1} = the writer.</summary>
    public required string ReasonWriter { get; init; }

    /// <summary>Gets the reason for a title of a genre the user watches a lot: {0} = the genre.</summary>
    public required string ReasonGenres1 { get; init; }

    /// <summary>Gets the reason for a title of two genres the user watches a lot.</summary>
    public required string ReasonGenres2 { get; init; }

    /// <summary>Gets the reason for a title watched by users with similar taste.</summary>
    public required string ReasonPeers { get; init; }

    /// <summary>Gets the reason for a title just added to the library.</summary>
    public required string ReasonNew { get; init; }

    /// <summary>Gets the reason for a title liked in Popcorn Match and not watched yet.</summary>
    public required string ReasonSwiped { get; init; }

    public required string ReasonTopRated { get; init; }

    public required string TaskName { get; init; }

    public required string TaskDescription { get; init; }

    public required string ErrNoSmtp { get; init; }

    public required string ErrNoEmail { get; init; }

    public required string ErrNothingSent { get; init; }

    public required string ErrSomeNotSent { get; init; }

    public required string ErrSmtpTimeout { get; init; }

    public required string PlaylistName { get; init; }

    public required string ErrNoChannel { get; init; }

    public required string ErrNoTelegramToken { get; init; }

    public required string FeedNo { get; init; }

    public required string FeedSeen { get; init; }

    public required string FeedNoAsk { get; init; }

    public required string FeedSeenAsk { get; init; }

    public required string FeedConfirm { get; init; }

    public required string FeedDone { get; init; }

    public required string FeedUndo { get; init; }

    public required string FeedUndone { get; init; }

    public required string UnsubLine { get; init; }

    public required string UnsubLink { get; init; }

    public required string UnsubNoLink { get; init; }

    public required string UnsubPageTitle { get; init; }

    /// <summary>Gets the confirmation question; {0} = user name.</summary>
    public required string UnsubConfirm { get; init; }

    public required string UnsubButton { get; init; }

    /// <summary>Gets the confirmation; {0} = user name.</summary>
    public required string UnsubDone { get; init; }

    public required string UnsubInvalid { get; init; }

    /// <summary>Gets the subject of the notice to the administrator; {0} = user name.</summary>
    public required string AdminUnsubSubject { get; init; }

    /// <summary>Gets the notice to the administrator; {0} = user name, {1} = email, {2} = date.</summary>
    public required string AdminUnsubBody { get; init; }

    /// <summary>Gets the line under the title of an occasion made in the settings without one of its own.</summary>
    public required string CustomIntro { get; init; }

    public required string ContinueTitle { get; init; }

    public required string ContinueIntro { get; init; }

    /// <summary>Gets the next episode text; {0} = "S2·E5 – Title".</summary>
    public required string NextEpisode { get; init; }

    /// <summary>Gets the position in a film; {0} = time.</summary>
    public required string StoppedAt { get; init; }

    /// <summary>Gets the position in a film; {0} = time, {1} = length.</summary>
    public required string StoppedAtOf { get; init; }

    /// <summary>Gets the monthly summary title; {0} = month name.</summary>
    public required string StatsMonth { get; init; }

    /// <summary>Gets the year in review title; {0} = year.</summary>
    public required string StatsYear { get; init; }

    public required string StatsPeriod { get; init; }

    public required string StatMovies { get; init; }

    public required string StatEpisodes { get; init; }

    public required string StatHours { get; init; }

    public required string StatGenres { get; init; }

    public required string StatSeries { get; init; }

    public required string AnniversariesTitle { get; init; }

    public required string AnniversariesIntro { get; init; }

    /// <summary>Gets the anniversary label; {0} = years, {1} = release date.</summary>
    public required string AnniversaryPill { get; init; }

    /// <summary>Gets the label of a themed title the user has already seen.</summary>
    public required string Rewatch { get; init; }

    /// <summary>Gets the texts of each occasion (see <see cref="Newsletter.Occasions"/>): section title, intro and label.</summary>
    public required IReadOnlyDictionary<string, (string Title, string Intro, string Pill)> Occasions { get; init; }

    /// <summary>The texts for a language code ("it", "it-IT", "en"…); English when not supported.</summary>
    public static Texts For(string? lang)
    {
        return (lang ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            var l when l.StartsWith("it", StringComparison.Ordinal) => Italian,
            _ => English,
        };
    }

    /// <summary>Subject, heading and "nothing watched" note, chosen by how long the period is.</summary>
    public (string Subject, string Heading, string NoWatchNote) PeriodLabels(TimeSpan span)
    {
        if (span.TotalDays <= 8.5)
        {
            return (SubjectWeek, HeadingWeek, NoWatchWeek);
        }

        if (span.TotalDays <= 24)
        {
            return (SubjectWeeks, HeadingWeeks, NoWatchWeeks);
        }

        return (SubjectMonth, HeadingMonth, NoWatchMonth);
    }

    /// <summary>A date range such as "12–18 December 2026" or "28 November – 4 December 2026".</summary>
    public string DateRange(DateTime a, DateTime b)
    {
        if (a.Year == b.Year && a.Month == b.Month)
        {
            return $"{a.Day}–{b.Day} {Months[b.Month - 1]} {b.Year}";
        }

        if (a.Year == b.Year)
        {
            return $"{a.Day} {Months[a.Month - 1]} – {b.Day} {Months[b.Month - 1]} {b.Year}";
        }

        return $"{a.Day} {Months[a.Month - 1]} {a.Year} – {b.Day} {Months[b.Month - 1]} {b.Year}";
    }
}
