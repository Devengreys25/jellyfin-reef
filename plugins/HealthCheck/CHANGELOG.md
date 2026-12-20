# Changelog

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
