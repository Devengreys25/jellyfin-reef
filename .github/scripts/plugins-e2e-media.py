#!/usr/bin/env python3
"""The library for plugins-e2e.py: eight good films (two tagged for grown-ups, one with a DVD subtitle made of pictures
next to it), one with an audio track without a language, one without audio, one cut in half, one that isn't a video at
all; a series with three episodes of the first season, and one TVmaze doesn't know, numbered straight through.
Usage: plugins-e2e-media.py <folder>"""
import os, random, subprocess, sys

ROOT = sys.argv[1]
GOOD = [("The Red Lantern", 2001, "Drama", 7.9), ("Quiet Harbour", 2004, "Drama", 7.2), ("Paper Moons", 2008, "Comedy", 6.9),
        ("The Long Way Down", 2011, "Thriller", 7.5), ("Northern Lights", 2013, "Adventure", 8.1), ("A Winter Map", 2015, "Adventure", 7.0),
        ("Glass Orchard", 2018, "Science Fiction", 7.7), ("The Ninth Bell", 2020, "Mystery", 6.8)]

GROWNUPS = ("Glass Orchard", "The Ninth Bell")


def video(path, audio=True, language="eng", seconds=20):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    args = ["ffmpeg", "-y", "-loglevel", "error", "-f", "lavfi", "-i", f"testsrc=size=320x180:rate=24:duration={seconds}"]
    if audio:
        args += ["-f", "lavfi", "-i", f"sine=frequency=440:sample_rate=48000:duration={seconds}", "-c:a", "aac", "-ac", "2"]
        if language:
            args += ["-metadata:s:a:0", f"language={language}"]
    subprocess.run(args + ["-c:v", "libx264", "-preset", "ultrafast", "-pix_fmt", "yuv420p", "-map_metadata", "-1", "-shortest", path], check=True)


def nfo(path, tag, title, year, genre="Drama", rating=7.0, extra=""):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        f.write(f"<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<{tag}><title>{title}</title><year>{year}</year><plot>What happens in {title}.</plot>"
                f"<genre>{genre}</genre><rating>{rating}</rating>{extra}<lockdata>true</lockdata></{tag}>\n")


def film(title, year, genre="Drama", rating=7.0, **kind):
    base = os.path.join(ROOT, "movies", f"{title} ({year})", f"{title} ({year})")
    nfo(base + ".nfo", "movie", title, year, genre, rating, "<tag>grownups</tag>" if title in GROWNUPS else "")
    video(base + ".mkv", **kind)
    return base + ".mkv"


for title, year, genre, rating in GOOD:
    film(title, year, genre, rating)
film("Track Without Language", 2002, language=None)
film("Silent By Mistake", 2003, audio=False)
cut = film("Cut In Half", 2010, seconds=60)
os.truncate(cut, os.path.getsize(cut) // 2)
broken = film("Not A Video", 2006)
with open(broken, "wb") as f:
    f.write(random.Random(37).randbytes(400_000))  # one of the two in a hundred that ffprobe takes for an old H.263 video
pictures = os.path.join(ROOT, "movies", "The Long Way Down (2011)", "The Long Way Down (2011)")
with open(pictures + ".sub", "wb") as f:
    f.write(b"\x00\x00\x01\xba" + random.Random(1).randbytes(40_000))
with open(pictures + ".idx", "w", encoding="utf-8") as f:
    f.write("# VobSub index file, v7 (do not modify this line!)\nsize: 720x576\nid: it, index: 0\ntimestamp: 00:00:01:000, filepos: 000000000\n")

show = os.path.join(ROOT, "shows", "Breaking Bad (2008)")
nfo(os.path.join(show, "tvshow.nfo"), "tvshow", "Breaking Bad", 2008, extra='<uniqueid type="tvdb" default="true">81189</uniqueid><uniqueid type="imdb">tt0903747</uniqueid>')
for n in (1, 2, 4):
    video(os.path.join(show, "Season 01", f"Breaking Bad S01E{n:02}.mkv"), seconds=5)
odd = os.path.join(ROOT, "shows", "Zqxw Straight Numbers (2012)")
nfo(os.path.join(odd, "tvshow.nfo"), "tvshow", "Zqxw Straight Numbers", 2012)
for season, n in ((1, 1), (1, 2), (2, 3), (2, 4)):
    video(os.path.join(odd, f"Season {season:02}", f"Zqxw Straight Numbers S{season:02}E{n:02}.mkv"), seconds=5)
print("films:", len(os.listdir(os.path.join(ROOT, "movies"))), "episodes: 7")
