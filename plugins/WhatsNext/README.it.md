# What's Next per Jellyfin

![What's Next](../../docs/whatsnext/img/social.png)

*[Read in English](README.md)* · **[Documentazione con immagini](https://devengreys25.github.io/jellyfin-reef/whatsnext/)**

What's Next manda per email a ogni utente del tuo server Jellyfin una breve lista di **titoli già nella tua libreria
che non ha ancora visto**, scelti in base a cosa ha guardato di recente.

- **Consigli personali intelligenti**: i gusti di ogni utente vengono ricavati da tutto quello che ha visto (contano di più le visioni recenti, quelle ripetute e i preferiti; i titoli segnati «non mi piace» contano contro) e confrontati con ogni titolo non visto per genere, parole chiave, regista, sceneggiatori, attori, studio e decennio. Conta anche cosa hanno visto gli utenti del tuo server con gusti simili, e la lista resta varia. Resta disponibile il modo *Classico* (titoli simili, stesso regista o attori delle ultime visioni).
  Ogni consiglio dice perché è stato scelto ("Simile a «Arrival»", "Stesso regista di «Dune»: Denis Villeneuve"…).
- **Solo titoli non visti**: una serie conta come vista appena se ne è visto un episodio, quindi le serie lasciate a metà non vengono riproposte.
- **Le librerie le scegli tu**: indichi da quali librerie prendere i consigli (per esempio solo *Film* e *Serie TV*).
- **Il calendario lo scegli tu**: ogni settimana, due volte al mese o una volta al mese, nel giorno e all'ora che vuoi.
  Se a quell'ora il server è spento, l'email parte quando Jellyfin viene riavviato.
- **Consigli a tema**: prima di Natale, Halloween, San Valentino o di una giornata dei film (lo Star Wars Day il 4 maggio,
  Ritorno al futuro il 21 ottobre…), una sezione con fino a 3 titoli per l'occasione.
- **Da finire**: film iniziati e serie con il prossimo episodio da vedere, fermi da qualche giorno.
- **In numeri**: un riepilogo mensile di cosa si è guardato (film, episodi, ore, generi), e il riepilogo dell'anno a gennaio.
- **«Non mi interessa» e «Già visto»** sotto ogni titolo dell'email: un tocco, senza accedere, e non torna più.
- **Anniversari**: film della libreria che compiono 10, 20, 25, 30… anni prima della prossima email.
- **Le tue occasioni**: spegni quelle già pronte che non vuoi e aggiungi le tue (un nome, i giorni e una collezione,
  un genere o una parola chiave da cui prendere i titoli).
- **Niente ripetizioni**: un titolo già consigliato non torna per il numero di settimane che imposti.
- **Playlist**: i consigli finiscono anche in una playlist di ogni utente, pronti nelle app di Jellyfin.
- **Telegram, Discord e ntfy** oltre all'email (o al suo posto), ognuno da attivare e configurare nelle impostazioni.
- **Link per annullare l'iscrizione** in ogni email, e il pulsante "Annulla iscrizione" di Gmail e delle altre app di posta.
- **Il tuo stile**: schede o lista compatta, tema chiaro/scuro/automatico, il tuo colore, i dettagli che vuoi, i tuoi
  testi e l'ordine delle sezioni. Pensata per il telefono, con le copertine caricate dal tuo server (niente allegati).
- **Italiano e inglese**, sia per la pagina delle impostazioni sia per le email.
- **Privato**: legge solo la tua libreria Jellyfin. Nessun servizio esterno, nessuna chiave API, nessun account.

Serve **Jellyfin 12.x** e un account email da cui inviare (qualsiasi provider con SMTP, per esempio Gmail).

## Installazione

1. In Jellyfin vai in **Pannello di controllo → Plugin → Repository** e aggiungi:
   ```
   https://raw.githubusercontent.com/Devengreys25/jellyfin-reef/main/manifest.json
   ```
2. Apri il **Catalogo**, cerca **What's Next**, installalo e riavvia Jellyfin.

Da lì gli aggiornamenti compaiono in Jellyfin come quelli di qualsiasi altro plugin.

<details>
<summary>Installazione manuale</summary>

Scarica lo zip dell'ultima [release](https://github.com/Devengreys25/jellyfin-reef/releases),
estrailo in una cartella chiamata `What's Next_<versione>` dentro la cartella `plugins` di Jellyfin
(`/var/lib/jellyfin/plugins` su Debian/Ubuntu, `config/plugins` con Docker) e riavvia Jellyfin.

</details>

<details>
<summary>Compilarlo dal codice</summary>

Con [.NET 10 SDK](https://dotnet.microsoft.com/download) (oppure Docker) sul server Jellyfin:

```bash
git clone https://github.com/Devengreys25/jellyfin-reef.git
cd jellyfin-reef/plugins/WhatsNext
bash install.sh                   # oppure: bash install.sh /percorso/di/jellyfin/config/plugins
```

Lo script compila il plugin, toglie le versioni precedenti, lo installa e riavvia Jellyfin (systemd).

</details>

## Configurazione

**Pannello di controllo → Plugin → What's Next**:

1. **Quando inviarla**: quante volte, in che giorno e a che ora. Sotto compare la data del prossimo invio.
2. **Destinatari**: spunta gli utenti che ricevono l'email e scrivi il loro indirizzo. Ognuno riceve consigli basati su quello che ha guardato lui.
3. **Librerie da cui scegliere i titoli**: spunta le librerie da cui prendere i consigli. Se non ne spunti nessuna, le usa tutte.
4. **Contenuto**: lingua dell'email, quanti titoli consigliare e dopo quante settimane un titolo può tornare.
5. **Email (SMTP)**: il tuo account email. Con Gmail: `smtp.gmail.com`, porta `587`, STARTTLS attivo, il tuo indirizzo
   completo come utente e una [password per le app](https://myaccount.google.com/apppasswords) (serve la Verifica in due passaggi).
6. **Altri canali** (facoltativo): attiva Telegram, Discord o ntfy, poi scrivi la destinazione di ogni destinatario
   sotto il suo nome in Destinatari:
   - *Telegram*: crea un bot con [@BotFather](https://t.me/BotFather) e incolla il suo token; ogni destinatario scrive
     `/start` al bot, e il suo chat id (un numero, per esempio da @userinfobot) va sotto il suo nome.
   - *Discord*: un URL webhook per destinatario (impostazioni del canale → Integrazioni → Webhook).
   - *ntfy*: il server (`https://ntfy.sh` o il tuo), un token se il topic è protetto, e un topic per destinatario.
7. **Salva**, poi **Anteprima** per vedere l'email in una nuova scheda e **Invia prova** per riceverla subito.

Il plugin invia le email da solo all'ora scelta. Se a quell'ora il server è spento, partono quando Jellyfin viene
riavviato (dopo un lungo periodo di spegnimento ne parte una sola; se la successiva è a meno di 12 ore, aspetta quella).
Se l'invio non riesce, riprova ogni ora, solo per chi non ha ricevuto nulla, o solo sul canale che non ha funzionato. La pagina delle impostazioni mostra quando è partito l'ultimo invio.
L'attività *Invia le email di What's Next* (Pannello di controllo → Attività pianificate) non ha un orario suo:
lanciala a mano per inviare subito.

## Come vengono scelti i titoli

Per i titoli guardati da ciascun utente nel periodo (fino a 8), What's Next considera:

| Fonte | Peso |
|---|---|
| I "titoli simili" di Jellyfin | alto, decrescente con la posizione |
| Altri titoli dello stesso regista | alto |
| Altri titoli con gli stessi attori (i primi 4) | medio |

Restano fuori i titoli che l'utente ha già visto o iniziato e quelli consigliati nelle ultime settimane. Restano fuori
anche gli altri film di una saga già iniziata (visto un "Harry Potter", gli altri li conosce): si usa la collezione TMDB
dei metadati (o il titolo, quando manca), e si può disattivare nelle impostazioni. Ogni email contiene al massimo un
film per saga: per una saga non ancora iniziata viene proposto il primo film ("Paddington", non anche "Paddington 2").
Un film lasciato a metà non viene mai consigliato: compare in "Da finire". Se i consigli
non bastano, la lista si completa con i titoli non visti meglio valutati. Se nel periodo l'utente non ha guardato
niente, si usa il mese precedente.

Il riepilogo "in numeri" conta ogni titolo nel giorno in cui è stato visto l'ultima volta: un film visto a marzo e
rivisto a giugno conta a giugno. Jellyfin non conserva lo storico completo delle visioni, quindi i numeri sono una buona
approssimazione, non un registro.

## Problemi frequenti

- **Il plugin non compare o risulta "NotSupported"**: controlla che la cartella del plugin contenga
  `Jellyfin.Plugin.WhatsNext.dll` e `meta.json` e che Jellyfin sia una 12.x. Il log di Jellyfin dice il motivo.
- **Invio non riuscito**: il messaggio di "Invia prova" riporta l'errore del server SMTP. Con Gmail è quasi sempre la password per le app.
- **Porta**: 587 con STARTTLS oppure 465, quella indicata dal tuo provider.
- **Niente locandine**: vengono dalle immagini salvate da Jellyfin; un titolo senza immagine principale ha un riquadro grigio.
- **Pochi consigli**: controlla le librerie spuntate. Con spuntata solo una libreria di film, le serie non vengono mai proposte.

## Aggiornare da "Newsletter settimanale"

What's Next è il nuovo nome di quel plugin (stesso identificativo). Impostazioni, destinatari e storico dei titoli
consigliati vengono recuperati, e le email restano in italiano. Togli la vecchia cartella `Newsletter settimanale_*`
dalla cartella dei plugin (`install.sh` lo fa da solo).

## Licenza

[MIT](LICENSE). What's Next non è affiliato al progetto Jellyfin.

Parte di [Reef](../../README.it.md), scritto in gran parte con l'AI: [come è fatto](../../README.it.md#come-è-fatto).
