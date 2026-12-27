# Reef · Plugins for Jellyfin

![Reef](docs/img/social.png)

[![Jellyfin 12](https://img.shields.io/badge/Jellyfin-12.x-AA5CC3)](https://jellyfin.org) [![CI](https://github.com/Devengreys25/jellyfin-reef/actions/workflows/ci.yml/badge.svg)](https://github.com/Devengreys25/jellyfin-reef/actions/workflows/ci.yml) [![License: MIT](https://img.shields.io/badge/license-MIT-00A4DC)](LICENSE) [![Website](https://img.shields.io/badge/guides-website-f2b84b)](https://devengreys25.github.io/jellyfin-reef/)

*[Leggi in italiano](README.it.md)* · **[Website with guides](https://devengreys25.github.io/jellyfin-reef/)**

**A little ecosystem for Jellyfin.** Jellyfin is a jellyfish, and Reef is the coral reef where it lives with its friends: five free plugins for **Jellyfin 12**, from one address.

Written mostly with AI, code and guides included: [how it's made](#how-its-made).

| Plugin | What it does | Guide |
|---|---|---|
| **[Popcorn Match](plugins/PopcornMatch)** | Pick what to watch by swiping, together or alone: matches, super likes, join by QR, play on the TV. | [Guide](https://devengreys25.github.io/jellyfin-reef/popcorn-match/) |
| **[What's Next](plugins/WhatsNext)** | An email (or Telegram, Discord, ntfy) with what to watch next from your own library, chosen from each user's taste. | [Guide](https://devengreys25.github.io/jellyfin-reef/whatsnext/) |
| **[Series Radar](plugins/SeriesRadar)** | What you're missing, what just came out and which seasons are coming, Netflix-style, with a calendar and Sonarr / Jellyseerr requests. | [Guide](https://devengreys25.github.io/jellyfin-reef/seriesradar/) |
| **[Health Check](plugins/HealthCheck)** | Finds broken, incomplete and badly tagged files, duplicates and missing episodes, and fixes what it can. | [Guide](https://devengreys25.github.io/jellyfin-reef/healthcheck/) |
| **[Scribe](plugins/Scribe)** | Makes subtitles good to look at, downloads those that already exist and, when nothing is found, makes them by listening to the audio, written like professional ones and translated into European languages. | [Guide](https://devengreys25.github.io/jellyfin-reef/scribe/) |

![The five plugins: a film to swipe in Popcorn Match, the email of What's Next, the subtitles window of Scribe, the coming episodes in Series Radar and the problems found by Health Check](docs/img/plugins-en.jpg)

## Install

1. In Jellyfin go to **Dashboard → Plugins → Repositories**, press **+** and add:
   ```
   https://raw.githubusercontent.com/Devengreys25/jellyfin-reef/main/manifest.json
   ```
2. To see their buttons inside Jellyfin too, add the address of [File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation), a free plugin by IAmParadox27:
   ```
   https://www.iamparadox.dev/jellyfin/plugins/manifest.json
   ```
   Without it the plugins still work from their own pages.
3. Open the **Catalog**, install the plugins you want (and File Transformation) and restart Jellyfin.

Updates then show up in Jellyfin like those of any other plugin.

## Working together

Every plugin works on its own. Installed together, they also pass each other what they know:

- **Series Radar → What's Next:** the email gets a "Your series" section, with new episodes and coming seasons of the series each user watches.
- **Popcorn Match → What's Next:** each user's swipes become taste for the picks (a like as a title enjoyed, a no as one not wanted). Guests' swipes are never kept.
- **Series Radar → Health Check:** the missing episodes are one list, the same in both.
- **Health Check → Scribe:** the titles without subtitles in the languages you want have "Create with Scribe". Nothing starts by itself.

## Support

Reef supports **Jellyfin 12.x** and the **latest version** of each plugin: update from the Catalog before reporting.

- **Something doesn't work**: open an [issue](https://github.com/Devengreys25/jellyfin-reef/issues/new/choose) with the form (plugin, version, log lines).
- **A question or an idea**: [Discussions](https://github.com/Devengreys25/jellyfin-reef/discussions).
- **A security problem**: privately, as [SECURITY.md](SECURITY.md) says.

Reef is a personal project: answers usually come within a week.

## How it's made

Reef started as a way to solve problems on one home server, and is shared for free with the community. It is written
**mostly with AI**, code and guides included; what the plugins do is decided by one person, who tries them on a home server.
A version is published only after its automatic tests, on a real Jellyfin, have passed. The plugins themselves need no online AI service: Scribe, for example, can listen to the audio on your own server.

## For developers

- `plugins/<Name>/`: each plugin, with its own README, CHANGELOG and project.
- `plugins/Shared/`: the code the plugins have in common, compiled into each one.
- `plugins.json`: the list of plugins (id, project, picture, catalog texts).
- `manifest.json`: the catalog Jellyfin reads. GitHub updates it at every release.
- `scripts/release.py` and `scripts/check_page.py`: packaging, catalog and settings-page checks.
- `docs/`: the website (GitHub Pages, `main` branch, `/docs` folder).

How to publish a version: [RELEASING.md](RELEASING.md). How to help: [CONTRIBUTING.md](CONTRIBUTING.md). Security: [SECURITY.md](SECURITY.md). Third-party work: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Licence

Reef, all five plugins included, is [MIT](LICENSE): use it, change it and share it as you like. Not affiliated with Jellyfin.
The Jellyfin icon in the pictures is © Jellyfin contributors, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/), from [jellyfin-ux](https://github.com/jellyfin/jellyfin-ux), used unchanged to stand for Jellyfin.
The word lists Scribe uses to fix misspellings come from [FrequencyWords](https://github.com/hermitdave/FrequencyWords) (OpenSubtitles), [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/), downloaded by Scribe when needed. How often words are said together is counted from the [OpenSubtitles v2018](https://opus.nlpl.eu/OpenSubtitles-v2018.php) corpus of OPUS, made from [opensubtitles.org](http://www.opensubtitles.org/).
