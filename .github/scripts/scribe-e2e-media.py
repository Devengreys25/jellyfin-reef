#!/usr/bin/env python3
"""A 5-minute test film for scribe-e2e.py: a tone wherever a line is "said", and Italian subtitles for the same lines
made for "another copy" that starts 2.5 s later, so every line comes 2.5 s early. Saved as many old subtitles are: with
Windows' accents instead of UTF-8, italics and a line at the top of the picture. Usage: scribe-e2e-media.py <folder>"""
import os, random, subprocess, sys

out = sys.argv[1]
os.makedirs(out, exist_ok=True)
random.seed(4)
lines, t = [], 10.0
while t < 290:
    d = 1.2 + random.random() * 2.3
    lines.append((t, t + d))
    t += d + 1.0 + random.random() * 4
# The voice: a tone in each line (volume expression on the time), quiet noise elsewhere.
expr = "+".join(f"between(t,{a:.2f},{b:.2f})" for a, b in lines)
subprocess.run(["ffmpeg", "-y", "-loglevel", "error",
                "-f", "lavfi", "-i", "testsrc=size=320x180:rate=24:duration=300",
                "-f", "lavfi", "-i", f"sine=frequency=330:sample_rate=48000:duration=300,volume='0.02+0.6*({expr})':eval=frame",
                "-c:v", "libx264", "-preset", "ultrafast", "-c:a", "aac", "-ac", "1", "-shortest", os.path.join(out, "film.mkv")], check=True)


def ts(x):
    h, x = divmod(x, 3600)
    m, x = divmod(x, 60)
    return f"{int(h):02}:{int(m):02}:{x:06.3f}".replace(".", ",")


said = {1: "<i>Perch\u00e9 no?</i>", 2: "{\\an8}<font color=\"#ffff00\">Cos\u00ec \u00e8 la vita.</font>"}
srt = "".join(f"{i}\n{ts(a - 2.5)} --> {ts(b - 2.5)}\n{said.get(i, f'Riga di prova numero {i}.')}\n\n" for i, (a, b) in enumerate(lines, 1))
for path in (os.path.join(out, "film.it.srt"), os.path.join(out, "..", "film.it.srt.orig")):
    with open(path, "w", encoding="cp1252") as f:
        f.write(srt)
print(f"{len(lines)} lines, first said at {lines[0][0]:.1f} s, written at {lines[0][0] - 2.5:.1f} s")
