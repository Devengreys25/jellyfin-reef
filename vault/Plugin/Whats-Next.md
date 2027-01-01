# What's Next

Scrive a ogni persona cosa guardare, scegliendo tra i titoli che ci sono già. [Guida per chi lo usa](https://devengreys25.github.io/jellyfin-reef/whatsnext/) · [Note di versione](../../plugins/WhatsNext/CHANGELOG.md)

## Com'è diviso

Tutto sta in `plugins/WhatsNext/Jellyfin.Plugin.WhatsNext`. `NewsletterService` è una classe sola divisa in più file.

| Cosa | Dove |
|---|---|
| Cosa hai visto, sezioni comuni | `Newsletter/NewsletterService.cs` |
| Le scelte in base ai gusti | `Newsletter/NewsletterService.Smart.cs` |
| Da finire, numeri, anniversari, feste | `Newsletter/NewsletterService.Sections.cs`, `Newsletter/Occasions.cs` |
| Le tue serie, da Series Radar | `Newsletter/NewsletterService.Radar.cs` |
| Invio, tentativi, playlist | `Newsletter/NewsletterService.Delivery.cs` |
| Aspetto dell'email | `Newsletter/HtmlRenderer.cs` |
| Porta 465 | `Newsletter/ImplicitTlsMail.cs` |
| «Non mi interessa» e «Già visto» | `Newsletter/Feedback.cs` |
| Tutti i testi del server | `Newsletter/Texts.cs` |
| Quando inviare | `SendScheduler.cs`, `Newsletter/Schedule.cs` |
| Impostazioni | `Web/config.html`, `Web/config.js` |

I dati (`history.json`, `state.json`, `feedback.json`, `playlists.json`) stanno in `plugins/configurations/WhatsNext` di Jellyfin, così un aggiornamento non li perde.

## Vedere un'email senza server

`plugins/WhatsNext/tools/EmailPreview` crea email di esempio con titoli inventati nei testi e copertine disegnate. A ogni push la CI le mette tra gli allegati dell'esecuzione, con il nome `email-samples`. Le immagini della guida si rifanno con `tools/media/emails.py`.

## Da ricordare

- Tra un invio e l'altro il plugin **dorme**: niente controlli continui.
- Un canale che non funziona si riprova da solo, senza rimandare a chi ha già ricevuto.
- I link nell'email funzionano senza accesso: sono firmati, e servono l'indirizzo pubblico di Jellyfin.
- La playlist di ogni utente contiene i consigli ed è **spenta all'inizio**: Jellyfin mostra le playlist come una libreria a parte, e a qualcuno dà fastidio. Chi aveva già salvato le impostazioni tiene quello che aveva.
- Lo stesso titolo in due librerie (HD e 4K) è un titolo solo: `plugins/Shared/SameTitle.cs`.
