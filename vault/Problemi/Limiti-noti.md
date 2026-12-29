# Limiti noti

Cose che sappiamo e che non sono errori da correggere in fretta.

## Scribe

- **Tutti e due i motori sbagliano:** se nessuno sente la parola giusta, Scribe non può saperla. Si corregge a mano, dalla matita accanto al file.
- **Lingue inventate:** si scrive «[in un'altra lingua]», non cosa viene detto.
- **La parola evidenziata** funziona solo con i sottotitoli creati ascoltando il film, e sulle TV solo in `.ass`.
- **Alcune TV** con i file `.ass` fanno ricodificare il video al server.
- **I nomi** dipendono da quello che Wikipedia, TVmaze e Jellyfin sanno del titolo.
- **La durata** cambia moltissimo da un computer all'altro: da pochi minuti a molte ore.

## Gli altri

- **Pulsanti e voci di menu** ci sono solo nell'interfaccia web e nelle app che la usano, e solo con File Transformation.
- **Series Radar** conosce le serie che conosce TVmaze.
- **«In numeri» di What's Next** è una stima: Jellyfin ricorda solo l'ultima volta che hai visto un titolo.
- **Outlook su Windows** non mostra le immagini di sfondo nelle email.

## Il progetto

- Le email di esempio nella guida di What's Next non mostrano i link «Non mi interessa» e «Già visto»: vanno rifatte con `plugins/WhatsNext/tools/EmailPreview`.
