# Health Check for Jellyfin

*[Leggi in italiano](README.it.md)*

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
- **Webhook** (optional) after each scan, only when there are **new** problems at or above the severity you choose:
  generic JSON, **Discord** or **ntfy**.
- **Italian and English.**

It uses Jellyfin's own `ffmpeg` and `ffprobe` (the ones set in Dashboard → Playback → Transcoding), runs them at low
priority, and never changes your files.

## Install

1. Jellyfin → **Dashboard → Plugins → Repositories → +**, and add:
   ```
   https://raw.githubusercontent.com/Devengreys25/jellyfin-plugin-healthcheck/main/manifest.json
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
| ffprobe time limit | 30 s | Per file |
| Length difference allowed | 10% and 120 s | Reported only above both |
| Tracks without language | on | |
| External subtitles | on | |
| Deep scan: only new or changed | on | Off = every file, oldest-checked first |
| Deep scan: files per run | 50 | 0 = no limit |
| Deep scan: hours per run | 6 | 0 = no limit; the rest goes to the next run |
| Deep scan: time per file | 240 min | |
| Webhook | off | Address, format (JSON, Discord, ntfy), minimum severity |

To run the deep scan regularly, add a trigger to **Health Check: deep scan** in **Dashboard → Scheduled tasks**
(for example weekly at night).

## Webhook format

JSON (default):

```json
{
  "source": "jellyfin-healthcheck",
  "mode": "quick",
  "filesChecked": 1520,
  "newIssues": [
    { "severity": "error", "kind": "unreadable", "name": "Film (2021)", "library": "Movies",
      "path": "/media/movies/Film.mkv", "subPath": "", "detail": "Invalid data found when processing input", "itemId": "…" }
  ],
  "text": "Health Check (quick): 1 new problems in 1520 files checked (1 errors, 0 warnings)."
}
```

Discord gets `{ "content": text }`; ntfy gets the text as the body with a title.

## Privacy and safety

Everything stays on your server. The results page and its API are for administrators only. The tools get the file
name as a separate argument (never through a shell), with time limits, at low priority.

## License

MIT
