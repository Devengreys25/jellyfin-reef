# Scribe for Jellyfin

![Scribe](../../docs/scribe/img/social.png)

*[Leggi in italiano](README.it.md)* · **[Guide with screenshots](https://devengreys25.github.io/jellyfin-reef/scribe/)** · part of [Reef](https://github.com/Devengreys25/jellyfin-reef)

Scribe takes care of the subtitles of films and episodes, in this order, when you ask:

1. **Makes them good to look at.** A look of your choice (Netflix, Cinema, Large, Contrast or your own) applies to every
   subtitle in the web player and desktop apps; for TV apps it makes a copy in the look, leaving the original as it is.
2. **Downloads those that already exist** through the subtitle sources installed in Jellyfin (such as the Open
   Subtitles plugin), preferring those made for the very same file and leaving out machine translations.
3. **Makes those it can't find** by **listening to the audio with Whisper**, written **like professional subtitlers
   do** and translated into the **European languages** you choose.

- **Knows the film before listening.** It looks up the plot and the character names (Jellyfin, TVmaze, Wikipedia in the
  language of the audio, TMDB if you want) and builds a **glossary**, so names come out spelled right. For dubbed films it
  finds the dubbed names. You can edit each glossary.
- **Written like professional subtitles.** At most two lines of 42 characters, a reading speed people can follow
  (17 characters a second), at least 5/6 of a second on screen, short replies joined ("Yes. Let's go."), line breaks after
  commas or before conjunctions, never after an article, never inside a name.
- **Removes what speech engines invent** on silence and music ("Subtitles by the Amara.org community", loops of the same
  line).
- **Scenes in other languages.** Where the film speaks another language (like Fremen in Dune) Scribe writes "[in French]"
  or "[in another language]" instead of invented lines, and recovers dialogue Whisper wrote in the wrong language
  after such a scene.
- **Translates scene by scene**, keeping names and the formal/informal register, with a language model (Ollama, LM Studio,
  OpenAI), DeepL or LibreTranslate. Without a translator, English can come from Whisper itself.
- **Fast where it can be.** If a film already has subtitles in the spoken language, Scribe translates those instead of
  listening (seconds instead of hours). Otherwise it reads the audio once, finds the voices, skips silence and most music,
  skips intros and credits Jellyfin knows about, and uses an NVIDIA, AMD or Intel graphics card by itself (Vulkan) when
  there is one. A job stopped, or cut short by a restart, goes on from where it was. Making a film's
  subtitles again doesn't hear it all from the start, and after the first listen there is already a draft to watch with.
- **Tells you what to use.** *Analyse the server* looks at the processor, memory and graphics card and suggests the
  settings, applied with one click.
- **Any server.** whisper.cpp downloaded by Scribe (Linux x64/ARM, Docker included, and Windows: nothing to install), your
  own whisper.cpp, a Whisper ASR Webservice in Docker (CPU or graphics card), or any OpenAI-compatible speech server
  (Speaches, LocalAI, Groq, OpenAI).
- **Two engines, if you want.** Next to Whisper, Scribe can listen with NVIDIA's Parakeet, on the processor, with no graphics
  card: together, compared word by word, they got 55 words wrong out of 2,121 in our test instead of 71; Parakeet alone is
  much faster, with a few more mistakes. You choose who listens.
- **On time.** When each word is said comes from the sound, not from Whisper's guess: in our test 94 words in 100 start within a
  tenth of a second from the voice (28 as Whisper guesses).
- **The word being said.** Each word can light up the moment it is said, as in TikTok videos: in the browser, and wherever
  .ass subtitles are supported.
- **Any device.** SRT files play everywhere. The look (Netflix, Cinema, Large, High contrast or your own) is applied in the
  web player, desktop apps and Jellyfin Media Player; ASS files carry it to apps that support it.
- **Put right by you, once.** A wrong line can be corrected from the title's window, hearing that moment of the film; a name
  corrected once is right everywhere, also the next time. The lines Scribe wasn't sure of are listed, with what to choose between. The finished subtitles can be downloaded from there.
- **Only when you ask.** Nothing runs on a schedule. Ask from Scribe's page, or with the **Subtitles** button on a film or
  episode page, choosing the languages each time; you choose which users may ask. Every job shows how long it took,
  who asked and how many names were fixed, with a **report** to download: what was heard, and why each doubtful line was
  kept, changed or taken out.

Italian and English settings page. Jellyfin 12.

## Install

Scribe is in the Reef catalog: add
`https://raw.githubusercontent.com/Devengreys25/jellyfin-reef/main/manifest.json` in **Dashboard → Plugins →
Repositories**, install **Scribe** from the Catalog and restart Jellyfin. Then open **Dashboard → Scribe → Engine** and press
**Install** (or choose a speech server), then open a film and press **Subtitles**.

## How long it takes

How long it takes depends a lot on the computer. As a rough guide, for a 2-hour film with *large-v3-turbo*: under a
minute when subtitles in the spoken language are already there (Scribe only translates them), a few minutes on a
separate graphics card, from about an hour to 3–4 hours on graphics built into the processor, about 40–90 minutes on a
recent processor at *Fast* speed and 1–2 hours at *Balanced*. Requests wait in line, one at a time, and survive a
restart of Jellyfin.
With Telegram, Discord or ntfy filled in (*Requests → Notifications*), Scribe writes to you when the subtitles are ready
or couldn't be made.

## Privacy

With whisper.cpp on your server or a speech server at home, the audio never leaves your network. Scribe only sends titles
and years to TVmaze, Wikipedia and TMDB to find names. With an online speech service or DeepL/OpenAI, the audio or the
text goes to that service.

Credits: [whisper.cpp](https://github.com/ggml-org/whisper.cpp) and OpenAI's Whisper models (MIT);
NVIDIA's [Parakeet](https://huggingface.co/nvidia/parakeet-tdt-0.6b-v3) (CC BY 4.0) with
[sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) (Apache 2.0);
[TVmaze](https://www.tvmaze.com) and Wikipedia (CC BY-SA) data. Licence: MIT.

Part of [Reef](../../README.md), written mostly with AI: [how it's made](../../README.md#how-its-made).
