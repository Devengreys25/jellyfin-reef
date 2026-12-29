# Si pubblica solo dopo un sì, e solo con le prove passate

**Quando:** dicembre 2026

## Il problema
Un aggiornamento arriva da solo sui server degli altri e chiede un riavvio.

## Cosa abbiamo scelto
- Le correzioni vanno su `main` appena pronte e provate.
- Una **versione** esce solo quando il proprietario dice di sì.
- `.github/scripts/tests-passed.py` blocca la pubblicazione se le prove non sono passate.
- Le correzioni si raccolgono, invece di farne uscire una per volta.

## Cosa abbiamo scartato
Un secondo catalogo per le versioni di prova: due strade da mantenere e nessuno che le usa.
