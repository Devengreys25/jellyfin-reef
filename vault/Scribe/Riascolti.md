# Silenzi e battute dubbie

Il primo ascolto non basta: in un film con battaglie, folla o lingue inventate Whisper salta battute e ne inventa altre. Qui Scribe torna sui punti sospetti.

## I silenzi

`plugins/Scribe/Jellyfin.Plugin.Scribe/Engines/GapFill.cs` riascolta i tratti dove non è stato scritto niente ma c'è una voce, o il suono dei dialoghi non è silenzioso.

Whisper non può riascoltare tutto: ha un massimo per film, 55 tratti con il processore e 135 con la scheda video. **Con Parakeet attivo** è lui ad ascoltarli tutti per primo, perché è veloce, e Whisper va soprattutto dove Parakeet ha sentito una frase. **Senza Parakeet** si comincia da:

1. dove altri sottotitoli del film, in qualunque lingua, hanno una battuta. Se ne guardano **solo i tempi, mai il testo** (`plugins/Scribe/Jellyfin.Plugin.Scribe/Text/SubtitleGuide.cs`);
2. dove c'è una voce e nessuna riga, con una parte riservata a quello che potrebbe essere un sussurro: si riconosce dal respiro, perché non ha timbro (`plugins/Scribe/Jellyfin.Plugin.Scribe/Text/Whispers.cs`);
3. gli altri, prima i più vicini a una battuta, con una parte riservata alle scene rumorose lontane da tutto.

Se al centro non si capisce niente si prova ai lati del suono, e poi senza i suoni profondi.

**La regola:** una frase trovata in un silenzio resta solo se esce uguale più di una volta, o se la sentono tutti e due i motori. Quello che Whisper inventa sulla musica cambia ogni volta.

## Le battute dubbie

`plugins/Scribe/Jellyfin.Plugin.Scribe/Engines/LanguageCheck.cs` cerca le righe con parole che non possono essere della lingua del film. Può trattarsi di:

- una battuta vera sentita male: si riascolta e si prende la versione migliore;
- una scena in un'altra lingua: si mette «[in inglese]», solo se l'audio ne è sicuro;
- una lingua inventata: si mette «[in un'altra lingua]».

Come si distinguono le parole vere da quelle inventate: `plugins/Scribe/Jellyfin.Plugin.Scribe/Text/Vocabulary.cs` (elenchi di parole) e `plugins/Scribe/Jellyfin.Plugin.Scribe/Text/LetterPattern.cs` (quali lettere si seguono in quella lingua).

## Più ascolti della stessa battuta

`plugins/Scribe/Jellyfin.Plugin.Scribe/Engines/Hearings.cs` li confronta **parola per parola**, invece di prenderne uno intero: in uno può essere giusta la prima metà, nell'altro la seconda. Ogni parola viene comunque da uno degli ascolti.

## Non rifare il lavoro

`plugins/Scribe/Jellyfin.Plugin.Scribe/Engines/ClipMemory.cs` ricorda ogni pezzetto già riascoltato. Rifare i sottotitoli, o riprendere dopo uno stop, ascolta solo quelli nuovi.

## Quello che resta incerto

Le scelte per un soffio finiscono in «Da controllare» (`plugins/Scribe/Jellyfin.Plugin.Scribe/Text/Doubts.cs`): la persona ascolta e decide con un clic.
