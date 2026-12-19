# Changelog

Tutte le modifiche rilevanti / All notable changes.

## 1.0.4

- Fine mazzo in modalità insieme: «Possibili match» divisi in «I tuoi possibili match» (manca il ♥ di qualcuno, con chi manca) e «Piaciuti agli altri», con il pulsante «♥ Anche a me» che può far scattare il match. Disponibile anche quando ci sono già match.
  End of deck in group mode: "Possible matches" split into "Your possible matches" (who is still missing) and "Liked by the others", with a "♥ Me too" button that can trigger a match. Also offered when there are already matches.
- La faccina affranta dopo un super ♥ respinto ora arriva davvero all'altra persona, che può ripensarci con un tocco.
  The heartbroken face after a turned-down super ♥ now really reaches the other person, who can reconsider with one tap.
- Scansione del QR: su http spiega che serve scattare la foto; dal vivo legge meglio i QR piccoli e vibra quando lo trova.
  QR scanning: on http it explains that a photo is needed; live scanning reads small QRs better and vibrates when it finds one.

## 1.0.3

- Il pulsante si mette prima di tutto il gruppo di icone in alto a destra (SyncPlay, trasmetti, ricerca) invece di sovrapporsi a una di esse.
  The button goes before the whole group of top-right icons (SyncPlay, cast, search) instead of overlapping one of them.

## 1.0.2

- Più sicuro con l'app Jellyfin per iOS: il pulsante non viene più inserito dentro l'intestazione di Jellyfin (gestita da React), ma galleggia accanto alla ricerca. Inserirlo dentro poteva bloccare l'interfaccia.
  Safer with the Jellyfin iOS app: the button is no longer put inside Jellyfin's header (managed by React) but floats next to search. Putting it inside could crash the interface.
- Il pulsante viene cercato solo all'avvio di Jellyfin (per pochi secondi), poi niente gira più in sottofondo. Cambiando pagina viene solo mostrato o nascosto: appare sulla home, mai sopra il player.
  The button is looked for only when Jellyfin starts (for a few seconds); after that nothing runs in the background. Changing page only shows or hides it: it appears on the home screen, never over the player.
- Su telefono la schermata non scorre più su e giù durante lo swipe: la pagina di Jellyfin sotto resta ferma e solo gli elenchi lunghi scorrono, senza trascinare tutto oltre i bordi.
  On phones the screen no longer moves up and down while swiping: Jellyfin's page underneath stays still and only long lists scroll, without dragging everything past their ends.
- Nuova impostazione «Mostra Popcorn Match nell'interfaccia di Jellyfin» per spegnerlo su tutti i dispositivi.
  New setting "Show Popcorn Match in Jellyfin's interface" to turn it off on every device.
- Interruttore d'emergenza per un solo browser: `?popcornmatch=off` / `?popcornmatch=on`.
  Emergency switch for one browser: `?popcornmatch=off` / `?popcornmatch=on`.

## 1.0.1

- Lo stesso profilo Jellyfin si può usare su più telefoni nella stessa serata: ognuno conta come una persona, con i suoi voti.
  One Jellyfin profile can now be used on several phones in the same session: each phone is its own person, with its own votes.
- Nuovo campo facoltativo «Il tuo nome nella serata» / New optional "Your name in the session" field.
- Riprendendo una serata dopo aver chiuso l'app si torna come la stessa persona / Resuming a session after closing the app keeps you as the same person.
- Virgolette inglesi nell'interfaccia in inglese / English quote marks in the English interface.

## 1.0.0

- Prima versione per Jellyfin 12 / First release for Jellyfin 12.
- Swipe insieme o da soli, match, quasi match, super mi piace con provocazioni e messaggio spezzacuore.
- Swipe together or alone, matches, near matches, super likes with provocations and heartbreak messages.
- QR a schermo e lettura del QR con la fotocamera / On-screen QR and camera scanning.
- Dettagli del titolo, punteggio Rotten Tomatoes, playlist «Da vedere», avvio sulla TV.
- Title details, Rotten Tomatoes score, "Watch later" playlist, play on TV.
- Interfaccia in italiano e inglese / Italian and English interface.
