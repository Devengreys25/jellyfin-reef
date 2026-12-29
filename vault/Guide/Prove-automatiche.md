# Le prove automatiche

Partono da sole a ogni push su `main`, se cambia quello che riguardano.

## Devono passare

| Prova | Cosa controlla | Quanto dura |
|---|---|---|
| `.github/workflows/ci.yml` | Catalogo, pagine, impronte dei motori, questo quaderno, e compila tutto | pochi minuti |
| `.github/workflows/plugins-e2e.yml` | I plugin insieme su un Jellyfin 12 vero, in Docker | pochi minuti |
| `.github/workflows/jellyfin-e2e.yml` | Scribe su un Jellyfin vero: installa il motore e crea sottotitoli davvero | una ventina di minuti |
| `.github/workflows/engine-test.yml` | L'ascolto su registrazioni vere, a ogni velocità. Solo se cambia l'ascolto | lunga |

`.github/scripts/tests-passed.py` impedisce di pubblicare un plugin se l'ultima modifica al suo codice non le ha superate.

## Sono misure, non prove

`before.yml`, `judge.yml`, `second-ear.yml` e `word-times.yml` servono a **decidere**, non a bloccare. Partono solo se cambia il loro script. I risultati utili vanno copiati in [Le misure](../Misure/Misure-di-Scribe.md): i log di GitHub scadono.

## Regole

- Una correzione porta con sé la prova che, senza, fallirebbe. Provala **anche sul codice vecchio**: una prova che passa sempre non prova niente.
- Voci e testi delle prove sono registrazioni libere (FLEURS, Sintel) o frasi inventate. Mai audio o battute di film.
- Non mettere `[skip ci]` nei commit che toccano il codice: la pubblicazione cercherebbe prove che non ci sono.
