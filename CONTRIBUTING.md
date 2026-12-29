# Contributing / Come contribuire

Thanks for helping the reef grow. / *Grazie di aiutare la barriera a crescere.*

## Reporting a problem or an idea / Segnalare un problema o un'idea

Open an [issue](https://github.com/Devengreys25/jellyfin-reef/issues/new/choose) and pick the form: it asks for the
plugin, its version, your Jellyfin version and the log lines, which is what's needed to find the cause.
Check the **Problems** section of the plugin's [guide](https://devengreys25.github.io/jellyfin-reef/) first.

*Apri una [segnalazione](https://github.com/Devengreys25/jellyfin-reef/issues/new/choose) e scegli il modulo: chiede
plugin, versione, versione di Jellyfin e righe del log, cioè quello che serve a trovare la causa. Prima guarda la
sezione **Problemi** della [guida](https://devengreys25.github.io/jellyfin-reef/) del plugin.*

Security problems go [privately](SECURITY.md), not in a public issue. / *I problemi di sicurezza vanno segnalati
[in privato](SECURITY.md), non in una segnalazione pubblica.*

## Changing the code / Modificare il codice

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and Python 3. / *Servono .NET 10 SDK e Python 3.*

```sh
# Build one plugin and make an installable zip / Compila un plugin e crea lo zip installabile
dotnet publish plugins/Scribe/Jellyfin.Plugin.Scribe -c Release -o out
python3 scripts/release.py package scribe 0.0.0.0 out scribe-dev.zip

# The same checks CI runs / Gli stessi controlli della CI
python3 scripts/release.py check
python3 scripts/check_page.py plugins/Scribe/Jellyfin.Plugin.Scribe/Configuration/configPage.html
```

Every change to a plugin is also tried on a real Jellyfin 12, with all the plugins installed together: see
`.github/scripts/plugins-e2e.py` and `scribe-e2e.py`. A new feature deserves a line there. / *Ogni modifica a un plugin
viene provata anche su un Jellyfin 12 vero, con tutti i plugin installati insieme: vedi `.github/scripts/plugins-e2e.py`
e `scribe-e2e.py`. Una funzione nuova merita una riga lì.*

To try a build, unzip it into Jellyfin's `plugins/` folder (in a subfolder named after the plugin) and restart
Jellyfin. Every push also builds all plugins: the zips are under *Actions → the run → Artifacts*.

*Per provare una build, scompatta lo zip nella cartella `plugins/` di Jellyfin (in una sottocartella col nome del
plugin) e riavvia Jellyfin. Ogni push compila anche tutti i plugin: gli zip sono in Actions → l'esecuzione → Artifacts.*

How the project is made, why, what was measured and which mistakes were already made is in the maintainers' notebook,
[`vault/`](vault/README.md) (in Italian; it opens in Obsidian too). / *Com'è fatto il progetto, perché, cosa è stato misurato
e quali errori sono già stati fatti è nel quaderno, [`vault/`](vault/README.md): si apre anche con Obsidian.*

## House rules for changes / Regole della casa

- Every text the user sees exists in **English and Italian**. / *Ogni testo visibile esiste in inglese e italiano.*
- No emoji in the plugins' interface. / *Niente emoji nell'interfaccia dei plugin.*
- Plain words: say what happens and what to do, not how it works inside. / *Parole semplici: cosa succede e cosa
  fare, non come funziona dentro.*
- A plugin never needs another one: when two work together, each one finds the other at run time and does without
  it if it's missing. / *Un plugin non ha mai bisogno di un altro: quando due collaborano, ognuno trova l'altro mentre
  gira e ne fa a meno se manca.*
- Anything users will notice gets a line at the top of the plugin's `CHANGELOG.md`. / *Ogni cambiamento visibile ha
  una riga in cima al `CHANGELOG.md` del plugin.*

Publishing a version is described in [RELEASING.md](RELEASING.md). / *La pubblicazione di una versione è in RELEASING.md.*

By contributing you agree that your work is released under the MIT licence, like the rest of Reef, and to follow the [code of conduct](CODE_OF_CONDUCT.md).
*Contribuendo accetti che il tuo lavoro sia rilasciato con la licenza MIT, come il resto di Reef e di seguire il [codice di condotta](CODE_OF_CONDUCT.md).*
