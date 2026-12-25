# Changelog

## 1.0.13

- La pagina dice quando qualcosa non riesce: impostazioni non salvate, serie o calendario non letti, un aggiornamento che non parte. Prima restava ferma senza spiegare niente.
  The page says when something doesn't work: settings not saved, series or calendar not read, an update that doesn't start. Before, it just stood there.
- Se Jellyfin non risponde mentre la pagina delle impostazioni si apre, «Salva» non scrive più i campi vuoti sopra le impostazioni che avevi: ti chiede di ricaricare la pagina.
  When Jellyfin doesn't answer while the settings page opens, "Save" no longer writes the empty fields over the settings you had: it asks you to reload the page.

## 1.0.12

- Una serie con le stagioni su due dischi o cartelle compare una volta sola, come in Jellyfin, con gli episodi di tutte e due le parti. Prima erano due serie, ognuna con gli episodi dell'altra tra i mancanti. Le scelte fatte restano.
  A series with its seasons on two disks or folders appears once, as in Jellyfin, with the episodes of both parts. Before, it was two series, each with the other's episodes among the missing ones. The choices you made stay.

## 1.0.11

- «Copia i canali da un altro plugin»: prende Telegram, Discord e ntfy da Health Check, What's Next o Scribe, senza riscriverli.
  "Copy the channels from another plugin": takes Telegram, Discord and ntfy from Health Check, What's Next or Scribe, without typing them again.
- Con più canali di notifica, se uno non funziona gli altri non ricevono più le stesse novità a ogni aggiornamento. Quello che non funziona le riceve quando torna a posto.
  With several notification channels, when one doesn't work the others no longer get the same news at every update. The one that doesn't work gets them when it is back.
- Le serie numerate di seguito passano a What's Next anche i numeri che vedi in Jellyfin.
  Series numbered straight through now give What's Next the numbers you see in Jellyfin too.
- Togliere una libreria e aggiungerla di nuovo non fa più perdere quello che avevi scelto per le sue serie: seguite o ignorate, da quale stagione, il collegamento a TVmaze fatto a mano. Resta per tre mesi. Con la 1.0.10 andava perso in meno di un minuto.
  Removing a library and adding it again no longer loses what you chose for its series: followed or ignored, from which season, a TVmaze link made by hand. It is kept for three months. With 1.0.10 it was lost in less than a minute.
- Calendario del telefono: ogni profilo abilitato ha il suo indirizzo, che mostra solo le serie che vede in Jellyfin e smette di funzionare quando lo disabiliti. Chi si era già iscritto con l'indirizzo comune continua a vederle tutte finché un amministratore non preme «Nuovo indirizzo».
  Phone calendar: each enabled profile has its own address, which shows only the series they see in Jellyfin and stops working when you disable them. Those already subscribed with the shared address go on seeing them all until an administrator presses "New address".
- «Dalla stagione» elenca anche le stagioni numerate per anno, come fanno certi programmi.
  "From season" also lists seasons numbered by year, as some shows do.

## 1.0.10

- Un episodio che aggiungi alla libreria smette di risultare mancante nel giro di un minuto, senza aspettare l'aggiornamento; lo stesso se lo togli. Vale anche per l'email di What's Next.
  An episode you add to the library stops being missing within a minute, without waiting for the update; the same if you remove it. It holds for What's Next's email too.
- Nuovo: notifiche su Telegram, Discord o ntfy. Dopo ogni aggiornamento, un solo messaggio: gli episodi usciti che non hai, le stagioni annunciate o con una data nuova, le serie concluse. Scegli tu quali, e c'è un messaggio di prova.
  New: notifications on Telegram, Discord or ntfy. After each update, a single message: episodes out that you don't have, seasons announced or with a new date, series that ended. You choose which, and there is a test message.
- Gli episodi aggiunti a una serie con i metadati bloccati in Jellyfin restavano mancanti per sempre: Jellyfin non dà loro un numero. Ora viene letto dal nome del file.
  Episodes added to a series whose metadata is locked in Jellyfin stayed missing for good: Jellyfin gives them no number. It is now read from the file name.
- Le serie numerate di seguito, come tanti anime (la stagione 2 che parte dall'episodio 13, o una sola stagione lunga), vengono confrontate in base al posto degli episodi. Prima risultava mancante tutto quello dopo la prima stagione.
  Series numbered straight through, as many anime are (season 2 starting at episode 13, or a single long season), are compared by the place of their episodes. Before, everything past the first season looked missing.
- Quando i numeri dei tuoi episodi non esistono su TVmaze, la serie è segnata «Numerazione diversa» e va tra quelle da verificare, invece di mostrare un elenco di mancanti sbagliato.
  When your episodes have numbers TVmaze doesn't have, the series is marked "Different numbering" and goes among those to check, instead of showing a wrong list of missing ones.

## 1.0.9

- Una serie che TVmaze non ha riconosciuto la prima volta viene cercata di nuovo a ogni aggiornamento: spesso Jellyfin non ha ancora i suoi dati quando la aggiungi. Quelle che scolleghi a mano restano scollegate.
  A series TVmaze didn't recognise the first time is looked for again at every update: often Jellyfin doesn't have its data yet when you add it. The ones you unlink by hand stay unlinked.
- Una risposta lenta di TVmaze ferma solo la serie che stava guardando, non più tutto l'aggiornamento. Se TVmaze non risponde affatto, l'aggiornamento si ferma subito invece di insistere per ore.
  A slow answer from TVmaze costs only the series being looked at, no longer the whole update. If TVmaze doesn't answer at all, the update stops at once instead of insisting for hours.
- Chi usa Series Radar senza essere amministratore vede solo le serie che può vedere anche in Jellyfin.
  Whoever uses Series Radar without being an administrator only sees the series they can see in Jellyfin too.
- Spostare la cartella di una serie, o escludere per un po' la sua libreria, non fa più perdere quello che avevi scelto (seguita o no, da quale stagione, il collegamento a TVmaze).
  Moving a series' folder, or leaving its library out for a while, no longer loses what you chose (followed or not, from which season, the link to TVmaze).
- Un collegamento fatto a mano mentre è in corso un aggiornamento non viene più sovrascritto.
  A link made by hand while an update is running is no longer overwritten.
- Se l'elenco delle librerie non si carica, salvare le impostazioni non cancella più la scelta fatta.
  If the list of libraries doesn't load, saving the settings no longer clears what was chosen.

## 1.0.8

- Le icone dell'interfaccia di Jellyfin non si vedono più come caratteri strani («î€·»): la pagina modificata dichiara di essere UTF-8 come prima cosa, così il browser non sbaglia codifica.
  Jellyfin's interface icons no longer show as odd characters ("î€·"): the changed page declares UTF-8 first thing, so the browser doesn't guess the wrong encoding.

## 1.0.7

- Series Radar ora sta nel repository [Reef](https://github.com/Devengreys25/jellyfin-reef), con gli altri plugin: un solo indirizzo in Jellyfin per tutti.
  Series Radar now lives in the [Reef](https://github.com/Devengreys25/jellyfin-reef) repository, with the other plugins: one address in Jellyfin for all of them.

## 1.0.6

- **Richiedi**: collega **Sonarr** o **Jellyseerr / Overseerr** (Impostazioni → Richieste degli episodi mancanti, con «Prova il collegamento») e accanto a quello che ti manca compare «Richiedi»: in «Le mie serie» per tutti i mancanti, nel dettaglio per ogni stagione, in Prossimamente per gli episodi appena usciti. Sonarr cerca subito gli episodi; Jellyseerr riceve la richiesta delle stagioni. Di base possono richiedere solo gli amministratori.
  **Request**: connect **Sonarr** or **Jellyseerr / Overseerr** (Settings → Requests for missing episodes, with "Test the connection") and "Request" shows next to what you're missing: in "My series" for all missing ones, in the details for each season, in Coming soon for episodes just out. Sonarr searches for the episodes at once; Jellyseerr gets a request for the seasons. By default only administrators can request.
- What's Next può leggere le uscite di Series Radar e metterle nella sua email («Le tue serie»).
  What's Next can read Series Radar's releases and put them in its email ("Your series").

## 1.0.5

- **Pulsante nella barra in alto** di Jellyfin, accanto alla ricerca: apre Prossimamente, Calendario e Le mie serie sopra la pagina, senza passare dalle impostazioni. La voce «Series Radar» compare anche nel menu laterale del nuovo aspetto di Jellyfin, non solo in quello classico.
  **button in Jellyfin's top bar**, next to search: opens Coming soon, Calendar and My series over the page, without going through the settings. The "Series Radar" entry also shows in the side menu of Jellyfin's new layout, not only the classic one.
- La vista veloce mostra solo il radar: le impostazioni restano nella pagina del plugin.
  The quick view shows only the radar: the settings stay on the plugin's page.
- Tolto il pulsante «Segui su Series Radar» dalle pagine delle serie e dei film, con la sua opzione. Puoi sempre seguire o ignorare una serie da «Le mie serie».
  Removed the "Follow on Series Radar" button from series and film pages, with its option. You can still follow or ignore a series from "My series".

## 1.0.4

- Corretta davvero la pagina vuota nelle impostazioni di Jellyfin: un tag chiuso di troppo lasciava lo script fuori dalla pagina, e Jellyfin non lo eseguiva. Ora un controllo automatico blocca la compilazione se succede di nuovo.
  Really fixed the empty page in Jellyfin's settings: one closing tag too many left the script outside the page, and Jellyfin didn't run it. An automatic check now stops the build if it happens again.

## 1.0.3

- Corretta la pagina vuota nelle impostazioni di Jellyfin: se Jellyfin teneva in memoria la versione precedente della pagina, i testi e i dati finivano nella copia vecchia. Ora, se qualcosa va storto, l'errore compare accanto ad «Aggiorna ora».
  Fixed the empty page in Jellyfin's settings: when Jellyfin kept the previous version of the page in memory, texts and data went into the old copy. Now, if something goes wrong, the error shows next to "Update now".

## 1.0.2

- **Nuova pagina principale «Prossimamente»**, in stile Netflix: per ogni serie una grande immagine con la data a lato, cosa esce (nuova stagione o episodio), la trama, il servizio di streaming e quanti episodi seguono. In cima gli **appena usciti**, con l'avviso se non ce li hai ancora; in fondo le stagioni annunciate senza data. Filtri: Tutto, Nuove stagioni, Episodi, Quelli che non hai.
  **New main page "Coming soon"**, Netflix style: for each series a large picture with the date beside it, what's coming (new season or episode), the plot, the streaming service and how many episodes follow. **Just out** on top, with a note if you don't have them yet; seasons announced without a date at the bottom. Filters: Everything, New seasons, Episodes, The ones you don't have.
- Tre schede: **Prossimamente**, **Calendario** e **Le mie serie**. La pagina riapre l'ultima scheda usata.
  Three tabs: **Coming soon**, **Calendar** and **My series**. The page reopens the last tab used.
- **Le mie serie**: i contatori diventano filtri compatti, e ogni serie ha una barra con quanti episodi hai.
  **My series**: the counters become compact filters, and each series has a bar showing how many episodes you have.
- Il calendario in elenco mostra le locandine.
  The calendar list shows the posters.

## 1.0.1

- Nuova immagine del plugin: un calendario delle uscite con gli episodi che hai, quelli mancanti, i nuovi e quelli in arrivo.
  New plugin image: a release calendar with the episodes you have, the missing ones, the new ones and those coming.
- **Calendario a mese**, con le frecce per scorrere i mesi e «Oggi»: le uscite sono segnate sui giorni con il colore dello stato (ce l'hai, nuovo, manca, in arrivo); resta anche la vista **Elenco**. Le stagioni annunciate senza data sono sotto il mese.
  **Month calendar**, with arrows to move between months and "Today": releases are marked on the days with the colour of their state (you have it, new, missing, coming); the **List** view stays too. Seasons announced without a date are below the month.
- **Nel calendario del telefono:** un indirizzo .ics da aggiungere al calendario di iPhone, Android, Google o Outlook («Iscriviti», «Copia indirizzo», «Scarica .ics»); si aggiorna da solo. «Nuovo indirizzo» disattiva quello vecchio.
  **In your phone's calendar:** an .ics address to add to the iPhone, Android, Google or Outlook calendar ("Subscribe", "Copy address", "Download .ics"); it updates by itself. "New address" turns the old one off.
- **Dove esce:** per ogni serie il servizio di streaming (Netflix, Disney+, Apple TV+…) o il canale TV (HBO (US)) secondo TVmaze, anche nel calendario.
  **Where it airs:** for each series the streaming service (Netflix, Disney+, Apple TV+…) or TV channel (HBO (US)) according to TVmaze, in the calendar too.
- **Pulsante «Segui su Series Radar»** nella pagina delle serie in Jellyfin (con File Transformation), attivabile o disattivabile nelle impostazioni.
  **"Follow on Series Radar" button** on series pages in Jellyfin (with File Transformation), which you can turn on or off in the settings.

## 1.0.0

- Prima versione per Jellyfin 12. / First release for Jellyfin 12.
- Riconosce da solo le serie delle librerie e le collega a TVmaze (ID TVDB/IMDb, poi titolo e anno; «Da verificare» quando non è sicuro).
  Recognises the series in your libraries by itself and links them to TVmaze (TVDB/IMDb ids, then title and year; "To check" when unsure).
- Segnala serie incomplete, nuovi episodi usciti, prossimi episodi e stagioni in arrivo, serie concluse; griglia delle stagioni e calendario.
  Reports incomplete series, new episodes out, next episodes and upcoming seasons, ended series; season grid and calendar.
- Segui o ignora ogni serie, «Segui da stagione X», «Solo nuove stagioni»; modalità «tutte tranne quelle ignorate» o «solo quelle che scelgo».
  Follow or ignore each series, "Follow from season X", "New seasons only"; "all except ignored" or "only those I choose" mode.
- Aggiornamento ogni giorno, settimana o mese; le serie concluse si ricontrollano più di rado.
  Updates every day, week or month; ended series are checked less often.
