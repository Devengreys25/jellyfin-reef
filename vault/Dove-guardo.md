# Voglio cambiare… dove guardo?

| Voglio cambiare… | Guarda |
|---|---|
| Un testo in una pagina delle impostazioni | L'oggetto `T` (inglese e italiano) in fondo a `configPage.html` del plugin. Per What's Next: `plugins/WhatsNext/Jellyfin.Plugin.WhatsNext/Web/config.js` |
| Un testo delle email di What's Next | `plugins/WhatsNext/Jellyfin.Plugin.WhatsNext/Newsletter/Texts.cs` |
| Le frasi di Popcorn Match | `plugins/PopcornMatch/Jellyfin.Plugin.PopcornMatch/Web/client.js` |
| La finestra «Sottotitoli» di un titolo | `plugins/Scribe/Jellyfin.Plugin.Scribe/Web/client.js` |
| Un'impostazione | [Aggiungere un'impostazione](Guide/Aggiungere-un-impostazione.md) |
| Uno stile pronto dei sottotitoli | `plugins/Scribe/Jellyfin.Plugin.Scribe/Jobs/StylePresets.cs` |
| Dove va a capo una battuta | `plugins/Scribe/Jellyfin.Plugin.Scribe/Text/LineBreaker.cs` e `plugins/Scribe/Jellyfin.Plugin.Scribe/Text/Segmenter.cs` |
| Come si scelgono i consigli | `plugins/WhatsNext/Jellyfin.Plugin.WhatsNext/Newsletter/NewsletterService.Smart.cs` |
| Un nuovo tipo di problema in Health Check | [Health Check](Plugin/Health-Check.md) |
| Il pulsante o la voce che un plugin aggiunge a Jellyfin | [Il codice in comune](Plugin/Codice-in-comune.md) |
| La versione di whisper.cpp o di Parakeet | [I motori](Scribe/Motori.md) |
| Il catalogo (`manifest.json`) | **Non a mano**: lo aggiorna la pubblicazione. Vedi [Pubblicare](Guide/Pubblicare.md) |
| Nome, descrizione e immagine nel catalogo | `plugins.json` |
| Una pagina del sito | [Il sito](Guide/Sito.md) |

## Un utente segnala un problema

1. Chiedi versione del plugin, versione di Jellyfin e righe del log: il modulo delle segnalazioni lo fa già.
2. Per Scribe chiedi il **Resoconto** del lavoro: [come si legge](Guide/Leggere-un-Resoconto.md).
3. Cerca tra gli [errori già fatti](Problemi/Errori-gia-fatti.md) e i [limiti noti](Problemi/Limiti-noti.md).
4. Scrivi prima una prova che fallisce, poi la correzione.
5. Correggi la causa, non quel film: una regola che vale per un titolo solo non entra.
