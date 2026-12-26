#!/usr/bin/env python3
"""Where Whisper and Parakeet differ, does a small language model that reads the whole passage tell which of the two is right
better than how surely each was heard and which words go together? A measure to decide with, on Italian people really say:
customers on the phone (MInDS-14, CC-BY 4.0) and books read aloud (Multilingual LibriSpeech, CC-BY 4.0), under the music and
effects of a real film (Sintel, CC-BY, Blender Foundation).
  scribe-judge.py hear phone|book part whisper-cli turbo.bin parakeet-folder    prints and writes hear-*.json: what each heard
  scribe-judge.py judge model revision hear-*.json                             how likely the model finds each of the two"""
import difflib, importlib.util, io, json, os, random, sys, time


def load(name):
    spec = importlib.util.spec_from_file_location(name.replace("-", "_"), os.path.join(os.path.dirname(__file__), f"scribe-{name}.py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


HF = "https://huggingface.co/datasets/"
SETS = {"phone": (HF + "PolyAI/minds14/resolve/main/it-IT/train-00000-of-00001.parquet", "transcription"),
        "book": (HF + "facebook/multilingual_librispeech/resolve/main/italian/test-00000-of-00001.parquet", "transcript")}
WINDOWS = 56


def hear(kind, part, cli, turbo, folder):
    import numpy as np
    import pyarrow.parquet as pq
    import soundfile as sf
    ear, stereo = load("second-ear"), load("stereo")
    ear.cli, ear.folder = cli, folder
    rate = stereo.RATE
    url, column = SETS[kind]
    stereo.get(url, "set.parquet")
    table = pq.read_table("set.parquet")
    print(table.schema.names, table.num_rows)
    rows = list(range(table.num_rows))
    random.Random(7).shuffle(rows)
    stereo.get("https://download.blender.org/durian/movies/sintel-m+e-st.flac", "me.flac")
    bed, r = sf.read("me.flac", dtype="float32")
    bed = bed.mean(1)
    bed = np.interp(np.arange(int(len(bed) * rate / r)) * r / rate, np.arange(len(bed)), bed).astype(np.float32)[60 * rate:]
    lines = []
    for i in rows[part::2]:
        text = table[column][i].as_py()
        sound = table["audio"][i].as_py()["bytes"]
        a, r = sf.read(io.BytesIO(sound), dtype="float32")
        a = a.mean(1) if a.ndim > 1 else a
        a = np.interp(np.arange(int(len(a) * rate / r)) * r / rate, np.arange(len(a)), a).astype(np.float32) if r != rate else a
        if 2.5 <= len(a) / rate <= 24 and len(text.split()) >= 4 and np.abs(a).max() > 0.01:
            lines.append((a * (0.09 / np.sqrt((a ** 2).mean())), text))
    windows, cur, left = [], [], 28.0
    for a, text in lines:
        if len(a) / rate + 0.5 > left and cur:
            windows.append(cur)
            cur, left = [], 28.0
        cur.append((a, text))
        left -= len(a) / rate + 0.5
    windows = windows[:WINDOWS]
    files, data = [], []
    for k, w in enumerate(windows):
        sound = np.concatenate([np.concatenate([np.zeros(rate // 4, np.float32), a, np.zeros(rate // 4, np.float32)]) for a, _ in w])
        at = (k * 28 * rate + part * 900 * rate) % (len(bed) - len(sound))
        under = bed[at:at + len(sound)]
        under = under * (0.09 / 10 ** ((4, 8, 14)[k % 3] / 20) / max(1e-3, float(np.sqrt((under ** 2).mean()))))
        files.append(f"{kind}{part}-{k}.wav")
        sf.write(files[-1], np.clip(sound + under, -0.99, 0.99), rate, subtype="PCM_16")
        data.append({"scene": f"{kind}{part}", "window": k, "said": " ".join(t for _, t in w)})
    print(len(windows), "windows,", sum(len(stereo.plain(d["said"])) for d in data), "words", flush=True)
    for name, how in {"turbo": ear.whisper(turbo, 3), "parakeet": ear.parakeet, "parakeet-later": lambda f: ear.parakeet(f, "later"), "parakeet-slower": lambda f: ear.parakeet(f, "slower")}.items():
        start = time.time()
        heard = how(files)
        for d, h in zip(data, heard):
            d[name] = h
        wrong = sum(stereo.wrong(stereo.plain(d["said"]), stereo.plain(" ".join(x[0] for x in d[name])))[0] for d in data)
        print(f"== {kind}{part} {name}: {wrong} words wrong, {time.time() - start:.0f} s", flush=True)
    # The windows one after the other, for Scribe's own code ("ScribeProbe again").
    film, spans, words, at = [], [], [], 1.0
    film.append(np.zeros(rate, np.float32))
    for f, d in zip(files, data):
        a, _ = sf.read(f, dtype="float32")
        spans.append([round(at, 3), round(at + len(a) / rate, 3)])
        words += [[w, p, round(at + t, 2)] for w, p, t in d["turbo"]]
        film += [a, np.zeros(2 * rate, np.float32)]
        at += len(a) / rate + 2
    sf.write(f"film-{kind}{part}.wav", np.concatenate(film), rate, subtype="PCM_16")
    json.dump({"windows": spans, "said": " ".join(d["said"] for d in data), "turbo": words}, open(f"film-{kind}{part}.json", "w", encoding="utf-8"), ensure_ascii=False)
    json.dump(data, open(f"hear-{kind}{part}.json", "w", encoding="utf-8"), ensure_ascii=False)
    for d in data:
        print("DATA " + json.dumps(d, ensure_ascii=False))


def places(d, plain):
    """Each stretch where the two differ: the words before, the two hearings, the words after."""
    a = [(w, k) for k, x in enumerate(d["turbo"]) for w in [" ".join(plain(x[0]))]]
    b = [(w, k) for k, x in enumerate(d["parakeet"]) for w in [" ".join(plain(x[0]))]]
    text = lambda name, i, j: " ".join(x[0] for x in d[name][i:j])
    for op, i, j, p, q in difflib.SequenceMatcher(None, [x[0] for x in a], [x[0] for x in b], autojunk=False).get_opcodes():
        if op != "equal":
            yield i, j, p, q, text("turbo", 0, i), text("turbo", i, j), text("parakeet", p, q), text("turbo", j, j + 12)


def judge(model, revision, files):
    import torch
    from transformers import AutoModelForCausalLM, AutoTokenizer
    stereo = load("stereo")
    torch.set_num_threads(os.cpu_count())
    tokens = AutoTokenizer.from_pretrained(model, revision=revision)
    net = AutoModelForCausalLM.from_pretrained(model, revision=revision, dtype=torch.float32).eval()

    @torch.inference_mode()
    def likely(before, words, after):
        """The logarithm of how likely the words and those after them are, once those before are read."""
        start = tokens(before.strip() or ".", return_tensors="pt").input_ids[0]
        whole = tokens(" ".join(x for x in (before.strip() or ".", words.strip(), after.strip()) if x), return_tensors="pt").input_ids[0]
        same = 0
        while same < min(len(start), len(whole)) and start[same] == whole[same]:
            same += 1
        if same >= len(whole):
            return 0.0, 0
        out = torch.log_softmax(net(whole[None]).logits[0], -1)
        at = torch.arange(max(1, same), len(whole))
        return float(out[at - 1, whole[at]].sum()), len(at)

    start, n = time.time(), 0
    for f in files:
        for d in json.load(open(f, encoding="utf-8")):
            for i, j, p, q, before, had, other, after in places(d, stereo.plain):
                x, y = likely(before, had, after), likely(before, other, after)
                n += 1
                print("JUDGE " + json.dumps([model, d["scene"], d["window"], i, j, p, q, round(x[0], 2), x[1], round(y[0], 2), y[1]]), flush=True)
    print(f"{model}: {n} places, {time.time() - start:.0f} s")


if __name__ == "__main__":
    if sys.argv[1] == "hear":
        hear(sys.argv[2], int(sys.argv[3]), *sys.argv[4:7])
    else:
        judge(sys.argv[2], sys.argv[3], sys.argv[4:])
