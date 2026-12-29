# Series Radar

Confronta le serie della libreria con TVmaze: cosa manca, cosa è uscito, cosa arriva. [Guida per chi lo usa](https://devengreys25.github.io/jellyfin-reef/seriesradar/) · [Note di versione](../../plugins/SeriesRadar/CHANGELOG.md)

## Com'è diviso

Tutto sta in `plugins/SeriesRadar/Jellyfin.Plugin.SeriesRadar`.

| Cosa | Dove |
|---|---|
| Le serie e gli episodi che hai | `Radar/SeriesReader.cs` |
| Le domande a TVmaze | `Radar/TvMazeClient.cs` |
| Il confronto | `Radar/RadarService.cs` |
| Serie numerate in modo diverso (anime, numerazione continua) | `Radar/Numbering.cs` |
| Episodi aggiunti o tolti, visti subito | `Radar/LibraryEvents.cs` |
| Calendario | `Radar/RadarEvents.cs` |
| Avvisi | `Radar/RadarNews.cs` |
| Richieste a Sonarr o Jellyseerr | `Radar/RequestService.cs` |
| Dati salvati: `seriesradar.db` in `data/seriesradar` di Jellyfin | `Data/RadarStore.cs` |
| Quello che offre agli altri plugin | `SeriesRadarBridge.cs` |

## Da ricordare

- La pagina si apre anche dal menu laterale, con `Web/page.html`: vedi [Health Check](Health-Check.md).
- **Numerazione diversa:** se i numeri degli episodi non esistono su TVmaze, la serie va tra quelle da verificare. Meglio dire «non so» che un elenco di mancanti sbagliato. Le regole hanno una prova loro: `tests/RadarNumbers`.
- Chi non è amministratore vede solo le serie che vede in Jellyfin. Vale anche per il calendario del telefono, che ha un indirizzo per persona.
- Se TVmaze non risponde, l'aggiornamento si ferma subito. Se è lento su una serie, si salta quella.
- Le scelte fatte su una serie restano tre mesi anche se la libreria sparisce.
