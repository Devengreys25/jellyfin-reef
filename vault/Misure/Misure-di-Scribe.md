# Le misure di Scribe

Tutte di dicembre 2026, con parlato **italiano** e il modello `large-v3-turbo`, se non è scritto altro. Le registrazioni sono libere: frasi di FLEURS sopra musica ed effetti di Sintel, telefonate di MInDS-14, libri letti ad alta voce.

> Un film vero è più difficile di queste prove, e ognuno è diverso. Questi numeri servono a **confrontare due modi di fare la stessa cosa**, non a promettere un risultato.

## Quale motore

48 mezzi minuti con tre scene (tavolata, battaglia, folla): 2.121 parole. Script: `.github/scripts/scribe-second-ear.py`.

| Chi ascolta | Parole sbagliate |
|---|---|
| Whisper | 71 |
| Parakeet | 85–90 |
| Insieme | 55–59 |
| Whisper `large-v3` | 81 |
| `large-v3` e Parakeet insieme | 49 |

- Una parola che scrivono **tutti e due** è sbagliata circa 1 volta su 100.
- Dove differiscono, quella di Whisper è sbagliata circa metà delle volte.
- Su registrazioni più difficili (telefonate e libri sotto musica ed effetti; 7.390 parole, 26 dicembre): Whisper 1.196 sbagliate, Parakeet 1.181, insieme 1.114. Scegliendo sempre la versione giusta sarebbero 888.

## Il volume delle voci

Una battuta forte e una molto più piano, a turno, su circa 2.560 parole. Script: `.github/scripts/scribe-before.py`.

| Differenza tra le battute | Senza livellare | Livellando |
|---|---|---|
| 24–36 dB | 249 | **48** |
| 18 dB o meno, prima scena | 75 | 57 |
| 18 dB o meno, seconda scena | 49 | 56 |

Aiuta moltissimo dove serve e cambia poco altrove. A Parakeet non fa differenza.

## Quando è detta una parola

Script: `.github/scripts/scribe-word-times.py`.

| | Prima | Dopo `when-said.patch` |
|---|---|---|
| Oltre mezzo secondo dalla voce | 4 su 10 | nessuna |
| Entro un decimo di secondo | – | 94 su 100 |

## I dialoghi veloci

In un film tutto parlato, dopo la nuova divisione delle battute: quelle in ritardo di oltre mezzo secondo da 336 a 44; quelle troppo veloci da leggere da 78 a 13.

## La velocità

- Una battuta riascoltata: leggere 20 secondi invece di 30 dimezza il tempo, con le stesse parole. Meno di così, comincia a ripetere le frasi.
- Scheda integrata Intel del 2017 (HD 630): circa 3 ore per un film di un'ora e mezza tutto parlato, riascolti compresi.

## A occhio, su un film vero

In un film d'azione con molte scene in una lingua inventata, controllato riga per riga: circa **93 battute su 100** senza errori, circa 95 parole su 100. È il caso difficile, e un solo film.

## Aggiungere una misura

Scrivi la data, le registrazioni, quante parole, il comando. Se il risultato è negativo, va in [Cosa non ha funzionato](Cosa-non-ha-funzionato.md): vale quanto uno positivo.
