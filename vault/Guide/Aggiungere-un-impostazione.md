# Aggiungere un'impostazione

Esempio con Scribe; gli altri sono uguali.

1. **La proprietà**, con il valore iniziale, in `Configuration/PluginConfiguration.cs`. Jellyfin legge e scrive il file da sé. Chi aggiorna riceve il valore iniziale, quindi **deve lasciare tutto com'era**: una novità parte spenta.
2. **Il campo** in `configPage.html`. Lo script deve stare **dentro** il blocco `data-role="page"`: Jellyfin tiene solo quello.
3. **Leggere e salvare** nella stessa pagina: una riga dove si riempie il modulo e una dove si salva. Health Check ha anche un elenco dei campi (`FIELDS`), che serve a sapere se ci sono modifiche non salvate: va aggiunto anche lì.
4. **I testi in inglese e in italiano**, nell'oggetto `T`. Parole semplici: cosa succede, non come funziona dentro.
5. **La guida** sul sito e il README, nelle due lingue, quando esce la versione.
6. **Una riga in cima al `CHANGELOG.md`**, italiano e inglese.
7. **Una prova.**

## Attenzioni

- Se Jellyfin non risponde mentre la pagina si apre, «Salva» **non deve scrivere** i campi vuoti sopra le impostazioni. Lo controlla `.github/scripts/settings-pages.py`.
- Un elenco che non si è caricato (librerie, utenti) non dice niente su cosa era scelto: si lascia l'impostazione com'è.
- In Health Check e Series Radar la pagina si apre anche dal menu laterale: se usi un metodo nuovo di `ApiClient`, aggiungilo a `Web/page.html`.
- Un numero scritto a mano ha sempre un minimo e un massimo.
