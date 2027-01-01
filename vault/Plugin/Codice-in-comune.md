# Il codice in comune

La cartella `plugins/Shared` non è una libreria: i suoi file vengono **compilati dentro** ogni plugin che li usa (vedi `Compile Include` nei `.csproj`). Così ogni plugin funziona da solo e due versioni diverse non si pestano i piedi.

| File | Cosa fa |
|---|---|
| `plugins/Shared/WebScript.cs` | Aggiunge lo script del plugin all'interfaccia web, attraverso File Transformation |
| `plugins/Shared/Channels.cs` | Messaggi su Telegram, Discord e ntfy |
| `plugins/Shared/DeletedUsers.cs` | Quando un utente viene eliminato, ne cancella le tracce |
| `plugins/Shared/SameTitle.cs` | Lo stesso film in due librerie è un film solo |
| `plugins/Shared/WholeSeries.cs` | Una serie con le stagioni su due dischi è una serie sola |

Popcorn Match, Health Check, Series Radar e Scribe li prendono tutti; What's Next prende solo gli ultimi tre.

## Aggiungere uno script a Jellyfin

`WebScript` chiede a File Transformation di modificare `index.html` mentre viene servito: **nessun file sul disco cambia**. Due attenzioni, imparate a nostre spese:

- L'espressione che sceglie il file deve essere **ancorata**, altrimenti prende anche altri file che contengono «index.html» nel nome.
- La pagina modificata deve dichiarare **UTF-8 come prima cosa** (`EnsureUtf8`), altrimenti le icone di Jellyfin diventano caratteri strani.

## Righe uguali in più pagine

Due blocchi sono identici in quattro pagine delle impostazioni. `scripts/check_page.py` controlla che lo restino: se ne cambi uno, cambia tutti.

- `reef:channels`: «Copia i canali da un altro plugin».
- `reef:buttons`: dice **perché i pulsanti non ci sono** dentro Jellyfin, e solo quando mancano davvero. Guarda la pagina aperta, quella che il server dà adesso e lo stato di File Transformation: manca, va riavviato Jellyfin, è spento, è appena partito, o il browser mostra ancora la pagina vecchia. Chi non vuole i pulsanti può dirgli di non ripeterlo.
