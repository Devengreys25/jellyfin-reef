# Provare in locale

I comandi per compilare e creare lo zip sono in [CONTRIBUTING.md](../../CONTRIBUTING.md). Qui il resto.

## Senza Jellyfin

| Cosa vuoi provare | Comando |
|---|---|
| Le regole del testo di Scribe | `dotnet run --project plugins/Scribe/tests/ScribeProbe -- text` |
| Le pagine delle impostazioni, anche dal menu laterale | `python3 .github/scripts/settings-pages.py` |
| La finestra «Sottotitoli» | `python3 .github/scripts/scribe-window.py` |
| La parola evidenziata | `python3 .github/scripts/scribe-words.py` |
| Popcorn Match | `python3 .github/scripts/popcorn-page.py` |
| Le email | `dotnet run --project plugins/WhatsNext/tools/EmailPreview -- email-samples` |
| Il tempo che manca | `dotnet run --project tests/JobClock` |
| La numerazione delle serie | `dotnet run --project tests/RadarNumbers` |

Quelle nel browser vogliono `pip install playwright` e Google Chrome.

## Vedere una pagina con dati finti

Gli [strumenti per le schermate](Schermate-e-video.md) hanno un Jellyfin finto per Health Check, Series Radar e Scribe: avvia `srv.py` e apri la pagina nel browser. È il modo più veloce per lavorare sull'aspetto.

## Con un Jellyfin vero

Scompatta lo zip in una sottocartella di `plugins/` e riavvia Jellyfin. Per pulsanti e voci di menu serve anche File Transformation.

## Prima di fare un commit

```sh
python3 scripts/release.py check
python3 scripts/check_vault.py
python3 .github/scripts/settings-pages.py
```
