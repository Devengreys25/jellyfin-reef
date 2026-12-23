#!/usr/bin/env python3
"""A three-minute test film with two real voices for scribe-e2e.py: the default audio track in English (Kennedy's
line, three times), the second in Italian (sentences from FLEURS, CC-BY), over a quiet noise.
Usage: scribe-e2e-voices.py <film.mkv> <what-is-said.json>"""
import csv, io, json, os, subprocess, sys, tarfile, tempfile, urllib.request

film, said = sys.argv[1], sys.argv[2]
os.makedirs(os.path.dirname(film), exist_ok=True)
work = tempfile.mkdtemp()
base = "https://huggingface.co/datasets/google/fleurs/resolve/main/data/it_it/"
rows = {r[1]: r[2] for r in csv.reader(io.StringIO(urllib.request.urlopen(base + "dev.tsv", timeout=120).read().decode()), delimiter="\t", quoting=csv.QUOTE_NONE)}
lines = []
# Read as a stream and left after a few sentences: the whole set is hundreds of megabytes.
with tarfile.open(fileobj=urllib.request.urlopen(base + "audio/dev.tar.gz", timeout=120), mode="r|gz") as tar:
    for m in tar:
        name = os.path.basename(m.name)
        if m.isfile() and name in rows and not any(c.isdigit() for c in rows[name]) and rows[name] not in [t for _, t in lines]:
            with open(os.path.join(work, name), "wb") as f:
                f.write(tar.extractfile(m).read())
            lines.append((os.path.join(work, name), rows[name]))
        if len(lines) == 6:
            break
jfk = os.path.join(work, "jfk.wav")
urllib.request.urlretrieve("https://raw.githubusercontent.com/ggml-org/whisper.cpp/master/samples/jfk.wav", jfk)


def track(files, step, out):
    """The files one every `step` seconds, starting at 8 s, over a quiet noise."""
    args = ["ffmpeg", "-y", "-loglevel", "error", "-f", "lavfi", "-t", "180", "-i", "anoisesrc=c=brown:r=48000:a=0.01"]
    for f in files:
        args += ["-i", f]
    delays = "".join(f"[{k}]aresample=48000,adelay={int((8 + (k - 1) * step) * 1000)}[v{k}];" for k in range(1, len(files) + 1))
    mix = "".join(f"[v{k}]" for k in range(1, len(files) + 1))
    subprocess.run(args + ["-filter_complex", f"{delays}[0]{mix}amix=inputs={len(files) + 1}:duration=first:normalize=0", "-ac", "2", out], check=True)


track([jfk] * 3, 55, os.path.join(work, "en.wav"))
track([f for f, _ in lines], 28, os.path.join(work, "it.wav"))
subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-f", "lavfi", "-i", "testsrc=size=320x180:rate=24:duration=180",
                "-i", os.path.join(work, "en.wav"), "-i", os.path.join(work, "it.wav"), "-map", "0:v", "-map", "1:a", "-map", "2:a",
                "-c:v", "libx264", "-preset", "ultrafast", "-c:a", "aac", "-metadata:s:a:0", "language=eng", "-metadata:s:a:1", "language=ita",
                "-disposition:a:0", "default", "-disposition:a:1", "0", film], check=True)
json.dump([{"start": 8 + 28 * k, "text": t} for k, (_, t) in enumerate(lines)], open(said, "w"), ensure_ascii=False)
print("\n".join(t for _, t in lines))
