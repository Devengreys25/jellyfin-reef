# Reef: il quaderno di chi ci lavora

Qui c'è quello che serve per **modificare** Reef senza ricominciare da capo ogni volta: com'è fatto, perché è fatto così, cosa è già stato provato. Per **usare** i plugin ci sono le [guide sul sito](https://devengreys25.github.io/jellyfin-reef/).

Si legge su GitHub oppure con [Obsidian](https://obsidian.md): *Apri cartella come vault* e scegli `vault`. Non servono componenti aggiuntivi.

*This folder is the maintainers' notebook, in Italian. To contribute in English start from [CONTRIBUTING.md](../CONTRIBUTING.md).*

## Da dove partire

- [Voglio cambiare qualcosa: dove guardo?](Dove-guardo.md)
- [Le parole usate qui](Glossario.md)

## I plugin

- [Health Check](Plugin/Health-Check.md) · [Series Radar](Plugin/Series-Radar.md) · [What's Next](Plugin/Whats-Next.md) · [Popcorn Match](Plugin/Popcorn-Match.md) · [Scribe](Plugin/Scribe.md)
- [Il codice in comune](Plugin/Codice-in-comune.md) · [Come si parlano i plugin](Plugin/Tra-i-plugin.md)

## Scribe a fondo

1. [Il percorso, dall'audio al sottotitolo](Scribe/Percorso.md)
2. [L'ascolto](Scribe/Ascolto.md)
3. [Silenzi e battute dubbie](Scribe/Riascolti.md)
4. [Il testo: nomi, parole, a capo](Scribe/Testo.md)
5. [I tempi e la parola evidenziata](Scribe/Tempi.md)
6. [I motori e i file scaricati](Scribe/Motori.md)
7. [Dove salva i dati](Scribe/Dati.md)

## Guide pratiche

- [Provare in locale](Guide/Provare-in-locale.md)
- [Aggiungere un'impostazione](Guide/Aggiungere-un-impostazione.md)
- [Le prove automatiche](Guide/Prove-automatiche.md)
- [Pubblicare una versione](Guide/Pubblicare.md)
- [Il sito e le guide](Guide/Sito.md)
- [Rifare schermate e video](Guide/Schermate-e-video.md)
- [Leggere un Resoconto di Scribe](Guide/Leggere-un-Resoconto.md)

## Il perché delle cose

- [Le decisioni prese](Decisioni/README.md)
- [Le misure di Scribe](Misure/Misure-di-Scribe.md)
- [Cosa non ha funzionato](Misure/Cosa-non-ha-funzionato.md)
- [Errori già fatti](Problemi/Errori-gia-fatti.md)
- [Limiti noti](Problemi/Limiti-noti.md)
- [Idee messe da parte](Problemi/Idee.md)

## Le regole di questo quaderno

- **Una cosa sta in un posto solo.** Quello che è già in una guida, in un README o in un `CHANGELOG.md` qui si collega, non si ricopia.
- **Cambia il codice, cambia la pagina**, nello stesso commit.
- Nelle misure ci sono la data e il modo in cui sono state fatte. Senza, un numero non serve.
- Niente dati personali, titoli delle librerie di qualcuno o testi di film: il repository è pubblico.
- `python3 scripts/check_vault.py` controlla che ogni collegamento e ogni file nominato esista. Gira a ogni push.
