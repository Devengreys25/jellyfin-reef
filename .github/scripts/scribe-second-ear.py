#!/usr/bin/env python3
"""Is there an engine that hears Italian as well as Whisper in a tenth of the time, or whose mistakes are others, so that
where the two agree a line is right? The three scenes of scribe-stereo.py, in the same windows, heard by whisper.cpp and by
NVIDIA's Parakeet TDT 0.6B v3 (CC-BY 4.0) on the processor alone.
  scribe-second-ear.py whisper-cli turbo.bin large.bin parakeet-folder [turbo|large|parakeet ...]
Every word with how sure it is goes to the log ("DATA"), to try ways of putting the two together."""
import importlib.util, json, os, subprocess, sys, time
import soundfile as sf

spec = importlib.util.spec_from_file_location("stereo", os.path.join(os.path.dirname(__file__), "scribe-stereo.py"))
stereo = importlib.util.module_from_spec(spec)
spec.loader.exec_module(stereo)
RATE, plain, wrong = stereo.RATE, stereo.plain, stereo.wrong
cli, turbo, large, folder = (sys.argv[1:5] + [""] * 4)[:4]


def whisper(model, beam):
    def hear(files):
        args = [cli, "-m", model, "-l", "it", "-t", str(os.cpu_count()), "-ojf", "-ml", "1", "-sow", "-sns", "-np", "-bs", str(beam), "-bo", str(beam), "-tpi", "0.4", "-mc", "224"]
        for f in files:
            args += ["-f", f, "-of", f]
        subprocess.run(args, check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        out = []
        for f in files:
            words = []
            for x in json.load(open(f + ".json", encoding="utf-8", errors="replace"))["transcription"]:
                ps = [t["p"] for t in x["tokens"] if not t["text"].startswith("[_")]
                if x["text"].strip():
                    words.append((x["text"].strip(), round(sum(ps) / max(1, len(ps)), 2), round(x["offsets"]["from"] / 1000, 2)))
            out.append(words)
        return out
    return hear


# The same clip a little otherwise: later, slower or faster (as a tape: the voice goes down or up with it). What the engine
# writes every time is surer than what it says it is sure of. On 48 windows, 26 December 2026: where the two engines differ and
# Scribe takes Parakeet's words it was right 30 times and wrong 15; without the places where one of two more times it wrote
# what Whisper had, right 30 times and wrong 9 ("later" and "slower").
WAYS = {"later": (0.34, 1), "slower": (0, 0.9)}


def changed(f, way):
    if not way:
        return f
    import numpy as np
    later, speed = WAYS[way]
    a, _ = sf.read(f, dtype="float32")
    a = np.interp(np.arange(0, len(a) - 1, speed), np.arange(len(a)), a) if speed != 1 else a
    sf.write(way + "-" + f, np.concatenate([np.zeros(int(later * RATE)), a]), RATE, subtype="PCM_16")
    return way + "-" + f


def parakeet(files, way=""):
    import math
    import sherpa_onnx
    files = [changed(f, way) for f in files]
    later, speed = WAYS.get(way, (0, 1))
    r = sherpa_onnx.OfflineRecognizer.from_transducer(encoder=folder + "/encoder.int8.onnx", decoder=folder + "/decoder.int8.onnx", joiner=folder + "/joiner.int8.onnx", tokens=folder + "/tokens.txt", num_threads=os.cpu_count(), model_type="nemo_transducer")
    out = []
    for f in files:
        a, _ = sf.read(f, dtype="float32")
        s = r.create_stream()
        s.accept_waveform(RATE, a)
        r.decode_stream(s)
        words = []
        logs = list(s.result.ys_log_probs) or [0.0] * len(s.result.tokens)
        for token, at, p in zip(s.result.tokens, s.result.timestamps, logs):
            if token.startswith((" ", "\u2581")) or not words:
                words.append([token.strip(" \u2581"), [], round(max(0, (at - later) * speed), 2)])
            else:
                words[-1][0] += token
            words[-1][1].append(math.exp(p))
        out.append([(w, round(sum(p) / len(p), 2), t) for w, p, t in words if w])
    return out


def main():
    ears = {"turbo": whisper(turbo, 3), "large": whisper(large, 3), "parakeet": parakeet}
    ears.update({"parakeet-" + w: (lambda files, w=w: parakeet(files, w)) for w in WAYS})
    ears = {k: v for k, v in ears.items() if k in (sys.argv[5:] or ears)}
    for scene in ("table", "battle", "crowd"):
        ref = json.load(open(scene + ".json", encoding="utf-8"))
        windows = [[]]
        for r in ref:
            if windows[-1] and r[1] - windows[-1][0][0] > 28:
                windows.append([])
            windows[-1].append(r)
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", scene + ".wav", "-af", stereo.MIX, "-ac", "1", "-ar", "16000", "heard.wav"], check=True)
        sound, _ = sf.read("heard.wav", dtype="float32")
        files = []
        for k, w in enumerate(windows):
            files.append(f"{scene}{k}.wav")
            sf.write(files[-1], sound[int(max(0, w[0][0] - 0.3) * RATE):int((w[-1][1] + 0.3) * RATE)], RATE, subtype="PCM_16")
        data = [{"scene": scene, "window": k, "said": " ".join(r[2] for r in w)} for k, w in enumerate(windows)]
        words = sum(len(plain(d["said"])) for d in data)
        for name, hear in ears.items():
            start = time.time()
            heard = hear(files)
            took = time.time() - start
            total = [0, 0, 0, 0]
            for d, h in zip(data, heard):
                d[name] = h
                total = [a + b for a, b in zip(total, wrong(plain(d["said"]), plain(" ".join(x[0] for x in h))))]
            print(f"== {scene:7s} {name:9s} {total[0]:4d} of {words} words wrong ({total[0] / words:.1%}): {total[1]} changed, {total[2]} lost, {total[3]} added, {took:.0f} s for {len(files)} windows", flush=True)
        for d in data:
            print("DATA " + json.dumps(d, ensure_ascii=False), flush=True)


if __name__ == "__main__":
    main()
