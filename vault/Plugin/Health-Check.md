# Health Check

Trova i file rovinati, incompleti o etichettati male e corregge quello che si può. [Guida per chi lo usa](https://devengreys25.github.io/jellyfin-reef/healthcheck/) · [Note di versione](../../plugins/HealthCheck/CHANGELOG.md)

## Com'è diviso

Tutto sta in `plugins/HealthCheck/Jellyfin.Plugin.HealthCheck`.

| Cosa | Dove |
|---|---|
| Controllo veloce: quello che Jellyfin sa già, più `ffprobe` se il file è nuovo o cambiato | `Scanning/QuickChecker.cs` |
| Controllo profondo: decodifica tutto il file con ffmpeg | `Scanning/DeepChecker.cs` |
| Controlli sulla libreria intera: doppioni, episodi e metadati mancanti | `Scanning/LibraryAnalyzer.cs` |
| Chi fa partire i controlli, uno alla volta | `Scanning/ScanCoordinator.cs` |
| Le correzioni | `Scanning/FileFixer.cs`, `Scanning/LanguageFixer.cs`, `Scanning/SubtitleRepair.cs` |
| Dischi scollegati | `Scanning/OfflineFolders.cs` |
| Pausa mentre qualcuno guarda | `Scanning/Playing.cs` |
| Avvisi | `Notifications/WebhookNotifier.cs` |
| Dati salvati: `healthcheck.db`, SQLite, in `data/healthcheck` di Jellyfin | `Data/HealthStore.cs` |
| Pagina delle impostazioni e dei risultati | `Configuration/configPage.html` |
| La stessa pagina aperta dal menu laterale | `Web/page.html` |

## Le due porte della stessa pagina

La pagina si apre in due modi, e **vanno provati tutti e due**:

- dal **Pannello di controllo**, dentro Jellyfin, che mette a disposizione `ApiClient` e `Dashboard`;
- dal **menu laterale**, per gli amministratori e i profili abilitati. Qui è `Web/page.html` a fare le veci di Jellyfin, con i soli metodi che ha. Se la pagina ne usa uno nuovo, va aggiunto lì: dimenticarlo l'ha [lasciata vuota per cinque giorni](../Problemi/Errori-gia-fatti.md).

Series Radar funziona allo stesso modo.

## Aggiungere un tipo di problema

1. Il nome in `Models/Issue.cs`.
2. Il controllo che lo trova, in `QuickChecker`, `DeepChecker` o `LibraryAnalyzer`.
3. I testi nelle due lingue in `configPage.html`: nome, spiegazione e, se si corregge, cosa fa la correzione.
4. La correzione in `FileFixer`, oppure tra i tipi che non si correggono (`NOFIX` nella pagina).
5. Una riga nella prova su un Jellyfin vero: `.github/scripts/plugins-e2e.py`.

## Da ricordare

- Un file video si riscrive solo se la persona lo permette, e dopo la correzione viene ricontrollato.
- Un file che il server non riesce a leggere in quel momento non è rovinato: si riprova.
- Un film può avere più versioni o più parti, e Jellyfin elenca solo la prima: vanno controllate tutte.
