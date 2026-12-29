# Errori già fatti

Con la causa, per non rifarli. In cima i più recenti.

## Pagina vuota dal menu laterale (Health Check, 1.0.12–1.0.18)

**Si vedeva:** pagina senza testi e «Le impostazioni non si sono caricate».
**Causa:** la pagina usava un metodo nuovo di Jellyfin, `getCurrentUserId`. Dal menu laterale è `Web/page.html` a fare le veci di Jellyfin, e quel metodo non c'era.
**Perché non ce ne siamo accorti:** le prove aprivano solo la pagina dal Pannello di controllo.
**Ora:** `.github/scripts/settings-pages.py` la apre in tutti e due i modi, da amministratore e da profilo abilitato.

## Un'azione riuscita che dice «non riuscito»

**Causa:** il client di Jellyfin, se gli chiedi JSON, prende una risposta vuota ma riuscita per un errore.
**Ora:** le pagine leggono la risposta da sole, senza chiedere JSON al client.

## «Non trovato» che arriva come «tutto bene»

**Causa:** in C#, in un metodo che restituisce `ActionResult<object>`, `x ? NotFound() : dati` manda il `NotFound` come contenuto di una risposta riuscita.
**Ora:** due `return` separati. Lo controlla `scripts/check_answers.py`.

## «Salva» che cancella le impostazioni

**Causa:** Jellyfin non rispondeva mentre la pagina si apriva, i campi restavano vuoti e «Salva» li scriveva.
**Ora:** senza impostazioni lette non si salva. Vale per tutti i plugin.

## Icone di Jellyfin come caratteri strani

**Causa:** la pagina modificata non dichiarava UTF-8 all'inizio.
**Ora:** ci pensa `EnsureUtf8`, in `plugins/Shared/WebScript.cs`.

## Un disco scollegato, migliaia di file «mancanti»

**Causa:** un disco assente lascia una cartella vuota, uguale a quella di file cancellati.
**Ora:** `OfflineFolders.cs` in Health Check: un problema solo, e le scelte fatte restano.

## La serie su due dischi

**Causa:** Jellyfin la mostra come una, ma dentro sono due serie. Chiedere gli episodi di una dà solo metà.
**Ora:** `plugins/Shared/WholeSeries.cs`. Usalo ogni volta che chiedi gli episodi di una serie.

## Il greco non riconosciuto

**Causa:** Jellyfin scrive il codice del greco in modo diverso dalle altre lingue, e i sottotitoli risultavano assenti.
**Regola:** mai confrontare i codici delle lingue come testo; passa da `LanguageCodes.cs` o `Languages.cs`.

## Il lavoro andato perso con l'aggiornamento

**Si vedeva:** Scribe aggiornato, ma ore di lavoro fatte dalla versione vecchia.
**Causa:** Jellyfin usa la versione nuova solo dopo il riavvio.
**Ora:** la pagina dice quale versione lavora e se una aspetta il riavvio.

## Schermate che mentono

**Si vedeva:** immagini delle guide con pulsanti vecchi, un codice al posto di una frase, l'interfaccia nella lingua sbagliata.
**Causa:** dati finti rimasti indietro, e nessuno che le riguardasse.
**Regola:** quando cambia una pagina, [rifai le schermate](../Guide/Schermate-e-video.md) e guardale.
