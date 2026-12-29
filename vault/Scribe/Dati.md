# Dove salva i dati

Due cartelle, dentro quelle di Jellyfin.

## `data/scribe`: da tenere

| Cosa | Contenuto |
|---|---|
| `state.json` | Coda e ultimi lavori |
| `engine`, `engine-vulkan`, `engine-parakeet` | I motori |
| `models` | I modelli e gli elenchi di parole |
| `glossary` | I nomi, uno per film o serie |
| `corrections` | Le battute corrette a mano |
| `words` | Quando è detta ogni parola |
| `speeds.json` | Quanto sono veloci scheda video e processore |

## `cache/scribe`: si può cancellare

Una cartella per titolo, con l'audio e i pezzi già ascoltati. L'audio si cancella a lavoro finito; quello che è stato sentito resta tre mesi, meno di un megabyte a film. Il lavoro fermato e mai ripreso si cancella dopo due settimane. Cancellarla fa solo ricominciare l'ascolto.

## I sottotitoli

Accanto al film: `Film.it.scribe.srt`, o `.styled.ass` per le copie con lo stile. Se lì Jellyfin non può scrivere, nella sua cartella dei metadati.

I nomi li decide e li riconosce `plugins/Scribe/Jellyfin.Plugin.Scribe/Jobs/ScribeFiles.cs`: è così che Scribe sa quali file sono suoi, e **tocca solo quelli**.

Si scrive sempre il file nuovo per intero prima di togliere il vecchio (`plugins/Scribe/Jellyfin.Plugin.Scribe/Jobs/Disk.cs`).

## Il vecchio nome

Scribe all'inizio si chiamava **Echo**. Al primo avvio le cartelle `echo` diventano `scribe` da sole, e nel catalogo resta l'alias. L'identificativo non è mai cambiato.
