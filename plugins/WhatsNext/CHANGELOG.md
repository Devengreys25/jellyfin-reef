# Changelog

## 2.6.6.0

- When settings can't be saved, the page now says so. Before, it seemed to have worked.
  Se le impostazioni non si salvano, la pagina ora lo dice. Prima sembrava che fosse andato tutto bene.

## 2.6.5.0

- Sagas whose titles differ (Casino Royale and Skyfall) are recognised: "At most one film per saga" and "Don't recommend sequels or other films of a saga already started" worked only when the titles were alike.
  Le saghe con titoli diversi (Casino Royale e Skyfall) vengono riconosciute: «Al massimo un film per saga» e «Non consigliare seguiti o altri film di una saga già iniziata» funzionavano solo quando i titoli si somigliavano.
- A film or series that is in two libraries (HD and 4K) is suggested only once, and never when you have already watched the other copy.
  Un film o una serie presente in due librerie (HD e 4K) viene consigliato una volta sola, e mai se ne hai già visto l'altra copia.
- Series with their seasons on two disks or folders are counted as one, in the tastes, in the numbers and among those to continue.
  Le serie con le stagioni su due dischi o cartelle sono contate come una sola, nei gusti, nei numeri e tra quelle da continuare.
- A file with two episodes that you have watched no longer brings the second one back among those just out.
  Un file con due episodi che hai già visto non fa più ricomparire il secondo tra quelli appena usciti.
- In the playlist a series starts from its first episode, not from a special.
  Nella playlist una serie parte dal primo episodio, non da uno speciale.

## 2.6.4.0

- When the email arrives but Telegram, Discord or ntfy doesn't (or the other way round), the missing one is tried again every hour, with the same titles. The channels that worked don't get it twice.
  Quando l'email arriva ma Telegram, Discord o ntfy no (o viceversa), quello che manca viene ritentato ogni ora, con gli stessi titoli. I canali che hanno funzionato non lo ricevono due volte.
- Changing the day or the hour less than an hour after a send could put the next one off by a day. Not any more.
  Cambiare il giorno o l'ora meno di un'ora dopo un invio poteva far slittare di un giorno quello successivo. Ora non succede più.
- "Copy the channels from another plugin": takes them from Health Check, Series Radar or Scribe. The bot and the ntfy server are for everyone; the chat, the webhook and the topic go only to your own row.
  «Copia i canali da un altro plugin»: li prende da Health Check, Series Radar o Scribe. Il bot e il server ntfy valgono per tutti; la chat, il webhook e l'argomento vanno solo nella tua riga.
- When a user is deleted from Jellyfin, their address, the titles suggested to them and what they said about them go too.
  Quando un utente viene eliminato da Jellyfin, vengono cancellati anche il suo indirizzo, i titoli che gli erano stati consigliati e quello che ne aveva detto.
- Installing from source (install.sh) sets the right version.
  L'installazione dai sorgenti (install.sh) mette la versione giusta.
- "Your series" no longer announces as new an episode you have already watched, in series numbered straight through (many anime) or whose metadata is locked in Jellyfin. When Series Radar can't tell whether an episode is there, nothing is said.
  «Le tue serie» non annuncia più come nuovo un episodio che hai già visto, nelle serie numerate di seguito (tanti anime) o con i metadati bloccati in Jellyfin. Quando Series Radar non sa dire se un episodio c'è, non dice nulla.
- A title marked "Not interested" could still turn up in the section for a holiday or an occasion of yours. Not any more; one marked "Already seen" is offered there as a rewatch.
  Un titolo segnato «Non mi interessa» poteva ancora comparire nella sezione di una festa o di una tua occasione. Ora no; uno segnato «Già visto» lì viene proposto come da rivedere.
- With a fixed number of days of history, the month in numbers and the year in review were repeated in every email. Now they come once, in the first email of the month or of the year.
  Con un numero fisso di giorni di storia, il mese in numeri e il riepilogo dell'anno si ripetevano in ogni email. Ora arrivano una volta sola, nella prima email del mese o dell'anno.
- "1 episodes" in the most watched series is now "1 episode".
  «1 episodi» nelle serie più viste ora è «1 episodio».

## 2.6.3.0

- Port 465 works too: some providers (Libero, Virgilio and Tiscali among them) offer only that one. It is encrypted from the start; just write 465 as the port.
  Funziona anche la porta 465: alcuni provider (tra cui Libero, Virgilio e Tiscali) offrono solo quella. È cifrata dall'inizio; basta scrivere 465 come porta.
- New: "Not interested" and "Already seen" under each title of the email. One tap, no sign-in, with Undo: that title isn't suggested to that person again, and a "Not interested" also counts for the next picks. They need the public address of Jellyfin and can be turned off.
  Nuovo: «Non mi interessa» e «Già visto» sotto ogni titolo dell'email. Un tocco, senza accedere, con Annulla: quel titolo non viene più proposto a quella persona, e un «Non mi interessa» conta anche per i consigli successivi. Serve l'indirizzo pubblico di Jellyfin e si possono spegnere.
- A power cut while What's Next writes its files no longer makes it forget what it had already suggested, or send the same email again.
  Se manca la corrente mentre What's Next scrive i suoi file, non dimentica più cosa aveva già consigliato e non rimanda la stessa email.

## 2.6.2.0

- When the email reaches some people and not others, What's Next tries again every hour (six tries in all), only for who got nothing. Before, they had to wait for the next one.
  Se l'email arriva ad alcuni e non ad altri, What's Next riprova ogni ora (sei tentativi in tutto), solo per chi non ha ricevuto nulla. Prima dovevano aspettare la volta dopo.
- A mail server, Telegram, Discord or ntfy that doesn't answer no longer stops the send for the people who come after, and no longer makes the ones before get it twice.
  Un server di posta, Telegram, Discord o ntfy che non risponde non ferma più l'invio per chi viene dopo, e non lo fa arrivare due volte a chi viene prima.
- Long messages on ntfy are shortened to its limit, instead of arriving as a file to open.
  I messaggi lunghi su ntfy vengono accorciati al suo limite, invece di arrivare come file da aprire.
- Saving the settings no longer signs up again who unsubscribed while the page was open, and no longer changes the libraries or the collection of an occasion when their lists don't load.
  Salvare le impostazioni non iscrive più di nuovo chi si è cancellato mentre la pagina era aperta, e non cambia più le librerie o la collezione di un'occasione quando i loro elenchi non si caricano.

## Licence change

From the next version What's Next is under the MIT licence, like the rest of Reef. Versions already published stay under GPL-3.0.
Dalla prossima versione What's Next ha la licenza MIT, come il resto di Reef. Le versioni già pubblicate restano GPL-3.0.

## 2.6.1.0

- With **Popcorn Match** installed, the smart picks use your swipes: a like counts as a title you enjoyed, a no as
  one you don't want, and a title you liked but haven't watched yet can come back as a pick ("You liked it in Popcorn
  Match"). It can be turned off in *Content*.
- What's Next now lives in the [Reef](https://github.com/Devengreys25/jellyfin-reef) repository,
  with the other plugins: one address in Jellyfin for all of them.

## 2.6.0.0

- **Your series**, a new section from the **Series Radar** plugin (when it is installed): new episodes of the series
  each user watches, "ready to watch" or "not in your library yet", and the next episode or season coming, with the
  streaming service (e.g. "Season 3 from 14 January · Apple TV+"). Only the series the user watches or marked as
  favourite; how many and how many days ahead in the settings. Also in Telegram, Discord and ntfy, and it can be moved
  like the other sections.
- **Smart recommendations**, a new way to choose the titles (on by default, *Content → How to choose the titles*):
  - each user's **taste** comes from everything they watched, not just the last week: recent views, rewatches,
    favourites and series followed for many episodes count more; titles marked "don't like" and films dropped early
    count against;
  - every unwatched film and series in the chosen libraries is matched with that taste by **genre, keywords,
    director, writers, main actors, studio and decade**; rare traits weigh more than common ones, so "Cyberpunk" says
    more than "Drama";
  - it adds what **viewers with similar taste on this server** watched (no names shown), Jellyfin's similar titles
    of the latest views, the rating and titles **just added** to the library;
  - the list is kept **varied**, so it doesn't hold six films of the same kind;
  - new reasons under each title: "Science Fiction and Thriller, genres you watch a lot", "Written by …",
    "Watched by people on this server with taste like yours", "Just added to your library".
- It works even for a user who watched nothing in the period: their whole history is used.
- The previous way is still there as *Classic*.

## 2.5.1.0

- The inbox no longer shows the subject twice: next to it, mail apps now show the first titles recommended
  ("Picked for you: …").
- No more emoji: none in the subject, and none in ntfy notifications.

## 2.5.0.0

- A film left halfway is no longer recommended: it only shows up in "Pick up where you left off". Films and series
  started count as seen for sagas too.
- At most one film per saga in each email (e.g. "Paddington" but not also "Paddington 2"). For a saga not started
  yet, the first film is the one suggested. It can be turned off in the settings.
- Top of the email in the settings: the small line above the title (your text, or hidden), the dates (shown or
  hidden), centred or left text, text colour (white, black or your choice) and background: a shade of the main colour,
  one colour, a shade between two colours, the background picture of the first title recommended, or a picture from a
  web address, darkened so the text stays readable.

## 2.4.0.0

- The email adapts to phones: no more narrow text column next to the poster.
- No more attachments: with the public address of Jellyfin set, posters are loaded from the server. When they are
  attached, they are named after the title instead of "noname".
- Look of the email in the settings: cards or compact list; light, dark or automatic theme (follows dark mode);
  main colour; posters from the server, attached or none; which details each title shows (year, genres and length,
  rating, reason, tagline, plot and its length, "Open in Jellyfin" button); the "What you watched" section and its length.
- Your texts: subject, title, a greeting and a footer line, with {name}, {range} and {count}.
- Sections in the order you choose, for the email and for Telegram, Discord and ntfy.
- Sagas are recognised by title too when the metadata has no TMDB collection (e.g. "… Part 1" and "…: Part 3").

## 2.3.0.0

- Playlist: at every send, each user's playlist ("What's Next", or a name you choose) is filled with the titles just
  recommended, so they are ready in the Jellyfin apps. A series goes in as its first unwatched episode.
- Unsubscribe: every email has an unsubscribe link and supports the one-click "Unsubscribe" button of Gmail and other
  mail apps (it needs the public address of Jellyfin). The recipient is switched off and you get an email about it.
- Telegram, Discord and ntfy: the picks can also be sent there, besides email or instead of it. Each channel is switched
  on in the settings, and each recipient gets their own destination. "Send test" tries every channel of a recipient.

## 2.2.0.0

- Sequels, prequels and other films of a saga the user has already started are no longer recommended
  (sagas come from the TMDB collection in the metadata). It can be turned off in the settings.
- Themed picks: when a holiday or a film day comes before the next email, a section with up to 3 titles for it
  is added. Christmas, Halloween and Valentine's Day (found by TMDB keywords); Star Wars Day, Back to the Future Day,
  Groundhog Day, Back to Hogwarts, Hobbit Day and Ghostbusters Day (found by TMDB saga). Unseen titles come first,
  seen ones are offered as a rewatch. It can be turned off in the settings.
- Each built-in occasion can be switched off, and you can add your own occasions in the settings: a name, the days,
  and where the titles come from (one of your collections, a genre or a TMDB keyword).
- New section "To finish": films started and series with a next episode, left for a few days (how many titles and
  after how many days can be set).
- New "in numbers" summary: films, episodes, hours, favourite genres and most watched series. Once a month by default
  (in the first email of the month, for the month before), in every email, or never; plus a year in review in the
  first email of January.
- New section "Anniversaries": films in your library that turn 10, 20, 25, 30… years before the next email.

## 2.1.0.0

- A missed email is no longer lost: if the server is off (or Jellyfin is stopped) at the scheduled time,
  the email goes out when Jellyfin starts again. After a long time off, only one email is sent.
- If the next regular email is less than 12 hours away, a missed one is skipped and the next one covers the whole period.
- If sending fails (for example the mail server can't be reached), it is retried every hour until it works.
- The email covers the time since the last one actually sent.
- The settings page shows when the last email went out.
- The task in Scheduled Tasks no longer has a trigger of its own: the plugin starts it on schedule.
  Running it by hand still sends right away.

## 2.0.0.0

First public release, under the new name **What's Next** (previously "Newsletter settimanale", Italian only).

- English and Italian: the settings page follows the dashboard language, the emails use the language you choose.
- Choose which libraries recommendations come from.
- Send every week, twice a month or once a month, on the day and at the time you choose; the next date is shown.
- The period covered runs from the previous email, and the subject adapts ("Your week", "Your month"…).
- Half-watched series are no longer recommended.
- Removed the Wikipedia trivia: the plugin no longer contacts any external service.
- Settings and history are carried over from "Newsletter settimanale".
- A picture for the plugin catalog.
