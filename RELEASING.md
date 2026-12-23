# Releasing a version / Pubblicare una versione

1. Add a section for the new version at the top of the plugin's `CHANGELOG.md` (`## 1.0.7`).
   *Aggiungi in cima al `CHANGELOG.md` del plugin la sezione della nuova versione.*
2. On GitHub: **Releases → Draft a new release**, create a tag made of the plugin id and the version:
   *Su GitHub: **Releases → Draft a new release**, crea un tag fatto da id del plugin e versione:*

   | Plugin | Tag |
   |---|---|
   | Health Check | `healthcheck-v1.0.12` |
   | Series Radar | `seriesradar-v1.0.7` |
   | What's Next | `whatsnext-v2.6.1.0` |
   | Popcorn Match | `popcorn-match-v1.0.15` |
   | Scribe | `scribe-v1.0.4` |

   Then press **Publish release**. / *Poi premi **Publish release**.*
3. The **Release** workflow builds that plugin, attaches the zip to the release and adds the version to
   `manifest.json` ("Catalog: … " commit on `main`). Jellyfin servers see it at their next check.
   *Il workflow **Release** compila quel plugin, allega lo zip e aggiunge la versione a `manifest.json`.*

**Or, without opening GitHub:** add a file `.github/release-requests/<tag>` with the title on its first line
(`Scribe 1.0.14`) and push it to `main`. The **Publish** workflow tags that commit, creates the release with the
changelog section as notes, builds it and updates the catalog. Claude adds these only after the owner says yes.
*Oppure, senza aprire GitHub: un file `.github/release-requests/<tag>` col titolo sulla prima riga; il workflow
**Publish** fa tag, release (con le note dal changelog), compilazione e catalogo. Claude lo aggiunge solo dopo il tuo sì.*

Versions must grow: Jellyfin compares four numbers (`1.0.7` becomes `1.0.7.0`).
*Le versioni devono crescere: Jellyfin confronta quattro numeri.*

Every push runs **CI**: catalog check, settings-page check and a build of each plugin (zips under
*Actions → the run → Artifacts*, to try a change before releasing it).
