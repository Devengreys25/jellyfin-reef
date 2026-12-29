# Motori nostri, con l'impronta

**Quando:** dicembre 2026

## Il problema
Scribe scarica un programma e lo esegue sul server di qualcuno. Se quel file cambiasse, per errore o per malizia, girerebbe con i permessi di Jellyfin.

## Cosa abbiamo scelto
- Compiliamo noi whisper.cpp, in pubblico, con un workflow che chiunque può leggere.
- L'impronta (SHA-256) di ogni file è **scritta dentro Scribe**. Un file diverso viene scartato prima di essere aperto.
- I file degli altri sono presi a una versione precisa, non «l'ultima».

## Il prezzo
Per cambiare un motore serve una versione nuova di Scribe, e un file pubblicato non si sostituisce mai. I passi: [I motori](../Scribe/Motori.md).
