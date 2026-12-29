# Nessun modello linguistico a fare da giudice

**Quando:** dicembre 2026

## Il problema
Dove i due motori scrivono cose diverse, un piccolo modello che legge la frase potrebbe scegliere meglio di una regola?

## Cosa abbiamo scelto
No, per ora. La scelta la fanno quanto il motore era sicuro, se le parole esistono e **quanto spesso stanno insieme** nei sottotitoli dei film: una tabella di conteggi, veloce e uguale su ogni computer.

## Cosa abbiamo scartato
Il modello linguistico, provato il 26 dicembre 2026 con `.github/scripts/scribe-judge.py` su 7.390 parole. Un po' **aiutava**: Qwen3-1.7B ne avrebbe messe a posto circa 30 in più, su 1.114 ancora sbagliate. Ma voleva dire un gigabyte da scaricare e due secondi e mezzo per ogni punto in dubbio: troppo per così poco.

Scegliendo sempre la versione giusta tra le due si arriverebbe a 888: è il massimo che si può ottenere **scegliendo**. Il resto non l'ha sentito nessuno dei due.

## Quando ripensarci

Se un modello molto più piccolo facesse lo stesso.

I modelli linguistici restano **solo per tradurre**, se la persona ne ha uno suo.
