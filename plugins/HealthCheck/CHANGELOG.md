# Changelog

## 1.0.5

- «Ricomincia da zero» azzera risultati, conteggi, storico e memoria dei file già controllati, così i controlli ripartono da capo (con l'opzione di mantenere i problemi ignorati e di avviare subito il controllo veloce). Non si può usare mentre un controllo è in corso.
  "Start over" clears results, counts, history and the memory of files already checked, so the scans start again from the beginning (with the option to keep ignored problems and start the quick scan at once). It can't be used while a scan is running.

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
