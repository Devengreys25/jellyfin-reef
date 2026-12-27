#!/usr/bin/env python3
"""What can be done to the sound before an engine hears it? The scenes of scribe-stereo.py, first as Scribe hears them today
(AudioFocus.cs), then with one thing more: the voices brought to one level, the noise taken out by a small network, the voice
pulled out of the music. Whisper and Parakeet hear each, and the words they get wrong are counted, with what it costs in time.
  scribe-before.py whisper-cli model.bin parakeet-folder models-folder way [way ...]
  scribe-before.py again ...the same          two other scenes, as loud as talk is in films, and music where nobody speaks
A cleaner sound to our ear isn't always one an engine hears better: it learnt from sound with noise in it. 27 December 2026,
2,790 words, Whisper turbo and Parakeet: as it is 122 and 103 words wrong; noise taken out (gtcrn, dpdfnet) 119 and 104 to 118;
voice pulled out of the music (spleeter) 119 and 123; one level for all voices 87 to 95 and 102 to 110: whispers no longer lost
by Whisper, and nothing changes for Parakeet. But "again", 2,062 other words: 49 as it is, 55 to 58 with any of those: it is good
where some whisper and some shout. "spread" says from how far apart: scribe-before.py spread <seed> ...the same. Whisper, two
seeds, about 425 words a scene: with every other line 0, 12 and 18 dB lower 75 words wrong as it is and 57 with one level; 24, 30
and 36 dB lower 249 and 48: whole lines were lost. ONLY=parakeet hears with that one alone.
"second <...> scene way [way ...]" asks another thing: a cleaner sound as a second hearing. Of the words both engines got wrong,
how many are right in it, and what happens if a word is changed only when both write the same new one there."""
import importlib.util, json, os, subprocess, sys, time
import numpy as np
import soundfile as sf

second, again, spread = sys.argv[1] == "second", sys.argv[1] == "again", int(sys.argv[2]) if sys.argv[1] == "spread" else 0
sys.argv = [sys.argv[0], *sys.argv[3 if spread else 2 if again or second else 1:]]
models, ways = sys.argv[4], sys.argv[5:]
sys.argv = [sys.argv[0], sys.argv[1], sys.argv[2], "", sys.argv[3]]
spec = importlib.util.spec_from_file_location("ear", os.path.join(os.path.dirname(__file__), "scribe-second-ear.py"))
ear = importlib.util.module_from_spec(spec)
spec.loader.exec_module(ear)
stereo, RATE = ear.stereo, ear.RATE
CORES = os.cpu_count()


def ffmpeg(source, filters, path, rate=RATE, channels=1):
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", source, "-filter_complex", filters, "-ac", str(channels), "-ar", str(rate), "-c:a", "pcm_f32le", path], check=True)
    return sf.read(path, dtype="float32", always_2d=channels > 1)[0]


def cleaner(name):
    import sherpa_onnx as s
    path = f"{models}/{name}.onnx"
    model = s.OfflineSpeechDenoiserModelConfig(num_threads=CORES, provider="cpu", debug=False)
    if name.startswith("gtcrn"):
        model.gtcrn = s.OfflineSpeechDenoiserGtcrnModelConfig(model=path)
    else:
        model.dpdfnet = s.OfflineSpeechDenoiserDpdfNetModelConfig(model=path)
    net = s.OfflineSpeechDenoiser(s.OfflineSpeechDenoiserConfig(model=model))

    def clean(scene):
        a = ffmpeg(scene + ".wav", stereo.FOCUS, "a.wav")
        b = np.array(net(a, RATE).samples, np.float32)
        return a, np.pad(b, (0, max(0, len(a) - len(b))))[:len(a)]
    return clean


def separator(name):
    import sherpa_onnx as s
    model = s.OfflineSourceSeparationModelConfig(num_threads=CORES, provider="cpu", debug=False)
    if name == "spleeter":
        at = f"{models}/sherpa-onnx-spleeter-2stems"
        model.spleeter = s.OfflineSourceSeparationSpleeterModelConfig(vocals=at + "/vocals.onnx", accompaniment=at + "/accompaniment.onnx")
    else:
        model.uvr = s.OfflineSourceSeparationUvrModelConfig(model=f"{models}/{name}.onnx")
    net = s.OfflineSourceSeparation(s.OfflineSourceSeparationConfig(model=model))

    def clean(scene):
        a = ffmpeg(scene + ".wav", stereo.FOCUS, "a.wav")
        both = ffmpeg(scene + ".wav", "anull", "b.wav", 44100, 2)
        out = []
        for k in range(0, len(both), 44100 * 60):  # a minute at a time: the memory it takes grows with the length
            part = net.process(sample_rate=44100, samples=np.ascontiguousarray(both[k:k + 44100 * 60].T))
            voice = np.array(part.stems[0].data, np.float32).T[:44100 * 60]
            out.append(np.where(np.abs(voice) > 1.5, 0, voice))  # a handful of samples at the edges come out in the tens
        sf.write("v.wav", np.concatenate(out), 44100, subtype="FLOAT")
        b = ffmpeg("v.wav", stereo.MIX, "v16.wav")
        return a, np.pad(b, (0, max(0, len(a) - len(b))))[:len(a)]
    return clean


FILTERS = {
    "shift": "", "voice": ",highpass=f=100:p=2,highpass=f=100:p=2,lowpass=f=7000:p=2", "phone": ",highpass=f=300:p=2,highpass=f=300:p=2,lowpass=f=3400:p=2,lowpass=f=3400:p=2",
    "today": "", "level": ",dynaudnorm=f=250:g=11:p=0.8:m=16", "level-slow": ",dynaudnorm=f=500:g=31:p=0.8:m=10", "speech": ",speechnorm=e=12:c=2:p=0.8",
    "high": ",highpass=f=90", "squeeze": ",acompressor=threshold=0.03:ratio=4:attack=5:release=250:makeup=4",
    "squeeze-more": ",acompressor=threshold=0.01:ratio=4:attack=5:release=250:makeup=8", "squeeze-most": ",acompressor=threshold=0.003:ratio=6:attack=5:release=250:makeup=16",
    "louder": ",volume=9dB,alimiter=limit=0.95:level=0", "speech-more": ",speechnorm=e=30:c=4:p=0.8",
}


APART = (0, 12, 18, 24, 30, 36)


def apart(seed):
    """Every other line lower than the one before, by so many dB, over a sound 12 dB under the lowest."""
    import csv, glob, random
    random.seed(seed)
    files = {os.path.basename(p): p for p in glob.glob("it/**/*.wav", recursive=True)}
    lines, seen = [], set()
    for r in csv.reader(open("it.tsv", encoding="utf-8"), delimiter="\t", quoting=csv.QUOTE_NONE):
        if r[0] in seen or r[1] not in files or any(c.isdigit() for c in r[2]):
            continue
        a, rate = sf.read(files[r[1]], dtype="float32")
        a = a.mean(1) if a.ndim > 1 else a
        if rate == RATE and 3 <= len(a) / RATE <= 9:
            seen.add(r[0])
            lines.append((a * (0.09 / np.sqrt((a ** 2).mean())), r[2]))
    random.shuffle(lines)
    print(len(lines), "sentences")
    lines = lines * (1 + 28 * len(APART) // len(lines))
    bed, rate = sf.read("me.flac", dtype="float32")
    bed = np.interp(np.arange(int(len(bed) * RATE / rate)) * rate / RATE, np.arange(len(bed)), bed.mean(1)).astype(np.float32)[(60 + 120 * (seed % 4)) * RATE:]
    for db in APART:
        sound, ref, t = np.zeros(400 * RATE, np.float32), [], 1.0
        for k in range(28):
            a, text = lines.pop()
            s = int(t * RATE)
            sound[s:s + len(a)] += a * (10 ** (-db / 20) if k % 2 else 1)
            ref.append((round(t, 2), round(t + len(a) / RATE, 2), text))
            t += len(a) / RATE + random.uniform(0.3, 1.2)
        sound = sound[:int(t * RATE)]
        part = np.resize(bed, len(sound))
        level = np.sort([np.sqrt((part[k:k + 1600] ** 2).mean()) for k in range(0, len(part) - 1600, 1600)])
        sound += part * (0.09 / 10 ** ((db + 12) / 20) / level[int(len(level) * 0.9)])
        sf.write(f"apart{db}.wav", np.clip(np.stack([sound, sound], 1), -0.99, 0.99), RATE, subtype="PCM_16")
        json.dump(ref, open(f"apart{db}.json", "w", encoding="utf-8"), ensure_ascii=False)


def each(sound, ref):
    """One gain for each line, as Scribe could do for each stretch where it finds a voice."""
    out = sound.copy()
    for a, b, _ in ref:
        i, j = int(max(0, a - 0.3) * RATE), int((b + 0.3) * RATE)
        frames = np.sort([np.sqrt((sound[k:k + 1600] ** 2).mean()) for k in range(i, j - 1600, 1600)])
        out[i:j] = sound[i:j] * min(16, 0.1 / max(1e-4, frames[int(len(frames) * 0.8)]))
    return np.clip(out, -1, 1)


def scenes():
    """Other sentences than those of scribe-stereo.py, at -27 dB as in films. "film": everybody at his own level, down to 20 dB
    lower, over a sound 28 dB under. "action": all the same, over music and effects as loud as in "battle". "music": those alone."""
    import csv, glob, random
    random.seed(97)
    old = {r[2] for n in ("table", "battle", "crowd", "uneven") for r in json.load(open(n + ".json", encoding="utf-8"))}
    files = {os.path.basename(p): p for p in glob.glob("it/**/*.wav", recursive=True)}
    lines, seen = [], set()
    for r in csv.reader(open("it.tsv", encoding="utf-8"), delimiter="\t", quoting=csv.QUOTE_NONE):
        if r[0] in seen or r[1] not in files or any(c.isdigit() for c in r[2]) or r[2] in old:
            continue
        a, rate = sf.read(files[r[1]], dtype="float32")
        a = a.mean(1) if a.ndim > 1 else a
        if rate == RATE and 2 <= len(a) / RATE <= 14:
            seen.add(r[0])
            lines.append((a * (0.045 / np.sqrt((a ** 2).mean())), r[2]))
    random.shuffle(lines)
    print(len(lines), "sentences never used")
    bed, rate = sf.read("me.flac", dtype="float32")
    at = np.arange(int(len(bed) * RATE / rate)) * rate / RATE
    bed = np.stack([np.interp(at, np.arange(len(bed)), bed[:, c]) for c in (0, 1)], 1).astype(np.float32)
    half = len(lines) // 2
    for name, some, under, start in (("film", lines[:half][:55], 28, 330), ("action", lines[half:][:55], 4, 60)):
        sound, ref, t = np.zeros((900 * RATE, 2), np.float32), [], 1.0
        for k, (a, text) in enumerate(some):
            a = a * 10 ** (-((0, 14, 4, 20, 8, 17)[k % 6]) / 20) if name == "film" else a
            s = int(t * RATE)
            sound[s:s + len(a)] += np.stack([a, a], 1)[:len(sound) - s]
            ref.append((round(t, 2), round(t + len(a) / RATE, 2), text))
            t += len(a) / RATE + random.uniform(0.3, 1.5)
        sound = sound[:int(t * RATE)]
        part = np.resize(bed[start * RATE:], sound.shape)
        level = np.sort([np.sqrt((part[k:k + 1600] ** 2).mean()) for k in range(0, len(part) - 1600, 1600)])
        sound += part * (0.045 / 10 ** (under / 20) / level[int(len(level) * 0.9)])
        sf.write(name + ".wav", np.clip(sound, -0.99, 0.99), RATE, subtype="PCM_16")
        json.dump(ref, open(name + ".json", "w", encoding="utf-8"), ensure_ascii=False)
    sf.write("music.wav", np.concatenate([bed[k * RATE:(k + 20) * RATE] for k in range(20, len(bed) // RATE - 25, 45)][:14]), RATE, subtype="PCM_16")
    json.dump([(20 * k + 0.3, 20 * k + 19.7, "") for k in range(14)], open("music.json", "w"))


def lay(want, got):
    """The word written in the place of each one said, or nothing."""
    n, m = len(want), len(got)
    d = [[i + j if not i * j else 0 for j in range(m + 1)] for i in range(n + 1)]
    for i in range(1, n + 1):
        for j in range(1, m + 1):
            d[i][j] = min(d[i - 1][j - 1] + (want[i - 1] != got[j - 1]), d[i - 1][j] + 1, d[i][j - 1] + 1)
    out, i, j = [None] * n, n, m
    while i and j:
        if d[i][j] == d[i - 1][j - 1] + (want[i - 1] != got[j - 1]):
            i, j = i - 1, j - 1
            out[i] = got[j]
        elif d[i][j] == d[i - 1][j] + 1:
            i -= 1
        else:
            j -= 1
    return out


def check(scene, names):
    if not os.path.exists(scene + ".json"):
        scenes()
    ref = json.load(open(scene + ".json", encoding="utf-8"))
    windows = [[]]
    for r in ref:
        if windows[-1] and r[1] - windows[-1][0][0] > 28:
            windows.append([])
        windows[-1].append(r)
    said = [stereo.plain(" ".join(r[2] for r in w)) for w in windows]
    truth = [w for s in said for w in s]

    def hear(sound, before):
        files = []
        for k, w in enumerate(windows):
            files.append(f"{scene}{k}.wav")
            sf.write(files[-1], np.clip(sound[int(max(0, w[0][0] - before) * RATE):int((w[-1][1] + 0.3) * RATE)], -1, 1), RATE, subtype="PCM_16")
        return [[x for s, h in zip(said, e(files)) for x in lay(s, stereo.plain(" ".join(w[0] for w in h)))] for e in (ear.whisper(ear.turbo, 3), ear.parakeet)]

    first = ffmpeg(scene + ".wav", stereo.FOCUS, "a.wav")
    w0, p0 = hear(first, 0.3)
    lost = [i for i, t in enumerate(truth) if w0[i] != t and p0[i] != t]
    alike = [i for i in lost if w0[i] == p0[i]]
    print(f"== {scene}: {len(truth)} words, wrong {sum(a != t for a, t in zip(w0, truth))} Whisper, {sum(a != t for a, t in zip(p0, truth))} Parakeet, {len(lost)} both, {len(alike)} of them with the same word", flush=True)
    for name in names:
        sound = ffmpeg(scene + ".wav", stereo.FOCUS + FILTERS[name], "a.wav") if name in FILTERS else (separator(name) if name == "spleeter" else cleaner(name))(scene)[1]
        w, p = hear(sound, 0.8 if name == "shift" else 0.3)
        back = [i for i in lost if truth[i] in (w[i], p[i])]
        new = [i for i in range(len(truth)) if w[i] and w[i] == p[i] and w[i] not in (w0[i], p0[i])]
        good = [i for i in new if w[i] == truth[i]]
        bad = [i for i in new if w[i] != truth[i] and truth[i] in (w0[i], p0[i])]
        print(f"== {scene:7s} {name:13s} alone {sum(a != t for a, t in zip(w, truth)):4d} Whisper {sum(a != t for a, t in zip(p, truth)):4d} Parakeet wrong; of {len(lost)} lost by both, {len(back)} heard by one; both agree on a new word {len(new)}: {len(good)} right, {len(bad)} spoil a right one", flush=True)


def main():
    if second:
        check(ways[0], ways[1:])
        return
    ears = {"turbo": ear.whisper(ear.turbo, 3), "parakeet": ear.parakeet}
    if again or spread:
        ears.pop("turbo" if os.environ.get("ONLY") == "parakeet" else "parakeet")
        scenes() if again else apart(spread)
    for way in ways:
        name, _, half = way.partition("+")
        clean = None if name in FILTERS or name == "each" else separator(name) if name in ("spleeter",) or name.startswith("UVR") else cleaner(name)
        for scene in [f"apart{db}" for db in APART] if spread else ("film", "action", "music") if again else ("table", "battle", "crowd", "uneven"):
            ref = json.load(open(scene + ".json", encoding="utf-8"))
            start = time.time()
            if clean is None:
                sound = ffmpeg(scene + ".wav", (stereo.MIX if spread else stereo.FOCUS) + FILTERS.get(name, ""), "a.wav")
                sound = each(sound, ref) if name == "each" else sound
            else:
                a, b = clean(scene)
                sound = (a + b) / 2 if half else b
            cost = (time.time() - start) / (len(sound) / RATE)
            windows = [[]]
            for r in ref:
                if windows[-1] and r[1] - windows[-1][0][0] > (20 if scene == "music" else 28):
                    windows.append([])
                windows[-1].append(r)
            files = []
            for k, w in enumerate(windows):
                files.append(f"{scene}{k}.wav")
                sf.write(files[-1], np.clip(sound[int(max(0, w[0][0] - 0.3) * RATE):int((w[-1][1] + 0.3) * RATE)], -1, 1), RATE, subtype="PCM_16")
            said = [stereo.plain(" ".join(r[2] for r in w)) for w in windows]
            for engine, hear in ears.items():
                total = [0, 0, 0, 0]
                for s, h in zip(said, hear(files)):
                    if scene == "music" and h:
                        print("   over music: " + " ".join(w[0] for w in h)[:200])
                    total = [x + y for x, y in zip(total, stereo.wrong(s, stereo.plain(" ".join(w[0] for w in h))))]
                print(f"== {way:18s} {scene:7s} {engine:9s} {total[0]:4d} of {sum(map(len, said))} words wrong: {total[1]} changed, {total[2]} lost, {total[3]} added; the sound took {cost:.3f} s a second", flush=True)


if __name__ == "__main__":
    main()
