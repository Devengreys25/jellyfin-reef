# Reef · Plugin per Jellyfin

![Reef](docs/img/social.png)

[![Jellyfin 12](https://img.shields.io/badge/Jellyfin-12.x-AA5CC3)](https://jellyfin.org) [![CI](https://github.com/Devengreys25/jellyfin-reef/actions/workflows/ci.yml/badge.svg)](https://github.com/Devengreys25/jellyfin-reef/actions/workflows/ci.yml) [![License: MIT](https://img.shields.io/badge/license-MIT-00A4DC)](LICENSE) [![Website](https://img.shields.io/badge/guides-website-f2b84b)](https://devengreys25.github.io/jellyfin-reef/)

*[Read in English](README.md)* · **[Sito con le guide](https://devengreys25.github.io/jellyfin-reef/)**

**Un piccolo ecosistema per Jellyfin.** Jellyfin è una medusa, e Reef è la barriera corallina dove vive con i suoi amici: cinque plugin gratuiti per **Jellyfin 12**, da un solo indirizzo.

Scritto in gran parte con l'AI, codice e guide compresi: [come è fatto](#come-è-fatto).

| Plugin | Cosa fa | Guida |
|---|---|---|
| **[Popcorn Match](plugins/PopcornMatch)** | Scegliete cosa guardare a colpi di swipe, insieme o da soli: match, super mi piace, ingresso con QR, avvio sulla TV. | [Guida](https://devengreys25.github.io/jellyfin-reef/popcorn-match/) |
| **[What's Next](plugins/WhatsNext)** | Un'email (o Telegram, Discord, ntfy) con cosa guardare dalla tua libreria, scelto in base ai gusti di ogni utente. | [Guida](https://devengreys25.github.io/jellyfin-reef/whatsnext/) |
| **[Series Radar](plugins/SeriesRadar)** | Cosa ti manca, cosa è appena uscito e quali stagioni arrivano, in stile Netflix, con calendario e richieste a Sonarr / Jellyseerr. | [Guida](https://devengreys25.github.io/jellyfin-reef/seriesradar/) |
| **[Health Check](plugins/HealthCheck)** | Trova i file rotti, incompleti o etichettati male, i duplicati e gli episodi mancanti, e corregge quello che può. | [Guida](https://devengreys25.github.io/jellyfin-reef/healthcheck/) |
| **[Scribe](plugins/Scribe)** | Rende belli da vedere i sottotitoli, scarica quelli che esistono già e, se non trova niente, li crea ascoltando l'audio, scritti come quelli professionali e tradotti nelle lingue europee. | [Guida](https://devengreys25.github.io/jellyfin-reef/scribe/) |

![I cinque plugin: un film da scorrere in Popcorn Match, l'email di What's Next, la finestra dei sottotitoli di Scribe, gli episodi in arrivo di Series Radar e i problemi trovati da Health Check](docs/img/plugins-it.jpg)

## Installazione

1. In Jellyfin vai in **Pannello di controllo → Plugin → Repository**, premi **+** e aggiungi:
   ```
   https://raw.githubusercontent.com/Devengreys25/jellyfin-reef/main/manifest.json
   ```
2. Per avere i loro pulsanti anche dentro Jellyfin, aggiungi l'indirizzo di [File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation), un plugin gratuito di IAmParadox27:
   ```
   https://www.iamparadox.dev/jellyfin/plugins/manifest.json
   ```
   Senza, i plugin funzionano lo stesso dalle loro pagine.
3. Apri il **Catalogo**, installa i plugin che vuoi (e File Transformation) e riavvia Jellyfin.

Gli aggiornamenti poi compaiono in Jellyfin come quelli di qualsiasi altro plugin.

## Come collaborano

Ogni plugin funziona da solo. Installati insieme, si passano anche quello che sanno:

- **Series Radar → What's Next:** l'email ha la sezione «Le tue serie», con nuovi episodi e stagioni in arrivo delle serie che ogni utente guarda.
- **Popcorn Match → What's Next:** gli swipe di ogni utente diventano gusti per i consigli (un like come un titolo piaciuto, un no come uno che non vuoi). Gli swipe degli ospiti non vengono mai tenuti.
- **Series Radar → Health Check:** gli episodi mancanti sono un elenco solo, uguale in tutti e due.
- **Health Check → Scribe:** i titoli senza sottotitoli nelle lingue che vuoi hanno «Crea con Scribe». Niente parte da solo.

## Supporto

Reef supporta **Jellyfin 12.x** e l'**ultima versione** di ogni plugin: aggiorna dal Catalogo prima di segnalare.

- **Qualcosa non funziona**: apri una [segnalazione](https://github.com/Devengreys25/jellyfin-reef/issues/new/choose) con il modulo (plugin, versione, righe del log).
- **Una domanda o un'idea**: [Discussions](https://github.com/Devengreys25/jellyfin-reef/discussions).
- **Un problema di sicurezza**: in privato, come dice [SECURITY.md](SECURITY.md).

Reef è un progetto personale: di solito le risposte arrivano entro una settimana.

## Come è fatto

Reef è nato per risolvere problemi su un server di casa, ed è regalato alla community. È scritto **in gran parte
con l'AI**, codice e guide compresi; cosa fanno i plugin lo decide una persona, che li prova sul server di casa. Una versione esce solo dopo che le sue prove automatiche, su un Jellyfin vero, sono andate bene.
I plugin non hanno bisogno di nessun servizio AI su internet: Scribe, per esempio, può ascoltare l'audio sul tuo server.

## Per sviluppatori

- `plugins/<Nome>/`: ogni plugin, con il suo README, CHANGELOG e progetto.
- `plugins/Shared/`: il codice che i plugin hanno in comune, compilato dentro ognuno.
- `plugins.json`: l'elenco dei plugin (id, progetto, immagine, testi del catalogo).
- `manifest.json`: il catalogo che Jellyfin legge. GitHub lo aggiorna a ogni release.
- `scripts/release.py` e `scripts/check_page.py`: pacchetti, catalogo e controllo delle pagine delle impostazioni.
- `docs/`: il sito (GitHub Pages, ramo `main`, cartella `/docs`).

Come pubblicare una versione: [RELEASING.md](RELEASING.md). Come aiutare: [CONTRIBUTING.md](CONTRIBUTING.md). Sicurezza: [SECURITY.md](SECURITY.md). Lavori di terzi: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Licenza

Reef, con tutti e cinque i plugin, è [MIT](LICENSE): usalo, modificalo e condividilo come vuoi. Non affiliato a Jellyfin.
L'icona di Jellyfin nelle immagini è © Jellyfin contributors, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/), presa da [jellyfin-ux](https://github.com/jellyfin/jellyfin-ux) e usata senza modifiche per indicare Jellyfin.
Gli elenchi di parole con cui Scribe corregge gli errori di ortografia vengono da [FrequencyWords](https://github.com/hermitdave/FrequencyWords) (OpenSubtitles), [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/), scaricati da Scribe quando servono. Quante volte le parole si dicono insieme è contato sul corpus [OpenSubtitles v2018](https://opus.nlpl.eu/OpenSubtitles-v2018.php) di OPUS, fatto con [opensubtitles.org](http://www.opensubtitles.org/).
