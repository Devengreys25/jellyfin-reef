# Whisper e Parakeet insieme

**Quando:** dicembre 2026, da Scribe 1.0.28

## Il problema
Whisper da solo sbaglia ancora qualche parola su cento, e **non sa quali**.

## Cosa abbiamo scelto
Un secondo motore, Parakeet di NVIDIA. Non perché sia migliore: sbaglia **in punti diversi**. Una parola scritta da tutti e due è sbagliata circa una volta su cento. E lavora sul processore, in una piccola parte del tempo.

È una scelta di chi usa Scribe («Chi ascolta»): all'inizio c'è solo Whisper, perché Parakeet scarica circa 0,5 GB e usa fino a 2 GB di memoria.

## Cosa abbiamo scartato
- **Il modello più grande di Whisper per tutto:** il doppio del tempo. Resta con la velocità «Precisa».
- **Solo Parakeet:** più errori, 25 lingue, e non si può dirgli i nomi del film. Resta come scelta per chi ha fretta.
- **Far riascoltare a Parakeet i punti diversi con il suono un po' cambiato:** provato, tolto. Vedi [Cosa non ha funzionato](../Misure/Cosa-non-ha-funzionato.md).
