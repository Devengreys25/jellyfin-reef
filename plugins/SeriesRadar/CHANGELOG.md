# Changelog

## 1.0.1

- Nuova immagine del plugin: un calendario delle uscite con gli episodi che hai, quelli mancanti, i nuovi e quelli in arrivo.
  New plugin image: a release calendar with the episodes you have, the missing ones, the new ones and those coming.
- **Calendario a mese**, con le frecce per scorrere i mesi e «Oggi»: le uscite sono segnate sui giorni con il colore dello stato (ce l'hai, nuovo, manca, in arrivo); resta anche la vista **Elenco**. Le stagioni annunciate senza data sono sotto il mese.
  **Month calendar**, with arrows to move between months and "Today": releases are marked on the days with the colour of their state (you have it, new, missing, coming); the **List** view stays too. Seasons announced without a date are below the month.
- **Nel calendario del telefono:** un indirizzo .ics da aggiungere al calendario di iPhone, Android, Google o Outlook («Iscriviti», «Copia indirizzo», «Scarica .ics»); si aggiorna da solo. «Nuovo indirizzo» disattiva quello vecchio.
  **In your phone's calendar:** an .ics address to add to the iPhone, Android, Google or Outlook calendar ("Subscribe", "Copy address", "Download .ics"); it updates by itself. "New address" turns the old one off.
- **Dove esce:** per ogni serie il servizio di streaming (▶ Netflix, Disney+, Apple TV+…) o il canale TV (📺 HBO (US)) secondo TVmaze, anche nel calendario.
  **Where it airs:** for each series the streaming service (▶ Netflix, Disney+, Apple TV+…) or TV channel (📺 HBO (US)) according to TVmaze, in the calendar too.
- **Pulsante «Segui su Series Radar»** nella pagina delle serie in Jellyfin (con File Transformation), attivabile o disattivabile nelle impostazioni.
  **"Follow on Series Radar" button** on series pages in Jellyfin (with File Transformation), which you can turn on or off in the settings.

## 1.0.0

- Prima versione per Jellyfin 12. / First release for Jellyfin 12.
- Riconosce da solo le serie delle librerie e le collega a TVmaze (ID TVDB/IMDb, poi titolo e anno; «Da verificare» quando non è sicuro).
  Recognises the series in your libraries by itself and links them to TVmaze (TVDB/IMDb ids, then title and year; "To check" when unsure).
- Segnala serie incomplete, nuovi episodi usciti, prossimi episodi e stagioni in arrivo, serie concluse; griglia delle stagioni e calendario.
  Reports incomplete series, new episodes out, next episodes and upcoming seasons, ended series; season grid and calendar.
- Segui o ignora ogni serie, «Segui da stagione X», «Solo nuove stagioni»; modalità «tutte tranne quelle ignorate» o «solo quelle che scelgo».
  Follow or ignore each series, "Follow from season X", "New seasons only"; "all except ignored" or "only those I choose" mode.
- Aggiornamento ogni giorno, settimana o mese; le serie concluse si ricontrollano più di rado.
  Updates every day, week or month; ended series are checked less often.
