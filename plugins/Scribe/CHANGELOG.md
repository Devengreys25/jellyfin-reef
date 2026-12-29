# Changelog

## 1.0.32

- Il motivo di un lavoro non riuscito ora è in italiano per chi usa Jellyfin in italiano, nella pagina di Scribe e nella finestra «Sottotitoli». Prima compariva in inglese.
  Why a job failed is now in Italian for those who use Jellyfin in Italian, on Scribe's page and in the "Subtitles" window. Before, it showed in English.
- La finestra «Sottotitoli» dice chiaramente quando la parola evidenziata è attiva, e che sulle TV serve il file .ass.
  The "Subtitles" window says plainly when the word being said is on, and that TVs need the .ass file.

## 1.0.31

- Chi sussurra accanto a chi urla non si perde più. Whisper ascolta mezzo minuto alla volta e lo misura sul momento più forte: una frase detta molto più piano poteva sparire intera. Ora Scribe porta le voci a un volume simile prima di fargliele ascoltare. In una prova apposta, con una frase forte e una pianissimo, le parole sbagliate sono scese da 249 a 48 su circa 2.560; dove tutti parlano allo stesso volume cambia poco. Per un film già ascoltato serve «Riascolta tutto da capo».
  A whisper next to a shout is no longer lost. Whisper hears half a minute at a time and measures it against its loudest moment: a sentence said much lower could disappear whole. Now Scribe brings the voices to a similar level before Whisper hears them. In a test made for this, one loud sentence and one very low in turn, wrong words went from 249 to 48 out of about 2,560; where everybody talks at the same level little changes. For a film already heard, tick "Listen again from the start".
- Con Whisper e Parakeet insieme, Parakeet ascolta per primo tutti i silenzi del film, anche quelli che prima restavano fuori perché erano troppi. Whisper va solo dove lui ha sentito una frase e in pochi altri: meno battute perse in meno tempo.
  With Whisper and Parakeet together, Parakeet hears every silence of the film first, also those left out before because there were too many. Whisper goes only where Parakeet heard a sentence, and to a few others: fewer lost lines in less time.
- Le battute dubbie richiedono meno tempo: il motore dice in che lingua si parla mentre riascolta, invece di ascoltare due volte, e dove nessuno dei due motori sente qualcosa di leggibile un solo riascolto basta.
  Doubtful lines take less time: the engine says which language is spoken while it listens again, instead of listening twice, and where neither engine hears anything readable one more listen is enough.
- Scene in una lingua inventata: quando tutti e due i motori scrivono parole che non esistono, Scribe non sceglie più la meno peggio e mette «[in un'altra lingua]». Niente più pezzi d'inglese o parole senza senso in mezzo.
  Scenes in an invented language: when both engines write words that don't exist, Scribe no longer picks the less bad one and writes "[in another language]". No more bits of English or nonsense in between.
- I nomi del film non si perdono più per parole che ci somigliano, e davanti a un nome non compare più una «a» che nessuno dice.
  Names of the film are no longer lost for words that sound like them, and a stray vowel no longer appears before a name.
- Una frase detta una volta si scrive una volta: niente più la stessa battuta a mezzo minuto di distanza, o ripetuta subito dopo.
  A sentence said once is written once: no more the same line half a minute apart, or repeated straight after.
- Meno pezzi rotti: la prima parola di una frase non si perde, l'ultima non finisce nella scena in un'altra lingua accanto, due parole attaccate o divise male si scelgono guardando la frase, e una frase vera piena di nomi stranieri resta.
  Fewer broken pieces: the first word of a sentence isn't lost, the last one doesn't end up in the scene in another language beside it, words joined or split in the wrong place are chosen by looking at the sentence, and a real sentence full of foreign names stays.
- La parola evidenziata spiega dove funziona. La finestra «Sottotitoli» di un titolo dice, accanto a ogni file di Scribe, se le parole si accendono, quale sottotitolo scegliere nel lettore e, se manca, cosa premere.
  The word being said now tells where it works. The "Subtitles" window of a title says, beside each of Scribe's files, whether words light up, which subtitle to choose in the player and, if there is none, what to press.
- Le battute e le parole accese non restano più 1 o 2 decimi di secondo indietro quando il video si blocca un attimo all'inizio, o quando sposti i sottotitoli a mano.
  Lines and lit words no longer stay a tenth or two of a second behind when the video stops for a moment as it starts, or when subtitles are moved by hand.
- Senza Parakeet, nei silenzi si cercano prima i sussurri, che è dove le battute perse si ritrovano più spesso.
  Without Parakeet, whispers come first in the silences: that is where lost lines are found most often.
- Il motore di Scribe si aggiorna da solo al primo lavoro (al massimo una ventina di MB).
  Scribe's engine updates by itself at the first job (about twenty MB at most).

## 1.0.30

- I sottotitoli vanno a tempo con la voce, parola per parola. Whisper il momento di una parola lo indovina soltanto: nella nostra prova quattro su dieci erano a più di mezzo secondo dalla voce. Ora Scribe lo ricava dal suono: 94 su 100 cominciano entro un decimo di secondo, nessuna è a mezzo secondo. Vale anche per le battute intere: nel nostro film di prova metà compariva almeno 0,4 secondi fuori tempo e qualcuna più di un secondo, ora 9 su 10 sono entro 0,07 secondi. Per un film già ascoltato rifai i sottotitoli con «Riascolta tutto da capo».
  Subtitles keep time with the voice, word by word. Whisper only guesses when a word is said: in our test four in ten were more than half a second away from the voice. Now Scribe takes it from the sound: 94 in 100 start within a tenth of a second, none is half a second away. It counts for whole lines too: in our test film half of them came at least 0.4 seconds off and some more than a second, now 9 in 10 are within 0.07 seconds. For a film already heard, make the subtitles again with "Listen again from the start".
- Nel browser ogni battuta, con la sua prima parola, compare nel momento giusto: prima poteva arrivare fino a un quarto di secondo dopo. Vale subito, anche per i sottotitoli già fatti.
  In the browser each line, with its first word, comes up at the right moment: it could be up to a quarter of a second late. It works at once, also for subtitles already made.
- «Da controllare»: dalla matita accanto a un file, Scribe mostra le battute in cui non era sicuro, con le parole in dubbio e quello che ha sentito l'altro motore. Ascolti e scegli con un clic, scrivi tu, o dici che va bene così. Quello che hai deciso resta anche se rifai i sottotitoli.
  "To check": from the pencil beside a file, Scribe shows the lines it wasn't sure of, with the words in doubt and what the other engine heard. Listen and choose with a click, write it yourself, or say it's right as it is. What you decide stays even if you make the subtitles again.
- Con Whisper e Parakeet insieme ci vuole meno tempo. Nei silenzi ascoltano tutti e due, e quello che lì scrivono uguale non si riascolta: nella prova Whisper ha riascoltato circa la metà. Dove non sono d'accordo Parakeet non riascolta più altre due volte: su una prova più grande non serviva.
  Whisper and Parakeet together take less time. Both listen in the silences, and what they write the same there isn't heard again: in our test Whisper listened again to about half as much. Where they don't agree Parakeet no longer listens twice more: on a larger test it was of no use.
- Una battuta lunga sentita bene da Parakeet non si perde più perché ogni sua parola ha un piccolo dubbio.
  A long line Parakeet heard well is no longer lost because each of its words has a little doubt.
- Un nome che nessun elenco conosce, in mezzo a una frase sentita bene, resta anche se è sentito male: prima poteva sparire e lasciare un buco («ai piedi di ovvero dei canti»).
  A name no list knows, in the middle of a sentence heard well, stays even if it is heard badly: it could disappear before, and leave a hole in the sentence.
- Una pausa vera in mezzo a una frase resta dov'è: la seconda metà non viene più anticipata.
  A real pause in the middle of a sentence stays: its second half no longer comes early.
- Il motore di Scribe si aggiorna da solo al primo lavoro (al massimo una ventina di MB). Se non riesce, quello che c'è continua a funzionare.
  Scribe's engine updates by itself at the first job (about twenty MB at most). If it can't, the one already there goes on working.

## 1.0.29

- La parola che si sta dicendo si può evidenziare anche colorando lo sfondo invece della scritta. Si sceglie in «Stile a video», «La parola del momento», o dalla finestra Sottotitoli di un titolo. La scritta sopra diventa nera o bianca, come si legge meglio. Nel browser vale subito, anche per i sottotitoli già fatti con la 1.0.28; nei file .ass da quelli creati dopo la scelta.
  The word being said can also light up with a coloured background instead of coloured text. Choose it in "On-screen look", "The word of the moment", or from a title's Subtitles window. The text over it turns black or white, whichever reads better. In the browser it works at once, also for subtitles already made with 1.0.28; in .ass files, from those made after the choice.
- Whisper e Parakeet insieme scelgono meglio. Dove scrivono cose diverse, Parakeet riascolta quel punto altre due volte con il suono un po' cambiato: se anche una sola volta scrive quello che aveva scritto Whisper, resta Whisper. E Scribe guarda quali parole stanno di solito insieme nei dialoghi: «grazie per la cena», non «per la scena». Per 21 lingue; la prima volta scarica 40 MB.
  Whisper and Parakeet together choose better. Where they write different things, Parakeet hears that moment twice more, with the sound a little changed: if even once it writes what Whisper had, Whisper's words stay. And Scribe looks at which words usually go together in dialogue. For 21 languages; it downloads 40 MB the first time.
- Le parole che i due motori hanno scritto uguali non si riascoltano più e non cambiano più: meno tempo, e una frase giusta non si rovina.
  Words both engines wrote the same are no longer heard again, nor changed: less time, and a right line isn't spoilt.
- Unendo i due ascolti: i numeri non si attaccano più alla parola prima («Le10»), una battuta che Whisper aveva messo prima di un lungo silenzio si scrive una volta sola, niente maiuscole o punti a metà frase dove le parole passano da un motore all'altro, niente parole tagliate o lettere sole, e un nome del film non si perde per una parola comune.
  When the two are put together: numbers are no longer glued to the word before, a line Whisper had put before a long silence is written once, no capitals or full stops in the middle of a sentence where the words pass from one engine to the other, no words cut short or single letters, and a name of the film isn't lost for an ordinary word.
- Una parola che non esiste non diventa più una che lì nessuno direbbe («al cerco»). I verbi con due pronomi («presentacela») sono riconosciuti, e «mi da fastidio» diventa «mi dà fastidio».
  A word that doesn't exist no longer becomes one nobody would say there. In Italian, verbs with two pronouns are known, and "mi da fastidio" gets its accent.

## 1.0.28

- Un secondo motore di ascolto, a scelta: Parakeet di NVIDIA, che lavora sul processore e non ha bisogno di una scheda video. In «Motore», «Chi ascolta»: solo Whisper (come finora), Whisper e Parakeet insieme (nella prova 55 parole sbagliate su 2121 invece di 71), oppure solo Parakeet (molto più veloce, qualche errore in più). Per 25 lingue europee; le altre restano a Whisper. Se il film è già stato ascoltato, Whisper non lo riascolta.
  A second speech engine, if you want it: NVIDIA's Parakeet, which works on the processor and needs no graphics card. Under "Engine", "Who listens": Whisper only (as until now), Whisper and Parakeet together (in our test 55 words wrong out of 2,121 instead of 71), or Parakeet only (much faster, a few more mistakes). For 25 European languages; the others stay with Whisper. A film already heard isn't listened to again by Whisper.
- La parola che si sta dicendo può accendersi, come nei video di TikTok, nel colore che vuoi. Si attiva in «Stile a video» o dalla finestra Sottotitoli di un titolo. Nel browser funziona da subito, sulle TV con il formato .ass. Serve che i sottotitoli siano fatti da questa versione in poi.
  The word being said can light up, as in TikTok videos, in the colour you like. Turn it on in "On-screen look" or from a title's Subtitles window. In the browser it works at once, on TVs with the .ass format. The subtitles must be made from this version on.
- La pagina di Scribe dice quale versione è in uso e se una più nuova aspetta il riavvio di Jellyfin.
  Scribe's page says which version is at work and whether a newer one waits for Jellyfin to restart.
- La prima battuta del film va nella sua scena anche quando Whisper la mette sui loghi iniziali.
  The first line of the film goes to its scene also when Whisper puts it over the opening logos.
- Una parola che non esiste, sentita giusta in un altro punto del film, si corregge da sola: «Cinevra» diventa «Ginevra», «spasciamo» diventa «sfasciamo». La parola giusta è sempre una detta nel film: non si inventa nulla.
  A word that doesn't exist, heard right somewhere else in the film, is put right: "Cinevra" becomes "Ginevra", "spasciamo" becomes "sfasciamo". The right word is always one said in the film: nothing is made up.
- Quando le parole possibili sono due, quella sentita resta com'è.
  When there are two words it could be, the one heard stays as it is.
- Le parole comuni che Wikipedia scrive con la maiuscola («eclissi di Luna») non passano più per nomi di personaggi.
  Common words Wikipedia writes with a capital ("eclissi di Luna") are no longer taken for names of characters.
- Una virgola rimasta appesa prima di un lungo silenzio viene tolta, e «vabbe» diventa «vabbè».
  A comma left hanging before a long silence goes.
- «Analizza il server» dà un tempo più vero per le schede video integrate: su quelle Intel più vecchie da 2 ore e mezza a 4 per film, non 20–60 minuti. Dice anche che il tempo dipende molto dal PC usato.
  "Analyse the server" gives a truer time for graphics built into the processor: from 2 and a half to 4 hours a film on the older Intel ones, not 20–60 minutes. It also says that the time depends a lot on the computer.

## 1.0.27

- Dialoghi veloci: quando le battute si seguono senza pause si dividono il tempo, e due frasi brevi stanno insieme, una per riga. I sottotitoli non restano quasi più indietro rispetto alle voci. In un film tutto parlato quelli in ritardo di oltre mezzo secondo scendono da 336 a 44, quelli troppo veloci da leggere da 78 a 13.
  Fast talk: when lines follow each other with no pause they share the time, and two short ones go together, a line each. The subtitles hardly ever fall behind the voices any more. In a film that is all talk the ones more than half a second late go from 336 to 44, the ones too fast to read from 78 to 13.
- «[in un'altra lingua]» si scrive solo dove c'è davvero una scena in un'altra lingua. Un momento sentito male in un film tutto in italiano non viene più segnato, e il titolo di una canzone detto al volo resta com'è.
  "[in another language]" is written only where there really is a scene in another language. A moment heard badly in a film all in one language isn't marked any more, and the title of a song said in passing stays as it is.
- Gli ascolti di una frase si confrontano parola per parola: si prende solo la parola giusta e il resto della frase non si perde.
  The hearings of a line are compared word by word: only the right word is taken, and the rest of the line isn't lost.
- Nomi: una parola comune non diventa più un nome del film («sale e pepe» con un Peppe tra i personaggi, «rossa» con una Rosa). Un nome che nessuno ha, a un suono da uno detto sempre, si scrive come quello («Beppe», «Peppe»). Un nome scritto minuscolo si riconosce da come è usato («vado da chicca»).
  Names: an ordinary word no longer becomes a name of the film ("sale e pepe" with a Peppe in it). A name nobody has, a sound away from one said all the time, is written like that one ("Beppe", "Peppe"). In Italian, a name written with no capital is told by the way it is used ("vado da chicca").
- Lettere: parole lunghe con due lettere sbagliate («dimensiato», «dimenticato»), consonanti che si confondono («dentarle», «tentarle»), «mangierà» diventa «mangerà». Il dialetto resta com'è («deluderve»).
  Letters: long words with two wrong letters, consonants easily mixed up, and in Italian "mangierà" becomes "mangerà". The dialect stays as it is.
- Quando Whisper si incanta su una parola e poi ricomincia la frase, il primo tentativo sparisce. Le prime parole del film scritte sopra i loghi tornano dove vengono dette. Niente più inglese inventato sopra un sospiro.
  When Whisper gets stuck on a word and then starts the sentence again, the first try goes. The first words of the film written over the logos go back where they are said. No more invented English over a sigh.

## 1.0.26

- Sussurri: la ricerca delle voci sente il timbro, e un sussurro non ne ha, quindi quelli bassi venivano saltati, anche ai lati del suono. Ora Scribe li riconosce dal respiro e riascolta quei punti.
  Whispers: the search for voices listens for the tone, and a whisper has none, so low ones were skipped, at the sides of the sound too. Now Scribe tells them by their breath and hears those moments again.
- Battute vere che andavano perse nei silenzi: quelle di due parole sentite uguali ogni volta, quelle dette lentamente con una lunga pausa in mezzo, quelle sentite bene una volta e un po' meno l'altra, due battute nello stesso silenzio.
  Real lines that got lost in the silences: those of two words heard the same every time, those said slowly with a long pause in the middle, those heard clearly once and a little less the other time, two lines in the same silence.
- Meno righe «[in un'altra lingua]» sopra battute italiane: quando una sola parola è capita male, quando è un nome del film, quando due parole sono scritte attaccate («Daremai»), e quando la frase finisce prima che cominci l'altra lingua.
  Fewer "[in another language]" lines over lines in the film's own: when a single word is misheard, when it is a name of the film, when two words are written as one, and when the sentence ends before the other language begins.
- Meno parole inventate sopra le lingue che non esistono, meno file di mozziconi di parole, meno pezzi di inglese in coda a una battuta, e la prima parola della battuta dopo non finisce più in quella prima.
  Fewer made-up words over languages that don't exist, fewer rows of crumbs of words, fewer scraps of English at the end of a line, and the first word of the next line no longer ends up in the one before.
- Una battuta riascoltata è scritta nella versione migliore: la punteggiatura di una volta e le parole giuste dell'altra. Una battuta sentita in due punti vicini è scritta una volta sola, anche quando la prima era a pezzi.
  A line heard again is written in its best form: the punctuation of one time and the right words of the other. A line heard in two places close together is written once, also when the first was in pieces.
- Una frase con una parola che non esiste viene riascoltata anche quando il resto è chiaro.
  A sentence with a word that doesn't exist is heard again also when the rest is clear.
- Righe spezzate in punti migliori: un ausiliare, un «ne» o un «miei» non restano più soli in fondo alla prima riga («Rabban ha / massacrato»).
  Lines split in better places: a helping verb or a possessive is no longer left alone at the end of the first line ("he has / destroyed").
- La stessa parola non ha più la maiuscola in una scena e la minuscola in un'altra.
  The same word no longer has a capital in one scene and none in another.
- Il Resoconto dice perché ogni silenzio è stato riascoltato e cosa c'è ai lati del suono.
  The report says why each silence was heard again, and what there is at the sides of the sound.
- Se Jellyfin non risponde mentre la pagina delle impostazioni si apre, «Salva» non scrive più i campi vuoti sopra le impostazioni che avevi: ti chiede di ricaricare la pagina. Se il salvataggio non riesce, ora lo dice.
  When Jellyfin doesn't answer while the settings page opens, "Save" no longer writes the empty fields over the settings you had: it asks you to reload the page. When saving doesn't work, it now says so.
- La finestra del titolo dice quando una richiesta non parte o quando non riesce ad aprirsi. Prima il pulsante tornava com'era e basta.
  The title's window says when a request isn't made or when it can't open. Before, the button just went back to how it was.

## 1.0.25

- Correggere le battute: la matita accanto a un file, nella finestra del titolo, apre l'elenco delle battute. Le trovi per parola o per minuto, ascolti quel pezzo di film, correggi e salvi. Le correzioni tornano al loro posto anche se rifai i sottotitoli.
  Correcting the lines: the pencil beside a file, in the title's window, opens the list of its lines. Find one by word or by time, hear that bit of the film, correct it and save. The corrections are put back even if you make the subtitles again.
- Un nome corretto si può scrivere giusto dappertutto in un colpo solo, e Scribe se lo ricorda per i prossimi episodi. L'elenco è nel Glossario, dove lo puoi togliere.
  A name you correct can be put right everywhere at once, and Scribe remembers it for the next episodes. The list is in the Glossary, where you can remove it.
- Il seguito di un film conosce anche i nomi dei film precedenti (fino a tre), che spesso si sentono senza essere nella trama nuova. Nel suggerimento dato al motore ci stanno più nomi, e i tuoi vengono per primi.
  The sequel of a film knows the names of the films before it too (up to three), often said without being in the new plot. More names fit in the hint given to the engine, and yours come first.
- Scheda video integrata nel processore: Scribe misura chi dei due è più veloce all'inizio di un lavoro, circa una volta al mese, e usa quello. I tempi sono nella scheda Motore.
  Graphics card inside the processor: Scribe measures which of the two is faster at the start of a job, about once a month, and uses that one. The times are in the Engine tab.
- I sottotitoli nuovi vengono scritti per intero prima di togliere quelli vecchi: se il disco è pieno o la cartella non si può scrivere, restano quelli di prima.
  New subtitles are written whole before the older ones go: if the disk is full or the folder can't be written, the ones you had stay.
- Se non c'è spazio per l'audio del film, un modello o il motore, Scribe lo dice subito, con quanto ne serve e quanto ce n'è.
  If there isn't room for the film's audio, a model or the engine, Scribe says so at once, with how much it takes and how much there is.
- Il tempo che manca conta anche i silenzi riascoltati ai lati del suono.
  The time left counts the silences heard again at the sides of the sound too.
- Sottotitoli in greco: Scribe riconosce i suoi file. Jellyfin scrive quella lingua in modo diverso dalle altre, e il titolo risultava sempre senza.
  Greek subtitles: Scribe recognises its own files. Jellyfin writes that language differently from the others, and the title always seemed to have none.
- Una serie con le stagioni su due dischi o cartelle: chiedendo la serie intera, Scribe fa gli episodi di tutte e due le parti.
  A series with its seasons on two disks or folders: ask for the whole series and Scribe does the episodes of both parts.
- Nella finestra del titolo, tra i file di Scribe ci sono solo i sottotitoli finiti. La bozza serve a guardare il film intanto: la trovi tra i sottotitoli del film, non più tra i file da scaricare.
  In the title's window, Scribe's files are only the finished subtitles. The draft is for watching meanwhile: it is among the film's subtitles, no longer among the files to download.

## 1.0.24

- Un tasto per scaricare i sottotitoli creati: accanto a ogni file nella finestra del titolo, e «Scarica» in «Ultimi lavori».
  A button to download the subtitles made: beside each file in the title's window, and "Download" in the latest jobs.
- Rifare i sottotitoli non riparte più da zero: Scribe conserva quello che ha sentito (meno di un megabyte a film, per tre mesi) e rifà solo i controlli e il taglio. Serve quando esce una versione nuova o correggi un nome. Riascolta tutto se cambi il film, il modello o le impostazioni di ascolto, o se lo chiedi con «Riascolta tutto da capo» nella finestra del titolo.
  Making the subtitles again no longer starts from nothing: Scribe keeps what it heard (less than a megabyte a film, for three months) and redoes only the checks and the cutting. It helps when a new version comes out or you put a name right. It listens to everything again if you change the film, the model or the listening settings, or if you ask with "Listen again from the start" in the title's window.
- Un lavoro fermato mentre riascolta silenzi e battute dubbie riprende da lì: prima quella parte ricominciava.
  A job stopped while it hears silences and doubtful lines again goes on from there: before, that part started over.
- Bozza: finito il primo ascolto trovi già dei sottotitoli provvisori, con «bozza» nel nome e le sole battute sicure, per guardare il film mentre Scribe finisce. Poi li sostituisce. Si spegne nella scheda Sottotitoli.
  Draft: after the first listen there are already subtitles for the time being, with "draft" in the name and only the lines it is sure of, to watch the film while Scribe finishes. Then it replaces them. Turn it off in the Subtitles tab.
- Se il film ha già sottotitoli in un'altra lingua, anche quelli a immagini dei Blu-ray, Scribe guarda quando compaiono (mai cosa dicono) e riascolta per primi i momenti in cui loro hanno una battuta e lui no, anche brevi. Li usa solo se vanno a tempo con il film.
  If the film already has subtitles in another language, the picture ones of Blu-rays too, Scribe looks at when they appear (never at what they say) and hears again first the moments where they have a line and it has none, even short ones. It uses them only if they are in time with the film.
- Riascoltare una battuta breve richiede circa la metà del tempo con i modelli large-v3-turbo e large-v3, con le stesse parole: misurato sul film di prova.
  Hearing a short line again takes about half the time with the large-v3-turbo and large-v3 models, with the same words: measured on the test film.
- Se nella lingua che serve ci sono due tracce audio, una stereo e una 5.1 o 7.1, Scribe ascolta la seconda, dove i dialoghi stanno in un canale a parte. Le tracce per non vedenti sono escluse.
  When the language needed has two audio tracks, one stereo and one 5.1 or 7.1, Scribe listens to the second, where the dialogue has a channel of its own. Tracks for the blind are left out.
- Se fermi un lavoro a metà e poi sostituisci il film con una copia migliore, Scribe non riparte più con l'audio di quella vecchia.
  If you stop a job halfway and then replace the film with a better copy, Scribe no longer goes on with the old one's audio.
- Voci ai lati del suono: Scribe ascolta il centro, dove stanno i dialoghi, e una voce mescolata solo ai lati (un pensiero, un sussurro, una voce lontana) lì spariva del tutto. Ora, dove al centro non c'è niente da capire, la cerca ai lati.
  Voices at the sides of the sound: Scribe listens to the middle, where the dialogue is, and a voice mixed only at the sides (a thought, a whisper, a voice far away) was completely lost there. Now, where the middle has nothing to understand, it looks for it at the sides.
- I nomi non si prendono più la parola che hanno accanto: un articolo o un «di» davanti a un cognome non diventa più il nome di un altro personaggio con lo stesso cognome, e «dell'» non va perso.
  Names no longer take the word beside them: an article or an "of" before a surname no longer becomes the first name of another character with that surname, and Italian "dell'" isn't lost.
- Meno frasi inventate sopra le lingue che Whisper non conosce: se una risposta gira su sé stessa, o la parola finale non esiste, non viene scritta. Una battuta con una sola lettera sbagliata non passa più per un'altra lingua.
  Fewer made-up lines over languages Whisper doesn't know: an answer that goes round in circles, or a last word that doesn't exist, isn't written. A line with a single letter wrong is no longer taken for another language.
- Le battute ritrovate nei silenzi sono scritte una volta sola, nella versione con le parole vere, e una sentita bene ma persa al secondo ascolto ha una terza possibilità.
  Lines found in the silences are written only once, in the version with real words, and one heard well but lost the second time gets a third chance.
- Tornano i punti che mancavano tra due frasi, la prima parola persa di una battuta riascoltata e qualche lettera sbagliata in più; i sottotitoli finiscono in punti migliori, senza lasciare una parola sola per il successivo.
  Full stops missing between two sentences are put back, and so are the first word lost in a line heard again and a few more wrong letters; subtitles end in better places, without leaving a single word for the next one.
- Le battute dubbie richiedono meno ascolti: la terza volta serve solo quando può cambiare qualcosa.
  Doubtful lines take fewer listens: the last one is done only when it can change something.

## 1.0.23

- Nuovo: Scribe ti scrive su Telegram, Discord o ntfy quando i sottotitoli sono pronti o quando non è riuscito a farli, e perché. Per una serie arriva un solo messaggio, dopo l'ultimo episodio. Si imposta nella scheda Richieste, anche copiando i canali da un altro plugin.
  New: Scribe writes to you on Telegram, Discord or ntfy when the subtitles are ready, or when it couldn't make them, and why. For a series there is a single message, after the last episode. Set it up in the Requests tab, also by copying the channels from another plugin.
- Nella cronologia, «not_found_online» ora è scritto in parole.
  In the history, "not_found_online" is now in words.
- Tempo rimanente: prima saliva e scendeva, perché la barra restava ferma mentre Scribe riascoltava i silenzi e le battute dubbie, che in un film difficile durano più del primo ascolto. Ora conta tutto il lavoro: già dopo i primi minuti prevede quanto ci sarà da riascoltare, misura la velocità del server mentre lavora e la ricorda per il film successivo. Finché non può saperlo scrive «calcolo quanto manca». Nel resoconto di ogni lavoro c'è quanto è durato ogni passaggio.
  Time left: it used to go up and down, because the bar stood still while Scribe listened again to the silences and the doubtful lines, which in a hard film takes longer than the first listen. Now all the work counts: after the first minutes it foresees how much there will be to hear again, measures how fast the server is as it goes, and remembers it for the next film. Until it can tell, it says "working out the time left". The report of each job says how long every step took.
- Lingue inventate: le parole che non possono essere della lingua del film vengono riascoltate anche quando sono state sentite chiaramente, hanno la maiuscola o sono una sola. Prima passavano per nomi e restavano nei sottotitoli. Un nome vero che nessun elenco conosce resta; una parola rara ma con la forma giusta («decalitri») non viene toccata.
  Invented languages: words that can't be of the film's language are heard again even when they came out clearly, have a capital or stand alone. Before, they passed for names and stayed in the subtitles. A real name no list knows stays; a rare word with the right shape isn't touched.
- Battute sussurrate mentre un'altra voce canta o parla in una lingua straniera: prima un silenzio veniva riascoltato solo se c'era abbastanza rumore, e un sussurro restava fuori. Adesso si riascolta per primo dove c'è una voce e nessuna battuta scritta, anche se è bassa; e dove non si capisce niente si prova ancora togliendo i suoni profondi, che un sussurro non ha. Resta la regola di sempre: si scrive solo quello che si sente uguale due volte. Un sussurro coperto da una voce più forte può ancora mancare.
  Lines whispered while another voice chants or talks in a foreign language: a silence used to be heard again only if it was loud enough, and a whisper was left out. Now the silences with a voice and no line come first, however low, and where nothing is understood they are heard once more without the deep sounds, which a whisper doesn't have. The usual rule holds: only what is heard the same twice is written. A whisper covered by a louder voice can still be missing.
- Il resoconto dice anche quali silenzi non sono stati riascoltati e perché.
  The report also says which silences weren't heard again, and why.
- Quello che Whisper sente al secondo ascolto prende il posto della riga dubbia solo se qualcuno può averlo detto davvero. Prima, sopra una lingua inventata, potevano restare frasi senza senso come «e il suo figlio è il suo figlio».
  What Whisper hears the second time takes the place of a doubtful line only if somebody could really have said it. Before, over an invented language, sentences that mean nothing could stay.
- Nomi: gli attori, i doppiatori e i ruoli in inglese dell'elenco del cast («Young Fremen Patrol») non vengono più suggeriti a Whisper, che a volte li scriveva.
  Names: actors, dubbing artists and the English roles of the cast list are no longer suggested to Whisper, which sometimes wrote them.
- «[in inglese]» e simili compaiono solo quando l'audio è sicuro di quella lingua, non più per poche parole capitate per caso.
  "[in English]" and the like appear only when the audio is sure of that language, no longer for a few words written by chance.
- I nomi vengono riconosciuti anche dopo un articolo con l'apostrofo, spezzati in più parole o con una virgola in mezzo («Siamo bene, Gesserit» torna «Siamo Bene Gesserit»).
  Names are recognised after an article with an apostrophe too, cut in several words, or with a comma in the middle.
- Taglio delle battute: dopo i puntini, «?!» o «!!» una frase nuova va nel sottotitolo successivo; un sottotitolo non finisce più con un articolo prima di una pausa; ogni frase comincia con la maiuscola.
  Cutting: after three dots, "?!" or "!!" a new sentence goes in the next subtitle; a subtitle no longer ends on an article before a pause; every sentence starts with a capital.
- «Grazie a tutti» scritto da Whisper nel silenzio sparisce anche quando qualcuno ha parlato pochi secondi prima.
  The "Thanks everyone" Whisper writes over silence goes also when somebody spoke a few seconds before.
- Copia con lo stile: il corsivo resta corsivo e le battute messe in alto restano in alto. Prima si leggevano i codici, come «<i>» o «(\an8)».
  Copy in the look: italics stay italics and lines placed at the top stay at the top. Before, their codes showed up as text, such as "<i>" or "(\an8)".
- I sottotitoli vecchi salvati con le lettere accentate di Windows vengono letti bene (prima «perché» diventava «perch�»), anche in greco, cirillico, polacco e nelle lingue baltiche.
  Old subtitles saved with Windows' accented letters are read right (before, "perché" became "perch�"), Greek, Cyrillic, Polish and Baltic ones too.
- L'audio del film, letto per mettere a tempo una copia, viene cancellato a lavoro finito: restavano centinaia di MB nella cartella temporanea.
  The film's audio, read to put a copy in time, is deleted when the job is over: hundreds of MB were left in the temporary folder.
- Chiedere un'altra lingua per il titolo su cui Scribe sta lavorando la mette in coda; prima la richiesta andava persa.
  Asking for another language for the title Scribe is working on puts it in the queue; before, the request was lost.
- Le prime parole di una scena, scritte qualche secondo prima che qualcuno parli, tornano dove vengono dette: guida la voce che c'è nell'audio.
  The first words of a scene, written a few seconds before anybody speaks, go back where they are said: the voice in the audio decides.
- Se il servizio di traduzione dice di aspettare o è occupato, Scribe riprova dopo un po' invece di rinunciare alla lingua.
  When the translation service says to wait or is busy, Scribe tries again a little later instead of giving the language up.
- Dopo aver scaricato i sottotitoli, Jellyfin li mostra subito anche quando la copia con lo stile è spenta.
  Downloaded subtitles show up in Jellyfin at once, also when the copy in the look is off.
- Chi può chiedere i sottotitoli senza essere amministratore può farlo solo per i titoli che vede in Jellyfin.
  People who may ask for subtitles without being administrators can do so only for the titles they see in Jellyfin.
- Nomi: se mentre li cercava mancava internet, o fermavi il lavoro in quel momento, l'elenco restava povero per un mese. Ora vengono cercati di nuovo al lavoro successivo. E sono sempre quelli della lingua che si sta ascoltando: un film doppiato può avere nomi diversi dall'originale.
  Names: with no internet while they were looked for, or when you stopped the job at that moment, the list stayed poor for a month. They are now looked for again at the next job. And they are always those of the language being heard: a dubbed film can have other names than its original.

## 1.0.22

- Cestino nella finestra del titolo: il file veniva eliminato, ma compariva lo stesso «Non riesco a eliminarlo: controlla i permessi». Ora l'avviso esce solo quando l'eliminazione non riesce davvero. Lo stesso valeva per «Salva lo stile», che diceva «Non salvato» dopo aver salvato.
  The bin in the title's window: the file was deleted, but "Could not delete it: check the permissions" showed up anyway. The message now appears only when deleting really fails. The same went for "Save the look", which said "Not saved" after saving.
- Nella pagina di Scribe, togliere un lavoro dalla cronologia o una richiesta dalla coda aggiorna subito l'elenco.
  On Scribe's page, removing a job from the history or a request from the queue refreshes the list at once.
- Health Check può passare a Scribe i titoli senza sottotitoli, quando premi «Crea con Scribe» nel suo elenco.
  Health Check can hand Scribe the titles without subtitles, when you press "Create with Scribe" in its list.

## 1.0.21

- Le battute vere non diventano più «[in un'altra lingua]». Una riga dubbia viene riascoltata una seconda volta e, se non basta, una terza tagliata in modo un po' diverso: quello che viene detto davvero esce uguale e resta, anche se gridato o sentito male; quello che è inventato cambia ogni volta. Il nome della lingua («[in inglese]») compare solo quando le parole sono proprio in quella lingua.
  Real lines no longer become "[in another language]". A doubtful line is heard a second time and, if that isn't enough, a third, cut a little differently: what is really said comes out the same and stays, even shouted or badly heard; what is made up changes every time. The language is named ("[in English]") only when the words themselves are in it.
- Le lingue inventate vengono riconosciute anche quando in mezzo c'è una parola vera, una maiuscola o una battuta italiana attaccata: le parole che non esistono diventano l'etichetta, la battuta resta. Più scene di fila nella stessa lingua hanno una sola etichetta.
  Invented languages are recognised even with a real word, a capital or a real line stuck to them: the words that don't exist become the label, the line stays. Several stretches in a row share one label.
- Nomi: la trama di Wikipedia viene letta tutta. Finora arrivavano solo le prime righe, dove i nomi quasi non ci sono. La pagina è quella del titolo esatto, trovata con il suo codice IMDb o TMDB. I glossari già salvati si aggiornano da soli al prossimo lavoro.
  Names: the whole plot is read from Wikipedia. Until now only its first lines arrived, where there are hardly any names. The page is the one of the exact title, found by its IMDb or TMDB id. Glossaries already saved are updated at the next job.
- Una parola comune non viene più scambiata per un nome («Barone» diventava «Baron», «Reverenda» «Reverend»), e un nome che nessun elenco conosce è scritto allo stesso modo in tutto il film.
  An ordinary word is no longer taken for a name, and a name no list knows is spelled the same way all through the film.
- Parole doppie e mescolate dove una riga era stata riascoltata («Cosa credi Cosa che credi»): sparite.
  Words written twice or mixed up where a line had been heard again: gone.
- Il punto viene tolto solo alla fine del sottotitolo: prima spariva anche a fine riga e due frasi sembravano una sola.
  The full stop is removed only at the end of the subtitle: before, it also went at the end of the first line, and two sentences read as one.
- Una domanda e la risposta nello stesso sottotitolo stanno su due righe.
  A question and its answer in the same subtitle go on two lines.
- Le frasi spezzate tra due momenti del film («Possa il tuo» … «coltello scheggiarsi») tornano intere.
  Sentences split between two moments of the film are whole again.
- Accenti in italiano: «E'» diventa «È», «Si!» diventa «Sì!», «puo» diventa «può». File di puntini e parole rimaste sole tra una scena e l'altra spariscono.
  Italian accents put right ("E'" is "È", "Si!" is "Sì!"). Rows of dots and words left alone between scenes are gone.
- Nelle scene rumorose lunghe, senza una battuta vicina (una battaglia, una folla), ora una parte dei riascolti è riservata a loro.
  Long loud scenes with no line near (a battle, a crowd) now have a share of the second listens for themselves.
- Resoconto di ogni lavoro, in «Ultimi lavori»: un file di testo con quello che è stato sentito e il motivo di ogni riga tenuta, cambiata o tolta. Serve quando segnali un problema.
  A report of each job, under "Latest jobs": a text file with what was heard and why each line was kept, changed or taken out. For when you report a problem.

## 1.0.20

- Il motore di ascolto e i modelli scaricati vengono controllati prima di usarli: se un file non è quello previsto (arrivato rovinato o cambiato sulla sua pagina), Scribe lo scarta e lo dice, senza avviarlo.
  The listening engine and the models are checked after the download and before use: a file that isn't the expected one (damaged on the way, or changed on its page) is discarded, never run, and Scribe says so.
- Un sito di sottotitoli che non risponde in tempo non ferma più il lavoro: Scribe passa alla lingua successiva o genera i sottotitoli da sé.
  A subtitle site that doesn't answer in time no longer stops the job: Scribe goes on to the next language or makes the subtitles itself.

## 1.0.19

- Ascolto rifatto. Il filtro della voce dentro Whisper tagliava le frasi troppo strette e incollava scene lontane tra loro: prime lettere perse, parole finite nella scena sbagliata, battute saltate sotto la musica. Ora Scribe trova le voci da solo, anche quelle deboli, e dà a Whisper tratti interi del film, tagliati nelle pause, con i nomi della trama in ogni mezzo minuto. Ogni parola torna nel tratto in cui è stata detta.
  Listening redone. The voice filter inside Whisper trimmed lines too tightly and glued distant scenes together: first letters lost, words in the wrong scene, lines missed under music. Scribe now finds the voices itself, faint ones too, and gives Whisper whole stretches of the film, cut in the pauses, with the names of the plot in every half minute. Every word goes back to the stretch it was said in.
- Traccia audio nella lingua chiesta: se la traccia predefinita è in un'altra lingua e il film ne ha una nella lingua dei sottotitoli, Scribe ascolta quella. Senza traduttore, più lingue chieste insieme nascono ognuna dalla propria traccia. Una traccia con l'etichetta della lingua sbagliata viene riconosciuta durante l'ascolto.
  The audio track in the language asked for: when the default track is in another language and the film has one in the language of the subtitles, Scribe listens to that one. Without a translator, several languages asked for together each come from their own track. A track with the wrong language label is recognised while listening.
- Una frase trovata riascoltando un silenzio resta solo se esce uguale due volte. Quello che Whisper inventa sopra la musica («grazie ai nostri spettatori») cambia ogni volta e viene scartato.
  A line found by listening again to a silence is kept only if it comes out the same twice. What Whisper invents over music changes every time and is left out.
- Frasi scritte due volte di fila senza il tempo di dirle: resta una sola copia. Una battuta breve ripetuta davvero («No! No! No!») resta tutta.
  Lines written twice in a row with no time to be said are kept once. A short line really repeated ("No! No! No!") stays whole.
- Quando Whisper scrive un tratto senza punteggiatura, Scribe lo riascolta per ritrovarla.
  When Whisper writes a stretch with no punctuation, Scribe listens to it again to get it back.
- Il controllo delle lingue fa molte meno domande a Whisper e finisce prima.
  The language check asks Whisper far fewer questions and finishes sooner.

## 1.0.18

- Lo stile dei sottotitoli si cambia anche dalla finestra del titolo, sotto l'anteprima («Modifica lo stile»): uno stile pronto, oppure grandezza, altezza, colore, grassetto e riquadro scuro. L'anteprima segue ogni modifica; «Salva lo stile» lo tiene per tutti. Solo per gli amministratori. Le copie con lo stile già create restano com'erano: per aggiornarle eliminale e premi di nuovo un pulsante.
  The subtitle look can be changed from the title's window too, under the preview: a ready-made look, or size, height, colour, bold and a dark box. Administrators only. Copies in the look already made stay as they were.
- Nel lettore web, quando compare la barra in basso (muovendo il mouse o in pausa), i sottotitoli salgono sopra di essa e tornano giù quando sparisce. Vale con qualsiasi stile, anche senza.
  In the web player, while the bar at the bottom is shown, subtitles go up above it and come back down when it hides.

## 1.0.17

- La copia con lo stile viene rimessa a tempo con il film quando i sottotitoli sono chiaramente in anticipo, in ritardo o scivolano piano (fatti per un'altra copia o con un altro frame rate). Scribe confronta i tempi con l'audio dei dialoghi e corregge solo se lo spostamento è chiaro e uguale nelle tre parti del film. L'originale non viene toccato. Si può spegnere.
  The copy in the look is put back in time with the film when the subtitles are clearly early, late or slowly sliding (another copy or frame rate), only when the shift is clear and the same across the film. The original is untouched.
- Parole messe in ritardo: una parola che Whisper ha collocato secondi dopo, dove non c'è voce, torna subito dopo la parola precedente quando lì c'è voce e la frase non era finita. Negli altri casi resta dov'è.
  Late words: a word Whisper placed seconds later, where there is no voice, goes back right after the word before when there is voice there and the sentence wasn't finished.
- Nella finestra del titolo c'è un'anteprima dello stile scelto, con una riga di esempio nelle proporzioni dello schermo.
  The title dialog shows a preview of the chosen look.

## 1.0.16

- Nella finestra del titolo scegli tu: «Cerca su internet» scarica i sottotitoli che esistono già (e dice quali non ha trovato), «Crea con Scribe» li crea ascoltando l'audio. In entrambi i casi i sottotitoli fatti da altri ricevono la copia con lo stile. Dalla pagina delle impostazioni, dove non si sceglie, vale l'opzione «Quando non scegli, prima cerca su internet».
  In the title dialog you choose: "Look online" downloads subtitles that already exist (and says which weren't found), "Make with Scribe" makes them by listening. Both give others' subtitles the copy in the look. Requests from the settings page follow the "When no choice is made, look online first" option.
- Copia con lo stile per le TV: per i sottotitoli scaricati o già presenti (fatti da altri) Scribe crea una copia «.styled.ass» con lo stesso testo e lo stile scelto, per le app che ignorano lo stile del lettore web. L'originale non viene toccato. Si può spegnere.
  Copy in the look for TVs: subtitles downloaded or already there get a ".styled.ass" copy with the same text and the chosen look, for apps that ignore the web player's look. The original is untouched. Can be turned off.
- I sottotitoli scaricati vengono salvati così come arrivano.
  Downloaded subtitles are saved as they come.
- I due pulsanti non rifanno le lingue già presenti: per quelle aggiungono solo la copia con lo stile, se manca. Per farle di nuovo con Scribe c'è «Rifai anche quelle presenti».
  Neither button redoes languages already there: they only add the copy in the look if missing. "Redo those present too" makes them again with Scribe.

## 1.0.15

- Nuova opzione «Prima cerca sottotitoli già fatti su internet»: per ogni lingua Scribe chiede prima ai fornitori di sottotitoli installati in Jellyfin (per esempio il plugin Open Subtitles) e scarica quelli fatti da persone, preferendo quelli per lo stesso file; le traduzioni automatiche vengono scartate. Crea solo le lingue che non trova. Spenta all'inizio.
  New option to download subtitles people already made, through the subtitle sources installed in Jellyfin, before making them. Off by default.
- Una o due parole staccate dalla loro frase da un silenzio (Whisper a volte le sposta di qualche secondo) si uniscono al resto della frase, invece di comparire da sole.
  One or two words cut off from their sentence by a silence join the rest of it.
- Nomi storpiati: una parola con la maiuscola che non esiste nella lingua («Cianni») viene riconosciuta come il nome della trama a cui somiglia; una parola vera («Gianni») resta com'è.
  Misheard names: a capitalised word that is no word of the language is matched to the plot's names a little more loosely; real words are left alone.
- Due parole sentite come una («perchénon») vengono divise solo quando entrambe le metà sono parole comuni e c'è un solo modo di dividerle. Nessuna lettera viene aggiunta o cambiata.
  Two words heard as one are split only between two common words, with no letter added or changed.
- Le frasi brevi (2–4 parole) senza nessuna parola vera della lingua vengono riconosciute come lingua inventata o sconosciuta.
  Short lines with no real word of the language are recognised as another language.
- Quando crea anche l'inglese, il riascolto dei silenzi si fa una volta sola: per l'inglese riascolta solo i punti dove aveva trovato frasi. Il lavoro è più corto.
  When English is made too, silences are heard again only once: the English pass hears only where lines were found.

## 1.0.14

- Il riascolto dei silenzi è più severo con quello che Whisper inventa quando c'è poco da sentire: niente più «Grazie a tutti», indirizzi web o frasi identiche ripetute in tanti silenzi diversi. Le parole di lingue inventate sentite nei silenzi («Acapsa», «Osallaveji») non vengono più scritte: una frase ritrovata deve essere fatta soprattutto di parole vere della lingua o di nomi della trama.
  Dove il primo ascolto non aveva sentito nulla, una frase viene scritta solo se Whisper è più sicuro del solito, e ancora di più per le frasi di una o due parole: meglio una battuta in meno che una inventata.
  Listening again to silences is stricter with what Whisper invents: no more "thanks for watching", web addresses or the same line in many silences, and invented-language words heard there are no longer written. Lines found there must be surer than usual, short ones surer still.

## 1.0.13

- Nella finestra «Sottotitoli con Scribe» c'è la lista dei file creati da Scribe per quel titolo (lingua, formato, cartella, data), ognuno con un cestino per eliminarlo. Se Jellyfin mostra ancora un sottotitolo il cui file non c'è più, un pulsante gli fa rileggere la cartella.
  The title dialog lists the files Scribe made (language, format, folder, date), each with a bin to delete it, and offers to refresh Jellyfin's list when it shows a file that is gone.
- I vecchi file della stessa lingua vengono sostituiti anche quando la lingua era scritta in un altro modo («ita», «Italian»), così non restano due tracce uguali.
  Older files of the same language are replaced even when the language was written another way, so two identical tracks no longer stay.

## 1.0.12

- Riascolto dei silenzi: dove nel testo resta un silenzio lungo ma l'audio dei dialoghi ha suono (una voce roca o sussurrata sopra la folla, come Feyd-Rautha nell'arena), Scribe riascolta quel pezzo senza il filtro della voce e con le impostazioni più attente. Tiene solo le frasi di cui è abbastanza sicuro. Si può spegnere (Audio → Riascolta i silenzi).
  Silences heard again: where the text has a long silence but the dialogue audio has sound, Scribe listens to it again without the voice filter and with the most careful settings, keeping only lines it is fairly sure of. Can be turned off.
- Le battute brevi subito dopo un pezzo incomprensibile («Fuoco!», «Basta!») non spariscono più insieme al pezzo segnato «in un'altra lingua», anche quando Whisper le attacca in coda alla frase incomprensibile.
  Short lines right after a stretch in another language ("Fire!") are no longer swallowed by it, even when Whisper writes them on the end of the invented words.

## 1.0.11

- Una X per togliere il messaggio dell'ultimo lavoro dalla finestra del film (resta nella cronologia), una X su ogni riga della cronologia nella scheda Stato e un pulsante «Svuota la cronologia». I sottotitoli creati non vengono toccati.
  An X to close the last job's message on the title's page, an X on each history row and an "Empty the history" button. Subtitles made are not touched.

## 1.0.10

- Corretto «ffmpeg could not read the audio: Stream map '' matches no streams»: la traccia audio ora si sceglie per posizione tra le tracce audio, non con il numero di Jellyfin, che su alcuni file non coincide con quello di ffmpeg. Se la traccia non si trova, Scribe usa la prima invece di fermarsi.
  Fixed "Stream map '' matches no streams": the audio track is now picked by its place among the audio tracks, not by Jellyfin's stream number; if it can't be found, the first one is used.

## 1.0.9

- Niente punto alla fine delle righe, come in molti sottotitoli: l'andare a capo dice già che la frase è finita. Punti interrogativi, esclamativi e puntini restano. Si può rimettere (Sottotitoli → Senza punto a fine riga).
  No full stop at the end of lines, as many subtitles do; question marks, exclamation marks and dots stay. Can be turned back on.
- Le battute italiane senza paroline comuni («Presto, corri, scappa, andiamo, subito!») non vengono più segnate come «in un'altra lingua»: Scribe controlla le parole sul dizionario della lingua. Le lingue inventate restano segnate.
  Real lines without the usual little words are no longer marked as another language: Scribe checks the words against the language's dictionary. Invented languages are still marked.

## 1.0.8

- **Parole con una lettera sbagliata corrette da sole.** Quando Whisper non è sicuro di una parola che nessun dialogo usa, Scribe la sostituisce con la parola comune a una lettera di distanza: «vileno» diventa «veleno», «losingata» «lusingata», «sfruttirli» «sfruttarli». Usa un elenco delle parole dei sottotitoli di film e serie (OpenSubtitles, tramite FrequencyWords, CC BY-SA 4.0), scaricato una volta per lingua: niente account, niente servizi. Non tocca mai nomi, parole con la maiuscola, finali di parola né le parole di cui Whisper è sicuro.
  **Words with one wrong letter fixed by themselves**, using a list of the words of film and TV subtitles (OpenSubtitles via FrequencyWords, CC BY-SA 4.0), downloaded once per language. Names, capitalised words, word endings and words Whisper is sure of are never touched.

## 1.0.7

- **Solo i dialoghi.** Nell'audio 5.1 e 7.1 Scribe ascolta solo la cassa centrale, dove stanno le voci; nello stereo isola le voci da musica ed effetti. Whisper sbaglia molto meno nelle scene d'azione e con musica forte, e inventa meno. Se in centro non c'è niente, ascolta tutto il mix come prima. Si può spegnere (Lingue → Audio da ascoltare).
  **Dialogue only.** In 5.1 and 7.1 audio Scribe listens to the centre speaker, where the voices are; in stereo it pulls the voices out of music and effects. Far fewer mistakes in action scenes and over loud music. If the centre is empty it listens to the whole mix. Can be turned off.
- **Seconda passata sui punti incerti.** Le frasi che Whisper ha capito con poca sicurezza vengono riascoltate da sole, con la ricerca più accurata, e resta la versione più sicura. Una frase capita male non viene più scambiata per un'altra lingua e tolta.
  **Second listen on unsure spots.** Lines Whisper wasn't sure of are heard again on their own with the most careful search, and the surer version is kept. A misheard line is no longer taken for another language and removed.
- **«Precisa» usa large-v3.** Con la velocità Precisa Scribe scarica large-v3 (circa 1 GB) e lo usa per tutto il film: circa il doppio del tempo, meno errori nelle lingue diverse dall'inglese. Una volta scaricato, lo usa a ogni velocità per la seconda passata.
  **"Accurate" uses large-v3.** At the accurate speed Scribe downloads large-v3 (about 1 GB) and uses it for the whole film; once there, every speed uses it for second listens.
- **Audio originale (facoltativo).** Con «Ascolta l'audio originale quando c'è», se un film doppiato ha anche la traccia originale (la lingua è presa da Wikidata) e c'è un traduttore, Scribe ascolta l'originale e traduce.
  **Original audio (optional).** With "Listen to the original audio when there is one", a dubbed film's original track (language from Wikidata) is listened to and translated, when a translator is set.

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
