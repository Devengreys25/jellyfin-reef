# Scribe

Rende belli i sottotitoli, li cerca su internet e, se non ci sono, li crea ascoltando il film. [Guida per chi lo usa](https://devengreys25.github.io/jellyfin-reef/scribe/) · [Note di versione](../../plugins/Scribe/CHANGELOG.md)

È il plugin più grande. Il viaggio completo è in [Il percorso](../Scribe/Percorso.md).

## Com'è diviso

Tutto sta in `plugins/Scribe/Jellyfin.Plugin.Scribe`.

| Cartella | Cosa fa |
|---|---|
| `Jobs` | Il lavoro: coda, passaggi, tempo che manca, file scritti, correzioni a mano, avvisi |
| `Engines` | Chi ascolta: Whisper, Parakeet, server esterni; scaricamento e controllo dei file; riascolti |
| `Text` | Il testo: nomi, parole, accenti, tagli, tempi, scrittura dei file |
| `Dossier` | I nomi del film |
| `Translation` | DeepL, LibreTranslate, modelli linguistici |
| `Api` | Le chiamate della pagina, della finestra del titolo e del lettore |
| `Web` | `client.js`: pulsante «Sottotitoli», finestra del titolo, parola evidenziata nel lettore |
| `Configuration` | Le impostazioni |

## Tre file da conoscere

- `Jobs/Pipeline.cs`: chiama tutti gli altri nell'ordine giusto. Se non sai dove succede una cosa, parti da qui.
- `Jobs/ScribeWorker.cs`: la coda. Un titolo alla volta.
- `Engines/WhisperCppEngine.cs`: come si chiama whisper.cpp e come si legge la risposta.

## Da ricordare

- Lavora [solo se qualcuno lo chiede](../Decisioni/Solo-su-richiesta.md).
- I sottotitoli degli altri [non si toccano](../Decisioni/Originali-intatti.md).
- Non scrive parole che [nessuno ha sentito](../Decisioni/Niente-di-inventato.md).
- I tempi dipendono moltissimo dal computer: va detto ovunque si parli di durata.
