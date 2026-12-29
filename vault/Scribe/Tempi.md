# I tempi e la parola evidenziata

## Quando è detta una parola

Whisper il momento di una parola lo indovina soltanto. Scribe lo ricava da **dove il modello guarda** mentre la scrive (l'«attenzione»), con una modifica a whisper.cpp: `engine/when-said.patch`. Senza la modifica si può avere lo stesso dato, ma più lentamente.

Poi si correggono i casi impossibili:

- `plugins/Scribe/Jellyfin.Plugin.Scribe/Text/WordTiming.cs`: una parola che dura minuti perché accanto c'era un silenzio;
- `plugins/Scribe/Jellyfin.Plugin.Scribe/Text/WordPlacement.cs`: le ultime parole di una frase finite sopra la musica che segue;
- `plugins/Scribe/Jellyfin.Plugin.Scribe/Text/Moments.cs`: a quale parola del sottotitolo finito corrisponde ogni tempo.

Ogni modello guarda con il suo ritardo: i valori sono in `Late`, in `WhisperCppEngine.cs`.

## La parola evidenziata

I tempi delle parole **non stanno nel file del sottotitolo**, che non ha un posto per loro: Scribe li tiene a parte (`plugins/Scribe/Jellyfin.Plugin.Scribe/Jobs/WordTimes.cs`).

| Dove | Come |
|---|---|
| Browser e app che mostrano l'interfaccia web | `client.js` chiede i tempi e colora la parola mentre il video va |
| TV e altre app | Serve il formato `.ass`, dove i colori sono scritti nel file |

Funziona **solo** con i sottotitoli creati ascoltando il film. In quelli scaricati o tradotti nessuno ha detto quelle parole in quel momento.

La prova in un browser vero è `.github/scripts/scribe-words.py`: a ogni sguardo la parola accesa deve essere quella detta.

## Rimettere a tempo i sottotitoli degli altri

`plugins/Scribe/Jellyfin.Plugin.Scribe/Text/SyncFix.cs` confronta i tempi con le voci e sposta **solo la copia con lo stile**, solo se lo spostamento è chiaro e uguale nelle tre parti del film.
