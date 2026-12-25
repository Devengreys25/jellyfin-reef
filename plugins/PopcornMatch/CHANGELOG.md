# Changelog

Tutte le modifiche rilevanti / All notable changes.

## 1.0.21

- Se Jellyfin non risponde mentre la pagina delle impostazioni si apre, «Salva» non scrive più i campi vuoti sopra le impostazioni che avevi: ti chiede di ricaricare la pagina. Se il salvataggio non riesce, ora lo dice.
  When Jellyfin doesn't answer while the settings page opens, "Save" no longer writes the empty fields over the settings you had: it asks you to reload the page. When saving doesn't work, it now says so.

## 1.0.20

- Un film presente in due librerie (HD e 4K) è una carta sola nel mazzo. Se qualcuno ha già visto una delle due copie, non esce nemmeno l'altra.
  A film that is in two libraries (HD and 4K) is a single card in the deck. If someone has watched one of the two copies, the other doesn't come up either.
- I voti vengono salvati su disco quando vi fermate un momento, non a ogni gesto: più leggero per chi ha Jellyfin su una scheda SD.
  Votes are saved to disk when you pause for a moment, not at every swipe: lighter for those with Jellyfin on an SD card.

## 1.0.19

- Quando un utente viene eliminato da Jellyfin, vengono cancellati anche i suoi swipe e le sue serate passate. Gli altri che c'erano tengono le loro.
  When a user is deleted from Jellyfin, their swipes and past evenings go too. The others who were there keep theirs.
- L'installazione dai sorgenti (install.sh) mette la versione giusta, e funziona di nuovo anche con Docker.
  Installing from source (install.sh) sets the right version, and works again with Docker too.
- Grande schermo: quando la ruota girava, lo schermo della TV si bloccava lì e non mostrava più niente. Ora fa vedere la ruota che gira, il film uscito e tutto quello che viene dopo.
  Big screen: when the wheel turned, the TV froze there and showed nothing more. Now it shows the wheel turning, the film that came out and everything after it.
- Schermata iniziale: scegliere un genere o una durata non riporta più in cima alla pagina, e se qualcuno apre una serata mentre scrivi il codice o inquadri il QR, il testo e la fotocamera restano dove sono.
  Start screen: choosing a genre or a length no longer takes you back to the top, and when someone opens a session while you type the code or frame the QR, your text and the camera stay as they are.
- «Condividi» copia il link anche quando Jellyfin è aperto senza https, come succede in quasi tutte le case. Prima il pulsante non faceva niente.
  "Share" copies the link even when Jellyfin is opened without https, as in most homes. Before, the button did nothing.
- Rete lenta: lo stesso avviso non compare più due o tre volte, una carta già votata non torna, una serata chiusa resta chiusa, e se la rete manca per un momento si può ancora rientrare con «Riprendi».
  Slow network: the same news no longer comes up two or three times, a card already voted doesn't come back, a closed session stays closed, and after a moment without network you can still go back in with "Resume".

## 1.0.18

- **«Solo titoli non visti» vale per tutti.** Finora contava solo chi creava la serata. Ora il mazzo tiene i titoli che nessuno di voi ha visto: quando entra qualcuno, quelli che ha già visto escono dal gioco e ne arrivano altri. Vale per chi entra con il proprio profilo Jellyfin; i match già fatti restano.
  **"Only unwatched titles" counts for everyone.** Until now only whoever created the session counted. Now the deck keeps the titles none of you has watched: when someone comes in, the ones they have already seen go out of play and others take their place. It counts for those who join with their own Jellyfin profile; the matches already made stay.
- **Serate passate.** I match di una serata non spariscono più quando la chiudi: li ritrovi nella schermata iniziale, solo se c'eri. Ognuno può togliere una serata dal proprio elenco.
  **Past evenings.** The matches of a session no longer disappear when you close it: you find them on the start screen, only if you were there. Everyone can remove an evening from their own list.
- I titoli rifiutati da tutti non tornano nel mazzo per 30 giorni (si cambia nelle impostazioni). Se con i filtri scelti restano pochi titoli, tornano in fondo.
  Titles everyone refused don't come back in the deck for 30 days (you can change it in the settings). When the chosen filters leave few titles, they come back at the end.

## 1.0.17

- **Controllo parentale per tutti.** Finora contavano solo i permessi di chi creava la serata: un profilo con limiti poteva entrare e vedere titoli, locandine e trame che in Jellyfin gli sono nascosti. Ora i titoli che qualcuno non può vedere escono dal gioco finché è dentro, al loro posto ne arrivano altri che potete vedere tutti, e tornano quando esce. Vale anche per lo schermo grande.
  **Parental controls for everyone.** Until now only the permissions of whoever created the session counted: a restricted profile could come in and see titles, posters and plots that Jellyfin hides from them. Now the titles someone can't see go out of play while they are in, others you can all watch take their place, and they come back when that person leaves. It holds for the big screen too.
- Quando qualcuno esce, quello che piace a tutti i rimasti diventa un match, e la ruota o la sfida a coppie non aspettano più il suo voto.
  When someone leaves, what everyone still there likes becomes a match, and the wheel or the head-to-head no longer wait for their vote.
- Annullare uno swipe toglie anche il match che aveva fatto.
  Undoing a swipe also takes away the match it had made.
- Chi vince la sfida a coppie si vede su tutti i telefoni e sullo schermo grande: prima il primo telefono che lo riceveva lo toglieva agli altri.
  The winner of the head-to-head shows on every phone and on the big screen: before, the first phone to get it took it away from the others.

## 1.0.16

- Le icone dell'interfaccia di Jellyfin non si vedono più come caratteri strani («î€·»): la pagina modificata dichiara di essere UTF-8 come prima cosa, così il browser non sbaglia codifica.
  Jellyfin's interface icons no longer show as odd characters ("î€·"): the changed page declares UTF-8 first thing, so the browser doesn't guess the wrong encoding.

## 1.0.15

- I mi piace e i no di ogni utente restano anche dopo la sessione, e What's Next li usa per i suoi consigli. Gli ospiti non vengono ricordati. Si può spegnere nelle impostazioni.
  Each user's likes and nos are kept after the session, and What's Next uses them for its picks. Guests are never remembered. It can be turned off in the settings.
- Popcorn Match ora sta nel repository [Reef](https://github.com/Devengreys25/jellyfin-reef), con gli altri plugin: un solo indirizzo in Jellyfin per tutti.
  Popcorn Match now lives in the [Reef](https://github.com/Devengreys25/jellyfin-reef) repository, with the other plugins: one address in Jellyfin for all of them.

## 1.0.14

- Con più di 16 match, «Sfida a coppie» lascia decidere la ruota della fortuna, che ora accetta fino a 40 titoli (oltre 16 spicchi senza scritte).
  With more than 16 matches, "Head-to-head" lets the wheel of fortune decide; the wheel now takes up to 40 titles (above 16 slices, without labels).
- Sfida a coppie: torneo tra i match con tabellone casuale; due locandine alla volta, tutti votano insieme, chi vince passa al turno dopo (pareggio deciso per sorteggio) fino al vincitore. Si vede anche sullo schermo grande.
  Head-to-head: a tournament between the matches with a random bracket; two posters at a time, everyone votes together, the winner goes through (ties settled by draw) until the champion. Also shown on the big screen.
- «Avete finito tutti!»: quando l'ultimo vota l'ultima carta, tutti ricevono l'avviso con il numero di match e le scorciatoie (ruota, match, possibili match).
  "Everyone's done!": when the last person votes the last card, everyone is told, with the number of matches and shortcuts (wheel, matches, possible matches).
- Ruota della fortuna di squadra: ognuno dà la sua spinta tenendo premuto e lasciando al momento giusto; quando tutti hanno spinto il server decide e la ruota gira uguale su ogni dispositivo.
  Team wheel of fortune: everyone gives a push by holding and letting go at the right moment; once all have pushed the server decides and the wheel spins the same on every device.
- Schermo grande: da «Serate in corso», l'icona TV apre un tabellone per la TV con QR, chi gioca e a che punto è, i match in arrivo e la ruota.
  Big screen: from "Sessions in progress", the TV icon opens a board for the TV with the QR, who is playing and how far along, incoming matches and the wheel.
- Festeggiamento sul match: popcorn e coriandoli che cadono (disattivati se il dispositivo chiede meno animazioni).
  Match celebration: falling popcorn and confetti (off when the device asks for reduced motion).
- Più match arrivati insieme si vedono in un'unica finestra «3 nuovi match!» invece che uno dopo l'altro.
  Several matches arriving together show in one "3 new matches!" window instead of one after another.
- I ♥ accanto ai profili in alto contano solo il mazzo corrente; con un nuovo mazzo ognuno ritrova il suo super ♥.
  The ♥ next to profiles at the top count the current deck only; a new deck gives everyone their super ♥ back.

## 1.0.13

- Sala d'attesa: per ogni persona si vede se «sta scorrendo · N voti» o «non ha ancora iniziato», e arriva l'avviso «Giulia ha iniziato a scorrere».
  Lobby: each person shows "swiping · N votes" or "hasn't started yet", with a "Julia started swiping" notice.
- «Serate in corso» elenca anche le tue serate precedenti (comprese quelle da solo) con «Chiudi» e «Chiudi tutte le mie serate». Può chiuderle l'utente che le ha create o un amministratore.
  "Sessions in progress" also lists your previous sessions (solo ones included) with "Close" and "Close all my sessions". The user who created them or an administrator can close them.
- Nell'app Jellyfin per iOS, che non segue i gruppi SyncPlay, «Guardate insieme» spiega di usare Safari e offre «Apri in Safari» e «Copia l'indirizzo».
  In the Jellyfin iOS app, which doesn't follow SyncPlay groups, "Watch together" explains to use Safari and offers "Open in Safari" and "Copy the address".

## 1.0.12

- SyncPlay: le richieste a SyncPlay passano dalla connessione dell'app Jellyfin stessa, così l'ingresso nel gruppo vale per quel dispositivo anche nell'app iOS (prima il telefono poteva risultare fuori dal gruppo).
  SyncPlay: SyncPlay requests go through the Jellyfin app's own connection, so joining the group counts for that very device, iOS app included (before, the phone could end up outside the group).

## 1.0.11

- SyncPlay: l'invito compare subito anche se è aperta la finestra di un match o i dettagli di un titolo; dopo «Non ora» quella finestra torna.
  SyncPlay: the invite shows at once even over a match pop-up or a title's details; after "Not now" that window comes back.

## 1.0.10

- SyncPlay: l'invito entra da solo nel gruppo dopo 5 secondi (si può dire «Non ora»), e Popcorn Match si chiude appena il film parte sul dispositivo, così il player non resta mai nascosto dietro la lista dei match.
  SyncPlay: the invite joins the group by itself after 5 seconds ("Not now" is still there), and Popcorn Match closes as soon as the film starts on the device, so the player is never hidden behind the matches list.
- Avviso alla stanza: quando qualcuno apre la lista dei match, gli altri vedono «Giulia sta guardando i match (3)».
  Room notice: when someone opens the matches list, the others see "Giulia is looking at the matches (3)".
- Il pulsante di Popcorn Match non compare più durante la riproduzione di un video, a schermo intero o sulle altre pagine (anche quando Jellyfin cambia pagina senza cambiare indirizzo).
  The Popcorn Match button no longer shows during video playback, in fullscreen or on other pages (also when Jellyfin changes page without changing address).
- SyncPlay: l'invito arriva anche a chi ha chiuso Popcorn Match durante una serata di gruppo.
  SyncPlay: the invite also reaches people who closed Popcorn Match during a group session.

## 1.0.9

- SyncPlay: da un match, «Guardate insieme con SyncPlay» crea un gruppo SyncPlay di Jellyfin, invita gli altri della serata (con account) e con «Avvia per tutti» fa partire il film in sincrono su ogni dispositivo. Usa i permessi SyncPlay di ogni utente.
  SyncPlay: from a match, "Watch together with SyncPlay" creates a Jellyfin SyncPlay group, invites the others in the session (with an account) and "Start for everyone" plays the film in sync on every device. Uses each user's SyncPlay permissions.

## 1.0.8

- Super ♥: 40 frasi per lingua, 4 pescate a caso ogni volta, più «Altre frasi» e «Sorprendimi». 20 messaggi spezza cuore per lingua.
  Super ♥: 40 lines per language, 4 picked at random each time, plus "More lines" and "Surprise me". 20 heartbreak lines per language.
- «Salva in una raccolta»: a fine serata tutti i match (o la lista da solo) finiscono in una raccolta di Jellyfin, nuova o già esistente. Serve il permesso di gestire le raccolte.
  "Save to a collection": at the end, all matches (or the solo list) go into a Jellyfin collection, new or existing. Requires permission to manage collections.

## 1.0.7

- «Serate in corso» nella schermata iniziale: le serate di gruppo aperte sul server, con «Entra» per unirsi con un tocco, senza QR né codice. Si può spegnere nelle impostazioni.
  "Sessions in progress" on the start screen: open group sessions on the server, with "Join" to hop in with one tap, no QR or code. Can be turned off in the settings.

## 1.0.6

- Corretta la schermata nera nell'app iOS e in Safari dopo un aggiornamento: il plugin chiedeva a File Transformation di modificare ogni file il cui nome somigliava a «index.html» e, se non trovava `</body>`, aggiungeva il tag alla fine del file. Ora tocca solo il vero `index.html` e solo se è una pagina HTML.
  Fixed the black screen in the iOS app and Safari after an update: the plugin asked File Transformation to change every file whose name looked like "index.html" and, without `</body>`, appended its tag at the end. Now only the real `index.html` is touched, and only if it is an HTML page.
- Lo script porta il numero di versione nell'indirizzo, così dopo un aggiornamento nessun dispositivo usa una copia vecchia.
  The script address carries the version, so after an update no device keeps an old copy.

## 1.0.4

- Ospiti senza account Jellyfin (spento di default): QR ospiti con invito da 256 bit valido un'ora, ogni ospite va approvato dall'host, l'ospite può solo fare swipe in quella serata. Solo hash lato server, limiti ai tentativi, intestazioni di sicurezza rigide, l'host può rimuovere gli ospiti.
  Guests without a Jellyfin account (off by default): guest QR with a 256-bit invite valid for an hour, each guest approved by the host, guests can only swipe in that session. Hashes only on the server, rate limits, strict security headers, the host can remove guests.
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
