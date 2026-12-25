const pluginId = 'b4ae6f9e-d438-4dd3-8150-4de92132b06d';

const textFields = ['SmtpHost', 'SmtpUser', 'SmtpPassword', 'FromAddress', 'FromName', 'PublicUrl', 'PlaylistName', 'AdminEmail', 'TelegramBotToken', 'NtfyServer', 'NtfyToken', 'CustomSubject', 'CustomHeading', 'Greeting', 'CustomFooter', 'CustomKicker', 'HeaderImageUrl'];
const numberFields = ['RadarCount', 'RadarDays', 'SmtpPort', 'DaysBack', 'Recommendations', 'AvoidRepeatWeeks', 'ContinueCount', 'ContinueIdleDays', 'AnniversaryCount', 'OverviewLength', 'WatchedCount'];
// Checkboxes that are on unless the saved settings say otherwise
const checkFields = ['UsePopcornMatch', 'RadarSection', 'RadarOnlyWatched', 'OnePerSaga', 'ShowKicker', 'ShowRange', 'HeaderShade', 'SkipKnownSagas', 'SeasonalPicks', 'ContinueWatching', 'YearInReview', 'Anniversaries', 'UpdatePlaylist',
    'ShowFacts', 'ShowRating', 'ShowReason', 'ShowTagline', 'ShowOverview', 'ShowButton', 'ShowWatched', 'FeedbackLinks'];
// Choice lists: field → allowed values (first = default)
const selectFields = { Engine: ['Smart', 'Classic'], Style: ['Cards', 'List'], Theme: ['Auto', 'Light', 'Dark'], Images: ['Auto', 'Linked', 'Attached', 'None'],
    HeaderBackground: ['Accent', 'Solid', 'Gradient', 'Backdrop', 'Image'], HeaderText: ['White', 'Black', 'Custom'] };
// Colour pickers: field → default
const colourFields = { AccentColor: '#7b5bd6', HeaderColor1: '#7b5bd6', HeaderColor2: '#1f1a3a', HeaderTextColor: '#ffffff' };
const defaultOrder = ['watched', 'stats', 'continue', 'series', 'picks', 'themed', 'anniversaries'];
// Channels: off unless switched on
const channelFields = ['TelegramEnabled', 'DiscordEnabled', 'NtfyEnabled'];
const statsValues = ['Off', 'EveryEmail', 'Monthly'];
const sourceValues = ['Collection', 'Genre', 'Tag'];

// Built-in occasions, same ids as the server (Newsletter/Occasions.cs)
const builtInOccasions = ['christmas', 'halloween', 'valentine', 'starwars', 'backtothefuture', 'groundhog', 'hogwarts', 'hobbit', 'ghostbusters'];

// Collections and genres the custom occasions can use, loaded with the page
const sources = { collections: [], genres: [] };

const days = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
const frequencies = ['Weekly', 'TwiceMonthly', 'Monthly'];

// Library types that can hold movies or series (music, books and the like are not shown)
const videoLibraryTypes = ['movies', 'tvshows', 'mixed', '', undefined, null];

// ---------------------------------------------------------------------------
// Translations. The page follows the language of the Jellyfin dashboard.
// To add a language: copy the "en" block, translate it, and add a case in pickLanguage().
// ---------------------------------------------------------------------------
const strings = {
    en: {
        intro: 'Emails each user the titles in your library they haven\'t seen yet, picked from what they watched: similar titles, same director, same actors.',
        whenTitle: 'When to send it',
        frequency: 'How often',
        weekly: 'Every week (about 4 times a month)',
        twiceMonthly: 'Twice a month (1st and 3rd chosen day of the month)',
        monthly: 'Once a month (1st chosen day of the month)',
        day: 'Day',
        time: 'Time',
        nextSend: 'Next email: {0}',
        lastSent: 'Last email: {0}.',
        neverSent: 'No email sent on schedule yet.',
        overdue: 'A scheduled email has not gone out yet: it will be sent when Jellyfin next starts, or retried within the hour if sending failed.',
        catchUpHelp: 'If the server is off at that time, the email goes out when Jellyfin starts again.',
        recipientsTitle: 'Recipients',
        recipientsHelp: 'Tick the users who should get the email and write their address. "Preview" and "Send test" save the settings first; a test send does not count towards the titles already recommended.',
        librariesTitle: 'Libraries to pick titles from',
        librariesHelp: 'Tick the libraries the recommendations come from. With none ticked, all of them are used. What was watched counts in every library either way.',
        noLibraries: 'No movie or TV libraries found.',
        libMovies: 'Movies',
        libShows: 'TV shows',
        libMixed: 'Movies and shows',
        libOther: 'Video',
        contentTitle: 'Content',
        emailLanguage: 'Email language',
        recommendations: 'How many titles to recommend',
        avoidRepeat: 'Weeks before a title can be recommended again',
        usePopcorn: 'Use the swipes made in Popcorn Match',
        usePopcornHelp: 'With the Smart way and Popcorn Match installed: a like counts as a title enjoyed, a no as one not wanted, and a title liked but not watched yet can come back as a pick.',
        engine: 'How to choose the titles',
        engineSmart: 'Smart: from everything you watched',
        engineClassic: 'Classic: similar to the latest views',
        engineHelp: 'Smart builds each user\'s taste from everything they watched (recent views, rewatches and favourites count more; titles marked "don\'t like" and films dropped early count against), matches it with every unwatched title by genre, keywords, director, writers, actors, studio and decade, adds what viewers with similar taste on this server watched, and keeps the list varied.',
        onePerSaga: 'At most one film per saga in each email',
        onePerSagaHelp: 'E.g. "Paddington" but not also "Paddington 2". For a saga not started yet, the first film is the one suggested.',
        skipSagas: 'Don\'t recommend sequels or other films of a saga already started',
        seasonal: 'Themed picks for holidays and film days',
        seasonalHelp: 'When an occasion comes before the next email, up to 3 titles for it are added: Christmas, Halloween, Valentine\'s Day, Star Wars Day (4 May), Back to the Future Day (21 October) and other film days. Titles are found by their TMDB keywords and sagas.',
        skipSagasHelp: 'If a user has seen a film of a saga (e.g. one "Harry Potter"), the other films of that saga are left out: they already know them. Sagas come from the TMDB metadata.',
        autoHistory: 'Cover everything watched since the previous email',
        autoHistoryHelp: 'Recommended: a weekly email covers the last week, a monthly one the last month.',
        daysBack: 'Days of history to consider',
        publicUrl: 'Public address of Jellyfin (optional)',
        publicUrlHelp: 'E.g. https://jellyfin.example.com — adds an "Open in Jellyfin" button to each title.',
        smtpTitle: 'Email (SMTP)',
        smtpHost: 'SMTP server',
        smtpHostHelp: 'For Gmail: smtp.gmail.com',
        smtpPort: 'Port',
        smtpPortHelp: '587 with STARTTLS, or 465 (encrypted from the start): use the one your provider gives.',
        smtpTls: 'Encrypt the connection (STARTTLS). With port 465 it always is.',
        smtpUser: 'SMTP user',
        smtpPassword: 'SMTP password',
        smtpPasswordHelp: 'With Gmail you need an "app password" (Google Account → Security), not your normal password.',
        fromAddress: 'Sender address',
        fromAddressHelp: 'If empty, the SMTP user is used.',
        fromName: 'Sender name',
        sectionsTitle: 'Email sections',
        continue: 'To finish: films and series left halfway',
        continueHelp: 'Films started and not finished, and series with a next episode to watch.',
        continueCount: 'How many titles',
        continueIdle: 'Days without watching before a title counts as left halfway',
        continueIdleHelp: 'So what someone is watching right now doesn\'t show up.',
        radar: 'Your series: new episodes and coming seasons, from Series Radar',
        radarHelp: 'New episodes of the series each user watches (ready to watch, or not in your library yet) and the next episode or season coming, with the streaming service.',
        radarOnlyWatched: 'Only the series the user watches (or marked as favourite)',
        radarCount: 'How many series at most',
        radarDays: 'Days ahead for what\'s coming',
        radarOn: 'Series Radar found.',
        radarOff: 'Series Radar is not installed: the section stays empty.',
        stats: 'Summary in numbers',
        statsMonthly: 'Once a month (in the first email of the month, for the month before)',
        statsEvery: 'In every email, for its period',
        statsOff: 'Never',
        statsHelp: 'Films, episodes and hours watched, favourite genres and most watched series.',
        yearInReview: 'Year in review in the first email of January',
        anniversaries: 'Anniversaries: films that turn 10, 20, 25, 30… years before the next email',
        anniversaryCount: 'How many films',
        occasionsTitle: 'Occasions',
        builtInHelp: 'Built-in occasions (untick the ones you don\'t want):',
        customTitle: 'Your occasions',
        customHelp: 'Add your own: a name, the days, and where the titles come from (one of your collections, a genre or a TMDB keyword). They come before the built-in ones.',
        addCustom: 'Add an occasion',
        customOn: 'On',
        customName: 'Name (e.g. Carnival)',
        customFrom: 'From',
        customTo: 'To',
        customSource: 'Titles from',
        srcCollection: 'A collection',
        srcGenre: 'A genre',
        srcTag: 'A TMDB keyword',
        customCollection: 'Collection',
        customGenre: 'Genre',
        customTag: 'Keyword, in English (e.g. carnival)',
        customIntro: 'Line under the title (optional)',
        missingCollection: 'The collection chosen before (not found now)',
        notSaved: 'Settings not saved: Jellyfin doesn\u2019t answer or gave an error. Try again shortly.',
        notLoaded: 'The settings could not be loaded: reload the page before saving.',
        noCollections: 'No collections in your library',
        remove: 'Remove',
        occasionNames: {
            christmas: 'Christmas (1 Dec – 6 Jan)',
            halloween: 'Halloween (15–31 Oct)',
            valentine: 'Valentine\'s Day (7–14 Feb)',
            starwars: 'Star Wars Day (4 May)',
            backtothefuture: 'Back to the Future Day (21 Oct)',
            groundhog: 'Groundhog Day (2 Feb)',
            hogwarts: 'Back to Hogwarts (1 Sep)',
            hobbit: 'Hobbit Day (22 Sep)',
            ghostbusters: 'Ghostbusters Day (8 Jun)'
        },
        playlist: 'Put the picks in a playlist for each user',
        playlistHelp: 'At every send the playlist is filled with the titles just recommended, so they are ready in the Jellyfin apps. A series goes in as its first unwatched episode.',
        playlistName: 'Playlist name (empty = a name in the email language)',
        adminEmail: 'Address told when someone unsubscribes',
        adminEmailHelp: 'Every email has an unsubscribe link (and the "Unsubscribe" button of Gmail and other mail apps). It needs the public address of Jellyfin above, reachable from the internet. If empty, the notice goes to the sender address.',
        channelsTitle: 'Other channels',
        copyFrom: 'Copy the channels from another plugin',
        copyPick: 'From which one?',
        copyNone: 'No other Reef plugin has channels set up.',
        copyDone: 'Copied from {0}. Press "Save" to keep them.',
        channelsHelp: 'Besides email, or instead of it. Switch a channel on here, then write each recipient\'s destination under their name above.',
        telegramToken: 'Bot token',
        telegramHelp: 'Create a bot with @BotFather on Telegram and paste its token. Each recipient writes /start to the bot, then their chat id (a number, e.g. from @userinfobot) goes under their name.',
        discordHelp: 'For each recipient, a webhook URL: in Discord, channel settings → Integrations → Webhooks → New webhook → Copy URL.',
        ntfyServer: 'ntfy server',
        ntfyServerHelp: 'https://ntfy.sh, or the address of your own ntfy server.',
        ntfyToken: 'Access token (optional)',
        ntfyHelp: 'Only for protected topics. For each recipient, write the topic they subscribed to in the ntfy app.',
        telegramChat: 'Telegram chat id',
        discordWebhook: 'Discord webhook URL',
        ntfyTopic: 'ntfy topic',
        unsubscribed: 'Unsubscribed on {0}',
        noChannelTitle: 'Nowhere to send',
        noChannel: 'Write an email address, or switch on a channel and fill in its field.',
        sentOn: 'Sent on: {0}.',
        failedOn: 'Not sent on: {0}',
        lookTitle: 'Look of the email',
        lookHelp: 'Use "Preview" next to a recipient to see the result. Order, sections and details also apply to Telegram, Discord and ntfy.',
        style: 'Style',
        styleCards: 'Cards with a large poster',
        styleList: 'Compact list',
        theme: 'Colours',
        themeAuto: 'Automatic (dark when the phone is in dark mode)',
        themeLight: 'Light',
        themeDark: 'Dark',
        accent: 'Main colour (header, buttons, labels)',
        images: 'Posters',
        imagesAuto: 'Automatic: from the server if the public address is set, otherwise attached',
        imagesLinked: 'From the server (no attachments; needs the public address)',
        imagesAttached: 'Attached to the email',
        imagesNone: 'No posters',
        headerTitle: 'Top of the email',
        showKicker: 'Small line above the title',
        customKicker: 'Its text (empty = "Your Jellyfin picks")',
        showRange: 'Dates under the title',
        headerCentered: 'Centred text',
        headerBackground: 'Background',
        bgAccent: 'Shade of the main colour',
        bgSolid: 'One colour',
        bgGradient: 'Shade between two colours',
        bgBackdrop: 'Background picture of the first title recommended (changes every email)',
        bgImage: 'A picture from a web address',
        headerColours: 'Background colours',
        headerImageUrl: 'Picture address (https://…)',
        headerShade: 'Darken the picture so the text stays readable',
        headerPictureHelp: 'Some mail apps (Outlook on Windows, sometimes Gmail with attached pictures) don\'t show background pictures: they show a plain colour instead. The Jellyfin picture works best with the public address set.',
        headerText: 'Text colour',
        textWhite: 'White',
        textBlack: 'Black',
        textCustom: 'Choose…',
        headerTextColour: 'Text colour',
        detailsTitle: 'Details of each title',
        showFacts: 'Year, type, genres and length',
        showRating: 'Rating',
        showReason: 'Why it was picked',
        showTagline: 'Tagline',
        showOverview: 'Plot',
        overviewLength: 'Longest plot, in characters',
        showButton: '"Open in Jellyfin" button (needs the public address)',
        feedbackLinks: '"Not interested" and "Already seen" under each suggested title (needs the public address)',
        feedbackLinksHelp: 'Who gets the email can answer without signing in: that title isn\'t suggested to them again, and a "Not interested" also counts for the next picks.',
        showWatched: '"What you watched" section',
        watchedCount: 'How many watched titles',
        orderTitle: 'Order of the sections',
        moveUp: 'Move up',
        moveDown: 'Move down',
        sectionNames: { watched: 'What you watched', stats: 'In numbers', continue: 'To finish', series: 'Your series (Series Radar)', picks: 'Up next (the picks)', themed: 'Themed (occasions)', anniversaries: 'Anniversaries' },
        textsTitle: 'Your texts',
        textsHelp: 'Leave empty for the default ones. You can use {name} (the user\'s name), {range} (the dates covered) and {count} (how many titles).',
        customSubject: 'Subject',
        customHeading: 'Title at the top',
        greeting: 'Greeting under the title (e.g. Hi {name}!)',
        customFooter: 'Line at the bottom',
        save: 'Save',
        preview: 'Preview',
        sendTest: 'Send test',
        emailPlaceholder: 'email@example.com',
        preparingPreview: 'Preparing the preview…',
        previewFailed: 'Preview failed',
        checkLog: 'Check the server log for details.',
        missingEmailTitle: 'Email missing',
        missingEmail: 'Write an address for this user.',
        sentTitle: 'Sent',
        sent: 'Test email sent to {0}.',
        sendFailed: 'Sending failed',
        checkSmtp: 'Check the SMTP settings and the server log.',
        dayNames: ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'],
        monthNames: ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'],
        formatDate: (dayName, day, monthName, time) => `${dayName} ${day} ${monthName} at ${time}`
    },
    it: {
        intro: 'Manda a ciascun utente i titoli della libreria che non ha ancora visto, scelti in base a cosa ha guardato: titoli simili, dello stesso regista o con gli stessi attori.',
        whenTitle: 'Quando inviarla',
        frequency: 'Quante volte',
        weekly: 'Ogni settimana (circa 4 volte al mese)',
        twiceMonthly: 'Due volte al mese (il 1° e il 3° giorno scelto del mese)',
        monthly: 'Una volta al mese (il 1° giorno scelto del mese)',
        day: 'Giorno',
        time: 'Ora',
        nextSend: 'Prossimo invio: {0}',
        lastSent: 'Ultimo invio: {0}.',
        neverSent: 'Nessun invio programmato ancora.',
        overdue: 'Un invio programmato non è ancora partito: partirà al prossimo avvio di Jellyfin, oppure entro un\'ora se l\'invio non è riuscito.',
        catchUpHelp: 'Se a quell\'ora il server è spento, l\'email parte quando Jellyfin viene riavviato.',
        recipientsTitle: 'Destinatari',
        recipientsHelp: 'Spunta gli utenti che devono ricevere l\'email e scrivi il loro indirizzo. "Anteprima" e "Invia prova" salvano prima le impostazioni; l\'invio di prova non conta per i titoli già consigliati.',
        librariesTitle: 'Librerie da cui scegliere i titoli',
        librariesHelp: 'Spunta le librerie da cui pescare i consigli. Se non ne spunti nessuna li prende da tutte. Quello che è stato guardato conta comunque in tutte le librerie.',
        noLibraries: 'Non ho trovato librerie di film o serie.',
        libMovies: 'Film',
        libShows: 'Serie TV',
        libMixed: 'Film e serie',
        libOther: 'Video',
        contentTitle: 'Contenuto',
        emailLanguage: 'Lingua dell\'email',
        recommendations: 'Quanti titoli consigliare',
        avoidRepeat: 'Settimane prima di riproporre un titolo',
        usePopcorn: 'Usa gli swipe fatti in Popcorn Match',
        usePopcornHelp: 'Con il modo Intelligente e Popcorn Match installato: un mi piace conta come un titolo apprezzato, un no come uno da evitare, e un titolo piaciuto ma non ancora visto può tornare come consiglio.',
        engine: 'Come scegliere i titoli',
        engineSmart: 'Intelligente: da tutto quello che hai visto',
        engineClassic: 'Classico: simili alle ultime visioni',
        engineHelp: 'Intelligente ricava i gusti di ogni utente da tutto quello che ha visto (contano di più le visioni recenti, quelle ripetute e i preferiti; i titoli segnati «non mi piace» e i film lasciati all\'inizio contano contro), li confronta con ogni titolo non visto per genere, parole chiave, regista, sceneggiatori, attori, studio e decennio, aggiunge cosa hanno visto gli utenti di questo server con gusti simili e tiene la lista varia.',
        onePerSaga: 'Al massimo un film per saga in ogni email',
        onePerSagaHelp: 'Es. "Paddington" ma non anche "Paddington 2". Per una saga non ancora iniziata viene proposto il primo film.',
        skipSagas: 'Non consigliare seguiti o altri film di una saga già iniziata',
        seasonal: 'Consigli a tema per feste e giornate dei film',
        seasonalHelp: 'Quando prima della prossima email cade un\'occasione, si aggiungono fino a 3 titoli a tema: Natale, Halloween, San Valentino, Star Wars Day (4 maggio), Ritorno al futuro (21 ottobre) e altre giornate dei film. I titoli si riconoscono dalle parole chiave e dalle saghe di TMDB.',
        skipSagasHelp: 'Se un utente ha visto un film di una saga (es. un "Harry Potter"), gli altri film della stessa saga vengono esclusi: li conosce già. Le saghe vengono dai metadati di TMDB.',
        autoHistory: 'Racconta tutto quello visto dall\'invio precedente',
        autoHistoryHelp: 'Consigliato: con l\'invio settimanale considera l\'ultima settimana, con quello mensile l\'ultimo mese.',
        daysBack: 'Giorni di cronologia da considerare',
        publicUrl: 'Indirizzo pubblico di Jellyfin (facoltativo)',
        publicUrlHelp: 'Es. https://jellyfin.miodominio.it — aggiunge a ogni titolo il pulsante "Apri in Jellyfin".',
        smtpTitle: 'Email (SMTP)',
        smtpHost: 'Server SMTP',
        smtpHostHelp: 'Per Gmail: smtp.gmail.com',
        smtpPort: 'Porta',
        smtpPortHelp: '587 con STARTTLS, oppure 465 (cifrata dall\'inizio): usa quella indicata dal tuo provider.',
        smtpTls: 'Cifra la connessione (STARTTLS). Con la porta 465 lo è sempre.',
        smtpUser: 'Utente SMTP',
        smtpPassword: 'Password SMTP',
        smtpPasswordHelp: 'Con Gmail serve una "password per le app" (Account Google → Sicurezza), non la password normale.',
        fromAddress: 'Indirizzo mittente',
        fromAddressHelp: 'Se vuoto usa l\'utente SMTP.',
        fromName: 'Nome mittente',
        sectionsTitle: 'Sezioni dell\'email',
        continue: 'Da finire: film e serie lasciati a metà',
        continueHelp: 'Film iniziati e non finiti, e serie con il prossimo episodio da vedere.',
        continueCount: 'Quanti titoli',
        continueIdle: 'Giorni senza guardarlo prima che un titolo conti come lasciato a metà',
        continueIdleHelp: 'Così non compare quello che si sta guardando in questi giorni.',
        radar: 'Le tue serie: nuovi episodi e stagioni in arrivo, da Series Radar',
        radarHelp: 'I nuovi episodi delle serie che ogni utente guarda (pronti da guardare, o non ancora nella libreria) e il prossimo episodio o stagione in arrivo, con il servizio di streaming.',
        radarOnlyWatched: 'Solo le serie che l\'utente guarda (o ha tra i preferiti)',
        radarCount: 'Quante serie al massimo',
        radarDays: 'Giorni avanti per quello in arrivo',
        radarOn: 'Series Radar trovato.',
        radarOff: 'Series Radar non è installato: la sezione resta vuota.',
        stats: 'Riepilogo in numeri',
        statsMonthly: 'Una volta al mese (nella prima email del mese, per il mese prima)',
        statsEvery: 'In ogni email, per il suo periodo',
        statsOff: 'Mai',
        statsHelp: 'Film, episodi e ore guardate, generi preferiti e serie più viste.',
        yearInReview: 'Riepilogo dell\'anno nella prima email di gennaio',
        anniversaries: 'Anniversari: film che compiono 10, 20, 25, 30… anni prima della prossima email',
        anniversaryCount: 'Quanti film',
        occasionsTitle: 'Occasioni',
        builtInHelp: 'Occasioni già pronte (togli la spunta a quelle che non vuoi):',
        customTitle: 'Le tue occasioni',
        customHelp: 'Aggiungine di tue: un nome, i giorni e da dove prendere i titoli (una tua collezione, un genere o una parola chiave TMDB). Hanno la precedenza su quelle già pronte.',
        addCustom: 'Aggiungi un\'occasione',
        customOn: 'Attiva',
        customName: 'Nome (es. Carnevale)',
        customFrom: 'Dal',
        customTo: 'Al',
        customSource: 'Titoli da',
        srcCollection: 'Una collezione',
        srcGenre: 'Un genere',
        srcTag: 'Una parola chiave TMDB',
        customCollection: 'Collezione',
        customGenre: 'Genere',
        customTag: 'Parola chiave, in inglese (es. carnival)',
        customIntro: 'Riga sotto il titolo (facoltativa)',
        missingCollection: 'La collezione scelta prima (ora non si trova)',
        notSaved: 'Impostazioni non salvate: Jellyfin non risponde o ha dato un errore. Riprova tra poco.',
        notLoaded: 'Le impostazioni non si sono caricate: ricarica la pagina prima di salvare.',
        noCollections: 'Nessuna collezione nella libreria',
        remove: 'Rimuovi',
        occasionNames: {
            christmas: 'Natale (1 dic – 6 gen)',
            halloween: 'Halloween (15–31 ott)',
            valentine: 'San Valentino (7–14 feb)',
            starwars: 'Star Wars Day (4 mag)',
            backtothefuture: 'Ritorno al futuro (21 ott)',
            groundhog: 'Giorno della Marmotta (2 feb)',
            hogwarts: 'Ritorno a Hogwarts (1 set)',
            hobbit: 'Hobbit Day (22 set)',
            ghostbusters: 'Ghostbusters Day (8 giu)'
        },
        playlist: 'Metti i consigli in una playlist per ogni utente',
        playlistHelp: 'A ogni invio la playlist si riempie con i titoli appena consigliati, così sono pronti nelle app di Jellyfin. Una serie entra con il suo primo episodio non visto.',
        playlistName: 'Nome della playlist (vuoto = un nome nella lingua dell\'email)',
        adminEmail: 'Indirizzo da avvisare quando qualcuno si disiscrive',
        adminEmailHelp: 'Ogni email ha un link per annullare l\'iscrizione (e il pulsante "Annulla iscrizione" di Gmail e delle altre app di posta). Serve l\'indirizzo pubblico di Jellyfin qui sopra, raggiungibile da internet. Se vuoto, l\'avviso va all\'indirizzo mittente.',
        channelsTitle: 'Altri canali',
        copyFrom: 'Copia i canali da un altro plugin',
        copyPick: 'Da quale?',
        copyNone: 'Nessun altro plugin di Reef ha dei canali impostati.',
        copyDone: 'Copiati da {0}. Premi \u00abSalva\u00bb per conservarli.',
        channelsHelp: 'Oltre all\'email, o al suo posto. Attiva qui un canale, poi scrivi la destinazione di ogni destinatario sotto il suo nome, più in alto.',
        telegramToken: 'Token del bot',
        telegramHelp: 'Crea un bot con @BotFather su Telegram e incolla il suo token. Ogni destinatario scrive /start al bot; poi il suo chat id (un numero, per esempio da @userinfobot) va sotto il suo nome.',
        discordHelp: 'Per ogni destinatario, un URL webhook: in Discord, impostazioni del canale → Integrazioni → Webhook → Nuovo webhook → Copia URL.',
        ntfyServer: 'Server ntfy',
        ntfyServerHelp: 'https://ntfy.sh, oppure l\'indirizzo del tuo server ntfy.',
        ntfyToken: 'Token di accesso (facoltativo)',
        ntfyHelp: 'Solo per i topic protetti. Per ogni destinatario, scrivi il topic a cui si è iscritto nell\'app ntfy.',
        telegramChat: 'Chat id Telegram',
        discordWebhook: 'URL webhook Discord',
        ntfyTopic: 'Topic ntfy',
        unsubscribed: 'Disiscritto il {0}',
        noChannelTitle: 'Nessuna destinazione',
        noChannel: 'Scrivi un indirizzo email, oppure attiva un canale e compila il suo campo.',
        sentOn: 'Inviata su: {0}.',
        failedOn: 'Non inviata su: {0}',
        lookTitle: 'Aspetto dell\'email',
        lookHelp: 'Usa "Anteprima" accanto a un destinatario per vedere il risultato. Ordine, sezioni e dettagli valgono anche per Telegram, Discord e ntfy.',
        style: 'Stile',
        styleCards: 'Schede con copertina grande',
        styleList: 'Lista compatta',
        theme: 'Colori',
        themeAuto: 'Automatico (scuro quando il telefono è in modalità scura)',
        themeLight: 'Chiaro',
        themeDark: 'Scuro',
        accent: 'Colore principale (intestazione, pulsanti, etichette)',
        images: 'Copertine',
        imagesAuto: 'Automatico: dal server se c\'è l\'indirizzo pubblico, altrimenti allegate',
        imagesLinked: 'Dal server (niente allegati; serve l\'indirizzo pubblico)',
        imagesAttached: 'Allegate all\'email',
        imagesNone: 'Nessuna copertina',
        headerTitle: 'Parte in alto dell\'email',
        showKicker: 'Riga piccola sopra il titolo',
        customKicker: 'Il suo testo (vuoto = "I consigli del tuo Jellyfin")',
        showRange: 'Date sotto il titolo',
        headerCentered: 'Testo centrato',
        headerBackground: 'Sfondo',
        bgAccent: 'Sfumatura del colore principale',
        bgSolid: 'Tinta unita',
        bgGradient: 'Sfumatura tra due colori',
        bgBackdrop: 'Immagine di sfondo del primo titolo consigliato (cambia a ogni email)',
        bgImage: 'Un\'immagine da un indirizzo web',
        headerColours: 'Colori dello sfondo',
        headerImageUrl: 'Indirizzo dell\'immagine (https://…)',
        headerShade: 'Scurisci l\'immagine perché il testo resti leggibile',
        headerPictureHelp: 'Alcune app di posta (Outlook su Windows, a volte Gmail con immagini allegate) non mostrano le immagini di sfondo: mostrano una tinta unita. L\'immagine da Jellyfin funziona meglio con l\'indirizzo pubblico impostato.',
        headerText: 'Colore del testo',
        textWhite: 'Bianco',
        textBlack: 'Nero',
        textCustom: 'Scegli…',
        headerTextColour: 'Colore del testo',
        detailsTitle: 'Dettagli di ogni titolo',
        showFacts: 'Anno, tipo, generi e durata',
        showRating: 'Voto',
        showReason: 'Perché è stato scelto',
        showTagline: 'Frase di lancio',
        showOverview: 'Trama',
        overviewLength: 'Lunghezza massima della trama, in caratteri',
        showButton: 'Pulsante "Apri in Jellyfin" (serve l\'indirizzo pubblico)',
        feedbackLinks: '"Non mi interessa" e "Già visto" sotto ogni titolo consigliato (serve l\'indirizzo pubblico)',
        feedbackLinksHelp: 'Chi riceve l\'email può rispondere senza accedere: quel titolo non gli viene più proposto, e un "Non mi interessa" conta anche per i consigli successivi.',
        showWatched: 'Sezione "Cosa hai guardato"',
        watchedCount: 'Quanti titoli visti mostrare',
        orderTitle: 'Ordine delle sezioni',
        moveUp: 'Sposta su',
        moveDown: 'Sposta giù',
        sectionNames: { watched: 'Cosa hai guardato', stats: 'In numeri', continue: 'Da finire', series: 'Le tue serie (Series Radar)', picks: 'Da vedere (i consigli)', themed: 'A tema (occasioni)', anniversaries: 'Anniversari' },
        textsTitle: 'I tuoi testi',
        textsHelp: 'Lascia vuoto per usare quelli predefiniti. Puoi usare {nome} (il nome dell\'utente), {periodo} (le date) e {numero} (quanti titoli).',
        customSubject: 'Oggetto',
        customHeading: 'Titolo in alto',
        greeting: 'Saluto sotto il titolo (es. Ciao {nome}!)',
        customFooter: 'Riga in fondo',
        save: 'Salva',
        preview: 'Anteprima',
        sendTest: 'Invia prova',
        emailPlaceholder: 'email@esempio.it',
        preparingPreview: 'Preparo l\'anteprima…',
        previewFailed: 'Anteprima non riuscita',
        checkLog: 'Controlla il log del server per i dettagli.',
        missingEmailTitle: 'Manca l\'email',
        missingEmail: 'Scrivi un indirizzo per questo utente.',
        sentTitle: 'Inviata',
        sent: 'Email di prova inviata a {0}.',
        sendFailed: 'Invio non riuscito',
        checkSmtp: 'Controlla le impostazioni SMTP e il log del server.',
        dayNames: ['domenica', 'lunedì', 'martedì', 'mercoledì', 'giovedì', 'venerdì', 'sabato'],
        monthNames: ['gennaio', 'febbraio', 'marzo', 'aprile', 'maggio', 'giugno', 'luglio', 'agosto', 'settembre', 'ottobre', 'novembre', 'dicembre'],
        formatDate: (dayName, day, monthName, time) => `${dayName} ${day} ${monthName} alle ${time}`
    }
};

function pickLanguage() {
    const lang = (document.documentElement.lang || navigator.language || 'en').toLowerCase();
    if (lang.startsWith('it')) { return 'it'; }
    return 'en';
}

const lang = pickLanguage();
const S = strings[lang];

function fmt(s, ...args) {
    return s.replace(/\{(\d+)\}/g, (_, i) => args[i]);
}

function escapeHtml(s) {
    return String(s || '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
}

// Translates the static texts of the page. Labels of inputs and selects are created by
// Jellyfin from the "label" attribute, so the generated <label> is updated too.
function translatePage(view) {
    view.querySelectorAll('[data-i18n]').forEach(el => {
        const text = S[el.dataset.i18n];
        if (text) { el.textContent = text; }
    });
    view.querySelectorAll('[data-i18n-label]').forEach(el => {
        const text = S[el.dataset.i18nLabel];
        if (!text) { return; }
        el.setAttribute('label', text);
        const label = view.querySelector(`label[for="${el.id}"]`);
        if (label) { label.textContent = text; }
    });
}

function pad(n) {
    return String(n).padStart(2, '0');
}

// Enums arrive as text ("Friday"); accept numbers too, just in case.
function enumName(value, names, fallback) {
    if (typeof value === 'number') { return names[value] || fallback; }
    return names.includes(value) ? value : fallback;
}

// Same rule as the server (Schedule.IsSendDay).
function isSendDay(d, frequency, dayIndex) {
    if (d.getDay() !== dayIndex) { return false; }
    const n = d.getDate();
    if (frequency === 'Monthly') { return n <= 7; }
    if (frequency === 'TwiceMonthly') { return n <= 7 || (n >= 15 && n <= 21); }
    return true;
}

// Uses the browser's clock: it matches the real send when the browser and server share a time zone.
function updateNextSend(view) {
    const frequency = view.querySelector('#Frequency').value;
    const dayIndex = days.indexOf(view.querySelector('#SendDay').value);
    const hour = parseInt(view.querySelector('#SendHour').value, 10) || 0;
    const now = new Date();
    const d = new Date(now.getFullYear(), now.getMonth(), now.getDate(), hour);
    for (let i = 0; i < 62; i++) {
        if (d > now && isSendDay(d, frequency, dayIndex)) {
            const when = S.formatDate(S.dayNames[d.getDay()], d.getDate(), S.monthNames[d.getMonth()], pad(hour) + ':00');
            view.querySelector('#wpNextSend').textContent = fmt(S.nextSend, when);
            return;
        }
        d.setDate(d.getDate() + 1);
    }
}

// Shows when the last scheduled email went out, and whether a missed one is about to go out.
function loadStatus(view) {
    const box = view.querySelector('#wpStatus');
    ApiClient.ajax({ type: 'GET', url: ApiClient.getUrl('WhatsNext/Status'), dataType: 'json' }).then(st => {
        const last = st.LastSentUtc || st.lastSentUtc;
        const overdue = st.Overdue ?? st.overdue;
        const radar = view.querySelector('#wpRadarState');
        if (radar) radar.textContent = (st.SeriesRadar ?? st.seriesRadar) ? S.radarOn : S.radarOff;
        let text;
        if (last) {
            const d = new Date(last);
            text = fmt(S.lastSent, S.formatDate(S.dayNames[d.getDay()], d.getDate(), S.monthNames[d.getMonth()], pad(d.getHours()) + ':' + pad(d.getMinutes())));
        } else {
            text = S.neverSent;
        }
        box.textContent = text + ' ' + (overdue ? S.overdue : S.catchUpHelp);
    }).catch(() => {
        box.textContent = S.catchUpHelp;
    });
}

function updateHistoryBox(view) {
    view.querySelector('#wpDaysBackBox').style.display = view.querySelector('#AutoHistory').checked ? 'none' : '';
}

function normId(id) {
    return String(id || '').replace(/-/g, '').toLowerCase();
}

function formatDate(iso) {
    const d = new Date(iso);
    return `${d.getDate()} ${S.monthNames[d.getMonth()]} ${d.getFullYear()}`;
}

function renderRecipients(view, users, recipients) {
    const byId = {};
    (recipients || []).forEach(r => { byId[normId(r.UserId)] = r; });
    view.querySelector('#wpRecipients').innerHTML = users.map(u => {
        const r = byId[normId(u.Id)] || {};
        const unsub = r.UnsubscribedUtc && !r.Enabled
            ? `<div class="fieldDescription" style="width:100%;margin:0 0 0 2.6em;">${escapeHtml(fmt(S.unsubscribed, formatDate(r.UnsubscribedUtc)))}</div>`
            : '';
        return `
<div class="wpRecipient" data-userid="${escapeHtml(u.Id)}" data-unsub="${escapeHtml(r.UnsubscribedUtc || '')}" style="padding:.6em 0;border-bottom:1px solid rgba(128,128,128,.25);">
  <div style="display:flex;flex-wrap:wrap;align-items:center;gap:.8em;">
    <label style="min-width:11em;"><input is="emby-checkbox" type="checkbox" class="wpEnabled" ${r.Enabled ? 'checked' : ''} /><span>${escapeHtml(u.Name)}</span></label>
    <input is="emby-input" type="email" class="wpEmail" placeholder="${escapeHtml(S.emailPlaceholder)}" value="${escapeHtml(r.Email)}" style="flex:1;min-width:14em;" />
    <button is="emby-button" type="button" class="raised wpPreview"><span>${escapeHtml(S.preview)}</span></button>
    <button is="emby-button" type="button" class="raised wpSend"><span>${escapeHtml(S.sendTest)}</span></button>
    ${unsub}
  </div>
  <div style="display:flex;flex-wrap:wrap;gap:.8em;margin:.5em 0 0 2.6em;">
    <input is="emby-input" type="text" class="wpTelegram wpCh-TelegramEnabled" placeholder="${escapeHtml(S.telegramChat)}" value="${escapeHtml(r.TelegramChatId)}" style="min-width:12em;" />
    <input is="emby-input" type="text" class="wpDiscord wpCh-DiscordEnabled" placeholder="${escapeHtml(S.discordWebhook)}" value="${escapeHtml(r.DiscordWebhook)}" style="flex:1;min-width:16em;" />
    <input is="emby-input" type="text" class="wpNtfy wpCh-NtfyEnabled" placeholder="${escapeHtml(S.ntfyTopic)}" value="${escapeHtml(r.NtfyTopic)}" style="min-width:10em;" />
  </div>
</div>`;
    }).join('');
}

function renderLibraries(view, folders, selected) {
    const chosen = new Set((selected || []).map(normId));
    const libs = (folders || []).filter(f => f.ItemId && videoLibraryTypes.includes(f.CollectionType));
    const box = view.querySelector('#wpLibraries');
    if (libs.length === 0) {
        box.innerHTML = `<div class="fieldDescription">${escapeHtml(S.noLibraries)}</div>`;
        return;
    }
    const typeNames = { movies: S.libMovies, tvshows: S.libShows, mixed: S.libMixed };
    box.innerHTML = libs.map(f => `
<div class="checkboxContainer" style="margin-bottom:.4em;">
  <label><input is="emby-checkbox" type="checkbox" class="wpLibrary" data-id="${escapeHtml(f.ItemId)}" ${chosen.has(normId(f.ItemId)) ? 'checked' : ''} />
  <span>${escapeHtml(f.Name)} <span style="opacity:.6;">· ${escapeHtml(typeNames[f.CollectionType] || S.libOther)}</span></span></label>
</div>`).join('');
}

function renderOrder(view, order) {
    const chosen = (order || []).map(x => String(x).toLowerCase()).filter(x => defaultOrder.includes(x));
    const all = [...new Set([...chosen, ...defaultOrder])];
    view.querySelector('#wpOrder').innerHTML = all.map(id => `
<div class="wpOrderRow" data-id="${id}" style="display:flex;align-items:center;gap:.6em;padding:.35em 0;border-bottom:1px solid rgba(128,128,128,.2);">
  <span style="flex:1;">${escapeHtml(S.sectionNames[id])}</span>
  <button is="emby-button" type="button" class="raised wpUp" title="${escapeHtml(S.moveUp)}"><span>↑</span></button>
  <button is="emby-button" type="button" class="raised wpDown" title="${escapeHtml(S.moveDown)}"><span>↓</span></button>
</div>`).join('');
}

function toggleBoxes(view) {
    const bg = view.querySelector('#HeaderBackground').value;
    const show = (sel, on) => { view.querySelector(sel).style.display = on ? '' : 'none'; };
    show('#wpKickerBox', view.querySelector('#ShowKicker').checked);
    show('#wpHeaderColours', bg === 'Solid' || bg === 'Gradient');
    show('#HeaderColor2', bg === 'Gradient');
    show('#wpHeaderImageBox', bg === 'Image');
    show('#wpHeaderShadeBox', bg === 'Image' || bg === 'Backdrop');
    show('#wpHeaderTextColourBox', view.querySelector('#HeaderText').value === 'Custom');
    view.querySelector('#wpOverviewBox').style.display = view.querySelector('#ShowOverview').checked ? '' : 'none';
    view.querySelector('#wpWatchedBox').style.display = view.querySelector('#ShowWatched').checked ? '' : 'none';
    view.querySelector('#wpContinueBox').style.display = view.querySelector('#ContinueWatching').checked ? '' : 'none';
    view.querySelector('#wpRadarBox').style.display = view.querySelector('#RadarSection').checked ? '' : 'none';
    view.querySelector('#wpAnniversaryBox').style.display = view.querySelector('#Anniversaries').checked ? '' : 'none';
    view.querySelector('#wpOccasionsBox').style.display = view.querySelector('#SeasonalPicks').checked ? '' : 'none';
    view.querySelector('#wpPlaylistBox').style.display = view.querySelector('#UpdatePlaylist').checked ? '' : 'none';
    [['TelegramEnabled', '#wpTelegramBox'], ['DiscordEnabled', '#wpDiscordBox'], ['NtfyEnabled', '#wpNtfyBox']].forEach(([field, box]) => {
        const on = view.querySelector('#' + field).checked;
        view.querySelector(box).style.display = on ? '' : 'none';
        view.querySelectorAll('.wpCh-' + field).forEach(el => { el.style.display = on ? '' : 'none'; });
    });
}

function renderBuiltInOccasions(view, disabled) {
    const off = new Set((disabled || []).map(x => String(x).toLowerCase()));
    view.querySelector('#wpOccasions').innerHTML = builtInOccasions.map(id => `
<div class="checkboxContainer" style="margin-bottom:.2em;">
  <label><input is="emby-checkbox" type="checkbox" class="wpOccasion" data-id="${id}" ${off.has(id) ? '' : 'checked'} /><span>${escapeHtml(S.occasionNames[id])}</span></label>
</div>`).join('');
}

function options(values, selected) {
    return values.map(([value, label]) => `<option value="${escapeHtml(value)}" ${String(value) === String(selected) ? 'selected' : ''}>${escapeHtml(label)}</option>`).join('');
}

function dayOptions(selected) {
    return options(Array.from({ length: 31 }, (_, i) => [i + 1, i + 1]), selected);
}

function monthOptions(selected) {
    return options(S.monthNames.map((m, i) => [i + 1, m]), selected);
}

// The field for the source's value: a list of collections, a list of genres, or a free keyword.
function valueField(source, value) {
    if (source === 'Collection') {
        const items = sources.collections.map(c => [c.Id, c.Name]);
        // The chosen one isn't in the list (deleted, or the list didn't load): keep it, or saving would pick another one
        if (value && !items.some(([id]) => normId(id) === normId(value))) { items.unshift([value, S.missingCollection]); }
        if (!items.length) { items.push(['', S.noCollections]); }
        return `<select is="emby-select" class="cValue" label="${escapeHtml(S.customCollection)}">${options(items, value)}</select>`;
    }
    if (source === 'Genre') {
        const names = sources.genres.map(g => g.Name);
        if (value && !names.includes(value)) { names.unshift(value); }
        return `<select is="emby-select" class="cValue" label="${escapeHtml(S.customGenre)}">${options(names.map(n => [n, n]), value)}</select>`;
    }
    return `<input is="emby-input" type="text" class="cValue" label="${escapeHtml(S.customTag)}" value="${escapeHtml(value)}" />`;
}

function customRow(o) {
    const now = new Date();
    o = Object.assign({ Name: '', Enabled: true, FromMonth: now.getMonth() + 1, FromDay: now.getDate(), ToMonth: now.getMonth() + 1, ToDay: now.getDate(), Source: 'Collection', Value: '', Intro: '' }, o || {});
    const source = enumName(o.Source, sourceValues, 'Collection');
    return `
<div class="wpCustomRow" style="border:1px solid rgba(128,128,128,.3);border-radius:8px;padding:.6em 1em;margin-bottom:1em;">
  <div style="display:flex;flex-wrap:wrap;gap:1em;align-items:center;">
    <label><input is="emby-checkbox" type="checkbox" class="cEnabled" ${o.Enabled !== false ? 'checked' : ''} /><span>${escapeHtml(S.customOn)}</span></label>
    <div class="inputContainer" style="flex:1;min-width:14em;margin:0;"><input is="emby-input" type="text" class="cName" label="${escapeHtml(S.customName)}" value="${escapeHtml(o.Name)}" /></div>
    <button is="emby-button" type="button" class="raised cRemove"><span>${escapeHtml(S.remove)}</span></button>
  </div>
  <div style="display:flex;flex-wrap:wrap;gap:1em;">
    <div class="selectContainer" style="min-width:5em;"><select is="emby-select" class="cFromDay" label="${escapeHtml(S.customFrom)}">${dayOptions(o.FromDay)}</select></div>
    <div class="selectContainer" style="min-width:9em;"><select is="emby-select" class="cFromMonth" label="&nbsp;">${monthOptions(o.FromMonth)}</select></div>
    <div class="selectContainer" style="min-width:5em;"><select is="emby-select" class="cToDay" label="${escapeHtml(S.customTo)}">${dayOptions(o.ToDay)}</select></div>
    <div class="selectContainer" style="min-width:9em;"><select is="emby-select" class="cToMonth" label="&nbsp;">${monthOptions(o.ToMonth)}</select></div>
  </div>
  <div style="display:flex;flex-wrap:wrap;gap:1em;">
    <div class="selectContainer" style="min-width:12em;"><select is="emby-select" class="cSource" label="${escapeHtml(S.customSource)}">${options([['Collection', S.srcCollection], ['Genre', S.srcGenre], ['Tag', S.srcTag]], source)}</select></div>
    <div class="selectContainer cValueBox" style="flex:1;min-width:14em;">${valueField(source, o.Value)}</div>
  </div>
  <div class="inputContainer" style="margin-bottom:0;"><input is="emby-input" type="text" class="cIntro" label="${escapeHtml(S.customIntro)}" value="${escapeHtml(o.Intro)}" /></div>
</div>`;
}

function renderCustomOccasions(view, list) {
    view.querySelector('#wpCustom').innerHTML = (list || []).map(customRow).join('');
}

function readCustomOccasions(view) {
    return Array.from(view.querySelectorAll('.wpCustomRow')).map(row => ({
        Name: row.querySelector('.cName').value.trim(),
        Enabled: row.querySelector('.cEnabled').checked,
        FromDay: parseInt(row.querySelector('.cFromDay').value, 10) || 1,
        FromMonth: parseInt(row.querySelector('.cFromMonth').value, 10) || 1,
        ToDay: parseInt(row.querySelector('.cToDay').value, 10) || 1,
        ToMonth: parseInt(row.querySelector('.cToMonth').value, 10) || 1,
        Source: row.querySelector('.cSource').value,
        Value: (row.querySelector('.cValue') || {}).value || '',
        Intro: row.querySelector('.cIntro').value.trim()
    })).filter(o => o.Name);
}

// reef:channels (the same lines in the settings of every plugin with notifications: scripts/check_page.py compares them)
var REEF_PLUGINS = { 'Health Check': 'de0d1472-fc09-4d48-b424-332b0ed67fe9', 'Series Radar': 'b92bdf52-86ab-4bb3-9098-7d99cfebb808', 'What\u2019s Next': 'b4ae6f9e-d438-4dd3-8150-4de92132b06d', 'Scribe': '5f4a5630-6733-4461-b0be-19a821c2a6f8' };
var REEF_CHANNELS = ['TelegramBotToken', 'TelegramChatId', 'DiscordWebhook', 'NtfyServer', 'NtfyTopic', 'NtfyToken'];
// The channels in a plugin's settings, whichever way it keeps them.
function reefChannels(c) {
    var r = {}, id = function (x) { return String(x || '').replace(/-/g, '').toLowerCase(); }, me = id(ApiClient.getCurrentUserId());
    REEF_CHANNELS.forEach(function (k) { r[k] = c[k] || ''; });
    // Health Check before 1.0.16: one address, and what it is.
    if (c.WebhookFormat === 'discord' && !r.DiscordWebhook) r.DiscordWebhook = c.WebhookUrl || '';
    var ntfy = c.WebhookFormat === 'ntfy' && !r.NtfyTopic && /^(https?:\/\/.+)\/([^\/?#]+)$/.exec(c.WebhookUrl || '');
    if (ntfy) { r.NtfyServer = ntfy[1]; r.NtfyTopic = ntfy[2]; }
    // What's Next has a destination for each person: only the one of who is here now, never someone else's.
    (c.Recipients || []).filter(function (p) { return id(p.UserId) === me; }).forEach(function (p) {
        ['TelegramChatId', 'DiscordWebhook', 'NtfyTopic'].forEach(function (k) { r[k] = r[k] || p[k] || ''; });
    });
    return r;
}
// The button that copies the channels from another plugin: asks which one when there are several.
function reefCopy(button, out, mine, text, fill) {
    button.addEventListener('click', function () {
        out.textContent = '';
        Promise.all(Object.keys(REEF_PLUGINS).filter(function (n) { return REEF_PLUGINS[n] !== mine; }).map(function (n) {
            return ApiClient.getPluginConfiguration(REEF_PLUGINS[n]).then(function (c) { return { name: n, channels: reefChannels(c || {}) }; }, function () { return null; });
        })).then(function (all) {
            var found = all.filter(function (x) { return x && (x.channels.TelegramBotToken || x.channels.DiscordWebhook || x.channels.NtfyTopic); });
            var take = function (x) { fill(x.channels); out.textContent = text('copyDone', { p: x.name }); };
            if (!found.length) out.textContent = text('copyNone');
            else if (found.length === 1) take(found[0]);
            else {
                out.textContent = text('copyPick') + ' ';
                found.forEach(function (x) {
                    var b = document.createElement('button');
                    b.type = 'button'; b.className = button.className; b.style.marginLeft = '6px'; b.textContent = x.name;
                    b.addEventListener('click', function () { take(x); });
                    out.appendChild(b);
                });
            }
        });
    });
}
// /reef:channels

function readForm(view, config) {
    textFields.forEach(f => { config[f] = view.querySelector('#' + f).value.trim(); });
    numberFields.forEach(f => { config[f] = parseInt(view.querySelector('#' + f).value, 10) || 0; });
    config.SmtpUseTls = view.querySelector('#SmtpUseTls').checked;
    config.AutoHistory = view.querySelector('#AutoHistory').checked;
    checkFields.forEach(f => { config[f] = view.querySelector('#' + f).checked; });
    config.Stats = view.querySelector('#Stats').value;
    Object.keys(selectFields).forEach(f => { config[f] = view.querySelector('#' + f).value; });
    Object.entries(colourFields).forEach(([f, d]) => { config[f] = view.querySelector('#' + f).value || d; });
    config.HeaderCentered = view.querySelector('#HeaderCentered').checked;
    config.SectionOrder = Array.from(view.querySelectorAll('.wpOrderRow')).map(r => r.dataset.id);
    config.DisabledOccasions = Array.from(view.querySelectorAll('.wpOccasion'))
        .filter(cb => !cb.checked)
        .map(cb => cb.dataset.id);
    config.CustomOccasions = readCustomOccasions(view);
    config.EmailLanguage = view.querySelector('#EmailLanguage').value;
    config.Frequency = view.querySelector('#Frequency').value;
    config.SendDay = view.querySelector('#SendDay').value;
    config.SendHour = parseInt(view.querySelector('#SendHour').value, 10) || 0;
    // A list that didn't load says nothing about what was chosen: leave the setting as it is
    if (view.querySelector('.wpLibrary')) {
        config.LibraryIds = Array.from(view.querySelectorAll('.wpLibrary'))
            .filter(cb => cb.checked)
            .map(cb => cb.dataset.id);
    }
    channelFields.forEach(f => { config[f] = view.querySelector('#' + f).checked; });
    // Who unsubscribed while this page was open stays unsubscribed
    const left = {};
    (config.Recipients || []).forEach(r => { if (!r.Enabled && r.UnsubscribedUtc) { left[normId(r.UserId)] = r.UnsubscribedUtc; } });
    config.Recipients = Array.from(view.querySelectorAll('.wpRecipient')).map(row => {
        const since = left[normId(row.dataset.userid)];
        if (since && since !== row.dataset.unsub) {
            row.dataset.unsub = since;
            row.querySelector('.wpEnabled').checked = false;
        }
        const enabled = row.querySelector('.wpEnabled').checked;
        return {
            UserId: row.dataset.userid,
            Email: row.querySelector('.wpEmail').value.trim(),
            Enabled: enabled,
            TelegramChatId: row.querySelector('.wpTelegram').value.trim(),
            DiscordWebhook: row.querySelector('.wpDiscord').value.trim(),
            NtfyTopic: row.querySelector('.wpNtfy').value.trim(),
            // Ticking the user again means they are back: forget the unsubscription
            UnsubscribedUtc: enabled ? null : (row.dataset.unsub || null)
        };
    });
    return config;
}

function load(view) {
    view.dataset.loaded = '';
    Dashboard.showLoadingMsg();
    Promise.all([
        ApiClient.getPluginConfiguration(pluginId),
        ApiClient.getUsers(),
        ApiClient.getVirtualFolders().catch(() => []),
        ApiClient.getItems(ApiClient.getCurrentUserId(), { IncludeItemTypes: 'BoxSet', Recursive: true, SortBy: 'SortName' }).catch(() => ({ Items: [] })),
        ApiClient.getGenres(ApiClient.getCurrentUserId(), { IncludeItemTypes: 'Movie,Series', Recursive: true, SortBy: 'SortName' }).catch(() => ({ Items: [] }))
    ]).then(([config, users, folders, collections, genres]) => {
        textFields.forEach(f => { view.querySelector('#' + f).value = config[f] || ''; });
        numberFields.forEach(f => { view.querySelector('#' + f).value = config[f]; });
        view.querySelector('#SmtpUseTls').checked = !!config.SmtpUseTls;
        view.querySelector('#AutoHistory').checked = config.AutoHistory !== false;
        checkFields.forEach(f => { view.querySelector('#' + f).checked = config[f] !== false; });
        channelFields.forEach(f => { view.querySelector('#' + f).checked = !!config[f]; });
        view.querySelector('#Stats').value = enumName(config.Stats, statsValues, 'Monthly');
        Object.entries(selectFields).forEach(([f, values]) => { view.querySelector('#' + f).value = enumName(config[f], values, values[0]); });
        Object.entries(colourFields).forEach(([f, d]) => { view.querySelector('#' + f).value = /^#[0-9a-fA-F]{6}$/.test(config[f] || '') ? config[f] : d; });
        view.querySelector('#HeaderCentered').checked = !!config.HeaderCentered;
        renderOrder(view, config.SectionOrder);
        sources.collections = (collections && collections.Items) || [];
        sources.genres = (genres && genres.Items) || [];
        renderBuiltInOccasions(view, config.DisabledOccasions);
        renderCustomOccasions(view, config.CustomOccasions);
        toggleBoxes(view);
        view.querySelector('#EmailLanguage').value = config.EmailLanguage === 'it' ? 'it' : 'en';
        view.querySelector('#Frequency').value = enumName(config.Frequency, frequencies, 'Weekly');
        view.querySelector('#SendDay').value = enumName(config.SendDay, days, 'Friday');
        view.querySelector('#SendHour').value = String(config.SendHour ?? 9);
        updateNextSend(view);
        updateHistoryBox(view);
        renderRecipients(view, users, config.Recipients);
        toggleBoxes(view);
        renderLibraries(view, folders, config.LibraryIds);
        loadStatus(view);
        view.dataset.loaded = 'yes';
        Dashboard.hideLoadingMsg();
    }).catch(() => {
        Dashboard.hideLoadingMsg();
        Dashboard.alert(S.notLoaded);
    });
}

function save(view, quiet) {
    // Never write an empty form over the saved settings
    if (view.dataset.loaded !== 'yes') {
        Dashboard.alert(S.notLoaded);
        return Promise.reject(new Error('not loaded'));
    }
    Dashboard.showLoadingMsg();
    return ApiClient.getPluginConfiguration(pluginId).then(config => {
        return ApiClient.updatePluginConfiguration(pluginId, readForm(view, config)).then(result => {
            if (quiet) {
                Dashboard.hideLoadingMsg();
            } else {
                Dashboard.processPluginConfigurationUpdateResult(result);
            }
        });
    });
}

function preview(view, userId) {
    const win = window.open('', '_blank');
    if (win) {
        win.document.write(`<p style="font-family:sans-serif;padding:2em;">${escapeHtml(S.preparingPreview)}</p>`);
    }
    save(view, true).then(() => {
        Dashboard.showLoadingMsg();
        return ApiClient.ajax({ type: 'GET', url: ApiClient.getUrl('WhatsNext/Preview/' + userId), dataType: 'text' });
    }).then(html => {
        Dashboard.hideLoadingMsg();
        if (win) {
            win.document.open();
            win.document.write(html);
            win.document.close();
        }
    }).catch(() => {
        Dashboard.hideLoadingMsg();
        if (win) { win.close(); }
        Dashboard.alert({ title: S.previewFailed, message: S.checkLog });
    });
}

function sendTest(view, row) {
    const on = f => view.querySelector('#' + f).checked;
    const filled = cls => row.querySelector(cls).value.trim() !== '';
    const hasChannel = filled('.wpEmail')
        || (on('TelegramEnabled') && filled('.wpTelegram'))
        || (on('DiscordEnabled') && filled('.wpDiscord'))
        || (on('NtfyEnabled') && filled('.wpNtfy'));
    if (!hasChannel) {
        Dashboard.alert({ title: S.noChannelTitle, message: S.noChannel });
        return;
    }
    save(view, true).then(() => {
        Dashboard.showLoadingMsg();
        return ApiClient.ajax({
            type: 'POST',
            url: ApiClient.getUrl('WhatsNext/Send/' + row.dataset.userid),
            dataType: 'json'
        });
    }).then(res => {
        Dashboard.hideLoadingMsg();
        const sent = (res && (res.Sent || res.sent)) || [];
        const failed = (res && (res.Failed || res.failed)) || [];
        let message = fmt(S.sentOn, sent.join(', '));
        if (failed.length) { message += '\n' + fmt(S.failedOn, failed.join(' · ')); }
        Dashboard.alert({ title: S.sentTitle, message: message });
    }).catch(err => {
        Dashboard.hideLoadingMsg();
        const show = msg => Dashboard.alert({ title: S.sendFailed, message: msg || S.checkSmtp });
        if (err && typeof err.text === 'function') {
            err.text().then(show, () => show());
        } else {
            show();
        }
    });
}

export default function (view) {
    // Day and hour options, in the page's language (Monday first)
    const daySelect = view.querySelector('#SendDay');
    daySelect.innerHTML = [1, 2, 3, 4, 5, 6, 0]
        .map(i => `<option value="${days[i]}">${escapeHtml(S.dayNames[i].charAt(0).toUpperCase() + S.dayNames[i].slice(1))}</option>`)
        .join('');
    view.querySelector('#SendHour').innerHTML = Array.from({ length: 24 }, (_, h) => `<option value="${h}">${pad(h)}:00</option>`).join('');
    translatePage(view);

    ['#Frequency', '#SendDay', '#SendHour'].forEach(id => view.querySelector(id).addEventListener('change', () => updateNextSend(view)));
    view.querySelector('#AutoHistory').addEventListener('change', () => updateHistoryBox(view));
    ['#ShowKicker', '#HeaderBackground', '#HeaderText', '#ContinueWatching', '#RadarSection', '#Anniversaries', '#SeasonalPicks', '#UpdatePlaylist', '#TelegramEnabled', '#DiscordEnabled', '#NtfyEnabled', '#ShowOverview', '#ShowWatched']
        .forEach(id => view.querySelector(id).addEventListener('change', () => toggleBoxes(view)));

    // Order of the sections: move a row up or down
    view.querySelector('#wpOrder').addEventListener('click', e => {
        const btn = e.target.closest('button');
        if (!btn) { return; }
        const row = btn.closest('.wpOrderRow');
        if (btn.classList.contains('wpUp') && row.previousElementSibling) {
            row.parentNode.insertBefore(row, row.previousElementSibling);
        } else if (btn.classList.contains('wpDown') && row.nextElementSibling) {
            row.parentNode.insertBefore(row.nextElementSibling, row);
        }
    });

    // Custom occasions: add, remove, and switch the value field when the source changes
    view.querySelector('#wpAddCustom').addEventListener('click', () => {
        view.querySelector('#wpCustom').insertAdjacentHTML('beforeend', customRow());
    });
    view.querySelector('#wpCustom').addEventListener('click', e => {
        const btn = e.target.closest('.cRemove');
        if (btn) { btn.closest('.wpCustomRow').remove(); }
    });
    view.querySelector('#wpCustom').addEventListener('change', e => {
        if (e.target.classList.contains('cSource')) {
            e.target.closest('.wpCustomRow').querySelector('.cValueBox').innerHTML = valueField(e.target.value, '');
        }
    });

    // The bot and the ntfy server are for everyone; the chat, the webhook and the topic go to who is here now
    reefCopy(view.querySelector('#wpCopy'), view.querySelector('#wpCopyOut'), pluginId, (k, vars) => fmt(S[k], vars && vars.p), c => {
        [['TelegramBotToken', 'TelegramEnabled'], ['DiscordWebhook', 'DiscordEnabled'], ['NtfyTopic', 'NtfyEnabled']].forEach(([has, on]) => { if (c[has]) { view.querySelector('#' + on).checked = true; } });
        ['TelegramBotToken', 'NtfyServer', 'NtfyToken'].forEach(f => { if (c[f]) { view.querySelector('#' + f).value = c[f]; } });
        const row = Array.from(view.querySelectorAll('.wpRecipient')).find(r => normId(r.dataset.userid) === normId(ApiClient.getCurrentUserId()));
        if (row) {
            [['.wpTelegram', 'TelegramChatId'], ['.wpDiscord', 'DiscordWebhook'], ['.wpNtfy', 'NtfyTopic']].forEach(([sel, f]) => { if (c[f] && !row.querySelector(sel).value) { row.querySelector(sel).value = c[f]; } });
        }
        toggleBoxes(view);
    });

    view.addEventListener('viewshow', () => load(view));

    view.querySelector('#watchPicksForm').addEventListener('submit', e => {
        e.preventDefault();
        save(view, false).catch(() => {
            Dashboard.hideLoadingMsg();
            if (view.dataset.loaded === 'yes') { Dashboard.alert(S.notSaved); }
        });
        return false;
    });

    view.querySelector('#wpRecipients').addEventListener('click', e => {
        const btn = e.target.closest('button');
        if (!btn) { return; }
        const row = btn.closest('.wpRecipient');
        if (btn.classList.contains('wpPreview')) {
            preview(view, row.dataset.userid);
        } else if (btn.classList.contains('wpSend')) {
            sendTest(view, row);
        }
    });
}
