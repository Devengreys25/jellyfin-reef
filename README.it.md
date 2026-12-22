# Reef · Plugin per Jellyfin

![Reef](docs/img/social.png)

*[Read in English](README.md)* · **[Sito con le guide](https://devengreys25.github.io/jellyfin-reef/)**

Jellyfin è una medusa, e Reef è la barriera corallina dove vive con i suoi amici: cinque plugin per **Jellyfin 12**, da un solo indirizzo.

| Plugin | Cosa fa | Guida |
|---|---|---|
| **[Popcorn Match](plugins/PopcornMatch)** | Scegliete cosa guardare a colpi di swipe, insieme o da soli: match, super mi piace, ingresso con QR, avvio sulla TV. | [Guida](https://devengreys25.github.io/jellyfin-reef/popcorn-match/) |
| **[What's Next](plugins/WhatsNext)** | Un'email (o Telegram, Discord, ntfy) con cosa guardare dalla tua libreria, scelto in base ai gusti di ogni utente. | [Guida](https://devengreys25.github.io/jellyfin-reef/whatsnext/) |
| **[Series Radar](plugins/SeriesRadar)** | Cosa ti manca, cosa è appena uscito e quali stagioni arrivano, in stile Netflix, con calendario e richieste a Sonarr / Jellyseerr. | [Guida](https://devengreys25.github.io/jellyfin-reef/seriesradar/) |
| **[Health Check](plugins/HealthCheck)** | Trova i file rotti, incompleti o etichettati male, i duplicati e gli episodi mancanti, e corregge quello che può. | [Guida](https://devengreys25.github.io/jellyfin-reef/healthcheck/) |
| **[Scribe](plugins/Scribe)** | Crea i sottotitoli che mancano ascoltando l'audio, li scrive come quelli professionali, trova da solo i nomi e li traduce nelle lingue europee. | [Guida](https://devengreys25.github.io/jellyfin-reef/scribe/) |

## Installazione

1. In Jellyfin vai in **Pannello di controllo → Plugin → Repository**, premi **+** e aggiungi:
   ```
   https://raw.githubusercontent.com/Devengreys25/jellyfin-reef/main/manifest.json
   ```
2. Apri il **Catalogo**, installa i plugin che vuoi e riavvia Jellyfin.

Gli aggiornamenti poi compaiono in Jellyfin come quelli di qualsiasi altro plugin.

**Arrivi dagli indirizzi di prima?** Prima ogni plugin aveva il suo repository. Impostazioni e dati restano come
sono. Aggiungi l'indirizzo qui sopra e togli i vecchi, così il Catalogo non mostra i plugin due volte.

## Meglio insieme

- **Series Radar → What's Next:** «Le tue serie» nell'email, con nuovi episodi e stagioni in arrivo.
- **Popcorn Match → What's Next:** gli swipe contano come gusti per i consigli.
- **Series Radar → Sonarr / Jellyseerr:** un clic richiede gli episodi che ti mancano.

## Per sviluppatori

- `plugins/<Nome>/`: ogni plugin, con il suo README, CHANGELOG e progetto.
- `plugins.json`: l'elenco dei plugin (id, progetto, immagine, testi del catalogo).
- `manifest.json`: il catalogo che Jellyfin legge. GitHub lo aggiorna a ogni release.
- `scripts/release.py` e `scripts/check_page.py`: pacchetti, catalogo e controllo delle pagine delle impostazioni.
- `docs/`: il sito (GitHub Pages, ramo `main`, cartella `/docs`).

Come pubblicare una versione: [RELEASING.md](RELEASING.md). Licenza: [MIT](LICENSE).
