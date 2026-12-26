#!/usr/bin/env python3
"""How far from the voice is the word that lights up? Real Italian sentences (FLEURS, CC-BY 4.0) whose words are first put in their
place on the clean recording by a forced aligner that is given the right text (MMS, right within a few hundredths of a
second), then heard under the music and effects of a real film (Sintel, CC-BY, Blender Foundation).
On 1,580 words with turbo, 26 December 2026: by its own guess 28% start within a tenth of a second from the voice and 41% are more
than half a second away; from where its attention goes, 94% and none, for 2% more time. Parakeet: 74% and one in a thousand.
  scribe-word-times.py make                                      builds the windows and the true times
  scribe-word-times.py hear whisper-cli model.bin preset how-many   what Whisper heard with its times ("TIMES"), and how far off
  scribe-word-times.py cost whisper-cli model.bin preset how-many   how much longer it takes when it also says when
  scribe-word-times.py film film.json film.wav                      when the voice of each line of the test film really starts"""
import csv, glob, importlib.util, json, os, random, statistics, subprocess, sys, tarfile, time, unicodedata

spec = importlib.util.spec_from_file_location("stereo", os.path.join(os.path.dirname(__file__), "scribe-stereo.py"))
stereo = importlib.util.module_from_spec(spec)
spec.loader.exec_module(stereo)
RATE = stereo.RATE
bare = lambda t: "".join(c for c in unicodedata.normalize("NFD", t.lower()) if c.isalnum() and not unicodedata.combining(c))


def make():
    import numpy as np
    import soundfile as sf
    import torch
    import torchaudio
    hf = "https://huggingface.co/datasets/google/fleurs/resolve/main/data/it_it"
    stereo.get(hf + "/dev.tsv", "it.tsv")
    stereo.get(hf + "/audio/dev.tar.gz", "it.tar.gz")
    with tarfile.open("it.tar.gz") as t:
        t.extractall("it", filter="data")
    files = {os.path.basename(p): p for p in glob.glob("it/**/*.wav", recursive=True)}
    kit = torchaudio.pipelines.MMS_FA
    net, tokenize, align = kit.get_model(), kit.get_tokenizer(), kit.get_aligner()
    stereo.get("https://download.blender.org/durian/movies/sintel-m+e-st.flac", "me.flac")
    bed, r = sf.read("me.flac", dtype="float32")
    bed = bed.mean(1)
    bed = np.interp(np.arange(int(len(bed) * RATE / r)) * r / RATE, np.arange(len(bed)), bed).astype(np.float32)[60 * RATE:]
    lines, seen = [], set()
    for row in csv.reader(open("it.tsv", encoding="utf-8"), delimiter="\t", quoting=csv.QUOTE_NONE):
        if row[0] in seen or row[1] not in files or any(c.isdigit() for c in row[2]):
            continue
        a, rate = sf.read(files[row[1]], dtype="float32")
        words = [w for w in row[2].replace("’", "'").replace("'", "' ").split() if bare(w)]
        if rate != RATE or not 3 <= len(a) / RATE <= 14 or not all(all("a" <= c <= "z" for c in bare(w)) for w in words):
            continue
        seen.add(row[0])
        with torch.inference_mode():
            out, _ = net(torch.from_numpy(a)[None])
            spans = align(out[0], tokenize([bare(w) for w in words]))
        step = len(a) / RATE / out.size(1)
        lines.append((a * (0.09 / np.sqrt((a ** 2).mean())), [(w, s[0].start * step, s[-1].end * step) for w, s in zip(words, spans)]))
    random.Random(3).shuffle(lines)
    windows, cur, left = [], [], 28.0
    for a, words in lines:
        if len(a) / RATE + 0.6 > left and cur:
            windows.append(cur)
            cur, left = [], 28.0
        cur.append((a, words))
        left -= len(a) / RATE + 0.6
    ref = []
    for k, w in enumerate(windows[:48]):
        parts, said, t = [], [], 0.0
        for n, (a, words) in enumerate(w):
            gap = np.zeros(int(RATE * (0.2, 0.6, 0.35)[n % 3]), np.float32)
            t += len(gap) / RATE
            said += [(x, round(t + s, 3), round(t + e, 3)) for x, s, e in words]
            parts += [gap, a]
            t += len(a) / RATE
        sound = np.concatenate(parts)
        under = bed[(k * 28 * RATE) % (len(bed) - len(sound)):][:len(sound)]
        under = under * (0.09 / 10 ** ((6, 12, 20)[k % 3] / 20) / max(1e-3, float(np.sqrt((under ** 2).mean()))))
        sf.write(f"t{k}.wav", np.clip(sound + under, -0.99, 0.99), RATE, subtype="PCM_16")
        ref.append(said)
    json.dump(ref, open("times.json", "w", encoding="utf-8"), ensure_ascii=False)
    print(len(ref), "windows,", sum(len(r) for r in ref), "words")


def whisper(cli, model, files, more):
    subprocess.run([cli, "-m", model, "-l", "it", "-t", str(os.cpu_count()), "-ojf", "-ml", "1", "-sow", "-sns", "-np", "-bs", "3", "-bo", "3", *more] + [x for f in files for x in ("-f", f, "-of", f)], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    out = []
    for f in files:
        # Each word, when it guesses it starts and ends, and each piece of it with when the attention leaves it.
        out.append([[x["text"].strip(), x["offsets"]["from"] / 1000, x["offsets"]["to"] / 1000, [[t["text"], round(t.get("t_dtw", -1) / 100, 2), round(t["p"], 2)] for t in x["tokens"] if not t["text"].startswith("[_")]]
                    for x in json.load(open(f + ".json", encoding="utf-8", errors="replace"))["transcription"] if x["text"].strip()])
    return out


def parakeet(folder, files):
    import sherpa_onnx
    import soundfile as sf
    r = sherpa_onnx.OfflineRecognizer.from_transducer(encoder=folder + "/encoder.int8.onnx", decoder=folder + "/decoder.int8.onnx", joiner=folder + "/joiner.int8.onnx", tokens=folder + "/tokens.txt", num_threads=os.cpu_count(), model_type="nemo_transducer")
    out = []
    for f in files:
        a, _ = sf.read(f, dtype="float32")
        s = r.create_stream()
        s.accept_waveform(RATE, a)
        r.decode_stream(s)
        words, space = [], False
        lasts = list(getattr(s.result, "durations", [])) or [0.08] * len(s.result.tokens)
        for token, at, last in zip(s.result.tokens, s.result.timestamps, lasts):
            text = token.replace("\u2581", " ")
            if not text.strip():
                space = True
                continue
            if not words or ((space or text[0] == " ") and any(c.isalnum() for c in text)):
                words.append([text.strip(), at, at + last])
            else:
                words[-1][0] += text.strip()
                words[-1][2] = at + last if any(c.isalnum() for c in text) else words[-1][2]
            space = False
        out.append([[w, round(a, 3), round(b, 3)] for w, a, b in words])
    return out


LATE = {"tiny": 0.13, "base": 0.02, "medium": 0.14, "large.v3": -0.085}


def by_attention(words, late=0):
    """When each word starts and ends, as WhisperCppEngine.Parse does: a piece ends where the attention leaves it, and the next
    word starts there; after a pause, a little before the end of its first piece."""
    out, before = [], None
    for text, start, end, pieces in words:
        said = [p for p in pieces if any(c.isalnum() for c in p[0])] or pieces
        if not said or said[0][1] < 0:
            out.append([text, start, end])
            before = None
            continue
        end = said[-1][1] - late
        alone = said[0][1] - late - 0.02 - 0.04 * min(8, sum(c.isalnum() for c in said[0][0]))
        out.append([text, round(min(alone if before is None or alone - before >= 0.12 else before + 0.07, end - 0.05), 2), end])
        before = end
    return out


def far(ref, heard, column=1):
    """How far each word starts from where it is said, for the words heard right."""
    import difflib
    out = []
    for said, got in zip(ref, heard):
        got = [(bare(p), g) for g in got for p in g[0].replace("’", "'").replace("'", "' ").split()[:1] if bare(p)]
        for a, b, n in difflib.SequenceMatcher(None, [bare(s[0]) for s in said], [g[0] for g in got], autojunk=False).get_matching_blocks():
            out += [got[b + k][1][column] - said[a + k][1] for k in range(n) if len(got[b + k][1]) > column]
    return out


def show(name, d):
    s = sorted(abs(x) for x in d)
    print(f"== {name}: {len(d)} words; starts {statistics.median(d):+.2f} s off in the middle, half within {s[len(s) // 2]:.2f} s, 9 in 10 within {s[len(s) * 9 // 10]:.2f} s; within 0.1 s {sum(x <= 0.1 for x in s) / len(s):.0%}, 0.2 s {sum(x <= 0.2 for x in s) / len(s):.0%}, more than half a second {sum(x > 0.5 for x in s) / len(s):.1%}", flush=True)


def hear(cli, model, preset, most):
    ref = json.load(open("times.json", encoding="utf-8"))[:int(most)]
    files = [f"t{k}.wav" for k in range(len(ref))]
    if os.path.isdir(model):
        heard = parakeet(model, files)
        show("Parakeet", far(ref, heard))
    else:
        heard = whisper(cli, model, files, ["-dtw", preset])
        show(preset + ", its own times", far(ref, heard))
        show(preset + ", by attention", far(ref, [by_attention(w, LATE.get(preset, 0)) for w in heard]))
    for k, said in enumerate(ref):
        print("TIMES " + json.dumps({"window": k, "said": said, "by": preset, "heard": heard[k]}, ensure_ascii=False))


def cost(cli, model, preset, most):
    files = [f"t{k}.wav" for k in range(int(most))]
    plain = None
    for name, more in (("as now", []), ("with the times", ["-dtw", preset]), ("with the times, whisper.cpp's own way", ["-dtw", preset, "-nfa"]), ("as now, again", [])):
        t = time.time()
        words = [[x[0] for x in w] for w in whisper(cli, model, files, more)]
        plain = plain or words
        print(f"== {preset}, {name}: {(time.time() - t) / len(files):.1f} s a window, {sum(a == b for a, b in zip(words, plain))} of {len(files)} written the same", flush=True)


def film(lines, sound):
    """A recording can begin with a click or a breath a second before the voice: scribe-film.py cuts it there, not where the voice is."""
    import soundfile as sf
    import torch
    import torchaudio
    kit = torchaudio.pipelines.MMS_FA
    net, tokenize, align = kit.get_model(), kit.get_tokenizer(), kit.get_aligner()
    a, _ = sf.read(sound, dtype="float32")
    for r in json.load(open(lines, encoding="utf-8")):
        words = [bare(w) for w in r["text"].replace("\u2019", "'").replace("'", "' ").split() if bare(w)]
        if r["kind"] in ("invented", "foreign") or not all(all("a" <= c <= "z" for c in w) for w in words):
            continue
        part = torch.from_numpy(a[int(r["start"] * RATE):int(r["end"] * RATE)])[None]
        with torch.inference_mode():
            out, _ = net(part)
            spans = align(out[0], tokenize(words))
        step = part.size(1) / RATE / out.size(1)
        print("LINE " + json.dumps([r["kind"], r["start"], r["end"], round(r["start"] + spans[0][0].start * step, 2), round(r["start"] + spans[-1][-1].end * step, 2), " ".join(words[:4])]), flush=True)


if __name__ == "__main__":
    make() if sys.argv[1] == "make" else {"cost": cost, "hear": hear, "film": film}[sys.argv[1]](*sys.argv[2:6])
