# Pubblicare una versione

I passi ufficiali sono in [RELEASING.md](../../RELEASING.md). In pratica si fa così.

1. **Il proprietario dice di sì.** Sempre, per ogni versione.
2. Un solo commit su `main` con:
   - la sezione nuova in cima al `CHANGELOG.md` del plugin, italiano e inglese;
   - la guida aggiornata, se cambia qualcosa per chi lo usa;
   - il file `.github/release-requests/<tag>` con il titolo, per esempio `Scribe 1.0.32`.
3. Il workflow `.github/workflows/publish.yml` aspetta le prove, crea tag e release, compila, allega lo zip e aggiorna `manifest.json`.
4. Controlla che nel catalogo sia comparsa la versione, poi `git pull`: il commit «Catalog: …» lo fa il workflow.

## Numeri

Jellyfin confronta quattro numeri, e devono crescere. What's Next li scrive tutti (`2.6.6.0`), gli altri ne scrivono tre.

## Consigli

- Raccogli più correzioni in una versione: ogni aggiornamento chiede a chi lo usa di riavviare Jellyfin.
- Nelle note scrivi cosa cambia **per chi lo usa**, non cosa è cambiato nel codice.
- Le novità vanno nella guida insieme alla versione. Le correzioni a una cosa sbagliata, subito.
- Una versione pubblicata non si modifica: se ha un difetto, ne esce un'altra.
