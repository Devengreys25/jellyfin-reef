# Rifare schermate e video

Gli strumenti sono in `tools/media`. Ogni cartella ha un **Jellyfin finto** (`srv.py`), che serve la pagina vera del plugin con dati di esempio, e uno script che la fotografa nelle due lingue.

Servono Google Chrome, ffmpeg, il carattere Inter e `pip install playwright pillow opencv-python numpy`. Tutto finisce in `/tmp/reef-media`, o nella cartella scritta in `REEF_OUT`.

## Schermate

```sh
# Health Check
python3 tools/media/healthcheck/srv.py 8790 &
python3 tools/media/healthcheck/shots.py

# Series Radar
python3 tools/media/seriesradar/srv.py 8801 it &
python3 tools/media/seriesradar/srv.py 8802 en &
python3 tools/media/seriesradar/shots.py

# Scribe: la pagina, poi la finestra «Sottotitoli»
python3 tools/media/scribe/srv.py 8811 it &
python3 tools/media/scribe/srv.py 8812 en &
python3 tools/media/scribe/pages.py
npm install material-icons
MATERIAL_ICONS=node_modules/material-icons/iconfont/material-icons.woff2 python3 tools/media/scribe/window.py
```

**Guardale prima di copiarle** in `docs/<plugin>/img`. Se compare un codice al posto di una frase, i dati finti sono rimasti indietro rispetto al plugin: aggiorna `srv.py`.

Le email di What's Next: `plugins/WhatsNext/tools/EmailPreview`.

## Video

```sh
# Popcorn Match: tre passi, per lingua (en o it)
python3 tools/media/video/popcorn-it/art.py
python3 tools/media/video/popcorn-it/phones.py
python3 tools/media/video/popcorn-it/comp.py

# Gli altri quattro
python3 tools/media/video/make.py prev scribe-it   # prima un foglio con i momenti principali
python3 tools/media/video/make.py go scribe-it     # poi il video
```

- Popcorn Match è **ripreso dal plugin vero** in un browser. Gli altri sono schermate delle guide mosse da una cinepresa: vanno rifatti dopo le schermate.
- Il video di Scribe ha bisogno del film disegnato da `popcorn-it/art.py` e delle finestre di `window.py`.
- Copia per il sito: 1440×810, `-crf 25`, più una copertina `poster-it.jpg`. Aggiorna anche i secondi scritti nella guida.
- Titoli, locandine e battute sono inventati.

## Immagini per i post

```sh
python3 tools/media/video/make.py go scribe-en
python3 tools/media/posts.py
```

Nove immagini in inglese, 1920×1080: cinque di Popcorn Match e una per ogni altro plugin. Usano i telefoni del video di Popcorn Match, i fotogrammi di quello di Scribe e le schermate delle guide, quindi vanno rifatte per ultime.

## Le email di esempio

Le immagini `email-*` della guida di What's Next si rifanno con `tools/media/emails.py`: in cima al file ci sono i tre comandi. Gli esempi si possono creare qui, oppure prendere dall'allegato `email-samples` di un'esecuzione della CI. Lo strumento si ferma se nelle email mancano i link «Non mi interessa» e «Già visto».
