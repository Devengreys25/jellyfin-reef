#!/usr/bin/env python3
"""Does the filter that pulls the voices out of a stereo mix help Whisper, or harm it? Two scenes in stereo, with real
Italian sentences (FLEURS, CC-BY) in the middle: "table", people around a table in a room, now and then two at once, with
hardly any music, and "battle", the music and effects of a real film (Sintel, CC-BY, Blender Foundation) as loud as they are.
Whisper hears each with every filter, and the words it gets wrong are counted.
  scribe-stereo.py make             builds table.wav, battle.wav (stereo) and their .json
  scribe-stereo.py score cli model  prepares the sound with ffmpeg, runs whisper-cli and counts"""
import csv, glob, json, os, random, re, subprocess, sys, tarfile, unicodedata, urllib.request

RATE = 16000
# Scribe's own way (AudioFocus.cs) is read from its code, so it is always the one judged.
FOCUS = re.search(r'\b2 => "([^"]+)"', open(os.path.join(os.path.dirname(__file__), "../../plugins/Scribe/Jellyfin.Plugin.Scribe/Text/AudioFocus.cs")).read()).group(1)
WAYS = {"the whole mix": ("pan=mono|c0=0.5*c0+0.5*c1", 3), "Scribe": (FOCUS, 3)}
if "all" in sys.argv:
    WAYS |= {"filter": ("dialoguenhance,pan=mono|c0=FC", 3), "gentle filter": ("dialoguenhance=original=1:enhance=0.3,pan=mono|c0=FC", 3),
             "half and half": ("asplit[a][b];[a]pan=mono|c0=0.5*c0+0.5*c1[m];[b]dialoguenhance,pan=mono|c0=FC[f];[m][f]amix=inputs=2:normalize=0:weights=0.6 0.4", 3),
             "the whole mix, 5 candidates": ("pan=mono|c0=0.5*c0+0.5*c1", 5)}


def get(url, path):
    for i in range(4):
        try:
            urllib.request.urlretrieve(url, path)
            return
        except OSError as e:
            print("again:", e)
    raise SystemExit("not downloaded: " + url)


def make():
    import numpy as np
    import soundfile as sf
    from scipy.signal import fftconvolve
    random.seed(41)
    hf = "https://huggingface.co/datasets/google/fleurs/resolve/main/data/it_it"
    get(hf + "/test.tsv", "it.tsv")
    get(hf + "/audio/test.tar.gz", "it.tar.gz")
    with tarfile.open("it.tar.gz") as t:
        t.extractall("it", filter="data")
    files = {os.path.basename(p): p for p in glob.glob("it/**/*.wav", recursive=True)}
    lines, seen = [], set()
    for r in csv.reader(open("it.tsv", encoding="utf-8"), delimiter="\t", quoting=csv.QUOTE_NONE):
        if r[0] in seen or r[1] not in files or any(c.isdigit() for c in r[2]):
            continue
        a, rate = sf.read(files[r[1]], dtype="float32")
        a = a.mean(1) if a.ndim > 1 else a
        if rate == RATE and 3 <= len(a) / RATE <= 11:
            seen.add(r[0])
            lines.append((a * (0.09 / np.sqrt((a ** 2).mean())), r[2]))
    random.shuffle(lines)
    get("https://download.blender.org/durian/movies/sintel-m+e-st.flac", "me.flac")
    bed, rate = sf.read("me.flac", dtype="float32")
    at = np.arange(int(len(bed) * RATE / rate)) * rate / RATE
    bed = np.stack([np.interp(at, np.arange(len(bed)), bed[:, c]) for c in (0, 1)], 1).astype(np.float32)[60 * RATE:]

    def room(a, seed, much):
        """The walls: unlike on the two sides, as a pair of microphones hears them."""
        out = np.stack([a, a], 1)
        for c in (0, 1):
            n = int(0.5 * RATE)
            r = np.random.default_rng(seed + c).standard_normal(n) * np.exp(-np.arange(n) / (0.12 * RATE))
            out[:, c] += much * fftconvolve(a, r / np.sqrt((r ** 2).sum()))[:len(a)]
        return out.astype(np.float32)

    for name, snr, much in (("table", 22, 0.45), ("battle", 2, 0.15)):
        sound, ref, t = np.zeros((int(420 * RATE), 2), np.float32), [], 1.0
        for k in range(26):
            a, text = lines.pop()
            s = int(t * RATE)
            sound[s:s + len(a)] += room(a, 10 * k, much)
            if name == "table" and k % 3 == 1:
                b = lines[-1 - k][0][:int(2.5 * RATE)] * 0.3  # somebody else, lower and to one side, over it
                sound[s + RATE:s + RATE + len(b)] += room(b, 500 + k, much) * np.array([1.0, 0.45] if k % 2 else [0.45, 1.0], np.float32)
            ref.append(text)
            t += len(a) / RATE + random.uniform(0.2, 0.9)
        sound = sound[:int(t * RATE)]
        part = bed[:len(sound)]
        level = np.sort([np.sqrt((part[k:k + 1600] ** 2).mean()) for k in range(0, len(part) - 1600, 1600)])
        sound += part * (0.09 / 10 ** (snr / 20) / level[int(len(level) * 0.9)])
        sf.write(name + ".wav", np.clip(sound, -0.99, 0.99), RATE, subtype="PCM_16")
        json.dump(ref, open(name + ".json", "w", encoding="utf-8"), ensure_ascii=False)
        print(f"{name}: {t:.0f} s, {len(ref)} sentences")


def plain(text):
    text = unicodedata.normalize("NFC", text.lower()).replace("’", "'").replace("'", "' ")
    return re.sub(r"[^\w' ]+", " ", text).split()


def wrong(want, got):
    row = list(range(len(got) + 1))
    for i, x in enumerate(want, 1):
        diagonal, row[0] = row[0], i
        for j, y in enumerate(got, 1):
            diagonal, row[j] = row[j], min(row[j] + 1, row[j - 1] + 1, diagonal + (x != y))
    return row[-1]


def score(cli, model):
    share = {}
    for scene in ("table", "battle"):
        want = plain(" ".join(json.load(open(scene + ".json", encoding="utf-8"))))
        for way, (filters, beam) in WAYS.items():
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", scene + ".wav", "-af" if ";" not in filters else "-filter_complex", filters, "-ac", "1", "-ar", "16000", "heard.wav"], check=True)
            subprocess.run([cli, "-m", model, "-f", "heard.wav", "-l", "it", "-t", str(os.cpu_count()), "-sns", "-np", "-nt", "-bs", str(beam), "-bo", str(beam), "-tpi", "0.4", "-mc", "64", "-otxt", "-of", "heard"], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            n = wrong(want, plain(open("heard.txt", encoding="utf-8").read()))
            share[scene, way] = n / len(want)
            print(f"{scene:7s} {way:28s} {n:4d} of {len(want)} words wrong ({n / len(want):.1%})", flush=True)
    worse = [scene for scene in ("table", "battle") if share[scene, "Scribe"] > share[scene, "the whole mix"] + 0.015]
    print("STEREO " + ("FAILED: Scribe's way hears worse than the whole mix: " + ", ".join(worse) if worse else "OK"))
    sys.exit(1 if worse else 0)


make() if sys.argv[1] == "make" else score(sys.argv[2], sys.argv[3])
