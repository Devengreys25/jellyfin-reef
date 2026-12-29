# I motori e i file scaricati

## Cosa scarica Scribe

L'elenco completo, con l'impronta di ogni file, è in `plugins/Scribe/Jellyfin.Plugin.Scribe/Engines/EngineFiles.cs`.

| Cosa | Da dove | Chi lo prepara |
|---|---|---|
| whisper.cpp | release `engine-whispercpp-…` di questo repository | `.github/workflows/engine.yml` |
| Parakeet (sherpa-onnx e modello) | release `engine-parakeet-…` | `.github/workflows/second-engine.yml` |
| Quali parole stanno insieme | release `phrases-…` | `.github/workflows/phrases.yml` |
| Modelli di Whisper e ricerca delle voci | Hugging Face | altri |
| Elenchi di parole per lingua | FrequencyWords su GitHub | altri |

Un file che non ha l'impronta attesa viene scartato **prima** di essere aperto. Il motivo: [Motori nostri, con l'impronta](../Decisioni/Motori-con-impronta.md).

## Le nostre modifiche a whisper.cpp

- `engine/when-said.patch`: quando è detta ogni parola, senza rallentare;
- `engine/which-language.patch`: in che lingua si parla, detto nello stesso ascolto invece che in uno in più.

## Cambiare versione

1. Cambia `engine/whispercpp.version` (o `engine/parakeet.version`). Per rifare la stessa versione aggiungi un suffisso: `1.9.6-r2`.
2. Il push fa partire la compilazione, che prova ogni motore su voci vere e pubblica la release.
3. Copia le impronte nuove in `EngineFiles.cs`, insieme al numero di versione.
4. `scripts/check_engine.py` controlla che coincidano, a ogni push.

**Mai sostituire un file già pubblicato:** gli Scribe già installati ne controllano l'impronta e smetterebbero di funzionare.

## Scheda video o processore

- Le versioni con Vulkan coprono NVIDIA, AMD e Intel. Se la scheda fallisce a metà, il lavoro continua sul processore.
- Una scheda **integrata** non è sempre più veloce: Scribe misura tutti e due all'inizio di un lavoro, circa una volta al mese, e usa il migliore.
- «Analizza il server» è `plugins/Scribe/Jellyfin.Plugin.Scribe/Engines/Advisor.cs`. Restituisce dei **codici**, che la pagina traduce: a ogni codice nuovo serve il testo nelle due lingue.
