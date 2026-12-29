# Come si parlano i plugin

Nessun plugin ha bisogno di un altro. Se l'altro c'è, lo trova mentre gira; se manca, ne fa a meno. Il motivo è in [Nessun plugin dipende da un altro](../Decisioni/Nessuna-dipendenza.md).

```mermaid
flowchart LR
  SR[Series Radar] -- episodi nuovi e in arrivo --> WN[What's Next]
  SR -- episodi mancanti --> HC[Health Check]
  PM[Popcorn Match] -- gusti --> WN
  HC -- titoli senza sottotitoli --> SC[Scribe]
```

## Come funziona

Chi offre qualcosa ha una classe **ponte**, statica, che riceve e restituisce solo testo (di solito JSON):

| Ponte | Cosa offre | Chi lo usa |
|---|---|---|
| `plugins/SeriesRadar/Jellyfin.Plugin.SeriesRadar/SeriesRadarBridge.cs` | `Digest`, `MissingEpisodes` | What's Next, Health Check |
| `plugins/Scribe/Jellyfin.Plugin.Scribe/ScribeBridge.cs` | `Ready`, `Make` | Health Check |
| `PopcornMatchBridge`, in `plugins/PopcornMatch/Jellyfin.Plugin.PopcornMatch/Services/TasteLog.cs` | i mi piace e i no | What's Next |

Chi lo usa cerca la classe **per nome** tra i plugin caricati. Per questo:

- **non rinominare** queste classi, i loro metodi o il loro spazio dei nomi: niente darebbe errore, smetterebbe solo di funzionare;
- aggiungere un campo al JSON va bene, toglierlo o cambiarne il senso no: gli altri plugin possono essere di una versione più vecchia.

La prova con tutti i plugin installati insieme (`.github/scripts/plugins-e2e.py`) controlla questi collegamenti.
