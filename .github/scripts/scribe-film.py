#!/usr/bin/env python3
"""An "Italian film" of eight minutes for Scribe's listening test, and its score.
  scribe-film.py make   builds film.wav and film.json: real Italian sentences (FLEURS, CC-BY) over a real film's music
                        and effects with no voices (Sintel, CC-BY, Blender Foundation), with an invented language
                        (Italian played backwards), a language of another film (Icelandic), a loud battle, a lone line
                        in a minute of loud music, lines spoken low, and lines whispered under a chant.
  scribe-film.py score  reads out.json (written by "ScribeProbe film") and tells, scene by scene, which lines came out,
                        which were taken for another language, and what was written that nobody says.
  scribe-film.py whispers  builds whispers.wav and whispers.json: two lines, and between them half a minute of a low
                        chant with four lines whispered under it, each lower than the one before: the place where the
                        first listen writes nothing ("ScribeProbe silences" hears it again).
  scribe-film.py low    builds low.wav and low.json: the same with no chant, only a far hum, and so low that the voice
                        detection has nothing to hear.
  scribe-film.py sides  builds sides.wav (stereo) and sides.json: two lines in the middle and, between them, two lines
                        whispered and two spoken that are only on the left or only on the right, over a low chant: in
                        the dialogue alone nothing of them is left."""
import csv, glob, json, os, random, re, sys, tarfile, unicodedata, urllib.request, wave

RATE = 16000


def make(mode="make"):
    import numpy as np
    import soundfile as sf
    from scipy.signal import butter, fftconvolve, lfilter
    random.seed(23)
    hf = "https://huggingface.co/datasets/google/fleurs/resolve/main/data/"

    def get(url, path):
        for i in range(4):
            try:
                urllib.request.urlretrieve(url, path)
                return
            except OSError as e:
                print("again:", e)
        raise SystemExit("not downloaded: " + url)

    def sentences(lang, shortest, longest):
        get(hf + lang + "/test.tsv", lang + ".tsv")
        get(hf + lang + "/audio/test.tar.gz", lang + ".tar.gz")
        with tarfile.open(lang + ".tar.gz") as t:
            t.extractall(lang, filter="data")
        os.remove(lang + ".tar.gz")
        files = {os.path.basename(p): p for p in glob.glob(lang + "/**/*.wav", recursive=True)}
        out, seen = [], set()
        for r in csv.reader(open(lang + ".tsv", encoding="utf-8"), delimiter="\t", quoting=csv.QUOTE_NONE):
            if r[0] in seen or r[1] not in files or any(c.isdigit() for c in r[2]):
                continue
            a, rate = sf.read(files[r[1]], dtype="float32")
            a = a.mean(1) if a.ndim > 1 else a
            e = np.array([np.sqrt((a[k:k + 320] ** 2).mean()) for k in range(0, len(a) - 320, 320)])
            on = np.where(e > e.max() * 0.06)[0]
            a = a[on[0] * 320:(on[-1] + 1) * 320]
            if rate == RATE and shortest <= len(a) / RATE <= longest:
                seen.add(r[0])
                out.append((a * (0.09 / np.sqrt((a ** 2).mean())), r[2]))
        random.shuffle(out)
        return out

    italian, other = sentences("it_it", 2.5, 9), sentences("is_is", 3, 12)

    film, ref, t = np.zeros(int(9 * 60 * RATE), np.float32), [], 4.0
    scenes = []

    def whispered(a, seed):
        """The same mouth with breath in place of the voice: linear prediction, with noise as the source."""
        order, n, hop, noise = 20, 400, 100, np.random.default_rng(seed).standard_normal(len(a) + 400)
        w, out, norm = np.hanning(n), np.zeros(len(a) + n), np.zeros(len(a) + n)
        pre = np.append(a[0], a[1:] - 0.95 * a[:-1])
        for i in range(0, len(a) - n, hop):
            f = pre[i:i + n] * w
            c = np.correlate(f, f, "full")[n - 1:n + order]
            if c[0] < 1e-7:
                continue
            c[0] *= 1.001
            k = np.linalg.solve(np.array([[c[abs(p - q)] for q in range(order)] for p in range(order)]), c[1:order + 1])
            gain = np.sqrt(max(1e-12, c[0] - k @ c[1:order + 1]) / (w ** 2).sum())
            out[i:i + n] += lfilter([gain], np.append(1, -k), noise[i:i + n]) * w
            norm[i:i + n] += w ** 2
        y = lfilter([1], [1, -0.7], (out / np.maximum(norm, 1e-3))[:len(a)])
        y = lfilter(*butter(2, 300 / (RATE / 2), "high"), y)
        return (y * (0.09 / np.sqrt((y ** 2).mean()))).astype(np.float32)

    def chant(a, seconds):
        """A deep voice, slow, in a big room: hardly anything over 1.5 kHz."""
        slow = np.interp(np.arange(int(len(a) * 1.5)) / 1.5, np.arange(len(a)), a)
        room = np.random.default_rng(3).standard_normal(int(1.6 * RATE)) * np.exp(-np.arange(int(1.6 * RATE)) / (0.35 * RATE))
        room = lfilter(*butter(1, 2500 / (RATE / 2)), room)
        room[0] = room.std() * 25
        y = fftconvolve(np.tile(slow, int(seconds * RATE / len(slow)) + 2), room)[len(slow):len(slow) + int(seconds * RATE)]
        return (y * (0.09 / np.sqrt((y ** 2).mean()))).astype(np.float32)

    def say(kind, sound, text, gain=1.0):
        nonlocal t
        s = int(t * RATE)
        film[s:s + len(sound)] += sound * gain
        ref.append({"start": round(t, 2), "end": round(t + len(sound) / RATE, 2), "kind": kind, "text": text})
        t += len(sound) / RATE

    def scene(name, snr):
        scenes.append((name, t, snr))

    def line(kind, gain=1.0):
        a, text = italian.pop()
        say(kind, a, text, gain)

    def write(name, sound):
        with wave.open(name + ".wav", "wb") as w:
            w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE)
            w.writeframes((np.clip(sound, -0.99, 0.99) * 32767).astype(np.int16).tobytes())
        json.dump(ref, open(name + ".json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)

    if mode == "sides":
        wide = np.zeros((len(film), 2), np.float32)

        def room(a, seed):
            """The same sound in a big room, unlike on the two sides."""
            r = np.random.default_rng(seed).standard_normal(int(0.4 * RATE)) * np.exp(-np.arange(int(0.4 * RATE)) / (0.08 * RATE))
            y = fftconvolve(a, r / np.sqrt((r ** 2).sum()))[:len(a)]
            return y.astype(np.float32)

        line("talk"); t += 1
        start = t; t += 3
        for k, gain in enumerate((0.2, 0.15, 0.3, 0.25)):
            a, text = italian.pop()
            a = (whispered(a, k) if k < 2 else a) * gain
            s = int(t * RATE)
            wide[s:s + len(a), k % 2] += a  # one on the left, one on the right
            ref.append({"start": round(t, 2), "end": round(t + len(a) / RATE, 2), "kind": "whispered", "text": text})
            t += len(a) / RATE + 2
        a = chant(np.concatenate([other.pop()[0][::-1], italian.pop()[0][::-1]]), t + 1 - start) * 0.05
        s = int(start * RATE)
        wide[s:s + len(a), 0] += room(a, 1); wide[s:s + len(a), 1] += room(a, 2)
        t += 3; line("talk"); t += 1
        n = int(t * RATE)
        both = wide[:n] + film[:n, None] + np.random.default_rng(9).standard_normal((n, 2)).astype(np.float32) * 0.0003
        sf.write("sides.wav", np.clip(both, -0.99, 0.99), RATE, subtype="PCM_16")
        json.dump(ref, open("sides.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
        print(f"{t:.0f} s, only the sides from {start:.0f} s")
        return

    if mode == "low":
        line("talk"); t += 2
        for k, gain in enumerate((0.06, 0.05, 0.04, 0.035)):
            a, text = italian.pop()
            say("whispered", whispered(a, k), text, gain); t += 3
        line("talk"); t += 1
        noise = np.random.default_rng(9)
        hum = lfilter(*butter(2, 60 / (RATE / 2), "high"), np.cumsum(noise.standard_normal(len(film))))
        film += (hum / np.sqrt((hum ** 2).mean()) * 0.0015 + noise.standard_normal(len(film)) * 0.0001).astype(np.float32)
        write("low", film[:int(t * RATE)])
        print(f"{t:.0f} s, whispers as low as {0.09 * 0.035:.4f}")
        return

    if mode == "whispers":
        line("talk"); t += 1
        start = t; t += 3
        for k, gain in enumerate((0.09, 0.07, 0.055, 0.045)):
            a, text = italian.pop()
            say("whispered", whispered(a, k), text, gain); t += 2
        a = chant(np.concatenate([other.pop()[0][::-1], italian.pop()[0][::-1]]), t + 1 - start) * 0.16
        film[int(start * RATE):int(start * RATE) + len(a)] += a
        t += 3; line("talk"); t += 1
        film += np.random.default_rng(9).standard_normal(len(film)).astype(np.float32) * 0.0005
        write("whispers", film[:int(t * RATE)])
        print(f"{t:.0f} s, the chant from {start:.0f} s")
        return

    get("https://download.blender.org/durian/movies/sintel-m+e-st.flac", "me.flac")
    bed, rate = sf.read("me.flac", dtype="float32")
    bed = bed.mean(1)
    bed = np.interp(np.arange(int(len(bed) * RATE / rate)) * rate / RATE, np.arange(len(bed)), bed).astype(np.float32)

    scene("talk", 15)
    for _ in range(9):
        line("talk"); t += random.uniform(0.4, 1.6)
    scene("invented", 12)
    for _ in range(4):
        a, _ = italian.pop()
        say("invented", a[::-1], ""); t += 0.7
        line("beside invented"); t += random.uniform(0.6, 1.2)
    scene("battle", 3)
    for _ in range(9):
        line("battle"); t += random.uniform(1.5, 7)
    scene("foreign", 12)
    for _ in range(3):
        a, text = other.pop()
        say("foreign", a, text); t += 0.6
    line("beside foreign"); t += 1
    line("beside foreign"); t += 1
    scene("far", 3)
    t += 30; line("far"); t += 28
    scene("low", 14)
    for _ in range(6):
        line("low", 0.18); t += random.uniform(0.6, 2)
    t += 1.5
    scene("whispers", 25)
    from_, under = t, np.concatenate([other.pop()[0][::-1], italian.pop()[0][::-1]])
    t += 2
    for k in range(6):
        a, text = italian.pop()
        say("whispered", whispered(a, k), text, 0.11 if k < 3 else 0.06); t += random.uniform(1.2, 2.5)
    a = chant(under, t + 1.5 - from_)
    film[int(from_ * RATE):int(from_ * RATE) + len(a)] += a * 0.2
    t += 4
    film = film[:int(t * RATE)]
    ends = [s[1] for s in scenes[1:]] + [t]
    for (name, start, snr), end in zip(scenes, ends):
        a, b = int(start * RATE), int(end * RATE)
        part = bed[60 * RATE + a:60 * RATE + b]
        level = np.sort([np.sqrt((part[k:k + 1600] ** 2).mean()) for k in range(0, len(part) - 1600, 1600)])
        film[a:b] += part * ((0.018 if name == "whispers" else 0.09) / 10 ** (snr / 20) / max(1e-4, level[int(len(level) * 0.9)]))
    write("film", film)
    print(f"{t:.0f} s, {len(ref)} lines:", ", ".join(f"{n} from {s:.0f} s" for n, s, _ in scenes))


def plain(text):
    text = unicodedata.normalize("NFC", text.lower()).replace("’", "'").replace("'", "' ")
    return re.sub(r"[^\w' ]+", " ", text).split()


def common(a, b):
    row = [0] * (len(b) + 1)
    for x in a:
        diagonal = 0
        for j, y in enumerate(b, 1):
            up = row[j]
            row[j] = diagonal + 1 if x == y else max(up, row[j - 1])
            diagonal = up
    return row[-1]


def score():
    ref = json.load(open("film.json", encoding="utf-8"))
    out = json.load(open(sys.argv[2] if len(sys.argv) > 2 else "out.json", encoding="utf-8"))
    print(out["srt"])
    labels = []
    for h, m, s, h2, m2, s2, text in re.findall(r"(\d+):(\d+):(\d+)[,.]\d+ --> (\d+):(\d+):(\d+)[,.]\d+\n(.*)", out["srt"]):
        if text.startswith("["):
            labels.append((int(h) * 3600 + int(m) * 60 + int(s), int(h2) * 3600 + int(m2) * 60 + int(s2) + 1, text))
    failures = []
    for step in ("listen", "gaps", "final"):
        words = out["steps"][step]
        kinds, used, late = {}, set(), []
        for r in ref:
            near = [i for i, w in enumerate(words) if r["start"] - 1 <= (w[0] + w[1]) / 2 <= r["end"] + 1]
            got = plain(" ".join(words[i][2] for i in near))
            want = plain(r["text"])
            if r["kind"] in ("invented", "foreign"):
                inside = [words[i][2] for i in near if r["start"] + 0.3 <= (words[i][0] + words[i][1]) / 2 <= r["end"] - 0.3]
                kinds.setdefault(r["kind"], []).append(len(inside))
                used.update(near)
                if step == "final":
                    label = next((l[2] for l in labels if l[0] <= r["end"] + 1 and l[1] >= r["start"] - 1), "no label")
                    print(f'{r["kind"]:16s} {r["start"]:6.1f}  {label}  written over it: {" ".join(inside) or "nothing"}')
                continue
            share = common(want, got) / len(want)
            kinds.setdefault(r["kind"], []).append(share)
            used.update(near)
            # Whether its first and last words are when they are said: the clip has a little silence at both ends.
            first = [i for i in near if plain(words[i][2])[:1] == want[:1]]
            last = [i for i in near if plain(words[i][2])[-1:] == want[-1:]]
            if first and last:
                late.append((words[first[0]][0] - r["start"], words[last[-1]][1] - r["end"]))
            if step == "final" and share < 0.75:
                taken = [l for l in labels if l[0] < r["end"] and l[1] > r["start"]]
                print(f'{r["kind"]:16s} {r["start"]:6.1f}  {share:.0%}  "{r["text"]}"  got "{" ".join(words[i][2] for i in near)}"' + (f"  LABEL {taken[0][2]}" if taken else ""))
        nobody = [w[2] for i, w in enumerate(words) if i not in used]
        print(f"== {step:7s}", ", ".join(f"{k}: {sum(v)} words" if k in ("invented", "foreign") else f"{k}: {sum(v) / len(v):.0%}" for k, v in kinds.items()), f"| said by nobody: {len(nobody)} {' '.join(nobody)[:200]}")
        middle = lambda l: f"{sorted(l)[len(l) // 2]:+.2f} s in the middle, 9 in 10 within {sorted(abs(x - sorted(l)[len(l) // 2]) for x in l)[len(l) * 9 // 10]:.2f} s of that"
        print(f"   lines start {middle([a for a, _ in late])}; end {middle([b for _, b in late])} ({len(late)} lines)")
        if step == "final":
            for kind, least in (("talk", 0.88), ("beside invented", 0.8), ("battle", 0.7), ("beside foreign", 0.75), ("low", 0.75), ("whispered", 0.5)):
                share = sum(kinds[kind]) / len(kinds[kind])
                if share < least:
                    failures.append(f"{kind}: {share:.0%}, at least {least:.0%} expected")
            for kind, most in (("invented", 8), ("foreign", 4)):
                if sum(kinds[kind]) > most:
                    failures.append(f"{sum(kinds[kind])} words written over the {kind} language, at most {most} expected")
            wrong = [f'{r["start"]:.0f} s' for r in ref if r["kind"] in ("talk", "battle", "low") and any(l[0] < r["end"] - 1 and l[1] > r["start"] + 1 for l in labels)]
            if wrong:
                failures.append("Italian lines taken for another language: " + ", ".join(wrong))
            if len(nobody) > 6:
                failures.append(f"{len(nobody)} words said by nobody")
    print(f'{out["seconds"]:.0f} s to make them')
    print("FILM FAILED: " + "; ".join(failures) if failures else "FILM OK")
    sys.exit(1 if failures else 0)


score() if sys.argv[1] == "score" else make(sys.argv[1])
