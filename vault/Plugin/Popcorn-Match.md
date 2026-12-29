# Popcorn Match

Si sceglie cosa guardare a colpi di swipe, insieme o da soli. [Guida per chi lo usa](https://devengreys25.github.io/jellyfin-reef/popcorn-match/) · [Note di versione](../../plugins/PopcornMatch/CHANGELOG.md)

## Com'è diviso

Tutto sta in `plugins/PopcornMatch/Jellyfin.Plugin.PopcornMatch`.

| Cosa | Dove |
|---|---|
| Tutta l'interfaccia: carte, match, ruota, sfida, schermo grande | `Web/client.js`, `Web/client.css` |
| Pagina per gli ospiti | `Web/guest.html` |
| Lettura dei QR | `Web/jsqr.js` (libreria di altri) |
| Le serate: chi c'è, voti, match | `Services/SessionStore.cs` |
| Il mazzo | `Services/CardBuilder.cs` |
| Serate passate e titoli rifiutati da tutti | `Services/EveningLog.cs` |
| Gusti, usati anche da What's Next | `Services/TasteLog.cs` |
| Ospiti senza account | `Controllers/GuestController.cs`, `Services/GuestGate.cs` |
| Il resto delle chiamate | `Controllers/PopcornMatchController.cs` |

## Da ricordare

- **Gli ospiti sono l'unica parte aperta a chi non ha un account.** Sono spenti all'inizio, entrano solo se chi ospita li accetta e possono solo votare in quella serata. Ogni modifica lì va pensata prima per la sicurezza.
- **Vale il limite di tutti:** un titolo che una persona del gruppo non può vedere in Jellyfin esce dal mazzo finché lei è dentro. Lo stesso per «solo titoli non visti».
- Quasi tutte le case usano Jellyfin senza https: fotocamera e «Condividi» devono avere un'alternativa che funziona anche così.
- Serve File Transformation: senza, il pulsante non può comparire.
- La pagina ha una prova sua in un browser vero: `.github/scripts/popcorn-page.py`.
