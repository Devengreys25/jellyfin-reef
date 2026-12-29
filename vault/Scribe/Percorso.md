# Il percorso, dall'audio al sottotitolo

Tutto passa da `RunAsync` in `plugins/Scribe/Jellyfin.Plugin.Scribe/Jobs/Pipeline.cs`.

```mermaid
flowchart TD
  A[Richiesta] --> B{Ci sono già, fatti da altri?}
  B -- sì --> C[Solo la copia con lo stile]
  B -- no --> D{Cercarli su internet?}
  D -- trovati --> C
  D -- no --> E[Nomi del film]
  E --> F{Sottotitoli nella lingua parlata?}
  F -- sì, e c'è un traduttore --> T[Traduzione]
  F -- no --> G[Primo ascolto]
  G --> H[Bozza]
  H --> I[Due ascolti messi insieme]
  I --> J[Silenzi riascoltati]
  J --> K[Battute dubbie riascoltate]
  K --> L[Nomi, parole, accenti]
  L --> M[Tagli e tempi]
  M --> N[Correzioni fatte a mano]
  N --> T
  T --> O[File scritti]
```

| Passaggio | Nome mostrato | Pagina |
|---|---|---|
| Nomi del film | `dossier` | [Il testo](Testo.md) |
| Audio letto una volta sola | `reading_audio` | [L'ascolto](Ascolto.md) |
| Ricerca delle voci | `finding_voices` | [L'ascolto](Ascolto.md) |
| Primo ascolto | `listening` | [L'ascolto](Ascolto.md) |
| Secondo motore | `second_ear` | [L'ascolto](Ascolto.md) |
| Silenzi | `filling_gaps` | [Riascolti](Riascolti.md) |
| Battute dubbie | `checking_languages` | [Riascolti](Riascolti.md) |
| Testo e tagli | `writing` | [Il testo](Testo.md) |
| Altre lingue | `translating` | sotto |

## Prima di cominciare

La cartella dove andranno i sottotitoli si controlla **subito**, non dopo ore di ascolto. Lo stesso per lo spazio su disco.

## Le altre lingue

In quest'ordine:

1. con un traduttore, si traduce scena per scena, con il glossario (`plugins/Scribe/Jellyfin.Plugin.Scribe/Translation/Translators.cs`);
2. senza, se il film ha una traccia audio in quella lingua, Scribe ascolta quella;
3. altrimenti l'inglese può farlo Whisper da solo, con un secondo ascolto. Le altre lingue si saltano, e la cronologia dice perché.

## Fermare e riprendere

Ogni pezzo ascoltato è salvato appena finito. Un lavoro fermato riparte da lì, e rifare i sottotitoli riusa l'ascolto per tre mesi. Cosa c'è sul disco: [Dove salva i dati](Dati.md).

## Il tempo che manca

`plugins/Scribe/Jellyfin.Plugin.Scribe/Jobs/JobClock.cs` conta il lavoro in finestre di film e misura quanto ne dura una **su quel server, in quel momento**. Prevede anche i riascolti, che in un film difficile durano più del primo ascolto. Finché non può saperlo, lo dice. La sua prova è in `tests/JobClock`.
