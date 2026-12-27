# Series Radar per Jellyfin

![Series Radar](../../docs/seriesradar/img/social.png)

*[Read in English](README.md)* · **[Guida con le immagini](https://devengreys25.github.io/jellyfin-reef/seriesradar/)**

Ti dice quali **serie delle tue librerie Jellyfin sono incomplete**, quali **episodi nuovi sono usciti**, quali **stagioni stanno arrivando** e quali serie **sono concluse**, con i dati gratuiti di [TVmaze](https://www.tvmaze.com).

- **Riconosce le serie da solo.** Legge tutte le serie delle librerie e le collega a TVmaze tramite gli ID TVDB/IMDb che Jellyfin ha già, poi per titolo e anno. Quando non è sicuro, la serie va in **Da verificare** con le possibili corrispondenze da scegliere, e viene cercata di nuovo a ogni aggiornamento.
- **Per ogni serie:** episodi mancanti (`S02: E06–E07 · S05: E09–E16`), episodi nuovi usciti negli ultimi giorni, il prossimo episodio con la data, una nuova stagione annunciata (con o senza data), serie concluse. Una **griglia delle stagioni** mostra a colpo d'occhio cosa hai, cosa manca e cosa arriva.
- **Calendario** dei prossimi episodi e degli inizi di stagione delle serie che segui.
- **Segui solo quello che ti piace:** Segui / Ignora per ogni serie, *Segui da stagione X*, *Solo nuove stagioni*. Modalità *tutte tranne quelle che ignoro* o *solo quelle che scelgo*.
- **Si aggiorna da solo** ogni giorno, settimana o mese (o solo a mano); le serie concluse si ricontrollano più di rado. TVmaze viene interrogato con calma, come chiedono le sue regole.
- **Chi può usarlo:** gli amministratori, più i profili che abilitano (voce nel menu laterale con il plugin File Transformation).
- **Ti avvisa:** un episodio uscito che non hai, una stagione annunciata o con la data, una serie conclusa: un solo messaggio dopo ogni aggiornamento, su Telegram, Discord o ntfy (spento finché non ne compili uno).
- **Vede quello che aggiungi:** un episodio aggiunto alla libreria smette di mancare nel giro di un minuto.
- **Numerazione diversa:** le serie numerate di seguito (tanti anime) vengono riconosciute; quando i numeri non tornano proprio con quelli di TVmaze lo dice, invece di dare per mancante mezza serie.
- **Richiedi quello che ti manca:** collega Sonarr o Jellyseerr / Overseerr nelle impostazioni e accanto agli episodi mancanti compare «Richiedi»: Sonarr li cerca subito, Jellyseerr riceve la richiesta delle stagioni.
- **Aprirlo senza passare dalle impostazioni:** con il plugin [File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation), un pulsante nella barra in alto di Jellyfin (accanto alla ricerca) e la voce «Series Radar» nel menu laterale aprono il radar sopra la pagina, sia con l'aspetto classico sia con quello nuovo di Jellyfin. Puoi anche salvare tra i preferiti `http://TUO-SERVER:8096/SeriesRadar/Page`. Senza quel plugin, aggiungi un collegamento in `web/config.json` di Jellyfin: `"menuLinks": [{ "name": "Series Radar", "icon": "event", "url": "/SeriesRadar/Page" }]`.
- **Italiano e inglese.**

## Installazione

1. Jellyfin → **Pannello di controllo → Plugin → Repository → +**, e aggiungi:
   ```
   https://raw.githubusercontent.com/Devengreys25/jellyfin-reef/main/manifest.json
   ```
2. **Catalogo → Series Radar → Installa**, poi riavvia Jellyfin.
3. Apri **Pannello di controllo → Series Radar** e premi **Aggiorna ora**. La prima volta collega ogni serie a TVmaze, quindi con una libreria grande ci mette qualche minuto.

Serve **Jellyfin 12.x** e che il server possa raggiungere `api.tvmaze.com`.

## Consigli

- Non serve attivare «Mostra episodi mancanti»: Series Radar confronta i tuoi file con TVmaze da solo.
- Se una serie è collegata a quella sbagliata (remake con lo stesso titolo), apri **Dettagli → Collegamento a TVmaze** e scegli quella giusta: la tua scelta resta.
- Le serie che Jellyfin non ha identificato (nessun ID TVDB/IMDb) vengono cercate per nome; sistemarle in Jellyfin (**Identifica**) rende il collegamento sicuro.

## Dati

I dati delle serie vengono da [TVmaze](https://www.tvmaze.com), con licenza [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). Series Radar non è affiliato a TVmaze né a Jellyfin.

## Licenza

MIT

Parte di [Reef](../../README.it.md), scritto in gran parte con l'AI: [come è fatto](../../README.it.md#come-è-fatto).
