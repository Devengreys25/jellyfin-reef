<p align="center"><img src="assets/banner.png" alt="Popcorn Match" width="820"></p>

<p align="center">
  <b>Scegliete cosa guardare a colpi di swipe, insieme o da soli, dentro Jellyfin.</b><br>
  <i>Pick what to watch by swiping, together or alone, right inside Jellyfin.</i><br><br>
  <a href="#italiano">Italiano</a> · <a href="#english">English</a>
</p>

<p align="center"><img src="assets/screens.png" alt="Schermate di Popcorn Match" width="100%"></p>

---

<a id="italiano"></a>

## Italiano

Popcorn Match è un plugin per **Jellyfin 12** che aggiunge un pulsante nell'intestazione di Jellyfin. Si apre una schermata a swipe: ognuno scorre i titoli della libreria, ♥ se gli va, ✕ se no, e quando un titolo piace a tutti scatta il **match**. Funziona nel browser e nelle app Jellyfin per iOS e Android, senza aprire altre app o pagine.

### Funzioni

- **Insieme**: crei una serata e sullo schermo compaiono un **QR** e un codice di 4 caratteri. Gli altri inquadrano il QR, oppure toccano **Inquadra il QR** o scrivono il codice nell'app.
- **Da solo**: metti ♥ a quello che ti ispira, poi premi **Fatto** per vedere la tua lista e scegliere, oppure lasci scegliere al plugin.
- **Dettagli**: tocca la card per trama, slogan, regia, cast, durata, lingue audio e sottotitoli, qualità (1080p, 4K, HDR).
- **Voti**: voto del pubblico (★) e, se c'è nei metadati, il punteggio **Rotten Tomatoes**.
- **Annulla**: torna indietro fino a 3 swipe (configurabile). I match trovati restano.
- **Super mi piace**: uno a serata (configurabile), con una **provocazione** a scelta. Gli altri vedono la card evidenziata e, se provano a scartarla, compare «Fermo lì.». Se la scartano lo stesso, arriva un **messaggio spezzacuore**.
- **Mi piace degli altri**: accanto agli avatar compare quanti ♥ ha messo ciascuno (si può disattivare).
- **Da vedere**: il segnalibro salva il titolo in una playlist personale, visibile in tutte le app Jellyfin.
- **Avvio sulla TV**: dal match scegli un tuo dispositivo con Jellyfin aperto e il titolo parte lì.
- **Fine mazzo**: se non c'è match vedi i **quasi match** (chi ha messo ♥ a cosa) e puoi **pescare altri titoli** senza chiudere la serata.
- **Menu ⋯**: ricomincia il mazzo, rivedi codice e QR, termina la serata.
- **Italiano e inglese**: automatico (lingua dell'app di ognuno) o fisso.

### Requisiti

| | |
|---|---|
| Jellyfin | **12.0** o successivo |
| Plugin consigliato | **File Transformation**: aggiunge l'interfaccia senza toccare file. In alternativa va bene **JavaScript Injector**. |
| App | Browser, «Jellyfin» per iOS, «Jellyfin» per Android. Le app native (Swiftfin, app TV) non mostrano lo swipe, ma possono ricevere il titolo da avviare. |

### Installazione dal catalogo (consigliata)

1. In Jellyfin vai su **Dashboard › Plugin › Repository** e aggiungi:
   - **File Transformation**: `https://www.iamparadox.dev/jellyfin/plugins/manifest.json`
   - **Popcorn Match**: `https://raw.githubusercontent.com/Devengreys25/popcorn-match/main/manifest.json`
2. Dal **Catalogo** installa File Transformation e Popcorn Match.
3. Riavvia Jellyfin e ricarica la pagina (Ctrl+Shift+R). Il pulsante con le due carte compare in alto a destra.

### Installazione manuale

1. Scarica lo zip dall'ultima [release](https://github.com/Devengreys25/popcorn-match/releases).
2. Ferma Jellyfin e scompatta lo zip in `plugins/PopcornMatch_<versione>/` dentro la cartella dati di Jellyfin (pacchetto Debian/Ubuntu: `/var/lib/jellyfin/plugins/`; Docker: `/config/plugins/`).
3. Riavvia Jellyfin.

### Configurazione

Da **Dashboard › Plugin › Popcorn Match**. La pagina è in italiano e in inglese.

| Opzione | Predefinito | A cosa serve |
|---|---|---|
| Lingua dell'interfaccia | Automatica | Automatica, italiano o inglese |
| Modalità da solo | Attiva | Mostra la scelta «Da solo» |
| Super mi piace | Attivo, 1 a serata | Quanti super ♥ ha ciascuno |
| Swipe annullabili | 3 | Da 0 a 10 |
| Mostra i mi piace degli altri | Attivo | Crea curiosità, ma può influenzare |
| Punteggio Rotten Tomatoes | Attivo | Se presente nei metadati |
| «Scegli tu per me» | Tra i 3 migliori | Tra i 3 migliori, sempre il migliore, a caso |
| Titoli per mazzo | 40 | Da 5 a 200 |
| Durata massima proposta | 150 min | 0 = qualsiasi |
| Aggiornamenti tra telefoni | 3 s | Da 1 a 10 secondi |
| Chiudi serate inattive dopo | 240 min | |
| Nome della playlist | «Da vedere» / «Watch later» | Una per utente |
| Provocazioni e messaggi spezzacuore | Testi del plugin | Personalizzabili, uno per riga, per lingua |

### Domande frequenti

<details><summary><b>Non vedo il pulsante</b></summary>

Controlla che File Transformation sia installato e guarda il log: `journalctl -u jellyfin | grep "Popcorn Match"`. Deve esserci «script added to the web interface». Poi ricarica con Ctrl+Shift+R. Se usi un tema che nasconde l'intestazione, compare un pulsante viola rotondo in basso a destra nella Home.
</details>

<details><summary><b>«Inquadra il QR» apre la fotocamera per una foto invece del mirino</b></summary>

I browser concedono la fotocamera dal vivo solo su **HTTPS**. Su `http://` Popcorn Match apre la fotocamera del telefono: scatti una foto al QR e viene letta. Con Jellyfin dietro un reverse proxy HTTPS si apre il mirino dal vivo.
</details>

<details><summary><b>Il QR funziona fuori casa?</b></summary>

Il QR contiene l'indirizzo con cui hai aperto Jellyfin. Se è un indirizzo di casa (`192.168.x.x`) funziona solo sul Wi-Fi di casa. Chi entra dall'app può sempre scrivere il codice.
</details>

<details><summary><b>Non vedo il punteggio Rotten Tomatoes</b></summary>

Jellyfin lo salva come «voto della critica» e di solito arriva dal provider di metadati **OMDb**. Attivalo nella libreria e aggiorna i metadati. Se un titolo non ce l'ha, non compare.
</details>

<details><summary><b>Cosa vedono gli altri di me?</b></summary>

Durante la serata: quanti ♥ hai messo (se l'opzione è attiva), i tuoi super ♥ con il messaggio e, a fine mazzo senza match, i titoli a cui hai messo ♥. Le serate restano solo in memoria e spariscono al riavvio o dopo il tempo di inattività.
</details>

<details><summary><b>Rispetta il controllo parentale?</b></summary>

Sì. Il mazzo viene preso dalla libreria di chi crea la serata, con i suoi permessi e le sue restrizioni.
</details>

### Compilare

Serve il .NET SDK 10.

```bash
dotnet publish Jellyfin.Plugin.PopcornMatch/Jellyfin.Plugin.PopcornMatch.csproj -c Release -o out
```

### Pubblicare una nuova versione

1. Aggiorna `CHANGELOG.md` con una sezione `## x.y.z`.
2. Crea e invia un tag: `git tag v1.0.1 && git push origin v1.0.1`.
3. GitHub compila, pubblica lo zip nella release e aggiorna `manifest.json`: i server con il repository aggiunto vedono l'aggiornamento.

---

<a id="english"></a>

## English

Popcorn Match is a **Jellyfin 12** plugin that adds a button to the Jellyfin header. It opens a swipe screen: everyone goes through titles from the library, ♥ if they're in, ✕ if not, and when everyone likes a title it's a **match**. It works in the browser and in the Jellyfin apps for iOS and Android, with no other app or page to open.

### Features

- **Together**: start a session and a **QR** plus a 4-character code appear on screen. The others scan the QR, or tap **Scan the QR** or type the code in the app.
- **Solo**: ♥ whatever tempts you, then tap **Done** to see your list and choose, or let the plugin pick.
- **Details**: tap the card for plot, tagline, director, cast, runtime, audio and subtitle languages, quality (1080p, 4K, HDR).
- **Scores**: audience rating (★) and, when the metadata has it, the **Rotten Tomatoes** score.
- **Undo**: go back up to 3 swipes (configurable). Matches found are kept.
- **Super like**: one per session (configurable), with an optional **provocation**. The others see the card highlighted and get a "Hold it." prompt if they try to pass. If they pass anyway, you get a **heartbreak message**.
- **Others' likes**: each avatar shows how many ♥ that person gave (can be turned off).
- **Watch later**: the bookmark saves the title to a personal playlist, visible in every Jellyfin app.
- **Play on TV**: from a match, pick one of your devices with Jellyfin open and the title starts there.
- **End of deck**: with no match, see **near matches** (who liked what) and **draw more titles** without ending the session.
- **⋯ menu**: restart the deck, show the code and QR again, end the session.
- **Italian and English**: automatic (each user's app language) or fixed.

### Install from the catalog (recommended)

1. In Jellyfin go to **Dashboard › Plugins › Repositories** and add:
   - **File Transformation**: `https://www.iamparadox.dev/jellyfin/plugins/manifest.json`
   - **Popcorn Match**: `https://raw.githubusercontent.com/Devengreys25/popcorn-match/main/manifest.json`
2. From the **Catalog**, install File Transformation and Popcorn Match.
3. Restart Jellyfin and reload the page (Ctrl+Shift+R). The two-cards button appears at the top right.

### Manual install

1. Download the zip from the latest [release](https://github.com/Devengreys25/popcorn-match/releases).
2. Stop Jellyfin and unzip it into `plugins/PopcornMatch_<version>/` in Jellyfin's data folder (Debian/Ubuntu package: `/var/lib/jellyfin/plugins/`; Docker: `/config/plugins/`).
3. Start Jellyfin.

### Settings

Under **Dashboard › Plugins › Popcorn Match**, in Italian and English: language, solo mode, super likes per session, undo limit, others' like counts, Rotten Tomatoes score, how "Pick one for me" chooses, deck size, suggested maximum runtime, update interval, idle timeout, playlist name, and custom provocations and heartbreak lines per language.

### FAQ

- **No button?** Check that File Transformation is installed and that the log says "script added to the web interface" (`journalctl -u jellyfin | grep "Popcorn Match"`), then reload with Ctrl+Shift+R. Themes that hide the header get a round purple button at the bottom right of Home.
- **The camera takes a photo instead of a live viewfinder?** Browsers only allow the live camera over **HTTPS**. Over `http://` the phone camera opens, you take a photo of the QR and it is read from there.
- **No Rotten Tomatoes score?** Jellyfin stores it as the critic rating, usually from the **OMDb** metadata provider. Enable it for the library and refresh metadata.
- **Parental controls?** Respected: the deck comes from the session creator's library, with their permissions.
- **Privacy:** during a session others can see your like count (if enabled), your super likes and message, and, at the end of a deck with no match, which titles you liked. Sessions live in memory only.

### Build

Requires the .NET 10 SDK: `dotnet publish Jellyfin.Plugin.PopcornMatch/Jellyfin.Plugin.PopcornMatch.csproj -c Release -o out`.
To release, add a `## x.y.z` section to `CHANGELOG.md`, then `git tag vx.y.z && git push origin vx.y.z`: GitHub builds the zip, publishes the release and updates `manifest.json`.

---

## Licenza / License

[MIT](LICENSE).

Terze parti / Third parties:
- **qrcode-generator** 2.0.4 di Kazuhiko Arase, licenza MIT (incluso in `Web/client.js`). "QR Code" è un marchio registrato di DENSO WAVE INCORPORATED.
- **jsQR** 1.4.0 di Cosmo Wolfe, Apache License 2.0 (`Web/jsqr.js`, testo completo in [`licenses/jsQR-LICENSE.txt`](licenses/jsQR-LICENSE.txt)).

Popcorn Match non è affiliato a Jellyfin né a Rotten Tomatoes. / Popcorn Match is not affiliated with Jellyfin or Rotten Tomatoes.
