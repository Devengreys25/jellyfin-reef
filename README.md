# Reef · Plugins for Jellyfin

![Reef](docs/img/social.png)

*[Leggi in italiano](README.it.md)* · **[Website with guides](https://devengreys25.github.io/jellyfin-reef/)**

Jellyfin is a jellyfish, and Reef is where it lives with its friends: five plugins for **Jellyfin 12**, from one address.

| Plugin | What it does | Guide |
|---|---|---|
| **[Popcorn Match](plugins/PopcornMatch)** | Pick what to watch by swiping, together or alone: matches, super likes, join by QR, play on the TV. | [Guide](https://devengreys25.github.io/jellyfin-reef/popcorn-match/) |
| **[What's Next](plugins/WhatsNext)** | An email (or Telegram, Discord, ntfy) with what to watch next from your own library, chosen from each user's taste. | [Guide](https://devengreys25.github.io/jellyfin-reef/whatsnext/) |
| **[Series Radar](plugins/SeriesRadar)** | What you're missing, what just came out and which seasons are coming, Netflix-style, with a calendar and Sonarr / Jellyseerr requests. | [Guide](https://devengreys25.github.io/jellyfin-reef/seriesradar/) |
| **[Health Check](plugins/HealthCheck)** | Finds broken, incomplete and badly tagged files, duplicates and missing episodes, and fixes what it can. | [Guide](https://devengreys25.github.io/jellyfin-reef/healthcheck/) |
| **[Scribe](plugins/Scribe)** | Makes missing subtitles by listening to the audio, writes them like professional ones, finds the names by itself and translates into European languages. | [Guide](https://devengreys25.github.io/jellyfin-reef/scribe/) |

## Install

1. In Jellyfin go to **Dashboard → Plugins → Repositories**, press **+** and add:
   ```
   https://raw.githubusercontent.com/Devengreys25/jellyfin-reef/main/manifest.json
   ```
2. Open the **Catalog**, install the plugins you want and restart Jellyfin.

Updates then show up in Jellyfin like those of any other plugin.

**Coming from the old addresses?** Each plugin used to have its own repository. Your settings and data stay as they
are. Add the address above and remove the old ones, so the Catalog doesn't show the plugins twice.

## Better together

- **Series Radar → What's Next:** "Your series" in the email, with new episodes and coming seasons.
- **Popcorn Match → What's Next:** swipes count as taste for the picks.
- **Series Radar → Sonarr / Jellyseerr:** one click requests the episodes you're missing.

## For developers

- `plugins/<Name>/`: each plugin, with its own README, CHANGELOG and project.
- `plugins.json`: the list of plugins (id, project, picture, catalog texts).
- `manifest.json`: the catalog Jellyfin reads. GitHub updates it at every release.
- `scripts/release.py` and `scripts/check_page.py`: packaging, catalog and settings-page checks.
- `docs/`: the website (GitHub Pages, `main` branch, `/docs` folder).

How to publish a version: [RELEASING.md](RELEASING.md). Licence: [MIT](LICENSE).
