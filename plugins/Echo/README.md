# Echo for Jellyfin

*[Leggi in italiano](README.it.md)* · **[Guide with screenshots](https://devengreys25.github.io/jellyfin-reef/echo/)** · part of [Reef](https://github.com/Devengreys25/jellyfin-reef)

Echo creates the subtitles your films and episodes are missing by **listening to the audio with Whisper**, and writes
them **like professional subtitlers do**. Then it translates them into the **European languages** you choose and gives
them the **look** you want in the player.

- **Knows the film before listening.** It looks up the plot and the character names (Jellyfin, TVmaze, Wikipedia in the
  language of the audio, TMDB if you want) and builds a **glossary**, so names come out spelled right. For dubbed films it
  finds the dubbed names. You can edit each glossary.
- **Written like professional subtitles.** At most two lines of 42 characters, a reading speed people can follow
  (17 characters a second), at least 5/6 of a second on screen, short replies joined ("Yes. Let's go."), line breaks after
  commas or before conjunctions, never after an article, never inside a name.
- **Removes what speech engines invent** on silence and music ("Subtitles by the Amara.org community", loops of the same
  line).
- **Translates scene by scene**, keeping names and the formal/informal register, with a language model (Ollama, LM Studio,
  OpenAI), DeepL or LibreTranslate. Without a translator, English can come from Whisper itself.
- **Any server.** whisper.cpp downloaded by Echo (Linux x64/ARM, Docker included, and Windows: nothing to install), your
  own whisper.cpp, a Whisper ASR Webservice in Docker (CPU or graphics card), or any OpenAI-compatible speech server
  (Speaches, LocalAI, Groq, OpenAI).
- **Any device.** SRT files play everywhere. The look (Netflix, Cinema, Large, High contrast or your own) is applied in the
  web player, desktop apps and Jellyfin Media Player; ASS files carry it to apps that support it.
- **Works at night.** It finds titles without subtitles and makes them in the hours you choose; titles you ask for start
  at once. Every job shows how long it took and how many names were fixed.

Italian and English settings page. Jellyfin 12.

## Install

Echo is in the Reef catalog: add
`https://raw.githubusercontent.com/Devengreys25/jellyfin-reef/main/manifest.json` in **Dashboard → Plugins →
Repositories**, install **Echo** from the Catalog and restart Jellyfin. Then open **Dashboard → Echo → Engine** and press
**Install** (or choose a speech server), tick the languages, and **Make subtitles** for a title to try it.

## How long it takes

Whisper is heavy. Without a graphics card a 2-hour film takes roughly 1–3 hours with *large-v3-turbo* on a modern
processor; *small* is several times faster but makes more mistakes. With a NVIDIA card (through the Whisper ASR
Webservice or Speaches) it takes minutes. That is why automatic work runs at night, a few titles at a time.

## Privacy

With whisper.cpp on your server or a speech server at home, the audio never leaves your network. Echo only sends titles
and years to TVmaze, Wikipedia and TMDB to find names. With an online speech service or DeepL/OpenAI, the audio or the
text goes to that service.

Credits: [whisper.cpp](https://github.com/ggml-org/whisper.cpp) and OpenAI's Whisper models (MIT);
[TVmaze](https://www.tvmaze.com) and Wikipedia (CC BY-SA) data. Licence: MIT.
