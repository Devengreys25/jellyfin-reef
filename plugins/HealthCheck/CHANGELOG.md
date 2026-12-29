# Changelog

## 1.0.19

- La pagina aperta dal menu laterale torna a funzionare. Dalla 1.0.12 restava vuota con l'avviso «Le impostazioni non si sono caricate», sia per gli amministratori sia per i profili abilitati; dal Pannello di controllo si apriva bene.
  The page opened from the side menu works again. Since 1.0.12 it stayed empty with the message "The settings could not be loaded", for administrators and for the profiles allowed to use it; from the Dashboard it opened fine.
- Testi più chiari: un file rovinato «va sostituito», e quando si cambia la lingua delle tracce la pagina avvisa che, se il file è collegato (hard link) a una copia in un'altra cartella, cambia anche quella.
  Clearer texts: a broken file "has to be replaced", and when changing the language of the tracks the page warns that, if the file is hard-linked to a copy in another folder, that one changes too.

## 1.0.18

- Se Jellyfin non risponde mentre la pagina delle impostazioni si apre, «Salva» non scrive più i campi vuoti sopra le impostazioni che avevi: ti chiede di ricaricare la pagina.
  When Jellyfin doesn't answer while the settings page opens, "Save" no longer writes the empty fields over the settings you had: it asks you to reload the page.
- Un file rovinato o criptato che per caso somiglia a un vecchio video viene segnalato come illeggibile. Prima, circa due su cento passavano per film da convertire. «Correggi» non lo riscrive mai.
  A broken or encrypted file that happens to look like an old video is reported as unreadable. Before, about two in a hundred passed for films to convert. "Fix" never rewrites it.

## 1.0.17

- Se un film ha più versioni (1080p accanto a 4K) o più parti, vengono controllati tutti i file. Prima solo il primo: Jellyfin non elenca gli altri, e un 4K rovinato passava inosservato.
  When a film has several versions (1080p next to 4K) or parts, every file is checked. Before, only the first: Jellyfin doesn't list the others, and a broken 4K went unnoticed.
- Una serie con le stagioni su due dischi o cartelle è controllata come una sola: niente più episodi mancanti che sono sull'altro disco, e un episodio presente su tutti e due è segnalato come doppione.
  A series with its seasons on two disks or folders is checked as one: no more missing episodes that are on the other disk, and an episode that is on both is reported as a duplicate.
- Sottotitoli scritti con vecchi alfabeti: per convertirli Health Check guarda la loro lingua. Polacco, ceco, greco, turco, ebraico, arabo, giapponese e altri prima venivano letti con l'alfabeto sbagliato.
  Subtitles written with older alphabets: to convert them Health Check looks at their language. Polish, Czech, Greek, Turkish, Hebrew, Arabic, Japanese and others used to be read with the wrong alphabet.
- I sottotitoli in greco accanto al film vengono riconosciuti: Jellyfin scrive quella lingua in modo diverso dalle altre, e il film risultava senza.
  Greek subtitles beside the film are recognised: Jellyfin writes that language differently from the others, and the film seemed to have none.

## 1.0.16

- Notifiche anche su Telegram. Telegram, Discord e ntfy hanno ora i loro campi e possono funzionare insieme; il webhook resta per le automazioni, in JSON. Le impostazioni di prima vengono portate nei campi nuovi da sole.
  Notifications on Telegram too. Telegram, Discord and ntfy now have their own fields and can work together; the webhook stays for automations, as JSON. The earlier settings move to the new fields by themselves.
- Il messaggio di prova usa quello che c'è scritto nella pagina, anche se non è ancora salvato, e dice quale canale non funziona e perché.
  The test message uses what is on the page, even if not saved yet, and says which channel doesn't work and why.
- Se un canale non risponde (Telegram irraggiungibile, internet che manca), l'avviso non va più perso: riprova dopo 2 minuti, 15 minuti e un'ora, poi con il controllo successivo. Quello che nel frattempo hai sistemato o ignorato non viene annunciato.
  When a channel doesn't answer (Telegram out of reach, no internet), the notification is no longer lost: it is tried again after 2 minutes, 15 minutes and an hour, then with the next scan. What you fixed or ignored meanwhile isn't announced.
- «Copia i canali da un altro plugin»: li prende da Series Radar, What's Next o Scribe, senza riscriverli.
  "Copy the channels from another plugin": takes them from Series Radar, What's Next or Scribe, without typing them again.
- Quando un singolo file manca e poi torna, quello che avevi ignorato o annotato resta com'era e i suoi problemi non vengono annunciati di nuovo. Prima succedeva solo per un disco intero.
  When a single file is missing and then comes back, what you ignored or noted stays as it was and its problems aren't announced again. Before, that held only for a whole disk.
- Controllo profondo: il tempo che manca non conta più i minuti in cui è fermo perché qualcuno sta guardando.
  Deep scan: the time left no longer counts the minutes it stands still because someone is watching.
- Un file che il server non era riuscito a leggere (disco lento o assente in quel momento) viene riprovato a ogni controllo veloce. Prima restava «illeggibile» per sempre, se il file non cambiava. Quelli per cui è scaduto il tempo si riprovano quando nelle impostazioni dai più tempo.
  A file the server couldn't read (disk slow or away at that moment) is tried again at every quick scan. Before, it stayed "unreadable" forever unless the file changed. Those that ran out of time are tried again when you allow more time in the settings.
- Lingua delle tracce: se una traccia non si può sistemare ma un'altra sì, Jellyfin vede subito quella sistemata.
  Track languages: when one track can't be fixed but another was, Jellyfin sees the fixed one at once.
- Pagina: se scegli un tipo di problema «da sistemare» (doppioni, senza sottotitoli, compatibilità) lo vedi anche con «nascondi» attivo; prima l'elenco restava vuoto. I nomi delle lingue seguono la lingua della pagina. Se il server non risponde mentre salvi, ignori o annoti, adesso lo dice, e «Salva e avvia» non avvia più un controllo con le impostazioni vecchie.
  Page: when you pick a "to tidy up" kind of problem (duplicates, no subtitles, compatibility) you see it even with "hide" on; before, the list stayed empty. Language names follow the page's language. When the server doesn't answer while you save, ignore or note, the page now says so, and "Save and start" no longer starts a scan with the old settings.
- Ignorare molti problemi insieme è una sola richiesta al server, non una per problema.
  Ignoring many problems at once is a single request to the server, not one for each.

## 1.0.15

- Un disco scollegato non fa più risultare mancanti tutti i suoi file: compare una riga sola, «Disco o cartella non raggiungibile», con quanti titoli contiene. Quello che avevi ignorato o annotato resta, e quando lo ricolleghi torna tutto com'era, senza notifiche.
  A disk that isn't connected no longer makes all its files look missing: there is one line, "Disk or folder out of reach", with how many titles it holds. What you ignored or noted stays, and when you connect it again everything is as it was, without notifications.
- Le notifiche sono scritte in parole semplici, in italiano o in inglese («Dune: durata diversa dai metadati»), non più con i codici («duration_mismatch»).
  Notifications are in plain words, in Italian or English ("Dune: length different from the metadata"), no longer with codes ("duration_mismatch").
- Le notifiche non annunciano più i problemi che Health Check ha appena corretto da solo.
  Notifications no longer announce the problems Health Check has just fixed by itself.
- Nuovo: i titoli senza sottotitoli nelle lingue che vuoi. Scegli le lingue nelle impostazioni e, con Scribe installato, ognuno ha «Crea con Scribe». Spento finché non scegli una lingua; niente parte da solo.
  New: titles without subtitles in the languages you want. Choose the languages in the settings and, with Scribe installed, each has "Create with Scribe". Off until you choose a language; nothing starts by itself.
- Il controllo profondo si ferma mentre qualcuno guarda qualcosa, anche a metà di un file, e riprende da lì quando ha finito. Si può spegnere.
  The deep scan stops while someone is watching, even halfway through a file, and goes on from there when they finish. It can be turned off.
- Con Series Radar installato gli episodi mancanti sono gli stessi nei due plugin; le serie che ignori lì restano fuori anche qui.
  With Series Radar installed the missing episodes are the same in both plugins; the series you ignore there are left out here too.
- Gli episodi a cui Jellyfin non dà un numero (succede nelle serie con i metadati bloccati) non risultano più mancanti: il numero viene letto dal nome del file.
  Episodes Jellyfin gives no number to (it happens in series whose metadata is locked) no longer look missing: the number is read from the file name.
- La guida diceva che Health Check non modifica mai i tuoi file: li modifica quando chiedi una correzione, o se spunti la correzione automatica. Ora lo dice.
  The guide said Health Check never changes your files: it does when you ask for a fix, or if you tick automatic fixes. Now it says so.
- Se il server si riavvia mentre un controllo o una correzione è in corso, la pagina aperta se ne accorge e smette di chiedere notizie di un lavoro che non c'è più.
  If the server restarts while a check or a fix is running, the open page notices and stops asking about a job that is gone.

## 1.0.14

- Un file ricostruito prende il posto dell'originale solo se ha le stesse tracce e la stessa durata. Prima bastava che si aprisse: di un film tagliato a metà restava una copia lunga la metà, e il problema spariva dall'elenco.
  A rebuilt file replaces the original only if it has the same tracks and the same length. Before, it was enough that it opened: a film cut in half was replaced by a copy half as long, and the problem left the list.
- «Conserva l'originale» vale anche quando il file viene riscritto per mettere la lingua alle tracce.
  "Keep the original" now also applies when the file is rewritten to set the tracks' language.
- I file riscritti tengono i permessi dell'originale, così Sonarr, Radarr e gli altri possono ancora modificarli.
  Rewritten files keep the original's permissions, so Sonarr, Radarr and the others can still change them.
- I sottotitoli dei DVD (.sub con il suo .idx) sono immagini: non vengono più scambiati per testo scritto male, e quando prendono la lingua nel nome i due file vengono rinominati insieme.
  DVD subtitles (.sub with its .idx) are pictures: they are no longer taken for badly written text, and when they get a language in their name the two files are renamed together.
- Le serie numerate di seguito (la stagione 2 che parte dall'episodio 25) non risultano più piene di episodi mancanti.
  Series numbered straight through (season 2 starting at episode 25) no longer show up full of missing episodes.
- Con alcune versioni di ffmpeg (per esempio la 6.1 di Ubuntu 24.04, non quella di Jellyfin) il controllo profondo segnava come rovinati film sani a 24 fotogrammi al secondo: ffmpeg si lamentava dei tempi della propria uscita. Gli avvisi falsi già in elenco spariscono da soli, e quei film vengono ricontrollati.
  With some versions of ffmpeg (for instance 6.1 of Ubuntu 24.04, not Jellyfin's own) the deep scan reported good films at 24 frames a second as damaged: ffmpeg was complaining about the timing of its own output. The false reports already on the list go away by themselves, and those films are checked again.
- Escludere una libreria per un po' non fa più perdere i problemi che avevi ignorato o messo nei da fare.
  Leaving a library out for a while no longer loses the problems you had ignored or put on the to-do list.
- Un controllo pianificato aspetta la fine delle correzioni in corso.
  A scheduled scan waits for the fixes in progress to end.
- Se l'elenco delle librerie o delle lingue non si carica, salvare le impostazioni non cancella più la scelta fatta.
  If the list of libraries or languages doesn't load, saving the settings no longer clears what was chosen.

## 1.0.13

- Le icone dell'interfaccia di Jellyfin non si vedono più come caratteri strani («î€·»): la pagina modificata dichiara di essere UTF-8 come prima cosa, così il browser non sbaglia codifica.
  Jellyfin's interface icons no longer show as odd characters ("î€·"): the changed page declares UTF-8 first thing, so the browser doesn't guess the wrong encoding.

## 1.0.12

- Health Check ora sta nel repository [Reef](https://github.com/Devengreys25/jellyfin-reef), con gli altri plugin: un solo indirizzo in Jellyfin per tutti.
  Health Check now lives in the [Reef](https://github.com/Devengreys25/jellyfin-reef) repository, with the other plugins: one address in Jellyfin for all of them.
- **Correggere tutto in un colpo**, in tre modi: per **categoria** («Correggi automaticamente…», con «Tutti / Nessuno»), sui **problemi selezionati** (nuove caselle su ogni problema e «Seleziona tutti i mostrati») o su **tutti i problemi trovati** senza filtri. Il pulsante dice quanti problemi correggerà.
  **Fix everything at once**, three ways: by **category** ("Fix automatically…", with "All / None"), on the **selected problems** (new tick boxes on each problem and "Select all shown") or on **every problem found** with no filters. The button says how many problems it will fix.
- Con una selezione puoi anche metterli tutti nei **da fare** o **ignorarli**.
  With a selection you can also put them all on the **to-do list** or **ignore** them.
- **Riepilogo finale per categoria**: risolti, non risolti, a mano ed errori per ogni tipo di problema, con i totali; il dettaglio di ogni file (prima gli errori); «Metti nei da fare quelli non risolti» ed «Esporta il riepilogo (CSV)».
  **Final summary by category**: fixed, not fixed, by hand and errors for each kind of problem, with totals; each file's detail (errors first); "Put the unfixed ones on the to-do list" and "Export the summary (CSV)".

## 1.0.11

- Filtro «Libreria»: solo i nomi, senza il numero tra parentesi; e trova i problemi anche per nome della libreria.
  "Library" filter: names only, without the number in brackets; it also matches problems by library name.
- Durante un controllo le correzioni sono in pausa (Correggi, Scegli la lingua, Correggi automaticamente): modificherebbero i file che il controllo sta leggendo. Diagnostica e «Controlla un file» restano disponibili; il controllo completo di un file aspetta la fine di un controllo profondo. Al contrario, mentre le correzioni lavorano i controlli non partono. Lo impone anche il server.
  While a scan runs, fixes are paused (Fix, Choose language, Fix automatically): they would change files the scan is reading. Diagnose and "Check one file" stay available; a full check of one file waits for a deep scan to end. The other way round, scans don't start while fixes are working. The server enforces it too.
- Il riquadro della diagnostica e delle correzioni ha una ✕ per chiuderlo quando ha finito; resta chiuso anche ricaricando la pagina, fino alla prossima diagnostica o correzione.
  The diagnose and fix panel has an ✕ to close it once finished; it stays closed after reloading the page, until the next diagnose or fix.

## 1.0.10

- Filtro «Libreria»: mostra tutte le librerie controllate, ognuna con il numero di problemi (anche 0), non solo quelle con problemi.
  "Library" filter: lists every checked library, each with its number of problems (0 too), not only those with problems.
- Ogni file viene assegnato alla libreria in base alle cartelle della libreria: prima alcuni episodi potevano finire sotto un'altra libreria (per esempio Movies invece di Shows). Si sistema al prossimo controllo veloce.
  Each file is assigned to its library from the library's folders: before, some episodes could end up under another library (e.g. Movies instead of Shows). It sorts itself out at the next quick scan.

## 1.0.9

- **Frequenza del controllo veloce:** ogni giorno, ogni settimana (domenica), ogni mese (la prima domenica) o mai, all'ora che scegli. Il plugin aggiorna da solo l'attività pianificata di Jellyfin; i pulsanti «Avvia» funzionano sempre.
  **Quick scan frequency:** every day, every week (Sunday), every month (first Sunday) or never, at the hour you choose. The plugin updates Jellyfin's scheduled task by itself; the Start buttons always work.

## 1.0.8

- Quando una correzione non ha il permesso di scrivere, il messaggio dice quale utente del server e quale cartella, e lo stesso finisce nel log di Jellyfin.
  When a fix isn't allowed to write, the message says which server user and which folder, and the same goes to Jellyfin's log.
- **Da fare:** «Da fare» su ogni problema lo mette in una lista che resta tra un controllo e l'altro, con una nota facoltativa; la casella «da fare» in alto (o «Solo i da fare») mostra solo quelli, e «Metti i mostrati nei da fare» aggiunge in un colpo quelli filtrati. Escono dalla lista quando il problema sparisce. Anche nell'esportazione CSV.
  **To do:** "To do" on each problem puts it on a list that stays between scans, with an optional note; the "to do" box at the top (or "Only to-dos") shows just those, and "Put the shown ones on the to-do list" adds the filtered ones at once. They leave the list when the problem goes away. Also in the CSV export.

## 1.0.7

- **Duplicati:** lo stesso film (per ID TMDb/IMDb, o titolo e anno) o lo stesso episodio presente più volte; per ogni copia mostra risoluzione, codec, audio e dimensione, con ★ sulla migliore. Le versioni che Jellyfin raggruppa apposta (Film - 1080p / Film - 4K) non contano.
  **Duplicates:** the same film (by TMDb/IMDb id, or title and year) or the same episode more than once; each copy shows resolution, codec, audio and size, with ★ on the best one. Versions Jellyfin groups on purpose (Film - 1080p / Film - 4K) don't count.
- **Compatibilità con i dispositivi:** audio solo DTS/TrueHD/PCM, video MPEG-2/VC-1/Xvid o H.264 a 10 bit, solo sottotitoli a immagine. «Correggi» sull'audio aggiunge una traccia AAC stereo senza ricodificare il video.
  **Device compatibility:** only DTS/TrueHD/PCM audio, MPEG-2/VC-1/Xvid or 10-bit H.264 video, only picture subtitles. "Fix" on audio adds a stereo AAC track without re-encoding the video.
- **Episodi mancanti:** buchi nella numerazione delle stagioni e, con «mostra episodi mancanti» attivo, episodi già andati in onda che non hai (per esempio «S02: E06–E07 · S05: E01–E16»).
  **Missing episodes:** gaps in season numbering and, with "display missing episodes" on, aired episodes you don't have (e.g. "S02: E06–E07 · S05: E01–E16").
- **Metadati mancanti:** film e serie senza locandina, trama, anno o non riconosciuti. «Correggi» fa cercare di nuovo metadati e immagini a Jellyfin; può farlo anche da solo dopo il controllo notturno.
  **Missing metadata:** films and series without poster, plot, year or not identified. "Fix" makes Jellyfin look again for metadata and images; it can also do it by itself after the nightly scan.
- Ognuno si attiva o disattiva nelle impostazioni del controllo veloce.
  Each one can be turned on or off in the quick scan settings.

## 1.0.6

- **Chi può usarlo.** Health Check resta solo per gli amministratori, a meno che un amministratore non abiliti altri profili nelle impostazioni («Chi può usare Health Check»). I profili abilitati vedono «Health Check» nel menu laterale di Jellyfin (serve il plugin File Transformation) e possono vedere i risultati, avviare i controlli e correggere i file; le impostazioni e «Ricomincia da zero» restano agli amministratori. Il server rifiuta le richieste di tutti gli altri.
  **Who can use it.** Health Check stays administrators-only unless an administrator enables other profiles in the settings ("Who can use Health Check"). Enabled profiles see "Health Check" in Jellyfin's side menu (needs the File Transformation plugin) and can see results, start scans and fix files; settings and "Start over" stay with administrators. The server refuses everyone else.

## 1.0.5

- «Ricomincia da zero» azzera risultati, conteggi, storico e memoria dei file già controllati, così i controlli ripartono da capo (con l'opzione di mantenere i problemi ignorati e di avviare subito il controllo veloce). Non si può usare mentre un controllo è in corso.
  "Start over" clears results, counts, history and the memory of files already checked, so the scans start again from the beginning (with the option to keep ignored problems and start the quick scan at once). It can't be used while a scan is running.
- **Correzione dei problemi.** «Correggi» su ogni problema (e «Correggi automaticamente…» per tutta la lista filtrata) prova a risolverlo e poi ricontrolla il file per dire se ha funzionato: scansione della libreria per i file mancanti, rilettura del file da parte di Jellyfin (audio o durata non aggiornati), conversione in UTF-8 e riparazione delle lettere accentate dei sottotitoli, correzione di estensione/intestazione/tempi, riconoscimento della lingua dei sottotitoli dal testo (e lingua predefinita per l'unica traccia audio), ricostruzione del contenitore con ffmpeg senza ricodificare per file illeggibili o con errori (solo se lo permetti, con copia .hc-backup dell'originale).
  **Fixing problems.** "Fix" on each problem (and "Fix automatically…" for the whole filtered list) tries to solve it, then checks the file again to tell whether it worked: library scan for missing files, Jellyfin re-reading the file (stale audio or length), subtitle UTF-8 conversion and accent repair, extension/header/time fixes, subtitle language recognised from the text (and a default language for a single audio track), container rebuild with ffmpeg without re-encoding for unreadable or damaged files (only if you allow it, keeping a .hc-backup of the original).
- **Correzione automatica** dopo il controllo notturno per i tipi che scegli (solo correzioni sicure, mai riscritture di video).
  **Automatic fixes** after the nightly scan for the kinds you choose (safe fixes only, never video rewrites).
- **Controlla un file:** cerca un titolo e fai un controllo veloce o completo solo su quello, con un rapporto (contenitore, durata, bitrate, tracce, problemi) e i pulsanti per correggere. «Diagnostica» su ogni riga fa lo stesso.
  **Check one file:** search a title and run a quick or full check on just that one, with a report (container, length, bit rate, tracks, problems) and fix buttons. "Diagnose" on each row does the same.
- ffprobe lento: il tempo scaduto ora è un problema a sé («ffprobe troppo lento»), non «illeggibile»; si può riprovare solo quel file con 10 min, 30 min, 2 ore o senza limite. Il tempo predefinito sale a 2 minuti ed è un menu (30 s – 30 min).
  Slow ffprobe: a timeout is now its own problem ("ffprobe too slow"), not "unreadable"; you can retry just that file with 10 min, 30 min, 2 hours or no limit. The default goes up to 2 minutes and is a menu (30 s – 30 min).

## 1.0.4

- In «Problemi trovati» i filtri Gravità e Problema permettono di spuntare più voci insieme (per esempio Errori + Avvisi, oppure più tipi di problema); «Mostra tutti» azzera la scelta, che resta memorizzata.
  In "Problems found" the Severity and Problem filters let you tick several items at once (for example Errors + Warnings, or several kinds of problem); "Show all" clears the choice, which is remembered.
- Librerie nelle impostazioni: le caselle usano la disposizione standard di Jellyfin e non si sovrappongono più alle impostazioni sotto. Dopo aver salvato, i problemi delle librerie escluse spariscono subito dalla lista e dal filtro (il controllo veloce successivo li cancella del tutto).
  Libraries in the settings: the checkboxes use Jellyfin's standard layout and no longer overlap the settings below. After saving, the problems of excluded libraries disappear from the list and filter at once (the next quick scan removes them for good).

## 1.0.3

- Se hai cambiato le impostazioni senza salvarle, all'avvio di un controllo il plugin chiede: «Salva e avvia», «Avvia senza salvare» o «Annulla».
  If you changed the settings without saving, starting a scan asks: "Save and start", "Start without saving" or "Cancel".
- Lista più compatta: «Una riga per titolo» raggruppa i problemi dello stesso file, la tabella è divisa in pagine (25/50/100/250 righe) e «Nascondi "Da sistemare"» toglie le tracce senza lingua dalla vista. Le scelte restano memorizzate.
  A more compact list: "One row per title" groups the problems of the same file, the table is split into pages (25/50/100/250 rows) and "Hide 'To tidy up'" takes tracks without language out of view. The choices are remembered.
- «Esporta la lista (CSV)» scarica i problemi mostrati (con filtri e ricerca), pronti per Excel.
  "Export the list (CSV)" downloads the problems shown (with filters and search), ready for Excel.

## 1.0.2

- Tasto «Ferma il controllo» sempre visibile accanto ai pulsanti di avvio.
  A "Stop the scan" button always next to the start buttons.
- Tracce senza lingua: «Scegli la lingua» apre una finestra con ogni traccia (codec, canali, titolo) e un elenco delle lingue, con «Imposta tutte a». I sottotitoli esterni vengono rinominati (Film.ita.srt); i file MKV vengono modificati all'istante con mkvpropedit se il server lo ha; altrimenti il file viene riscritto con ffmpeg senza ricodificare, passando da una copia temporanea controllata prima di sostituire l'originale. Poi Jellyfin rilegge il titolo.
  Tracks without a language: "Choose language" opens a window with each track (codec, channels, title) and a language list, with "Set all to". Separate subtitles are renamed (Film.ita.srt); MKV files are edited instantly with mkvpropedit when the server has it; otherwise the file is rewritten with ffmpeg without re-encoding, through a temporary copy checked before it replaces the original. Then Jellyfin re-reads the title.
- Anche i sottotitoli esterni senza lingua vengono segnalati.
  Separate subtitles without a language are reported too.

## 1.0.1

- I controlli si avviano e si fermano direttamente dalla pagina del plugin, con barra di avanzamento, file in corso, problemi trovati e tempo stimato; a fine controllo i risultati si aggiornano da soli.
  Scans start and stop right from the plugin page, with a progress bar, the file being checked, problems found and time left; results refresh by themselves when it ends.

## 1.0.0

- Prima versione per Jellyfin 12. / First release for Jellyfin 12.
- Controllo veloce (ogni notte): file mancanti o vuoti, illeggibili per ffprobe, senza audio, tracce senza lingua, durata diversa dai metadati, sottotitoli esterni illeggibili, non UTF-8, con caratteri strani o non validi.
  Quick scan (every night): missing or empty files, unreadable by ffprobe, no audio, tracks without language, length differing from metadata, external subtitles unreadable, not UTF-8, garbled or invalid.
- Controllo profondo (su richiesta): decodifica completa con ffmpeg, solo file nuovi o modificati, limiti per file e per durata, stato salvato in SQLite.
  Deep scan (on demand): full decode with ffmpeg, only new or changed files, limits per file and per run, state kept in SQLite.
- Pagina con riepilogo, tabella, filtri (gravità, libreria, problema, ricerca), "Ignora", e notifica via webhook (JSON, Discord, ntfy).
  Page with summary, table, filters (severity, library, problem, search), "Ignore", and webhook notification (JSON, Discord, ntfy).
