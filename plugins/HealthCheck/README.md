# Health Check for Jellyfin

![Health Check](../../docs/healthcheck/img/social.png)

*[Leggi in italiano](README.it.md)*

**Website and guide:** https://devengreys25.github.io/jellyfin-reef/healthcheck/

Finds the video files in your Jellyfin libraries that are **broken, incomplete or badly tagged**, before you find out
halfway through a film.

- **Quick scan, every night** (a Jellyfin scheduled task, 3:00 by default). Uses what Jellyfin already knows about each
  file, plus a light `ffprobe` only on new or changed files:
  - missing or empty files;
  - files `ffprobe` can't read;
  - videos without any audio track;
  - audio and subtitle tracks without a language;
  - a real length very different from the metadata (both a % and a number of seconds, so short differences don't count);
  - external subtitles that can't be read, aren't UTF-8 (usually Windows-1252), have garbled text ("Ã¨" for "è") or
    don't match their format (.srt, .vtt, .ass/.ssa).
- **Deep scan, on demand** (or on your own schedule). Decodes the whole file with `ffmpeg -v error -i file -f null -`:
  the only reliable way to find damage in the middle of a file. It's slow (about as long as the video), so by default it
  only checks **new or changed** files, with a limit of files and hours per run and a time limit per file. Which files
  were already checked is kept in the plugin's own **SQLite** database.
- **Results page** in the dashboard: totals, last runs, a table with **filters** (severity, library, problem, search),
  a link to each title, and **Ignore** for the ones you're fine with.
- **Notifications** (optional) after each scan, only when there are **new** problems at or above the severity you choose, in
  plain words: **Telegram**, **Discord**, **ntfy**, and a JSON **webhook** for automations. What it has just fixed by itself isn't announced.
- **A disk that isn't connected is one notice**, not thousands of missing files, and what you ignored or noted stays.
- **Titles without subtitles** in the languages you want (off until you choose them); with Scribe installed, **Create
  with Scribe** hands them over.
- **Library checks** after each quick scan: **duplicates** (same film or episode more than once, best copy marked ★),
  **missing episodes** in series, **missing metadata** (poster, plot, year, not identified), and **device compatibility**
  (audio, video or subtitles that make Jellyfin transcode on phones and browsers).
- **Italian and English.**

It uses Jellyfin's own `ffmpeg` and `ffprobe` (the ones set in Dashboard → Playback → Transcoding), runs them at low
priority, and only reads: a file changes only when you ask for a fix, or tick a kind of problem under automatic fixes.

## Install

1. Jellyfin → **Dashboard → Plugins → Repositories → +**, and add:
   ```
   https://raw.githubusercontent.com/Devengreys25/jellyfin-reef/main/manifest.json
   ```
2. **Catalog → Health Check → Install**, then restart Jellyfin.
3. Open **Dashboard → Health Check** (also in the side menu). The first quick scan runs tonight, or press
   **Run the quick scan**.

Requires **Jellyfin 12.x**.

## What the severities mean

| Severity | Problems |
|---|---|
| **Error** | file missing, empty, unreadable, decoding errors (corruption) |
| **Warning** | no audio, wrong length, broken external subtitles, deep check not finished in time |
| **To tidy up** | tracks without a language |

## Settings

| Setting | Default | |
|---|---|---|
| Libraries | all | Untick the ones not to check |
| ffprobe on new or changed files | on | Off = quick scan uses only Jellyfin's data |
| ffprobe time limit | 2 min | Per file |
| Length difference allowed | 10% and 120 s | Reported only above both |
| Tracks without language | on | |
| External subtitles | on | |
| Subtitles you want | none | Titles without them are listed; only for films in another language, if you like |
| Deep scan: only new or changed | on | Off = every file, oldest-checked first |
| Deep scan: files per run | 50 | 0 = no limit |
| Deep scan: hours per run | 6 | 0 = no limit; the rest goes to the next run |
| Deep scan: time per file | 240 min | |
| Deep scan: wait while someone watches | on | It stops where it is and goes on when they finish |
| Notifications | off | Telegram, Discord, ntfy (also copied from another Reef plugin), minimum severity |
| Webhook for automations | off | The same problems as JSON |

To run the deep scan regularly, add a trigger to **Health Check: deep scan** in **Dashboard → Scheduled tasks**
(for example weekly at night).

## Who can use it

Administrators always. Other profiles only if an administrator ticks them in **Who can use Health Check**: they get
"Health Check" in Jellyfin's side menu (this needs the [File Transformation](https://github.com/IAmParadox27/jellyfin-plugin-file-transformation)
plugin; without it they can open `/HealthCheck/Page` on your server) and can see results, start scans and fix files.
Settings and "Start over" stay with administrators. The server checks every request, so other profiles get nothing.

## Fixing problems

Each problem has **Fix**, and **Fix automatically…** works on the whole filtered list. After every fix the file is
checked again, and you see whether it worked:

| Problem | What the fix does |
|---|---|
| File missing | Starts Jellyfin's library scan (finds a moved file, drops a deleted one) |
| Unreadable, decoding errors | Rebuilds the container with ffmpeg, copying without re-encoding (only if you allow rewriting; the original is kept as `.hc-backup`) |
| No audio, wrong length | Jellyfin reads the file again; for the length, a container rebuild if allowed |
| Tracks without language | Subtitle language recognised from the text; a default language for a single audio track (setting) |
| Subtitle not UTF-8 / garbled / not valid | Converted to UTF-8, accents repaired, extension/header/times fixed (original kept as `.hc-backup`) |
| ffprobe too slow, deep check not finished | Tried again with more time |
| Empty file, subtitle missing | Nothing automatic: replace the file |

**Automatic fixes** can run after the nightly scan for the kinds you tick: safe fixes only, never a video rewrite.

## Check one file

Search a title and run a quick or full check on just that one: you get a report with container, length, bit rate,
tracks and problems, with the fix buttons. **Diagnose** on each row of the list does the same.

## Webhook format

JSON (default):

```json
{
  "source": "jellyfin-healthcheck",
  "mode": "quick",
  "filesChecked": 1520,
  "newIssues": [
    { "severity": "error", "kind": "unreadable", "problem": "unreadable file", "name": "Film (2021)", "library": "Movies",
      "path": "/media/movies/Film.mkv", "subPath": "", "detail": "Invalid data found when processing input", "itemId": "…" }
  ],
  "text": "Health Check (quick): 1 new problems in 1520 files checked (1 errors, 0 warnings)."
}
```

Telegram, Discord and ntfy have their own fields and get the text, with a title.

## Privacy and safety

Everything stays on your server. The results page and its API are for administrators only. The tools get the file
name as a separate argument (never through a shell), with time limits, at low priority.

## License

MIT

Part of [Reef](../../README.md), written mostly with AI: [how it's made](../../README.md#how-its-made).
