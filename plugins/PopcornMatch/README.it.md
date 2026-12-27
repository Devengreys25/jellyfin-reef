# Popcorn Match per Jellyfin

![Popcorn Match](../../docs/popcorn-match/img/social.png)

*[Read in English](README.md)* · **[Documentazione con screenshot](https://devengreys25.github.io/jellyfin-reef/popcorn-match/)**

Popcorn Match chiude per sempre la discussione «cosa guardiamo?». Un pulsante nell'intestazione di Jellyfin apre
una schermata a swipe: tutti scorrono lo stesso mazzo di titoli della vostra libreria, ♥ se va bene, ✕ se no, e
quando un titolo piace a tutti scatta il **match**. Lo avviate sulla TV e via con i popcorn.

![Schermate](assets/screens-it.png)

- **Insieme o da soli**: una serata per tutto il divano con i match, oppure un giro da soli che finisce con la tua lista.
- **Si entra con un QR**: a schermo compaiono un QR grande e un codice di 4 caratteri. Gli altri lo inquadrano con la
  fotocamera, toccano **Inquadra il QR** nell'app, o scrivono il codice.
- **Filtri**: film o serie, generi, durata massima, solo titoli che nessuno di voi ha visto.
- **Dettagli al tocco**: trama, slogan, regia, cast, durata, lingue audio e sottotitoli, qualità (1080p, 4K, HDR).
- **Voti**: il voto del pubblico e, se i metadati ce l'hanno, il punteggio **Rotten Tomatoes**.
- **Annulla**: torni indietro fino a 3 swipe. I match già trovati restano.
- **Super mi piace**: uno per mazzo (ricaricato a ogni mazzo nuovo), con una **provocazione**: 40 frasi, 4 a caso
  ogni volta, o «Sorprendimi». Gli altri vedono la card evidenziata, se provano a scartarla compare «Fermo lì.» e se
  la scartano lo stesso ti arriva il **messaggio spezzacuore**, a cui puoi rispondere con una faccina affranta.
- **Serate in corso**: la schermata iniziale elenca le serate aperte sul server: **Entra** con un tocco, senza QR né
  codice. Da lì chiudi anche le tue serate vecchie.
- **Festeggiamento sul match**: popcorn e coriandoli; più match arrivati insieme compaiono in una sola finestra.
- **Avete finito tutti!**: quando l'ultimo vota l'ultima carta, lo sanno tutti.
- **Sfida a coppie**: un torneo tra i match, due locandine alla volta, votano tutti insieme (fino a 16).
- **Ruota della fortuna di squadra**: ognuno dà la sua spinta; decide il server e gira uguale su ogni telefono (fino a 40).
- **Schermo grande**: un tabellone per la TV con il QR, chi sta scorrendo, i match in diretta, la sfida o la ruota.
- **Salva in una raccolta**: tutti i match in una raccolta di Jellyfin, nuova o esistente.
- **SyncPlay**: guardate un match insieme, in sincrono, con il SyncPlay di Jellyfin (nei browser; non nell'app iOS).
- **Ospiti senza account** (spento di default): approvati dall'host, solo swipe. Vedi sotto.
- **I mi piace degli altri**: accanto agli avatar compare quanti ♥ ha messo finora ciascuno (si può disattivare).
- **Serate passate**: i match restano nella schermata iniziale per chi c'era; i titoli rifiutati da tutti restano fuori dal mazzo per un po'.
- **Da vedere**: il segnalibro salva un titolo nella tua playlist, visibile in tutte le app Jellyfin.
- **Avvio sulla TV**: dal match avvii il titolo su un tuo dispositivo con Jellyfin aperto.
- **Nessun match?** Guardate i **possibili match** (i vostri e quelli degli altri, con «♥ Anche a me») o **pescate altri titoli** e continuate.
- **Menu ⋯**: ricomincia il mazzo, rivedi il QR, o termina la serata per tutti.
- **Italiano e inglese**, sia nella schermata a swipe sia nelle impostazioni.
- **Privato**: resta tutto sul tuo server. Nessun servizio esterno, nessuna chiave API, nessun account.

Servono **Jellyfin 12.x** e il plugin [**File Transformation**](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation) di IAmParadox27, che aggiunge il pulsante all'interfaccia di Jellyfin
senza modificare file. Funziona nel browser e nelle app Jellyfin per iOS e Android (quelle che mostrano l'interfaccia
web di Jellyfin).

## Installazione

1. In Jellyfin vai su **Pannello di controllo → Plugin → Repository** e aggiungi tutti e due:
   ```
   https://raw.githubusercontent.com/Devengreys25/jellyfin-reef/main/manifest.json
   https://www.iamparadox.dev/jellyfin/plugins/manifest.json
   ```
2. Apri il **Catalogo**, installa **File Transformation** e **Popcorn Match**, e riavvia Jellyfin.
3. Ricarica Jellyfin con Ctrl+Shift+R (sul telefono chiudi e riapri l'app). In alto a destra compare il pulsante con le due carte.

Poi gli aggiornamenti arrivano in Jellyfin come per qualsiasi altro plugin.

<details>
<summary>Installazione a mano</summary>

Scarica lo zip dell'ultima [release](https://github.com/Devengreys25/jellyfin-reef/releases), estrailo in una
cartella chiamata `Popcorn Match_<versione>` dentro la cartella `plugins` di Jellyfin
(`/var/lib/jellyfin/plugins` su Debian/Ubuntu, `config/plugins` con Docker) e riavvia Jellyfin.

</details>

<details>
<summary>Compilarlo dal sorgente</summary>

Con il [.NET SDK 10](https://dotnet.microsoft.com/download) (o Docker) sul server Jellyfin:

```bash
git clone https://github.com/Devengreys25/jellyfin-reef.git
cd jellyfin-reef/plugins/PopcornMatch
bash install.sh                   # oppure: bash install.sh /percorso/di/jellyfin/config/plugins
```

Lo script compila il plugin, toglie le versioni precedenti, lo installa e riavvia Jellyfin (systemd).

</details>

<details>
<summary>Senza File Transformation</summary>

Installa il plugin **JavaScript Injector** e aggiungi questo script:

```js
const s = document.createElement('script');
s.src = '../PopcornMatch/client.js';
s.defer = true;
document.head.appendChild(s);
```

</details>

## Come funziona una serata

1. Tocca il pulsante con le due carte, scegli **Insieme**, imposta i filtri e premi **Crea la serata e mostra il QR**.
2. Gli altri inquadrano il QR (o aprono Popcorn Match nell'app e scrivono il codice). Ogni telefono conta come una persona, anche con lo stesso profilo Jellyfin.
3. Ognuno scorre lo stesso mazzo sul proprio telefono. Tocca una card per i dettagli.
4. Quando un titolo piace a tutti: **È un match**. Lo avvii su un dispositivo o lo guardi lì.
5. A fine mazzo: i match, oppure i quasi match e **Pesca altri titoli**.

**Da solo**: stessi filtri, poi metti ♥ a quello che ti ispira e premi **Fatto** per vedere la tua lista.
**Scegli tu per me** ne sceglie uno tra i più votati.

### Decidere tutti insieme

![Decidere insieme](assets/screens2-it.png)

Troppi match? Avviate la **Sfida a coppie** (tabellone sorteggiato, votano tutti ogni sfida, pareggi per sorteggio)
o la **Ruota della fortuna** (ognuno tiene premuto e lascia per spingerla; con più di 16 match il pulsante della
sfida passa la mano alla ruota). Il vincitore va dritto su un dispositivo, su SyncPlay o in una raccolta.

### Sullo schermo grande

![Schermo grande](assets/board-it.png)

Apri Popcorn Match sulla TV e tocca l'icona della TV accanto a una serata in **Serate in corso**. La TV guarda
soltanto: non entra nella serata.

### Ospiti senza account

Spento di default: lo attiva un amministratore nelle impostazioni. Poi l'host tocca **Invita ospiti** nella sala d'attesa e mostra un secondo QR. L'ospite lo apre con la fotocamera normale del telefono, scrive un nome e aspetta: **ogni ospite va fatto entrare dall'host**.

Cosa lo rende sicuro:

- Un ospite può solo fare swipe in quella serata (♥, passa, super ♥, annulla, possibili match). Niente libreria, niente riproduzione, niente lista «Da vedere», nessun'altra pagina di Jellyfin, nessun account o token di Jellyfin.
- Il QR ospiti contiene un invito casuale da 256 bit, valido un'ora, che l'host può rinnovare o chiudere quando vuole. Sta dopo il `#` del link, quindi non finisce mai nei log del server, e viene tolto dalla barra degli indirizzi appena la pagina lo legge.
- Ogni ospite riceve un suo segreto casuale da 256 bit; il server conserva solo le impronte (hash) di inviti e segreti.
- Ogni tentativo fallito o respinto risponde allo stesso modo. Massimo 6 tentativi d'ingresso per indirizzo ogni 10 minuti, 5 ospiti in attesa, da 1 a 10 ospiti per serata (4 di default).
- Gli ospiti non vedono mai il codice della serata né l'id utente Jellyfin di nessuno. L'host può rimuovere un ospite in qualsiasi momento; spegnendo l'opzione tutti gli ospiti vengono esclusi subito.
- La pagina ospiti invia intestazioni di sicurezza rigide (una Content Security Policy che permette solo i suoi file, niente incorniciamento, niente cache, niente referrer).
- Le locandine arrivano dall'indirizzo delle immagini di Jellyfin, che Jellyfin serve già senza login.

## Impostazioni

**Pannello di controllo → Plugin → Popcorn Match** (in italiano e inglese). Funziona tutto già con i valori predefiniti.

| Impostazione | Predefinito | A cosa serve |
|---|---|---|
| Lingua dell'interfaccia | Automatica | La lingua di Jellyfin di ogni utente (italiano o inglese), oppure fissa |
| Serate in corso | Attive | Gli utenti del server vedono le serate di gruppo aperte e ci entrano con un tocco |
| Ospiti senza account | Spento | Gli host possono invitare ospiti che possono solo fare swipe; vedi sopra |
| Ospiti massimi per serata | 4 | Da 1 a 10 |
| Modalità da solo | Attiva | Mostra «Da solo» accanto a «Insieme» |
| Super mi piace | Attivo, 1 a serata | Quanti super ♥ ha ciascuno per serata (0–10) |
| Swipe annullabili | 3 | Da 0 a 10 di fila |
| Mostra i mi piace degli altri | Attivo | Il numero di ♥ accanto agli avatar |
| Punteggio Rotten Tomatoes | Attivo | Compare se il titolo lo ha nei metadati |
| «Scegli tu per me» | Tra i 3 migliori | A caso tra i tre più votati, sempre il migliore, o a caso |
| Titoli per mazzo | 40 | Da 5 a 200 |
| Durata massima proposta | 150 min | Preselezionata quando crei la serata; 0 = qualsiasi |
| Aggiornamenti tra telefoni | 3 s | Ogni quanto i telefoni controllano le novità (1–10 s) |
| Titoli rifiutati da tutti: non riproporli per | 30 giorni | 0 = possono tornare subito; se restano meno di 10 titoli, tornano in fondo al mazzo |
| Conserva i match delle serate passate | Attivo | «Serate passate» nella schermata iniziale, solo per chi c'era |
| Chiudi le serate inattive dopo | 240 min | Di una serata chiusa restano solo i match |
| Nome della playlist | Da vedere / Watch later | Una playlist per utente |
| Provocazioni e messaggi spezzacuore | Quelli del plugin | I tuoi, uno per riga, per lingua |

## Se qualcosa non va

- **Non vedo il pulsante**: controlla che File Transformation sia installato e che
  `journalctl -u jellyfin | grep "Popcorn Match"` dica «script added to the web interface». Ricarica con Ctrl+Shift+R.
  Con temi che nascondono l'intestazione compare un pulsante viola rotondo in basso a destra nella Home.
- **La fotocamera scatta una foto invece del mirino**: i browser concedono la fotocamera dal vivo solo su HTTPS.
  Su `http://` scatti una foto al QR e viene letta da lì.
- **Il QR non funziona fuori casa**: contiene l'indirizzo con cui hai aperto Jellyfin; `192.168.x.x` funziona solo sul tuo Wi-Fi.
- **Non vedo il punteggio Rotten Tomatoes**: Jellyfin lo salva come voto della critica, di solito dal provider OMDb.
- **SyncPlay non parte sull'iPhone**: l'app Jellyfin per iOS non segue i gruppi SyncPlay. Usa Safari (Condividi → Aggiungi alla schermata Home).
- **Schermata nera nell'app iOS o in Safari dopo l'installazione o un aggiornamento**: aggiorna alla 1.0.6 o successiva. Per escludere Popcorn Match, togli la spunta a **Mostra Popcorn Match nell'interfaccia di Jellyfin** nelle sue impostazioni (da un browser) e ricarica l'app. Su un solo browser, `?popcornmatch=off` alla fine dell'indirizzo lo spegne.
- **Più persone, un solo profilo Jellyfin**: nessun problema. Ogni telefono conta come una persona; scrivete **Il tuo nome nella serata** per distinguervi.
- **Nessun dispositivo su cui avviare**: apri l'app Jellyfin sulla TV con il tuo utente.

Il controllo parentale è rispettato per tutti quelli che entrano. Il mazzo viene dalla libreria di chi crea la serata, con i suoi permessi. Se entra qualcuno che in Jellyfin non può vedere alcuni di quei titoli (controllo parentale, una libreria che non è sua), quei titoli escono dal gioco per tutti e al loro posto ne arrivano altri che potete vedere insieme; tornano quando quella persona esce. Gli ospiti senza account vedono quello che possono vedere tutti i presenti.

## Traduzioni

I testi sono in `Jellyfin.Plugin.PopcornMatch/Web/client.js` (schermata a swipe) e
`Jellyfin.Plugin.PopcornMatch/Configuration/configPage.html` (impostazioni). Per aggiungere una lingua copia il
blocco inglese in entrambi, traducilo e apri una pull request.

## Licenza

[MIT](LICENSE). Popcorn Match non è affiliato al progetto Jellyfin né a Rotten Tomatoes.

Terze parti: **qrcode-generator** 2.0.4 di Kazuhiko Arase (MIT, in `Web/client.js`; «QR Code» è un marchio registrato
di DENSO WAVE INCORPORATED) e **jsQR** 1.4.0 di Cosmo Wolfe (Apache-2.0, `Web/jsqr.js`, licenza in
[`licenses/jsQR-LICENSE.txt`](licenses/jsQR-LICENSE.txt)).

Parte di [Reef](../../README.it.md), scritto in gran parte con l'AI: [come è fatto](../../README.it.md#come-è-fatto).
