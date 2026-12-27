# Series Radar for Jellyfin

![Series Radar](../../docs/seriesradar/img/social.png)

*[Leggi in italiano](README.it.md)* · **[Documentation with screenshots](https://devengreys25.github.io/jellyfin-reef/seriesradar/)**

Tells you which **series in your Jellyfin libraries are incomplete**, which **new episodes are out**, which **seasons are coming** and which series **have ended**, using the free [TVmaze](https://www.tvmaze.com) data.

- **Recognises your series by itself.** It reads every series in your libraries and links it to TVmaze through the TVDB/IMDb ids Jellyfin already has, then by title and year. When it isn't sure, the series goes to **To check** with the possible matches to pick from, and it is looked for again at every update.
- **For each series:** missing episodes (`S02: E06–E07 · S05: E09–E16`), new episodes out in the last days, the next episode with its date, a new season announced (with or without a date), ended series. A **season grid** shows at a glance what you have, what's missing and what's coming.
- **Calendar** of the next episodes and season premieres of the series you follow.
- **Follow only what you like:** Follow / Ignore each series, *Follow from season X*, *New seasons only*. Mode *all except those I ignore* or *only those I choose*.
- **Updates by itself** every day, week or month (or only by hand); ended series are checked again less often. TVmaze is asked slowly, as its rules require.
- **Who can use it:** administrators, plus the profiles they enable (side-menu entry with the File Transformation plugin).
- **Tells you:** an episode out that you don't have, a season announced or dated, a series that ended: one message after each update, on Telegram, Discord or ntfy (off until you fill one in).
- **Sees what you add:** an episode added to the library stops being missing within a minute.
- **Different numbering:** series numbered straight through (many anime) are recognised; when the numbers don't match TVmaze's at all, it says so instead of calling half the series missing.
- **Request what you're missing:** connect Sonarr or Jellyseerr / Overseerr in the settings and a "Request" link appears next to missing episodes: Sonarr searches for them at once, Jellyseerr gets a request for the seasons.
- **Open it without the settings:** with the [File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation) plugin, a button in Jellyfin's top bar (next to search) and a "Series Radar" entry in the side menu open the radar over the page, in both the classic and the new Jellyfin layout. You can also bookmark `http://YOUR-SERVER:8096/SeriesRadar/Page`. Without that plugin, add a link to Jellyfin's `web/config.json`: `"menuLinks": [{ "name": "Series Radar", "icon": "event", "url": "/SeriesRadar/Page" }]`.
- **Italian and English.**

## Install

1. Jellyfin → **Dashboard → Plugins → Repositories → +**, and add:
   ```
   https://raw.githubusercontent.com/Devengreys25/jellyfin-reef/main/manifest.json
   ```
2. **Catalog → Series Radar → Install**, then restart Jellyfin.
3. Open **Dashboard → Series Radar** and press **Update now**. The first time it links every series to TVmaze, so it takes a few minutes with a big library.

Requires **Jellyfin 12.x** and internet access from the server to `api.tvmaze.com`.

## Tips

- "Display missing episodes" isn't needed: Series Radar compares your files with TVmaze itself.
- If a series is linked to the wrong show (remakes with the same title), open **Details → Link to TVmaze** and pick the right one: your choice is kept.
- Series not identified by Jellyfin (no TVDB/IMDb id) are matched by name; fixing them in Jellyfin (**Identify**) makes the match certain.

## Data

Series data comes from [TVmaze](https://www.tvmaze.com), licensed [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). Series Radar isn't affiliated with TVmaze or Jellyfin.

## License

MIT

Part of [Reef](../../README.md), written mostly with AI: [how it's made](../../README.md#how-its-made).
