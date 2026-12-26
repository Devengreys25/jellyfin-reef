#!/usr/bin/env python3
"""A three-minute test film with two real voices for scribe-e2e.py: the default audio track in English (Kennedy's
line, three times), the second in Italian (sentences from FLEURS, CC-BY), over a quiet noise. The sentences are kept in
$KEPT, when it is set: a test doesn't depend on a busy site each time.
Usage: scribe-e2e-voices.py <film.mkv> <what-is-said.json>"""
import array, csv, io, json, os, subprocess, sys, tarfile, tempfile, time, urllib.request

film, said = sys.argv[1], sys.argv[2]
os.makedirs(os.path.dirname(film), exist_ok=True)
work = tempfile.mkdtemp()
base = "https://huggingface.co/datasets/google/fleurs/resolve/main/data/it_it/"


def opened(url):
    """A site too busy for a moment is no failure of ours."""
    for wait in (10, 30, 60, 120, 240, 0):
        try:
            return urllib.request.urlopen(url, timeout=120)
        except OSError as e:
            if not wait:
                raise
            print("again:", e)
            time.sleep(wait)


kept = os.environ.get("KEPT") or work
os.makedirs(kept, exist_ok=True)
listed = os.path.join(kept, "lines.json")
if os.path.exists(listed):
    lines = [(os.path.join(kept, n), t) for n, t in json.load(open(listed, encoding="utf-8"))]
else:
    rows = {r[1]: r[2] for r in csv.reader(io.StringIO(opened(base + "dev.tsv").read().decode()), delimiter="\t", quoting=csv.QUOTE_NONE)}
    lines = []
    # Read as a stream and left after a few sentences: the whole set is hundreds of megabytes.
    with tarfile.open(fileobj=opened(base + "audio/dev.tar.gz"), mode="r|gz") as tar:
        for m in tar:
            name = os.path.basename(m.name)
            if m.isfile() and name in rows and not any(c.isdigit() for c in rows[name]) and rows[name] not in [t for _, t in lines]:
                with open(os.path.join(kept, name), "wb") as f:
                    f.write(tar.extractfile(m).read())
                lines.append((os.path.join(kept, name), rows[name]))
            if len(lines) == 6:
                break
    json.dump([(os.path.basename(f), t) for f, t in lines], open(listed, "w", encoding="utf-8"), ensure_ascii=False)
jfk = os.path.join(work, "jfk.wav")
open(jfk, "wb").write(opened("https://raw.githubusercontent.com/ggml-org/whisper.cpp/master/samples/jfk.wav").read())


def track(files, step, out):
    """The files one every `step` seconds, starting at 8 s, over a quiet noise."""
    args = ["ffmpeg", "-y", "-loglevel", "error", "-f", "lavfi", "-t", "180", "-i", "anoisesrc=c=brown:r=48000:a=0.01"]
    for f in files:
        args += ["-i", f]
    delays = "".join(f"[{k}]aresample=48000,adelay={int((8 + (k - 1) * step) * 1000)}[v{k}];" for k in range(1, len(files) + 1))
    mix = "".join(f"[v{k}]" for k in range(1, len(files) + 1))
    subprocess.run(args + ["-filter_complex", f"{delays}[0]{mix}amix=inputs={len(files) + 1}:duration=first:normalize=0", "-ac", "2", out], check=True)


def silence(f):
    """How long before somebody speaks: these recordings begin with a second or two of nothing."""
    raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", f, "-ac", "1", "-ar", "16000", "-f", "s16le", "-"], check=True, capture_output=True).stdout
    a = array.array("h", raw[:len(raw) // 2 * 2])
    loud = [sum(x * x for x in a[i:i + 320]) ** 0.5 for i in range(0, len(a) - 320, 320)]
    level = sorted(loud)[len(loud) * 9 // 10] * 0.1
    # Half a second mostly loud: a breath or a click before the voice isn't one.
    return next(i for i in range(len(loud) - 25) if loud[i] > level and sum(x > level for x in loud[i:i + 25]) >= 18) * 0.02


track([jfk] * 3, 55, os.path.join(work, "en.wav"))
track([f for f, _ in lines], 28, os.path.join(work, "it.wav"))
# Spanish subtitles inside the film, in time with the Italian voices: Scribe looks only at when they come and go.
ts = lambda x: f"{int(x // 3600):02}:{int(x % 3600 // 60):02}:{x % 60:06.3f}".replace(".", ",")
srt, n = "", 0
for k, (f, _) in enumerate(lines):
    long = float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", f], check=True, capture_output=True, text=True).stdout)
    for part in range(4):
        n += 1
        srt += f"{n}\n{ts(8 + 28 * k + long * part / 4)} --> {ts(8 + 28 * k + long * (part + 1) / 4 - 0.05)}\nAlguien habla {n}\n\n"
open(os.path.join(work, "es.srt"), "w").write(srt)
subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-f", "lavfi", "-i", "testsrc=size=320x180:rate=24:duration=180",
                "-i", os.path.join(work, "en.wav"), "-i", os.path.join(work, "it.wav"), "-i", os.path.join(work, "es.srt"), "-map", "0:v", "-map", "1:a", "-map", "2:a", "-map", "3:s", "-c:s", "srt", "-metadata:s:s:0", "language=spa",
                "-c:v", "libx264", "-preset", "ultrafast", "-c:a", "aac", "-metadata:s:a:0", "language=eng", "-metadata:s:a:1", "language=ita",
                "-disposition:a:0", "default", "-disposition:a:1", "0", film], check=True)
json.dump([{"start": round(8 + 28 * k + silence(f), 2), "text": t} for k, (f, t) in enumerate(lines)], open(said, "w"), ensure_ascii=False)
print("\n".join(t for _, t in lines))
