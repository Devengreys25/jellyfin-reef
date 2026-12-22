# Security / Sicurezza

## Reporting a problem / Segnalare un problema

Please **don't open a public issue** for a security problem. Report it privately on GitHub:
**[Security → Report a vulnerability](https://github.com/Devengreys25/jellyfin-reef/security/advisories/new)**.
Say which plugin and version, what an attacker could do and how to reproduce it.

*Per un problema di sicurezza **non aprire una segnalazione pubblica**. Segnalalo in privato su GitHub:
**Security → Report a vulnerability**. Indica plugin e versione, cosa potrebbe fare un attaccante e come riprodurlo.*

You'll get an answer within a week. Once it's fixed, the release notes and the plugin's changelog mention it, with
your name if you like. / *Riceverai una risposta entro una settimana. Una volta corretto, le note della versione e il
changelog del plugin lo citano, con il tuo nome se vuoi.*

## Supported versions / Versioni supportate

Only the latest version of each plugin, on Jellyfin 12.x, gets fixes: update from the Catalog.
*Ricevono correzioni solo le ultime versioni di ogni plugin, su Jellyfin 12.x: aggiorna dal Catalogo.*

## What's worth reporting / Cosa vale la pena segnalare

The plugins touch files, accounts and secrets, so these matter most:
*I plugin toccano file, account e segreti, quindi contano soprattutto:*

- reaching a plugin's pages or API without the right Jellyfin account (administrator, or a user an admin allowed);
  *accedere alle pagine o alle API di un plugin senza l'account Jellyfin giusto;*
- reading or changing files outside the libraries (Health Check, Scribe);
  *leggere o modificare file fuori dalle librerie (Health Check, Scribe);*
- leaking stored secrets: mail passwords and bot tokens (What's Next), Sonarr / Jellyseerr keys (Series Radar),
  DeepL or other keys (Scribe); *far uscire segreti salvati: password di posta e token (What's Next), chiavi di Sonarr
  / Jellyseerr (Series Radar), chiavi di DeepL o altre (Scribe);*
- Popcorn Match guest links giving more than the one room they were made for.
  *link ospite di Popcorn Match che danno accesso a più della stanza per cui sono stati creati.*
