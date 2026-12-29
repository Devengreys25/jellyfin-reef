# Il testo: nomi, parole, a capo

Tutto in `plugins/Scribe/Jellyfin.Plugin.Scribe/Text`, tranne la raccolta dei nomi.

## I nomi

`plugins/Scribe/Jellyfin.Plugin.Scribe/Dossier/DossierBuilder.cs` li raccoglie da Jellyfin, TVmaze, Wikipedia **nella lingua dell'audio** (un film doppiato può avere nomi diversi) e TMDB se c'è la chiave. Per un seguito legge anche i film precedenti, fino a tre. `PlotNames.cs`, nella stessa cartella, li trova dentro la trama.

Servono due volte: come suggerimento a Whisper prima, e per correggere dopo (`GlossaryFixer.cs`).

## Chi corregge cosa

| File | Esempio |
|---|---|
| `GlossaryFixer.cs` | «Gran D'Inverno» → «Grande Inverno» |
| `SpellFix.cs` | «vileno» → «veleno»: solo parole incerte, che nessuno dice, a una lettera da una comune |
| `FilmWords.cs` | una parola che non esiste, sentita giusta in un altro punto del film |
| `Accents.cs` | «E'» → «È», «Si!» → «Sì!» |
| `Casing.cs` | la stessa parola con e senza maiuscola |
| `SentenceMarks.cs` | il punto che manca tra due frasi |
| `Hallucinations.cs` | «grazie per la visione», crediti, la stessa riga ripetuta |
| `WordRepair.cs` | chiama gli altri nell'ordine giusto, prima e dopo i riascolti |

**L'ordine conta.** I nomi si sistemano prima dei riascolti, altrimenti passano per parole di un'altra lingua.

## I tagli

`Segmenter.cs` decide dove finisce una battuta: un'idea alla volta, frasi intere se ci stanno, al massimo due righe, il tempo di leggere, niente lampi. `LineBreaker.cs` sceglie dove andare a capo: mai dopo un articolo, mai un ausiliare da solo.

Dialoghi veloci: le battute si dividono il tempo, e due frasi brevi stanno insieme, una per riga.

`FinalPeriod.cs` toglie il punto a fine sottotitolo, **non** a fine riga: altrimenti due frasi sembrerebbero una.

## Le correzioni a mano

`LineEdits.cs` e `plugins/Scribe/Jellyfin.Plugin.Scribe/Jobs/Corrections.cs`. Una battuta corretta torna al suo posto anche quando i sottotitoli vengono rifatti, e un nome corretto vale per i prossimi episodi.

## Prima di aggiungere una regola

- Vale per **qualunque** film, o solo per quello che hai davanti?
- Cosa rompe? Scrivi anche l'esempio che **non** deve cambiare.
- Le prove stanno in `plugins/Scribe/tests/ScribeProbe/TextChecks.cs`: una per ogni caso, con frasi inventate, mai con battute di film.
