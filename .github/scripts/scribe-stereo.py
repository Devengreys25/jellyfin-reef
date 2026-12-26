#!/usr/bin/env python3
"""Does the filter that pulls the voices out of a stereo mix help Whisper, or harm it? Two scenes in stereo, with real
Italian sentences (FLEURS, CC-BY) in the middle: "table", people around a table in a room, now and then two at once, with
hardly any music, and "battle", the music and effects of a real film (Sintel, CC-BY, Blender Foundation) as loud as they are.
A third one, "crowd", is for scribe-second-ear.py: the same table, talking a quarter faster and over each other. The last,
"uneven", is for scribe-before.py: a whisper after a shout, up to 24 dB apart, over a low sound.
Whisper hears each with every filter, and the words it gets wrong are counted.
  scribe-stereo.py make                   builds table.wav, battle.wav (stereo) and their .json
  scribe-stereo.py score cli model [way]  prepares the sound with ffmpeg, cuts it in windows as Scribe does, runs
                                          whisper-cli and counts; with no way, Scribe's own beside the whole mix"""
import csv, glob, json, os, random, re, subprocess, sys, tarfile, time, unicodedata, urllib.request

RATE = 16000
# Scribe's own way (AudioFocus.cs) is read from its code, so it is always the one judged.
FOCUS = re.search(r'\b2 => "([^"]+)"', open(os.path.join(os.path.dirname(__file__), "../../plugins/Scribe/Jellyfin.Plugin.Scribe/Text/AudioFocus.cs")).read()).group(1)
MIX = "pan=mono|c0=0.5*c0+0.5*c1"
HALF = "asplit[a][b];[a]pan=mono|c0=0.5*c0+0.5*c1[m];[b]dialoguenhance,pan=mono|c0=FC[f];[m][f]amix=inputs=2:normalize=0:weights=0.5 0.5"
WAYS = {"mix": (MIX, 3), "scribe": (FOCUS, 3), "mix-1": (MIX, 1), "mix-5": (MIX, 5), "filter": ("dialoguenhance,pan=mono|c0=FC", 3), "filter-5": ("dialoguenhance,pan=mono|c0=FC", 5), "half": (HALF, 3)}

def get(url, path):
    for i in range(4):
        try:
            urllib.request.urlretrieve(url, path)
            return
        except OSError as e:
            print("again:", e)
            time.sleep(10 * (i + 1))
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

    spare = [lines.pop() for _ in range(8)]
    once = list(reversed(lines))  # the third scene says some of the lines again
    def faster(a, by):
        sf.write("slow.wav", a, RATE, subtype="FLOAT")
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", "slow.wav", "-af", f"atempo={by}", "-c:a", "pcm_f32le", "fast.wav"], check=True)
        return sf.read("fast.wav", dtype="float32")[0]

    for name, snr, much in (("table", 22, 0.45), ("battle", 2, 0.15), ("crowd", 14, 0.45), ("uneven", 32, 0.3)):
        sound, ref, t = np.zeros((int(600 * RATE), 2), np.float32), [], 1.0
        for k in range(40):
            a, text = lines.pop() if lines else once.pop()
            a = faster(a, 1.25) if name == "crowd" else a
            a = a * 10 ** (-(0, 18, 6, 24, 12)[k % 5] / 20) if name == "uneven" else a
            s = int(t * RATE)
            sound[s:s + len(a)] += room(a, 10 * k, much)
            if name == "crowd":
                b = spare[k % len(spare)][0][:int(4 * RATE)] * 0.5  # half as loud, over the middle of every line
                b = b[:max(0, len(a) - RATE // 2)]
                sound[s + RATE // 2:s + RATE // 2 + len(b)] += room(b, 900 + k, much) * np.array([1.0, 0.45] if k % 2 else [0.45, 1.0], np.float32)
            if name == "table" and k % 3 == 1:
                b = spare[k % len(spare)][0][:int(2.5 * RATE)] * 0.3  # somebody else, lower and to one side, over it
                sound[s + RATE:s + RATE + len(b)] += room(b, 500 + k, much) * np.array([1.0, 0.45] if k % 2 else [0.45, 1.0], np.float32)
            ref.append((round(t, 2), round(t + len(a) / RATE, 2), text))
            t += len(a) / RATE + (random.uniform(0.2, 0.9) if name != "crowd" else 0.1)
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
    """Words changed, lost and added."""
    rows = [[(j, 0, 0, j) for j in range(len(got) + 1)]]
    for i, x in enumerate(want, 1):
        row = [(i, 0, i, 0)]
        for j, y in enumerate(got, 1):
            a, b, c = rows[-1][j - 1], rows[-1][j], row[j - 1]
            row.append(min((a[0] + (x != y), a[1] + (x != y), a[2], a[3]), (b[0] + 1, b[1], b[2] + 1, b[3]), (c[0] + 1, c[1], c[2], c[3] + 1)))
        rows = [row]
    return rows[-1][-1]


def score(cli, model, ways):
    import soundfile as sf
    share = {}
    for scene in ("table", "battle"):
        ref = json.load(open(scene + ".json", encoding="utf-8"))
        windows = [[]]
        for r in ref:
            if windows[-1] and r[1] - windows[-1][0][0] > 28:
                windows.append([])
            windows[-1].append(r)
        for way in ways:
            filters, beam = WAYS[way]
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", scene + ".wav", "-af" if ";" not in filters else "-filter_complex", filters, "-ac", "1", "-ar", "16000", "heard.wav"], check=True)
            sound, _ = sf.read("heard.wav", dtype="float32")
            args = [cli, "-m", model, "-l", "it", "-t", str(os.cpu_count()), "-ojf", "-ml", "1", "-sow", "-sns", "-np", "-bs", str(beam), "-bo", str(beam), "-tpi", "0.4", "-mc", "224"]
            for k, w in enumerate(windows):
                sf.write(f"w{k}.wav", sound[int(max(0, w[0][0] - 0.3) * RATE):int((w[-1][1] + 0.3) * RATE)], RATE, subtype="PCM_16")
                args += ["-f", f"w{k}.wav", "-of", f"w{k}"]
            start = time.time()
            subprocess.run(args, check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            total = [0, 0, 0, 0]
            for k, w in enumerate(windows):
                heard = "".join(x["text"] for x in json.load(open(f"w{k}.json", encoding="utf-8", errors="replace"))["transcription"])
                n = wrong(plain(" ".join(r[2] for r in w)), plain(heard))
                total = [a + b for a, b in zip(total, n)]
                if n[0] > 0:
                    print(f"   {scene} {way} window {k}: {n[1]} changed, {n[2]} lost, {n[3]} added: {heard.strip()[:400]}")
            words = sum(len(plain(r[2])) for r in ref)
            share[scene, way] = total[0] / words
            print(f"== {scene:7s} {way:9s} {total[0]:4d} of {words} words wrong ({total[0] / words:.1%}): {total[1]} changed, {total[2]} lost, {total[3]} added, {time.time() - start:.0f} s for {len(windows)} windows", flush=True)
    worse = [scene for scene in ("table", "battle") if "mix" in ways and "scribe" in ways and share[scene, "scribe"] > share[scene, "mix"] + 0.02]
    print("STEREO " + ("FAILED: Scribe's way hears worse than the whole mix: " + ", ".join(worse) if worse else "OK"))
    sys.exit(1 if worse else 0)


if __name__ == "__main__":
    make() if sys.argv[1] == "make" else score(sys.argv[2], sys.argv[3], sys.argv[4:] or ["mix", "scribe"])
