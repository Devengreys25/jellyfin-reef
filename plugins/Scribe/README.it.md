# Scribe per Jellyfin

![Scribe](../../docs/scribe/img/social.png)

*[Read in English](README.md)* · **[Guida con le immagini](https://devengreys25.github.io/jellyfin-reef/scribe/)** · fa parte di [Reef](https://github.com/Devengreys25/jellyfin-reef)

Scribe si occupa dei sottotitoli di film ed episodi, in quest'ordine, quando glielo chiedi:

1. **Li rende belli da vedere.** Uno stile a scelta (Netflix, Cinema, Grande, Contrasto o tuo) vale per tutti i
   sottotitoli nel lettore web e nelle app desktop; per le app TV crea una copia con lo stile, lasciando l'originale com'è.
2. **Scarica quelli che esistono già** con i fornitori di sottotitoli installati in Jellyfin (per esempio il plugin
   Open Subtitles), preferendo quelli fatti per lo stesso file e scartando le traduzioni automatiche.
3. **Crea quelli che non trova**, **ascoltando l'audio con Whisper**, scritti **come quelli dei sottotitolatori
   professionisti** e tradotti nelle **lingue europee** che scegli.

- **Conosce il film prima di ascoltarlo.** Cerca trama e nomi dei personaggi (Jellyfin, TVmaze, Wikipedia nella lingua
  dell'audio, TMDB se vuoi) e costruisce un **glossario**, così i nomi vengono scritti giusti. Per i film doppiati trova
  i nomi del doppiaggio. Ogni glossario si può modificare.
- **Scritti come quelli professionali.** Al massimo due righe da 42 caratteri, una velocità di lettura sostenibile
  (17 caratteri al secondo), almeno 5/6 di secondo a schermo, risposte brevi unite («Sì. Andiamo.»), a capo dopo le
  virgole o prima delle congiunzioni, mai dopo un articolo, mai dentro un nome.
- **Toglie quello che i motori inventano** su silenzi e musica («Sottotitoli creati dalla comunità Amara.org», la stessa
  frase ripetuta).
- **Scene in altre lingue.** Dove il film parla un'altra lingua (come il fremen in Dune) Scribe scrive «[in francese]» o
  «[in un'altra lingua]» invece di frasi inventate, e recupera i dialoghi che Whisper, dopo una scena così, ha scritto
  nella lingua sbagliata.
- **Traduce per scene**, mantenendo i nomi e il tu o il Lei, con un modello linguistico (Ollama, LM Studio, OpenAI), DeepL
  o LibreTranslate. Senza traduttore, l'inglese può arrivare da Whisper stesso.
- **Veloce dove si può.** Se un film ha già sottotitoli nella lingua parlata, Scribe traduce quelli invece di ascoltare
  (secondi invece di ore). Altrimenti legge l'audio una volta sola, lo taglia nelle pause, salta silenzi e musica,
  salta sigle e titoli di coda che Jellyfin conosce e usa da solo una scheda video NVIDIA, AMD o Intel (Vulkan) se c'è.
  Un lavoro fermato, o interrotto da un riavvio, riprende da dove era. Rifare i sottotitoli di un film non lo fa
  riascoltare da capo, e dopo il primo ascolto c'è già una bozza per guardarlo intanto.
- **Ti dice cosa usare.** *Analizza il server* guarda processore, memoria e scheda video e propone le impostazioni,
  applicabili con un clic.
- **Qualunque server.** whisper.cpp scaricato da Scribe (Linux x64/ARM, anche in Docker, e Windows: niente da installare),
  il tuo whisper.cpp, un Whisper ASR Webservice in Docker (processore o scheda video) o qualsiasi server compatibile
  OpenAI (Speaches, LocalAI, Groq, OpenAI).
- **Due motori, se vuoi.** Accanto a Whisper, Scribe può ascoltare con Parakeet di NVIDIA, sul processore, senza scheda
  video: insieme, confrontati parola per parola, nella nostra prova hanno sbagliato 55 parole su 2121 invece di 71; da solo
  Parakeet è molto più veloce, con qualche errore in più. Scegli tu chi ascolta.
- **A tempo.** Il momento di ogni parola viene dal suono, non da quello che Whisper indovina: nella nostra prova 94 parole su 100
  cominciano entro un decimo di secondo dalla voce (28 come le indovina Whisper).
- **La parola del momento.** Ogni parola può accendersi quando viene detta, come nei video di TikTok: nel browser, e
  dovunque funzionino i sottotitoli .ass.
- **Qualunque dispositivo.** I file SRT funzionano ovunque. Lo stile (Netflix, Cinema, Grande, Alto contrasto o il tuo)
  si applica nel lettore web, nelle app desktop e in Jellyfin Media Player; i file ASS lo portano alle app che lo supportano.
- **Le correzioni le fai una volta sola.** Una battuta sbagliata si corregge dalla finestra del titolo, ascoltando quel punto
  del film; un nome corretto una volta è giusto dappertutto, anche le prossime volte. Le battute in cui Scribe
  non era sicuro sono elencate, con le versioni tra cui scegliere. Da lì si scaricano anche i sottotitoli
  finiti.
- **Solo quando lo chiedi.** Niente parte da solo. Chiedi dalla pagina di Scribe, o con il pulsante **Sottotitoli** nella
  pagina di un film o episodio, scegliendo ogni volta le lingue; decidi tu quali utenti possono chiedere. Ogni lavoro
  mostra quanto ci ha messo, chi l'ha chiesto e quanti nomi ha corretto.

Pagina delle impostazioni in italiano e inglese. Jellyfin 12.

## Installazione

Scribe è nel catalogo di Reef: aggiungi
`https://raw.githubusercontent.com/Devengreys25/jellyfin-reef/main/manifest.json` in **Pannello di controllo → Plugin →
Repository**, installa **Scribe** dal Catalogo e riavvia Jellyfin. Poi apri **Pannello di controllo → Scribe → Motore** e
premi **Installa** (o scegli un server), poi apri un film e premi **Sottotitoli**.

## Quanto ci mette

Per un film di 2 ore con *large-v3-turbo*: meno di un minuto se ci sono già sottotitoli nella lingua parlata (Scribe li
traduce e basta), pochi minuti con una scheda video, circa 40–90 minuti con un processore recente in velocità *Veloce* e
1–2 ore in *Equilibrata*. Le richieste aspettano in fila, una alla volta, e sopravvivono a un riavvio di Jellyfin.
Con Telegram, Discord o ntfy compilati (*Richieste → Notifiche*), Scribe ti scrive quando i sottotitoli sono pronti o
non è riuscito a farli.

## Privacy

Con whisper.cpp sul tuo server o un server di trascrizione in casa, l'audio non esce mai dalla tua rete. Scribe manda a
TVmaze, Wikipedia e TMDB solo titoli e anni per trovare i nomi. Con un servizio online o con DeepL/OpenAI, l'audio o il
testo vanno a quel servizio.

Crediti: [whisper.cpp](https://github.com/ggml-org/whisper.cpp) e i modelli Whisper di OpenAI (MIT);
[Parakeet](https://huggingface.co/nvidia/parakeet-tdt-0.6b-v3) di NVIDIA (CC BY 4.0) con
[sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) (Apache 2.0); dati di
[TVmaze](https://www.tvmaze.com) e Wikipedia (CC BY-SA). Licenza: MIT.

Parte di [Reef](../../README.it.md), scritto in gran parte con l'AI: [come è fatto](../../README.it.md#come-è-fatto).
