#!/usr/bin/env python3
"""Scribe on a real Jellyfin: sets up a fresh server, adds a short film with Italian subtitles made for "another
copy" (2.5 s early), asks Scribe for Italian with "Make with Scribe", and checks what happened on disk and through the
API: the copy in the look is written and put back in time, the original is untouched, the dialog lists the files, and
the bin deletes the copy. Usage: scribe-e2e.py <base url> <media folder>"""
import json, os, re, sys, time, urllib.request

from reef_test import INBOX, Inbox, Server

BASE, MEDIA = sys.argv[1].rstrip("/"), sys.argv[2]
Inbox.open()
server = Server(BASE).first_run()
call, wait, expect = server.call, server.wait, server.expect

plugins = call("GET", "/Plugins")
expect("Scribe is loaded", any(p["Name"] == "Scribe" and p.get("Status") == "Active" for p in plugins), ", ".join(f'{p["Name"]}:{p.get("Status")}' for p in plugins))

call("POST", "/Library/VirtualFolders?name=Films&collectionType=movies&refreshLibrary=true", {"LibraryOptions": {"PathInfos": [{"Path": "/media"}]}})
# A first scan sometimes doesn't start or misses the file: ask for one again every 45 s while waiting.
last_refresh = [time.time()]


def film():
    if time.time() - last_refresh[0] > 45:
        call("POST", "/Library/Refresh")
        last_refresh[0] = time.time()
    return next((i for i in call("GET", "/Items?Recursive=true&IncludeItemTypes=Movie&Fields=MediaStreams,Path").get("Items") or [] if i.get("Path", "").endswith("/film.mkv")), None)


item = wait("the film in the library", film, 480)
iid = item["Id"]
print("film:", item.get("Name"), item.get("Path"))

# Jellyfin lists the film before it has read its streams: wait for the subtitle file to be seen.
try:
    state = wait("the subtitle file read by Jellyfin", lambda: (lambda s: s if "it" in (s.get("Have") or []) else None)(call("GET", f"/Scribe/Item/{iid}")), 120)
except SystemExit:
    state = call("GET", f"/Scribe/Item/{iid}")
expect("dialog sees the Italian subtitles", "it" in (state.get("Have") or []), str(state.get("Have")))
expect("dialog has a look preview", bool(state.get("Look")), str(state.get("LookName")))

scribe = f'/Plugins/{next(p["guid"] for p in json.load(open("plugins.json", encoding="utf-8")) if p["slug"] == "scribe")}/Configuration'
call("POST", scribe, call("GET", scribe) | {"NtfyServer": INBOX, "NtfyTopic": "reef"})
call("POST", "/Scribe/Queue", {"ItemId": iid, "Force": False, "Mode": "make", "Languages": ["it"]})
last = wait("the job", lambda: (lambda s: s["Last"] if s.get("Last") and not s.get("Working") and not s.get("Queued") else None)(call("GET", f"/Scribe/Item/{iid}")), 300)
print("job:", json.dumps(last)[:600])
expect("job ok", last.get("Ok") is True, str(last.get("Message")))
news = Inbox.take()
expect("a message says the subtitles are ready", len(news) == 1 and news[0]["title"] == "Scribe: subtitles ready" and "Italian" in news[0]["message"], str(news))
expect("copy in the look made", "it" in (last.get("Styled") or []))
synced = " ".join(last.get("Synced") or [])
m = re.search(r"([+-]\d+\.\d) s", synced)
expect("copy put back in time by about +2.5 s", bool(m) and abs(float(m.group(1)) - 2.5) <= 0.2, synced)

styled = os.path.join(MEDIA, "film.it.styled.ass")
original = os.path.join(MEDIA, "film.it.srt")
expect("styled copy on disk", os.path.exists(styled))
expect("original untouched", open(original, encoding="utf-8").read() == open(os.path.join(MEDIA, "..", "film.it.srt.orig"), encoding="utf-8").read())
if os.path.exists(styled):
    ass = open(styled, encoding="utf-8").read()
    first = re.search(r"Dialogue: \d+,(\d+):(\d+):(\d+)\.(\d+),", ass)
    start = int(first.group(1)) * 3600 + int(first.group(2)) * 60 + int(first.group(3)) + int(first.group(4)) / 100 if first else -1
    expect("first line of the copy starts at 10.0 s (7.5 s in the original)", abs(start - 10.0) <= 0.2, f"{start:.2f}")
    expect("copy has the look", "Style:" in ass and "[V4+ Styles]" in ass)

state = call("GET", f"/Scribe/Item/{iid}")
files = state.get("Files") or []
expect("dialog lists the copy", any(f.get("Kind") == "styled" and f.get("Language") == "it" for f in files), json.dumps(files)[:300])

call("POST", "/Scribe/Queue", {"ItemId": iid, "Force": False, "Mode": "make", "Languages": ["it"]})
again = wait("the second job", lambda: (lambda s: s["Last"] if s.get("Last") and s["Last"].get("At") != last.get("At") and not s.get("Working") and not s.get("Queued") else None)(call("GET", f"/Scribe/Item/{iid}")), 120)
expect("asking again makes nothing new", again.get("Message") == "nothing_missing", str(again.get("Message")))

styledFile = next((f for f in files if f.get("Kind") == "styled"), None)
if styledFile:
    call("POST", f"/Scribe/Item/{iid}/Files/Delete", {"Where": styledFile["Where"], "Name": styledFile["Name"]})
    expect("bin deletes the copy", not os.path.exists(styled))
    expect("bin leaves the original", os.path.exists(original))

# The look saved from the title's window is the one the dialog shows and the web player gets.
look = dict(state.get("Look") or {})
look.update({"SizePercent": 6.1, "Color": "#FFE066", "Box": True})
call("POST", "/Scribe/Look", {"Preset": "custom", "Style": look})
after = call("GET", f"/Scribe/Item/{iid}")
css = urllib.request.urlopen(BASE + "/Scribe/Style.css", timeout=30).read().decode()
expect("look saved from the window", after.get("LookName") == "custom" and abs((after.get("Look") or {}).get("SizePercent", 0) - 6.1) < 0.01, str(after.get("Look")))
expect("web player gets the saved look", "#FFE066" in css and "6.1vh" in css)

call("POST", f"/Scribe/Item/{iid}/Dismiss")
expect("message closed", call("GET", f"/Scribe/Item/{iid}").get("Last") is None)

# Made with Scribe for real: the engine and its model downloaded by the plugin, then a film whose default audio is
# English and which has an Italian track too. Italian is made from the Italian track, English from the English one.
voices = os.path.join(MEDIA, "voices", "voices.mkv")
if os.path.exists(voices):
    said = json.load(open(os.path.join(MEDIA, "..", "voices.json"), encoding="utf-8"))
    call("POST", "/Scribe/Engine/Install")
    engine = wait("the engine and the model", lambda: (lambda e: e if e.get("Ready") and not e.get("Downloading") else None)(call("GET", "/Scribe/Status")["Engine"]), 900)
    expect("engine and voice detection installed", bool(engine.get("Binary") and engine.get("Model") and engine.get("Vad")), str(engine.get("ModelPath")))
    vid = wait("the film with voices", lambda: next((i for i in call("GET", "/Items?Recursive=true&IncludeItemTypes=Movie&Fields=MediaStreams,Path")["Items"] if i.get("Path", "").endswith("voices.mkv") and len([s for s in i.get("MediaStreams") or [] if s["Type"] == "Audio"]) == 2), None), 300)["Id"]
    Inbox.got.clear()
    call("POST", "/Scribe/Queue", {"ItemId": vid, "Force": False, "Mode": "make", "Languages": ["it", "en"]})
    made = wait("the subtitles of the film with voices", lambda: (lambda s: s["Last"] if s.get("Last") and not s.get("Working") and not s.get("Queued") else None)(call("GET", f"/Scribe/Item/{vid}")), 1500)
    print("job:", json.dumps(made)[:900])
    news = Inbox.take()
    expect("and here with both languages", len(news) == 1 and "Italian" in news[0]["message"] and "English" in news[0]["message"], str(news))
    expect("both languages made", sorted(made.get("Languages") or []) == ["en", "it"], str(made.get("Message")))
    folder = os.path.dirname(voices)
    text = {}
    for lang in ("it", "en"):
        path = os.path.join(folder, f"voices.{lang}.scribe.srt")
        text[lang] = open(path, encoding="utf-8-sig").read() if os.path.exists(path) else ""
        print(f"--- {lang}\n{text[lang]}")
    plain = lambda t: re.findall(r"[^\W\d_]+", re.sub(r"\d+:\d+.*", "", t).lower())
    heard = set(plain(text["it"]))
    wanted = [w for s in said for w in plain(s["text"])]
    share = sum(w in heard for w in wanted) / max(1, len(wanted))
    expect("Italian made from the Italian track, nearly every word", share >= 0.9, f"{share:.0%}")
    expect("English made from the English track", text["en"].lower().count("country") >= 5, f'{text["en"].lower().count("country")} times "country"')
    # Every sentence starts where it is said.
    starts = [int(h) * 3600 + int(m) * 60 + int(s) + int(ms) / 1000 for h, m, s, ms in re.findall(r"(\d+):(\d+):(\d+),(\d+) -->", text["it"])]
    off = [min((abs(x - s["start"]) for x in starts), default=99) for s in said]
    expect("lines start where they are said", max(off) < 1.5, ", ".join(f"{o:.2f}" for o in off))
    # The report of the job: only for administrators, with what was heard and decided; gone with its entry.
    done = next(h for h in call("GET", "/Scribe/Status")["History"] if h["ItemId"] == vid)
    status, raw = server.raw("GET", f'/Scribe/History/{done["Id"]}/Report')
    report = raw.decode("utf-8", "replace")
    print(report[:3000])
    expect("the job has a report", done.get("Report") is True and status == 200 and all(x in report for x in ("== Listening, it ==", "== Doubtful lines, it ==", "== Heard the first time, it", "names, from")), str(status))
    expect("nobody signed out reads it", Server(BASE).raw("GET", f'/Scribe/History/{done["Id"]}/Report')[0] in (401, 403))
    call("POST", "/Scribe/History/Remove", {"Id": done["Id"]})
    expect("removing the job removes its report", server.raw("GET", f'/Scribe/History/{done["Id"]}/Report')[0] == 404 and not any(done["Id"] in f for _, _, fs in os.walk(os.path.join(MEDIA, "..", "config", "data", "scribe", "reports")) for f in fs))

    # Health Check, installed next to it, finds the titles without subtitles in a language and hands them over
    guid = next(p["guid"] for p in json.load(open("plugins.json", encoding="utf-8")) if p["slug"] == "healthcheck")
    settings = f"/Plugins/{guid}/Configuration"
    call("POST", settings, call("GET", settings) | {"WantedSubtitles": ["de"]})
    call("POST", "/HealthCheck/Scan/quick")
    lacking = wait("Health Check to list the titles without German", lambda: [i for i in call("GET", "/HealthCheck/Issues") if i["Kind"] == "no_subtitles" and i["ItemId"].replace("-", "") == vid.replace("-", "")], 90)
    call("POST", "/HealthCheck/Fix", {"Ids": [lacking[0]["Id"]]})
    job = wait("Health Check to ask Scribe", lambda: (lambda j: j if j and not j["Running"] and j["Kind"] == "fix" else None)(call("GET", "/HealthCheck/Job")), 60)
    expect("Health Check hands the title to Scribe", job["Results"][0]["Code"] == "scribe_asked", json.dumps(job["Results"][0]))

    def taken():
        s = call("GET", "/Scribe/Status")
        return [x for x in [s.get("Current")] + s["Queue"] + s["History"] if x and x["Languages"] == ["de"] and x["ItemId"].replace("-", "") == vid.replace("-", "")]

    expect("and Scribe takes it, only for that language", bool(wait("Scribe to take it", taken, 60)), json.dumps(taken())[:300])

# Names from the plot on Wikipedia, in the language of the audio: the page found by the IMDb id, not by the title (a
# film called "film" could be anything), and read whole, since names come up in the plot and not in the first lines.
dto = call("GET", f"/Users/{server.user}/Items/{iid}")
dto["ProviderIds"] = {"Imdb": "tt0133093"}
call("POST", f"/Items/{iid}", dto)
wait("the film's IMDb id saved", lambda: (call("GET", f"/Users/{server.user}/Items/{iid}").get("ProviderIds") or {}).get("Imdb") == "tt0133093", 60)
glossary = call("POST", f"/Scribe/Glossary/{iid}/Refresh")
found = glossary.get("Found") or []
print("names:", glossary.get("Sources"), found)
expect("names read from the plot on Wikipedia", any("Wikipedia" in x for x in glossary.get("Sources") or []) and all(n in found for n in ("Morpheus", "Trinity", "Zion")) and len(found) >= 10, ", ".join(found)[:300])

Server.finish()
