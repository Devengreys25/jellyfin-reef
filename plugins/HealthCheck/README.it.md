# Health Check per Jellyfin

*[Read in English](README.md)*

Trova i file video delle librerie Jellyfin **rotti, incompleti o etichettati male**, prima che te ne accorga a metà film.

- **Controllo veloce, ogni notte** (un'attività pianificata di Jellyfin, alle 3:00 di default). Usa quello che Jellyfin
  sa già di ogni file, più un `ffprobe` leggero solo sui file nuovi o modificati:
  - file mancanti o vuoti;
  - file che `ffprobe` non riesce a leggere;
  - video senza nessuna traccia audio;
  - tracce audio e sottotitoli senza lingua;
  - durata reale molto diversa da quella dei metadati (sia in % sia in secondi, così le piccole differenze non contano);
  - sottotitoli esterni illeggibili, non in UTF-8 (di solito Windows-1252), con caratteri strani («Ã¨» al posto di «è»)
    o che non corrispondono al loro formato (.srt, .vtt, .ass/.ssa).
- **Controllo profondo, su richiesta** (o pianificato da te). Decodifica il file intero con
  `ffmpeg -v error -i file -f null -`: l'unico modo affidabile per trovare corruzioni a metà file. È lento (circa quanto
  la durata del video), quindi di default controlla solo i file **nuovi o modificati**, con un limite di file e di ore
  per esecuzione e un tempo massimo per file. Quali file sono già stati controllati resta nel database **SQLite** del plugin.
- **Pagina dei risultati** nel pannello di controllo: totali, ultime esecuzioni, tabella con **filtri** (gravità,
  libreria, problema, ricerca), link a ogni titolo e **Ignora** per quelli che ti vanno bene così.
- **Webhook** (facoltativo) dopo ogni controllo, solo se ci sono problemi **nuovi** dalla gravità che scegli in su:
  JSON generico, **Discord** o **ntfy**.
- **Italiano e inglese.**

Usa l'`ffmpeg` e l'`ffprobe` di Jellyfin (quelli impostati in Pannello di controllo → Riproduzione → Transcodifica), li
avvia a bassa priorità e non modifica mai i tuoi file.

## Installazione

1. Jellyfin → **Pannello di controllo → Plugin → Repository → +**, e aggiungi:
   ```
   https://raw.githubusercontent.com/Devengreys25/jellyfin-plugin-healthcheck/main/manifest.json
   ```
2. **Catalogo → Health Check → Installa**, poi riavvia Jellyfin.
3. Apri **Pannello di controllo → Health Check** (anche nel menu laterale). Il primo controllo veloce parte stanotte,
   oppure premi **Avvia il controllo veloce**.

Serve **Jellyfin 12.x**.

## Cosa vogliono dire le gravità

| Gravità | Problemi |
|---|---|
| **Errore** | file mancante, vuoto, illeggibile, errori di decodifica (corruzione) |
| **Avviso** | niente audio, durata sbagliata, sottotitoli esterni rotti, controllo profondo non finito in tempo |
| **Da sistemare** | tracce senza lingua |

## Impostazioni

| Impostazione | Predefinito | |
|---|---|---|
| Librerie | tutte | Togli la spunta a quelle da non controllare |
| ffprobe sui file nuovi o modificati | attivo | Spento = il controllo veloce usa solo i dati di Jellyfin |
| Tempo massimo di ffprobe | 30 s | Per file |
| Differenza di durata tollerata | 10% e 120 s | Segnalata solo oltre entrambe |
| Tracce senza lingua | attivo | |
| Sottotitoli esterni | attivo | |
| Profondo: solo nuovi o modificati | attivo | Spento = tutti i file, dai controllati da più tempo |
| Profondo: file per esecuzione | 50 | 0 = nessun limite |
| Profondo: ore per esecuzione | 6 | 0 = nessun limite; il resto passa all'esecuzione dopo |
| Profondo: tempo per file | 240 min | |
| Webhook | spento | Indirizzo, formato (JSON, Discord, ntfy), gravità minima |

Per far girare il controllo profondo con regolarità, aggiungi una pianificazione a **Health Check: deep scan** in
**Pannello di controllo → Attività pianificate** (per esempio ogni settimana di notte).

## Formato del webhook

Vedi il [README in inglese](README.md#webhook-format): JSON con `newIssues` e `text`; Discord riceve `{ "content": testo }`;
ntfy riceve il testo come messaggio con un titolo.

## Privacy e sicurezza

Tutto resta sul tuo server. La pagina dei risultati e la sua API sono solo per gli amministratori. I programmi ricevono
il nome del file come argomento separato (mai tramite una shell), con tempi massimi e a bassa priorità.

## Licenza

MIT
