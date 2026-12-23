#!/usr/bin/env bash
# Builds e/mixed.wav for Scribe's language tests: English, French, reversed speech (like an invented language),
# Alsatian, English. Downloads the published engine and the turbo model into e/.
set -euo pipefail
V=$(tr -d '[:space:]' < engine/whispercpp.version)
mkdir -p e && cd e
curl -sSfL "https://github.com/$GITHUB_REPOSITORY/releases/download/engine-whispercpp-$V/whisper-cli-linux-x64.tar.gz" | tar xz
curl -sSfL -o turbo.bin https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-large-v3-turbo-q5_0.bin
curl -sSfL -o vad.bin https://huggingface.co/ggml-org/whisper-vad/resolve/main/ggml-silero-v5.1.2.bin
curl -sSfL -o jfk.wav https://raw.githubusercontent.com/ggml-org/whisper.cpp/master/samples/jfk.wav
UA="Reef-Scribe-test/1.0 (github.com/Devengreys25/jellyfin-reef)"
curl -sSfL -A "$UA" -o fr.ogg "https://commons.wikimedia.org/wiki/Special:FilePath/France_wikipedia_article_french.ogg"
curl -sSfL -A "$UA" -o als.ogg "https://commons.wikimedia.org/wiki/Special:FilePath/Als-Elsass_Cola-Artikel.ogg"
command -v ffmpeg > /dev/null || { sudo apt-get update -qq; sudo apt-get install -y -qq ffmpeg; } > /dev/null
f="-ac 1 -ar 16000 -c:a pcm_s16le"
ffmpeg -y -loglevel error -i jfk.wav $f a.wav
ffmpeg -y -loglevel error -ss 30 -t 20 -i fr.ogg $f b.wav
ffmpeg -y -loglevel error -i jfk.wav -af areverse $f c.wav
ffmpeg -y -loglevel error -ss 20 -t 15 -i als.ogg $f d.wav
ffmpeg -y -loglevel error -f lavfi -t 1.5 -i anullsrc=r=16000:cl=mono $f gap.wav
ffmpeg -y -loglevel error -i a.wav -i gap.wav -i b.wav -i gap.wav -i c.wav -i gap.wav -i d.wav -i gap.wav -i a.wav \
  -filter_complex "concat=n=9:v=0:a=1" $f mixed.wav
echo "stretches: english 0-11, french 12.5-32.5, reversed 34-45, alsatian 46.5-61.5, english 63-74"
# A film moment: a line, a minute of music, the line again (Whisper may stretch a word over the music).
ffmpeg -y -loglevel error -f lavfi -t 60 -i "sine=f=220:r=16000,volume=0.25" -f lavfi -t 60 -i "sine=f=330:r=16000,volume=0.2" -f lavfi -t 60 -i "anoisesrc=c=pink:r=16000:a=0.08" \
  -filter_complex "amix=inputs=3,tremolo=f=2:d=0.6" $f music.wav
ffmpeg -y -loglevel error -i a.wav -i music.wav -i a.wav -filter_complex "concat=n=3:v=0:a=1" $f gap.wav
echo "gap.wav: english 0-11, music 11-71, english 71-82"
# A film mix: the line in the centre speaker, loud music in the others (5.1), and a stereo mix of the same.
ffmpeg -y -loglevel error -f lavfi -t 11 -i "sine=f=196:r=48000,volume=0.6" -f lavfi -t 11 -i "sine=f=293:r=48000,volume=0.6" -f lavfi -t 11 -i "anoisesrc=c=pink:r=48000:a=0.25" \
  -filter_complex "[0][1][2]amix=inputs=3:normalize=0,tremolo=f=3:d=0.5" -ac 1 -ar 48000 loud.wav
ffmpeg -y -loglevel error -i a.wav -ar 48000 voice48.wav
ffmpeg -y -loglevel error -i loud.wav -i loud.wav -i voice48.wav -f lavfi -t 11 -i "anullsrc=r=48000:cl=mono" -i loud.wav -i loud.wav \
  -filter_complex "[0][1][2][3][4][5]join=inputs=6:channel_layout=5.1:map=0.0-FL|1.0-FR|2.0-FC|3.0-LFE|4.0-BL|5.0-BR" -c:a pcm_s16le surround.wav
ffmpeg -y -loglevel error -i voice48.wav -i loud.wav -f lavfi -t 11 -i "sine=f=440:r=48000,volume=0.5" \
  -filter_complex "[0][1]amix=inputs=2:normalize=0[l];[0][2]amix=inputs=2:normalize=0[r];[l][r]join=inputs=2:channel_layout=stereo" -c:a pcm_s16le stereo.wav
echo "surround.wav: the line in the centre, loud music around; stereo.wav: the line in both sides, different music on each"
