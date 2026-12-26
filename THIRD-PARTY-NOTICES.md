# Third-party notices

Reef's own code, all five plugins included, is under the [MIT licence](LICENSE).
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
| [Parakeet TDT 0.6B v3](https://huggingface.co/nvidia/parakeet-tdt-0.6b-v3), NVIDIA's speech model, made smaller (int8, ONNX) by the sherpa-onnx project; only when the second engine is chosen | CC BY 4.0 | this repository's `engine-parakeet` releases, packed again in `second-engine.yml` with no other change |
| [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) (runs Parakeet) | Apache License 2.0 | the same releases, from the official builds |
| [ONNX Runtime](https://github.com/microsoft/onnxruntime), part of sherpa-onnx | MIT | the same releases |
| [FrequencyWords](https://github.com/hermitdave/FrequencyWords) word lists, built from OpenSubtitles | content CC BY-SA 4.0 | GitHub, the first time a language is needed |
| Which words go together: counts of two and three words in a row in the [OpenSubtitles v2018](https://opus.nlpl.eu/OpenSubtitles-v2018.php) corpus of OPUS (P. Lison and J. Tiedemann, 2016), made from [opensubtitles.org](http://www.opensubtitles.org/). Counts only, no text | made by this repository (`engine/phrases`) | this repository's `phrases` releases, the first time a language is needed |

## In the pictures and on the website

| What | Licence |
| --- | --- |
| The Jellyfin icon, from [jellyfin-ux](https://github.com/jellyfin/jellyfin-ux), © Jellyfin contributors, used unchanged to stand for Jellyfin (never as Reef's logo) | CC BY-SA 4.0 |
| Fonts on the website (Fira Sans, DM Sans, Fraunces, Figtree, Newsreader and others), loaded from Google Fonts; those of the home page are kept in `docs/fonts` with their licence | SIL Open Font License 1.1 |

Reef is not affiliated with the Jellyfin project.
