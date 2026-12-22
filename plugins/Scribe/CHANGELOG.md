# Changelog

## 1.0.6

- Nella finestra Sottotitoli, se scegli solo lingue che ci sono già e premi «Crea», Scribe ora le rifà invece di non fare niente. Prima il lavoro finiva subito con «non mancava niente» e restava il file vecchio.
  In the Subtitles dialog, choosing only languages that are already there and pressing "Make" now makes them again instead of doing nothing.
- Se l'ultimo lavoro non ha fatto niente perché le lingue c'erano già, la finestra lo dice e indica il pulsante «Rifai anche quelle presenti».
  When the last job did nothing because the languages were already there, the dialog says so and points to "Redo those present too".
- Rifare una lingua sostituisce sempre i sottotitoli di Scribe di prima, anche se erano nell'altra cartella (quella del film o quella dei metadati di Jellyfin, per esempio dopo aver sistemato i permessi) o in un formato non più scelto. Jellyfin non mostra più due tracce della stessa lingua.
  Remaking a language always replaces Scribe's previous subtitles, even when they were in the other folder (the film's or Jellyfin's metadata folder) or in a format no longer chosen: Jellyfin no longer lists two tracks of the same language.
- Lo storico dei lavori indica con quale versione di Scribe è stato fatto ogni lavoro: si vede subito se un aggiornamento era già attivo.
  The job history shows which Scribe version did each job.

## 1.0.5

- I nomi capiti male si correggono molto più spesso: anche senza apostrofi o trattini («Muadib» diventa «Muad'Dib», «benegesserit» «Bene Gesserit») e quando cambiano le vocali, come succede con il doppiaggio («Fade Rotha» diventa «Feyd-Rautha», «Garniallek» «Gurney Halleck»). Un nome non si mangia più le parole vicine («i Fremen» resta così).
  Misheard names are fixed far more often: also without apostrophes or hyphens ("Muadib" becomes "Muad'Dib") and when the vowels change, as happens with dubbing ("Fade Rotha" becomes "Feyd-Rautha"). A name no longer swallows the words next to it.
- Dopo una scena in un'altra lingua, il pezzo di film successivo non eredita più il modo sbagliato di scrivere (frasi senza punteggiatura, maiuscole a metà frase).
  After a scene in another language, the next part of the film no longer inherits the wrong way of writing (sentences without punctuation, capitals mid-sentence).

## 1.0.4

- I sottotitoli non restano più sullo schermo per minuti: quando Whisper allunga una parola sopra la musica o il silenzio (succedeva soprattutto nelle scene senza dialoghi), Scribe le ridà la sua durata normale, dal lato giusto. Niente più frasi spezzate in una parola lampo e il resto dopo, né sottotitoli che si sovrappongono.
  Subtitles no longer stay on screen for minutes: when Whisper stretches a word over music or silence (mostly in scenes without dialogue), Scribe gives it back its normal length, on the right side. No more sentences split into a one-word flash and the rest, nor overlapping subtitles.
- Le ripetizioni inventate («cacca cacca cacca…», la stessa frase dieci volte) vengono tolte: una parola o una frase ripetuta da quattro a sette volte di fila resta una volta sola, otto volte o più sparisce.
  Invented repetitions (the same word or line over and over) are removed: four to seven times in a row is kept once, eight or more disappears.
- Le scene in una lingua che Whisper non conosce (il chakobsa dei Fremen, per esempio) vengono riconosciute anche quando Whisper le scrive con parole inventate che sembrano italiane: niente più righe senza senso, al loro posto «[in un'altra lingua]». Più controlli per i film lunghi.
  Scenes in a language Whisper doesn't know (the Fremen's Chakobsa, for example) are recognised even when Whisper writes them as invented words: no more nonsense lines, "[in another language]" instead. More checks for long films.

## 1.0.3

- Se Jellyfin non può scrivere nella cartella del film, i sottotitoli vanno nella sua cartella dei metadati (dove Jellyfin li trova lo stesso) invece di far fallire il lavoro, e lo si scopre subito, non dopo l'ascolto. Se un lavoro fallisce, quello che è già stato ascoltato resta: chiedendo di nuovo riprende da lì. I sottotitoli nuovi compaiono subito nel lettore.
  If Jellyfin can't write in the film's folder, subtitles go in its metadata folder (where Jellyfin finds them too) instead of the job failing, and that is found out at once, not after listening. If a job fails, what was already heard is kept: asking again goes on from there. New subtitles show in the player at once.
- Quando un lavoro finisce, al posto di «Nessun lavoro in corso» compare com'è andato; quando non c'è niente di nuovo il riquadro sparisce.
  When a job ends, how it went shows instead of "Nothing running"; when there is nothing new the box goes away.

## 1.0.2

- Echo ora si chiama Scribe. Si aggiorna come al solito dal Catalogo: impostazioni, cronologia, glossari, richieste in coda e motore scaricato restano. I sottotitoli già fatti (`.echo.srt`) vengono sostituiti dai nuovi (`.scribe.srt`) quando rifai quel titolo.
  Echo is now called Scribe. Update from the Catalog as usual: settings, history, glossaries, waiting requests and the downloaded engine stay. Subtitles already made (`.echo.srt`) are replaced by the new ones (`.scribe.srt`) when you redo that title.

## 1.0.1

- Le icone dell'interfaccia di Jellyfin non si vedono più come caratteri strani («î€·»): la pagina modificata dichiara di essere UTF-8 come prima cosa, così il browser non sbaglia codifica.
  Jellyfin's interface icons no longer show as odd characters ("î€·"): the changed page declares UTF-8 first thing, so the browser doesn't guess the wrong encoding.

## 1.0.0

- Prima versione di Scribe: sottotitoli con Whisper, scritti con le regole dei sottotitolatori professionisti, glossario dei nomi cercato da solo (Jellyfin, TVmaze, Wikipedia, TMDB), traduzione nelle lingue europee (modello linguistico, DeepL, LibreTranslate), stili a video (Netflix, Cinema, Grande, Alto contrasto, personalizzato).
  First Scribe release: subtitles with Whisper, written by professional subtitling rules, a glossary of names found by itself (Jellyfin, TVmaze, Wikipedia, TMDB), translation into European languages (language model, DeepL, LibreTranslate), on-screen looks (Netflix, Cinema, Large, High contrast, custom).
- Solo su richiesta: niente lavoro pianificato. Si chiede dalla pagina di Scribe o con il pulsante Sottotitoli nella pagina del titolo, scegliendo ogni volta le lingue; si sceglie quali utenti possono chiedere. Le richieste sopravvivono ai riavvii.
  Only on request: nothing runs on a schedule. Ask from Scribe's page or with the Subtitles button on the title page, choosing the languages each time; choose which users may ask. Requests survive restarts.
- Veloce dove si può: traduce i sottotitoli già presenti nella lingua parlata invece di riascoltare, legge l'audio una volta e lo taglia nelle pause, salta sigle e titoli di coda noti, usa da solo la scheda video (Vulkan: NVIDIA, AMD, Intel), due pezzi alla volta sui processori grandi, inglese in un solo ascolto, riprende da dove si era fermato, lascia processori a chi guarda.
  Fast where it can be: translates subtitles already present in the spoken language instead of listening again, reads the audio once and cuts it in pauses, skips known intros and credits, uses the graphics card by itself (Vulkan: NVIDIA, AMD, Intel), two pieces at once on big processors, English in a single pass, resumes where it stopped, leaves processors to people watching.
- Consiglio per il tuo server: Scribe guarda processore, memoria e scheda video e propone le impostazioni, applicabili con un clic.
  Advice for your server: Scribe looks at the processor, memory and graphics card and suggests the settings, applied with one click.
- Scene in altre lingue: segnalate con «[in francese]» o «[in un'altra lingua]»; i dialoghi che Whisper scrive nella lingua sbagliata dopo una scena così vengono riascoltati e recuperati.
  Scenes in other languages: marked "[in French]" or "[in another language]"; dialogue Whisper writes in the wrong language after such a scene is heard again and recovered.
