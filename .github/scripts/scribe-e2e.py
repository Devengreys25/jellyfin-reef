#!/usr/bin/env python3
"""Scribe on a real Jellyfin: sets up a fresh server, adds a short film with Italian subtitles made for "another
copy" (2.5 s early), asks Scribe for Italian with "Make with Scribe", and checks what happened on disk and through the
API: the copy in the look is written and put back in time, the original is untouched, the dialog lists the files, and
the bin deletes the copy. Usage: scribe-e2e.py <base url> <media folder>"""
import datetime, glob, json, os, re, subprocess, sys, time, urllib.parse, urllib.request

from reef_test import INBOX, Inbox, Server

BASE, MEDIA = sys.argv[1].rstrip("/"), sys.argv[2]
Inbox.open()
server = Server(BASE).first_run()
call, wait, expect = server.call, server.wait, server.expect

plugins = call("GET", "/Plugins")
expect("Scribe is loaded", any(p["Name"] == "Scribe" and p.get("Status") == "Active" for p in plugins), ", ".join(f'{p["Name"]}:{p.get("Status")}' for p in plugins))
version = next((p["Version"] for p in plugins if p["Name"] == "Scribe"), "")
state = call("GET", "/Scribe/Status")
expect("the page says which version is at work", bool(state.get("Running")) and version.startswith(state["Running"]) and not state.get("Waiting"), f'{version} {state.get("Running")} {state.get("Waiting")}')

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
expect("original untouched", open(original, "rb").read() == open(os.path.join(MEDIA, "..", "film.it.srt.orig"), "rb").read())
if os.path.exists(styled):
    ass = open(styled, encoding="utf-8").read()
    first = re.search(r"Dialogue: \d+,(\d+):(\d+):(\d+)\.(\d+),", ass)
    start = int(first.group(1)) * 3600 + int(first.group(2)) * 60 + int(first.group(3)) + int(first.group(4)) / 100 if first else -1
    expect("first line of the copy starts at 10.0 s (7.5 s in the original)", abs(start - 10.0) <= 0.2, f"{start:.2f}")
    expect("copy has the look", "Style:" in ass and "[V4+ Styles]" in ass)
    said = [line.split(",", 9)[9] for line in ass.splitlines() if line.startswith("Dialogue:")]
    expect("accents of an old file read right, italics and places kept, no code shown as text", said[:2] == ["{\\i1}Perch\u00e9 no?{\\i0}", "{\\an8}Cos\u00ec \u00e8 la vita."] and not any("<" in x or "\ufffd" in x for x in said), str(said[:3]))
kept = glob.glob(os.path.join(MEDIA, "..", "cache", "scribe", "*", "*.wav"))
expect("the film's audio, read to put the copy in time, isn't left on disk", not kept, str(kept))

state = call("GET", f"/Scribe/Item/{iid}")
files = state.get("Files") or []
expect("dialog lists the copy", any(f.get("Kind") == "styled" and f.get("Language") == "it" for f in files), json.dumps(files)[:300])

call("POST", "/Scribe/Queue", {"ItemId": iid, "Force": False, "Mode": "make", "Languages": ["it"]})
again = wait("the second job", lambda: (lambda s: s["Last"] if s.get("Last") and s["Last"].get("At") != last.get("At") and not s.get("Working") and not s.get("Queued") else None)(call("GET", f"/Scribe/Item/{iid}")), 120)
expect("asking again makes nothing new", again.get("Message") == "nothing_missing", str(again.get("Message")))

styledFile = next((f for f in files if f.get("Kind") == "styled"), None)
if styledFile:
    one = lambda where, name: server.raw("GET", f"/Scribe/Item/{iid}/File?" + urllib.parse.urlencode({"where": where, "name": name}))
    status, raw = one(styledFile["Where"], styledFile["Name"])
    expect("the copy can be downloaded as it is", status == 200 and raw == open(styled, "rb").read(), f"{status}, {len(raw or b'')} bytes")
    others = [one("media", n)[0] for n in ("film.it.srt", "film.mkv", "../film.it.srt.orig")]
    expect("only Scribe's own files can", others == [404, 404, 404], str(others))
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

# Someone allowed to ask, but not to see this library: for them the film isn't there.
call("POST", "/Users/New", {"Name": "anna", "Password": "anna-e2e"})
anna = Server(BASE, "anna").sign_in("anna", "anna-e2e")
call("POST", scribe, call("GET", scribe) | {"AllowedUsers": [anna.user]})
policy = call("GET", f"/Users/{anna.user}")["Policy"]
sees = anna.raw("GET", f"/Scribe/Item/{iid}")[0]
call("POST", f"/Users/{anna.user}/Policy", policy | {"EnableAllFolders": False, "EnabledFolders": []})
hidden = [anna.raw("GET", f"/Scribe/Item/{iid}")[0], anna.raw("POST", "/Scribe/Queue", {"ItemId": iid, "Languages": ["it"]})[0]]
expect("who may ask can ask only about titles they see", sees == 200 and hidden == [404, 404], f"{sees}, {hidden}")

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
    wait("the job to start", lambda: call("GET", f"/Scribe/Item/{vid}").get("Working"), 60)
    # Asked again meanwhile: nothing for the languages it is making, a new request for another one; taking that one out
    # of the queue doesn't touch the job.
    same = call("POST", "/Scribe/Queue", {"ItemId": vid, "Mode": "make", "Languages": ["en"]})["Added"]
    more = call("POST", "/Scribe/Queue", {"ItemId": vid, "Mode": "make", "Languages": ["fr"]})["Added"]
    waiting = [q["Languages"] for q in call("GET", "/Scribe/Status")["Queue"]]
    call("POST", "/Scribe/Queue/Remove", {"ItemId": vid})
    left = call("GET", "/Scribe/Status")
    expect("another language asked while it works goes in the queue", same == 0 and more == 1 and waiting == [["fr"]], f"{same} {more} {waiting}")
    expect("and can be taken out without stopping the job", left["Queue"] == [] and bool(left["Current"]), json.dumps(left["Current"])[:200])
    # The bar and the time left, asked every second until the end.
    seen, end, drafts = [], time.time() + 1500, set()
    while time.time() < end:
        now = call("GET", f"/Scribe/Item/{vid}")
        if not now.get("Working"):
            break
        drafts |= {f["Name"] for f in now.get("Files") or [] if f["Kind"] == "draft"}
        seen.append((now["Working"]["Stage"], now["Working"]["Detail"], now["Working"]["Fraction"], now["Working"].get("Left"), now["Working"]["Timing"]))
        time.sleep(1)
    for k, x in enumerate(seen):
        if k == 0 or x[0] != seen[k - 1][0] or k % 10 == 0:
            print("   ", k, "s", *x)
    timed = [x for x in seen if x[0] not in ("starting", "dossier")]
    shares = [x[2] for x in seen]
    expect("the bar only goes forward, through every step", shares == sorted(shares) and shares[-1] > 0.6 and len({round(x, 3) for x in shares}) > 8, f"{len(seen)} looks, last {shares[-1]:.2f}, " + ", ".join(dict.fromkeys(x[0] for x in seen)))
    expect("the time left is told, or said to be worked out", all(x[3] is not None or x[4] for x in timed) and any(x[3] for x in timed), str([round(x[3]) for x in timed if x[3]][:40]))
    made = wait("the subtitles of the film with voices", lambda: (lambda s: s["Last"] if s.get("Last") and not s.get("Working") and not s.get("Queued") else None)(call("GET", f"/Scribe/Item/{vid}")), 60)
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
    expect("lines start where they are said", max(off) < 0.6, ", ".join(f"{o:.2f}" for o in off))
    # The report of the job: only for administrators, with what was heard and decided; gone with its entry.
    done = next(h for h in call("GET", "/Scribe/Status")["History"] if h["ItemId"] == vid)
    status, raw = server.raw("GET", f'/Scribe/History/{done["Id"]}/Report')
    report = raw.decode("utf-8", "replace")
    print(report[:3000], "\n…\n", report[report.find("== Listening, it =="):][:6000])
    expect("the job has a report", done.get("Report") is True and status == 200 and all(x in report for x in ("== Listening, it ==", "== Doubtful lines, it ==", "== Heard the first time, it", "names, from", "== Time ==", "listen: ")), str(status))
    # To watch with meanwhile: written after the first listen, gone when the finished ones are there.
    expect("a draft was there until the finished subtitles", "draft written after the first listen" in report and not glob.glob(os.path.join(folder, "*.scribe-*")), f"seen in the window: {sorted(drafts)}")
    expect("the times of the Spanish subtitles in the file are used, not their text", "the subtitles already in the file go with what is said" in report and "alguien" not in (text["it"] + text["en"]).lower(), next((x for x in report.splitlines() if "already in the file" in x), "nothing about them"))
    expect("nobody signed out reads it", Server(BASE).raw("GET", f'/Scribe/History/{done["Id"]}/Report')[0] in (401, 403))
    call("POST", "/Scribe/History/Remove", {"Id": done["Id"]})
    expect("removing the job removes its report", server.raw("GET", f'/Scribe/History/{done["Id"]}/Report')[0] == 404 and not any(done["Id"] in f for _, _, fs in os.walk(os.path.join(MEDIA, "..", "config", "data", "scribe", "reports")) for f in fs))

    # Made again: what was heard is still there, a few hundred kilobytes and no audio, and nothing is listened to twice.
    kept = [f for f in glob.glob(os.path.join(MEDIA, "..", "cache", "scribe", vid.replace("-", ""), "**"), recursive=True) if os.path.isfile(f)]
    size = sum(os.path.getsize(f) for f in kept)
    expect("what was heard is kept, not the audio", any(f.endswith("piece0.json") for f in kept) and any(f.endswith("again.json") for f in kept) and not any(f.endswith(".wav") for f in kept) and size < 1_000_000, f"{len(kept)} files, {size // 1024} KB")
    before = call("GET", f"/Scribe/Item/{vid}").get("Heard")

    def redo(**more):
        at = (call("GET", "/Scribe/Status")["History"] or [{}])[0].get("At")
        call("POST", "/Scribe/Queue", {"ItemId": vid, "Force": True, "Mode": "make", "Languages": ["it"]} | more)
        return wait("it made again", lambda: (lambda s: s["History"][0] if not s.get("Current") and not s["Queue"] and s["History"] and s["History"][0]["At"] != at else None)(call("GET", "/Scribe/Status")), 900)

    path = os.path.join(folder, "voices.it.scribe.srt")
    quick = redo()
    expect("made again without listening again, and it comes out the same", bool(before) and quick["Ok"] and quick["Resumed"] > 0.99 and quick["Seconds"] < done["Seconds"] / 2 and open(path, encoding="utf-8-sig").read() == text["it"], f'{done["Seconds"]:.0f} s, then {quick["Seconds"]:.0f} s, {quick["Resumed"]:.0%} heard before')

    # A line corrected by hand, and a word put right everywhere: in the file at once, and still there made again, even
    # listening from the start.
    where = {"where": "media", "name": os.path.basename(path)}
    lines = call("GET", f"/Scribe/Item/{vid}/Lines?" + urllib.parse.urlencode(where))
    counted = {}
    for l in lines["Lines"][1:]:
        for w in set(re.findall(r"[^\W\d_]{5,}", l["Text"])):
            counted[w] = counted.get(w, 0) + 1
    word = max(counted, key=lambda w: (counted[w], len(w)))
    first = lines["Lines"][0]
    change = {"Where": "media", "Name": where["name"], "Lines": [{"Start": first["Start"], "Was": first["Text"], "Now": first["Text"] + ", detto a mano"}], "Fix": {"From": word, "To": "Zanzibar"}}
    status, sound = server.raw("GET", f'/Scribe/Item/{vid}/Sound?lang=it&from={first["Start"]}&to={first["End"]}')
    expect("the lines are given as written, with their sound", lines["Language"] == "it" and len(lines["Lines"]) == len(starts) and status == 200 and len(sound) > 4000 and (sound[:3] == b"ID3" or sound[0] == 0xFF), f'{len(lines["Lines"])} lines, {status}, {len(sound)} bytes')
    refused = [anna.raw("GET", f"/Scribe/Item/{vid}/Lines?" + urllib.parse.urlencode(where))[0], anna.raw("POST", f"/Scribe/Item/{vid}/Lines", change)[0], anna.raw("GET", f"/Scribe/Item/{vid}/Sound?lang=it&from=1&to=2")[0],
               server.raw("GET", f"/Scribe/Item/{iid}/Lines?where=media&name=film.it.srt")[0], server.raw("POST", f"/Scribe/Item/{vid}/Lines", change | {"Lines": [change["Lines"][0] | {"Was": "mai detto"}]})[0]]
    expect("not of titles not seen, nor of others' files, nor over a file changed meanwhile", refused == [404, 404, 404, 404, 409], str(refused))
    now = call("POST", f"/Scribe/Item/{vid}/Lines", change)
    text_now = open(path, encoding="utf-8").read()
    right = lambda t: "detto a mano" in t.replace("\n", " ") and not re.search(rf"\b{word}\b", t) and t.count("Zanzibar") == counted[word]
    expect("a line corrected, and a word everywhere", now["Words"] >= 1 and right(text_now) and len(re.findall("-->", text_now)) == len(starts), f'"{word}" {counted[word]} times: {now["Words"]} put right')
    named = call("GET", f"/Scribe/Glossary/{vid}")
    expect("the word is remembered with the names", {"From": word, "To": "Zanzibar"} in named["Fixes"] and "Zanzibar" in named["Added"], json.dumps(named["Fixes"]))
    slow = redo(Fresh=True)
    text_now = open(path, encoding="utf-8").read()
    print(text_now)
    expect("made again from the start, the corrections are still there", "detto a mano" in text_now.replace("\n", " ") and "Zanzibar" in text_now and not re.search(rf"\b{word}\b", text_now))
    expect("asked to, it listens from the start", slow["Ok"] and slow["Resumed"] == 0 and slow["Seconds"] > quick["Seconds"], f'{slow["Seconds"]:.0f} s')

    # The word being said lights up: the server tells the player when each word of Scribe's track is said, and nothing when
    # it is off, about others' tracks, or to who can't see the title.
    streams = lambda: call("GET", f"/Items?Ids={vid}&Fields=MediaStreams,Path")["Items"][0]["MediaStreams"]
    print("tracks:", json.dumps([{k: x.get(k) for k in ("Index", "Type", "Language", "Title", "Codec", "IsExternal", "Path")} for x in streams()]))
    index = str(wait("the subtitles among the film's tracks", lambda: next(({"at": x["Index"]} for x in streams() if x["Type"] == "Subtitle" and x["IsExternal"] and (x.get("Language") or "")[:2] == "it"), None), 60)["at"])
    others = next(str(x["Index"]) for x in streams() if x["Type"] == "Subtitle" and not x["IsExternal"])
    off = server.raw("GET", f"/Scribe/Words/{vid}/{index}")[0]
    call("POST", "/Scribe/Look", {"Preset": "netflix", "Highlight": True, "HighlightColor": "#12D4A0", "HighlightStyle": "text"})
    lit = call("GET", f"/Scribe/Words/{vid}/{index}")
    apart = [server.raw("GET", f"/Scribe/Words/{vid}/{others}")[0], anna.raw("GET", f"/Scribe/Words/{vid}/{index}")[0], Server(BASE).raw("GET", f"/Scribe/Words/{vid}/{index}")[0]]
    expect("the word being said: only when on, only Scribe's track, only to who sees the title", off == 204 and lit["Color"] == "#12D4A0" and apart[:2] == [204, 404] and apart[2] in (401, 403), f'{off} {lit["Color"]} {apart}')
    told = {f["Language"]: f["Lights"] for f in call("GET", f"/Scribe/Item/{vid}")["Files"] if f["Kind"] == "made"}
    expect("the title's window says which subtitle lights up", told.get("it") is True, json.dumps(told))
    bare = lambda t: "".join(c for c in t.lower() if c.isalnum())
    events = call("GET", f"/Videos/{vid}/{vid.replace('-', '')}/Subtitles/{index}/0/Stream.js")["TrackEvents"]
    expect("the same lines the player gets", [bare(c["T"]) for c in lit["Cues"]] == [bare(e["Text"]) for e in events] and len(events) == len(starts), f'{len(lit["Cues"])} and {len(events)}')
    pairs = [list(zip(c["W"][::2], c["W"][1::2])) for c in lit["Cues"]]
    expect("a moment for each word, one after the other, while its line is on screen", all(len(p) == len(c["T"].split()) and all(c["S"] <= a <= b <= c["E"] for a, b in p) and all(p[i][1] <= p[i + 1][0] + 0.011 or p[i + 1][0] == p[i + 1][1] for i in range(len(p) - 1)) for p, c in zip(pairs, lit["Cues"])), json.dumps(lit["Cues"][0], ensure_ascii=False))

    # Two engines: the second one downloaded by the plugin, what Whisper heard used again, and the words still right. The
    # .ass file carries the word that lights up with it, also after a line is put right by hand.
    call("POST", scribe, call("GET", scribe) | {"Ears": "both", "Format": "both"})
    call("POST", "/Scribe/Engine/Install")
    engine = wait("the second engine", lambda: (lambda e: e if e.get("Parakeet") and not e.get("Downloading") else None)(call("GET", "/Scribe/Status")["Engine"]), 600)
    expect("the second engine installed", engine["EarsWanted"] and not engine.get("DownloadError"), str(engine.get("DownloadError")))
    share = lambda t: sum(w in set(plain(t)) for w in wanted if w != word.lower()) / max(1, sum(w != word.lower() for w in wanted))
    tried = call("POST", "/Scribe/Engine/Test", {})
    expect("the test on the page tries both", tried["Ok"] and (tried.get("EarMs") or 0) > 0 and not tried.get("EarNote"), json.dumps(tried)[:300])
    two = redo()
    report = server.raw("GET", f'/Scribe/History/{two["Id"]}/Report')[1].decode("utf-8", "replace")
    print("\n".join(x for x in report.splitlines() if " -> the " in x or "words the same" in x))
    text_now = open(path, encoding="utf-8").read()
    expect("both engines, without Whisper listening again", two["Ok"] and two["Ears"] == "both" and not two["EarNote"] and two["Resumed"] > 0.99 and "== Where the two engines differ, it ==" in report and "== Heard by the second engine, it" in report and "told also by which words go together" in report, f'{two["Seconds"]:.0f} s, {two["Resumed"]:.0%} heard before, {two["EarFixes"]} put right, {two["EarNote"]}')
    expect("and the words are right", share(text_now) >= 0.9 and "Zanzibar" in text_now, f"{share(text_now):.0%}")
    # What it isn't sure of is asked in the window; said to be right, the line isn't asked about again and the file isn't touched.
    given = call("GET", f"/Scribe/Item/{vid}/Lines?" + urllib.parse.urlencode(where))["Lines"]
    asked = [l for l in given if l.get("Ask")]
    print("to check:", json.dumps([(l["Text"], l["Ask"]) for l in asked], ensure_ascii=False))
    one, stamp = (asked or given[1:])[0], os.stat(path).st_mtime_ns
    left = call("POST", f"/Scribe/Item/{vid}/Lines", {"Where": "media", "Name": where["name"], "Lines": [{"Start": one["Start"], "Was": one["Text"], "Now": one["Text"]}], "Settled": one["Ask"][0]["From"] if asked else "x"})["Lines"]
    there = next(l for l in left if l["Start"] == one["Start"])
    expect("places to check, each with its words", all(l["Text"][a["At"]:a["At"] + a["Length"]] == a["From"] for l in asked for a in l["Ask"]), str(len(asked)))
    expect("said to be right: not asked again, the file as it was", len(left) == len(given) and there["Text"] == one["Text"] and len(there.get("Ask") or []) == max(0, len(one.get("Ask") or []) - 1) and os.stat(path).st_mtime_ns == stamp)
    ass = path[:-3] + "ass"
    drawn = lambda: [l for l in open(ass, encoding="utf-8").read().splitlines() if l.startswith("Dialogue")]
    expect("the .ass file lights up each word", all("&HA0D412&" in l for l in drawn()) and len(drawn()) == len(re.findall("-->", text_now)), drawn()[0])
    first = call("GET", f"/Scribe/Item/{vid}/Lines?" + urllib.parse.urlencode(where))["Lines"][0]
    call("POST", f"/Scribe/Item/{vid}/Lines", {"Where": "media", "Name": where["name"], "Lines": [{"Start": first["Start"], "Was": first["Text"], "Now": first["Text"].replace("a mano", "di nuovo a mano")}]})
    expect("also a line put right by hand", all("&HA0D412&" in l for l in drawn()) and "nuovo" in drawn()[0] and "nuovo" in open(path, encoding="utf-8").read(), drawn()[0])
    # The other way: a box behind the word. The .ass file has a piece for each word, and is still one subtitle for each line.
    call("POST", "/Scribe/Look", {"Preset": "netflix", "HighlightStyle": "box"})
    boxed = call("GET", f"/Scribe/Words/{vid}/{index}")
    first = call("GET", f"/Scribe/Item/{vid}/Lines?" + urllib.parse.urlencode(where))["Lines"][0]
    call("POST", f"/Scribe/Item/{vid}/Lines", {"Where": "media", "Name": where["name"], "Lines": [{"Start": first["Start"], "Was": first["Text"], "Now": first["Text"].replace("di nuovo", "ancora")}]})
    said_ass = [l["Text"] for l in call("GET", f"/Scribe/Item/{vid}/Lines?" + urllib.parse.urlencode({"where": "media", "name": os.path.basename(ass)}))["Lines"]]
    said_srt = [l["Text"] for l in call("GET", f"/Scribe/Item/{vid}/Lines?" + urllib.parse.urlencode(where))["Lines"]]
    expect("or a box behind it, in the player and in the .ass file", boxed["Box"] is True and boxed["Ink"] == "#111111" and boxed["Color"] == "#12D4A0" and len(drawn()) > 5 * len(said_srt) and any("{\\rWord}ancora{\\r}" in l for l in drawn()) and said_ass == said_srt, f"{len(drawn())} pieces, {len(said_ass)} and {len(said_srt)} lines")
    # The second engine alone: a film heard from the start in less time.
    call("POST", scribe, call("GET", scribe) | {"Ears": "parakeet", "Format": "srt"})
    fast = redo(Fresh=True)
    text_now = open(path, encoding="utf-8").read()
    print(text_now)
    expect("Parakeet alone", fast["Ok"] and fast["Ears"] == "parakeet" and fast["Resumed"] == 0 and fast["Seconds"] < slow["Seconds"] and share(text_now) >= 0.85, f'{fast["Seconds"]:.0f} s and not {slow["Seconds"]:.0f}, {share(text_now):.0%}')
    # Broken, it takes nothing away: Whisper goes on alone, and the job says so.
    broken = "/config/data/scribe/engine-parakeet/sherpa-onnx-offline"
    subprocess.run(["docker", "exec", "-u", "root", "jellyfin", "sh", "-c", f"mv {broken} {broken}.ok && printf '#!/bin/sh\nexit 3\n' > {broken} && chmod 755 {broken}"], check=True)
    tried = call("POST", "/Scribe/Engine/Test", {})
    expect("the test on the page says when the second one doesn't start", tried["Ok"] and bool(tried.get("EarNote")), json.dumps(tried)[:300])
    # Whisper's own engine from an older Scribe, one that doesn't even start: the job replaces it before it listens.
    bin_ = "/config/data/scribe/engine"
    subprocess.run(["docker", "exec", "-u", "root", "jellyfin", "sh", "-c", f"cat {bin_}/version && printf '#!/bin/sh\nexit 3\n' > {bin_}/whisper-cli && echo 1.0 > {bin_}/version"], check=True)
    for ears in ("parakeet", "both"):
        call("POST", scribe, call("GET", scribe) | {"Ears": ears})
        alone = redo(Fresh=ears == "parakeet")
        expect(f"the second engine broken ({ears}): Whisper alone, and it is said", alone["Ok"] and alone["Ears"] == "" and bool(alone["EarNote"]) and share(open(path, encoding="utf-8").read()) >= 0.9, f'{alone["Ears"]} {alone["EarNote"]}')
    said = subprocess.run(["docker", "exec", "jellyfin", "sh", "-c", f"cat {bin_}/version; echo; ls {bin_} {bin_}.new"], capture_output=True, text=True).stdout
    expect("an older engine is replaced before the job", said.split()[0] == open("engine/whispercpp.version").read().strip() and "whisper-cli" in said, said)
    call("POST", scribe, call("GET", scribe) | {"Ears": "whisper", "HighlightWord": False})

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
# First with Wikipedia out of reach: what is found then isn't taken for all there is, for a month.
inside = lambda what: subprocess.run(["docker", "exec", "-u", "root", "jellyfin", "sh", "-c", what], check=True)
inside("cp /etc/hosts /tmp/hosts; echo '127.0.0.1 it.wikipedia.org en.wikipedia.org www.wikidata.org' >> /etc/hosts")
poor = call("POST", f"/Scribe/Glossary/{iid}/Refresh")
inside("cat /tmp/hosts > /etc/hosts")
age = datetime.datetime.now(datetime.timezone.utc) - datetime.datetime.fromisoformat(poor["Updated"][:19] + "+00:00")
expect("names searched without internet are searched again soon", not any("Wikipedia" in x for x in poor["Sources"]) and age.days >= 29, f'{poor["Sources"]}, {age.days} days')
glossary = call("POST", f"/Scribe/Glossary/{iid}/Refresh")
age = datetime.datetime.now(datetime.timezone.utc) - datetime.datetime.fromisoformat(glossary["Updated"][:19] + "+00:00")
expect("and once found they are kept for a month, for their language", age.days == 0 and bool(glossary.get("Language")), f'{age.days} days, {glossary.get("Language")}')
found = glossary.get("Found") or []
print("names:", glossary.get("Sources"), found)
expect("names read from the plot on Wikipedia", any("Wikipedia" in x for x in glossary.get("Sources") or []) and all(n in found for n in ("Morpheus", "Trinity", "Zion")) and len(found) >= 10, ", ".join(found)[:300])

# A sequel: who was in the films before is named again, often without being in the new plot.
dto = call("GET", f"/Users/{server.user}/Items/{iid}")
dto["ProviderIds"] = {"Imdb": "tt0242653"}
call("POST", f"/Items/{iid}", dto)
wait("the sequel's IMDb id saved", lambda: (call("GET", f"/Users/{server.user}/Items/{iid}").get("ProviderIds") or {}).get("Imdb") == "tt0242653", 60)
sequel = call("POST", f"/Scribe/Glossary/{iid}/Refresh")
found = sequel.get("Found") or []
print("names of the sequel:", sequel.get("Sources"), found)
expect("a sequel knows the names of the films before, after its own", any("films before" in x or "film precedenti" in x for x in sequel["Sources"]) and "Cypher" in found and "Trinity" in found and found.index("Trinity") < found.index("Cypher") and len(found) <= 140, f"{len(found)} names")

Server.finish()
