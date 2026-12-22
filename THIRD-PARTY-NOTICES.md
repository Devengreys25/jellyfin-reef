# Third-party notices

Reef's own code is under the [MIT licence](LICENSE) (What's Next: [GPL-3.0](plugins/WhatsNext/LICENSE)).
It also contains, or downloads when needed, the following work by others.

## Included in the plugins

| What | Used by | Licence | Where |
| --- | --- | --- | --- |
| [jsQR](https://github.com/cozmo/jsQR) | Popcorn Match (reading a room's QR code with the phone camera) | Apache License 2.0 | `plugins/PopcornMatch/Jellyfin.Plugin.PopcornMatch/Web/jsqr.js`, licence in `plugins/PopcornMatch/licenses/jsQR-LICENSE.txt` |
| [qrcode-generator](https://github.com/kazuhikoarase/qrcode-generator) 2.0.4, © 2009 Kazuhiko Arase | Popcorn Match (showing a room's QR code) | MIT | embedded unchanged at the top of `plugins/PopcornMatch/Jellyfin.Plugin.PopcornMatch/Web/client.js`, with its notice. "QR Code" is a registered trademark of DENSO WAVE INCORPORATED |

## Downloaded by Scribe on the user's server, not included in this repository

| What | Licence | From |
| --- | --- | --- |
| [whisper.cpp](https://github.com/ggml-org/whisper.cpp) (the speech engine; Reef builds it unchanged in `engine.yml`) | MIT | this repository's engine releases, built from the official sources |
| Whisper models (large-v3-turbo, large-v3, medium), converted by the whisper.cpp project | MIT (OpenAI) | [huggingface.co/ggerganov/whisper.cpp](https://huggingface.co/ggerganov/whisper.cpp) |
| Silero voice activity detector, converted by the whisper.cpp project | MIT | [huggingface.co/ggml-org/whisper-vad](https://huggingface.co/ggml-org/whisper-vad) |
| [FrequencyWords](https://github.com/hermitdave/FrequencyWords) word lists, built from OpenSubtitles | content CC BY-SA 4.0 | GitHub, the first time a language is needed |

## In the pictures and on the website

| What | Licence |
| --- | --- |
| The Jellyfin icon, from [jellyfin-ux](https://github.com/jellyfin/jellyfin-ux), © Jellyfin contributors, used unchanged to stand for Jellyfin (never as Reef's logo) | CC BY-SA 4.0 |
| Fonts on the website (Fira Sans, DM Sans, Fraunces, Figtree, Newsreader and others), loaded from Google Fonts | SIL Open Font License 1.1 |

Reef is not affiliated with the Jellyfin project.
