# Nessun plugin dipende da un altro

**Quando:** dicembre 2026

## Il problema
What's Next può usare i dati di Series Radar, Health Check può chiedere sottotitoli a Scribe. Ma chi ne installa uno solo non deve accorgersi di niente.

## Cosa abbiamo scelto
Ognuno cerca l'altro **per nome mentre gira**. Se non c'è, quella parte non compare. Si scambiano solo testo. Come funziona: [Come si parlano i plugin](../Plugin/Tra-i-plugin.md).

## Cosa abbiamo scartato
Una libreria comune: Jellyfin carica ogni plugin per conto suo, e due versioni diverse della stessa libreria sono una fonte di errori difficili da capire.

## L'eccezione
**File Transformation**, di un altro autore, serve a chi aggiunge un pulsante o una voce di menu. Popcorn Match non può farne a meno; gli altri funzionano anche senza, dalla loro pagina. L'alternativa era modificare i file di Jellyfin sul disco: un aggiornamento li cancella e in Docker spesso non si possono scrivere.
