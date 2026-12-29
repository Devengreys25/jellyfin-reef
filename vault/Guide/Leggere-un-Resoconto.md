# Leggere un Resoconto di Scribe

In «Ultimi lavori», pulsante **Resoconto**: un file di testo con le note del lavoro. Resta sul server finché la persona non lo manda. Lo scrive `plugins/Scribe/Jellyfin.Plugin.Scribe/Jobs/JobReport.cs`.

Dentro ci sono:

- **le impostazioni** e la versione che ha fatto il lavoro;
- **i nomi** cercati;
- **le parole** del primo ascolto, con quanto il motore ne era sicuro, e quelle del secondo motore;
- **ogni silenzio**: riascoltato o no, perché, e cosa è uscito;
- **ogni battuta dubbia**: cosa è stato sentito ogni volta e perché è stata tenuta, cambiata o tolta.

## Come si cerca un errore

1. Trova il minuto della battuta sbagliata nel sottotitolo.
2. Cerca lo stesso minuto nel Resoconto.
3. Chiediti **a che punto si è rotta**:

| Cosa vedi | Dove guardare |
|---|---|
| Era giusta nel primo ascolto, sbagliata dopo | [Riascolti](../Scribe/Riascolti.md) o [Testo](../Scribe/Testo.md) |
| Un motore l'aveva giusta, ha vinto l'altro | `TwoEars.cs`: [L'ascolto](../Scribe/Ascolto.md) |
| Nessuno dei due l'ha sentita giusta | È un limite del motore: [Limiti noti](../Problemi/Limiti-noti.md) |
| La battuta manca e il silenzio non è stato riascoltato | L'ordine dei silenzi in `GapFill.cs` |
| Il testo è giusto ma compare tardi | [I tempi](../Scribe/Tempi.md) |

4. Conta quante battute hanno la **stessa causa**. Si corregge la causa più frequente, non la più fastidiosa.
5. Riproduci il caso in `TextChecks.cs` con una frase inventata.

Un Resoconto contiene i dialoghi del film: **non metterlo nel repository**, nemmeno in una segnalazione.
