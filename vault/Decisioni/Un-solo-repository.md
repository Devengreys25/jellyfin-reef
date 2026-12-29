# Un repository e un solo indirizzo

**Quando:** dicembre 2026

## Il problema
I plugin erano in repository separati, ognuno con il suo indirizzo da aggiungere a Jellyfin e la stessa manutenzione da rifare ogni volta.

## Cosa abbiamo scelto
Un repository, un catalogo (`manifest.json`), un elenco dei plugin (`plugins.json`). Ogni plugin ha comunque la sua versione e le sue note.

## Cosa abbiamo scartato
- **Un plugin unico:** chi vuole i sottotitoli non deve installare anche le email.
- **Repository separati:** correggere la stessa cosa in cinque posti.

## Conseguenze
Il codice comune si [compila dentro ogni plugin](../Plugin/Codice-in-comune.md). Una modifica lì li riguarda tutti, e fa ripartire le prove di tutti.
