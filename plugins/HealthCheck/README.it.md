# Health Check per Jellyfin

![Health Check](../../docs/healthcheck/img/social.png)

*[Read in English](README.md)*

**Sito e guida:** https://devengreys25.github.io/jellyfin-reef/healthcheck/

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
- **Notifiche** (facoltative) dopo ogni controllo, solo se ci sono problemi **nuovi** dalla gravità che scegli in su,
  scritte in parole semplici: **Telegram**, **Discord**, **ntfy**, e un **webhook** JSON per le automazioni. Quello che ha appena corretto da solo non viene annunciato.
- **Un disco scollegato è un avviso solo**, non migliaia di file mancanti, e quello che avevi ignorato o annotato resta.
- **Titoli senza sottotitoli** nelle lingue che vuoi (spento finché non le scegli); con Scribe installato, **Crea con
  Scribe** li passa a lui.
- **Controlli sulla libreria** dopo ogni controllo veloce: **duplicati** (stesso film o episodio più volte, copia
  migliore segnata con ★), **episodi mancanti** nelle serie, **metadati mancanti** (locandina, trama, anno, non
  riconosciuto) e **compatibilità con i dispositivi** (audio, video o sottotitoli che costringono Jellyfin a transcodificare
  su telefoni e browser).
- **Italiano e inglese.**

Usa l'`ffmpeg` e l'`ffprobe` di Jellyfin (quelli impostati in Pannello di controllo → Riproduzione → Transcodifica), li
avvia a bassa priorità e legge soltanto: un file cambia solo quando chiedi una correzione, o se spunti un tipo di
problema nella correzione automatica.

## Installazione

1. Jellyfin → **Pannello di controllo → Plugin → Repository → +**, e aggiungi:
   ```
   https://raw.githubusercontent.com/Devengreys25/jellyfin-reef/main/manifest.json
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
| Tempo massimo di ffprobe | 2 min | Per file |
| Differenza di durata tollerata | 10% e 120 s | Segnalata solo oltre entrambe |
| Tracce senza lingua | attivo | |
| Sottotitoli esterni | attivo | |
| Sottotitoli che vuoi | nessuno | Elenca i titoli che non li hanno; se vuoi, solo per i film in un'altra lingua |
| Profondo: solo nuovi o modificati | attivo | Spento = tutti i file, dai controllati da più tempo |
| Profondo: file per esecuzione | 50 | 0 = nessun limite |
| Profondo: ore per esecuzione | 6 | 0 = nessun limite; il resto passa all'esecuzione dopo |
| Profondo: tempo per file | 240 min | |
| Profondo: aspetta mentre qualcuno guarda | attivo | Si ferma dov'è e riprende quando ha finito |
| Notifiche | spente | Telegram, Discord, ntfy (anche copiati da un altro plugin di Reef), gravità minima |
| Webhook per automazioni | spento | Gli stessi problemi in JSON |

Per far girare il controllo profondo con regolarità, aggiungi una pianificazione a **Health Check: deep scan** in
**Pannello di controllo → Attività pianificate** (per esempio ogni settimana di notte).

## Chi può usarlo

Gli amministratori sempre. Gli altri profili solo se un amministratore li spunta in **Chi può usare Health Check**:
trovano «Health Check» nel menu laterale di Jellyfin (serve il plugin [File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation);
senza, possono aprire `/HealthCheck/Page` sul tuo server) e possono vedere i risultati, avviare i controlli e correggere
i file. Impostazioni e «Ricomincia da zero» restano agli amministratori. Il server controlla ogni richiesta, quindi gli
altri profili non ottengono niente.

## Correggere i problemi

Ogni problema ha **Correggi**, e **Correggi automaticamente…** lavora su tutta la lista filtrata. Dopo ogni correzione
il file viene ricontrollato e vedi se ha funzionato:

| Problema | Cosa fa la correzione |
|---|---|
| File mancante | Avvia la scansione della libreria di Jellyfin (ritrova un file spostato, toglie uno cancellato) |
| Illeggibile, errori di decodifica | Ricostruisce il contenitore con ffmpeg copiando senza ricodificare (solo se permetti la riscrittura; l'originale resta come `.hc-backup`) |
| Niente audio, durata sbagliata | Jellyfin rilegge il file; per la durata, ricostruzione del contenitore se permessa |
| Tracce senza lingua | Lingua dei sottotitoli riconosciuta dal testo; una lingua predefinita per l'unica traccia audio (impostazione) |
| Sottotitolo non UTF-8 / con caratteri strani / non valido | Convertito in UTF-8, accenti riparati, estensione/intestazione/tempi corretti (l'originale resta come `.hc-backup`) |
| ffprobe troppo lento, controllo profondo non finito | Riprova con più tempo |
| File vuoto, sottotitolo mancante | Niente di automatico: va sostituito |

La **correzione automatica** può partire dopo il controllo notturno per i tipi che spunti: solo correzioni sicure, mai
riscritture di video.

## Controllare un file

Cerca un titolo e fai un controllo veloce o completo solo su quello: ottieni un rapporto con contenitore, durata,
bitrate, tracce e problemi, con i pulsanti per correggere. **Diagnostica** su ogni riga della lista fa lo stesso.

## Formato del webhook

Vedi il [README in inglese](README.md#webhook-format): JSON con `newIssues` e `text`. Telegram, Discord e ntfy hanno i
loro campi e ricevono il testo, con un titolo.

## Privacy e sicurezza

Tutto resta sul tuo server. La pagina dei risultati e la sua API sono solo per gli amministratori. I programmi ricevono
il nome del file come argomento separato (mai tramite una shell), con tempi massimi e a bassa priorità.

## Licenza

MIT

Parte di [Reef](../../README.it.md), scritto in gran parte con l'AI: [come è fatto](../../README.it.md#come-è-fatto).
