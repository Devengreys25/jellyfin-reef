#!/usr/bin/env python3
"""Scribe on a real Jellyfin: sets up a fresh server, adds a short film with Italian subtitles made for "another
copy" (2.5 s early), asks Scribe for Italian with "Make with Scribe", and checks what happened on disk and through the
API: the copy in the look is written and put back in time, the original is untouched, the dialog lists the files, and
the bin deletes the copy. Usage: scribe-e2e.py <base url> <media folder>"""
import json, os, re, sys, time, urllib.request, urllib.error

BASE, MEDIA = sys.argv[1].rstrip("/"), sys.argv[2]
AUTH = 'MediaBrowser Client="Reef e2e", Device="ci", DeviceId="reef-e2e", Version="1.0"'
token = None


def call(method, path, body=None, ok=(200, 204)):
    data = None if body is None else json.dumps(body).encode()
    req = urllib.request.Request(BASE + path, data=data, method=method)
    req.add_header("Content-Type", "application/json")
    req.add_header("Authorization", AUTH + (f', Token="{token}"' if token else ""))
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            raw = r.read()
            if r.status not in ok:
                raise SystemExit(f"{method} {path}: {r.status}")
            return json.loads(raw) if raw else None
    except urllib.error.HTTPError as e:
        raise SystemExit(f"{method} {path}: {e.code} {e.read()[:500]!r}")


def wait(what, check, seconds=180):
    end = time.time() + seconds
    while time.time() < end:
        try:
            got = check()
            if got:
                return got
        except SystemExit:
            pass
        except (urllib.error.URLError, ConnectionError, OSError):
            pass
        time.sleep(3)
    raise SystemExit("timed out waiting for " + what)


failures = []


def expect(name, cond, detail=""):
    print(("PASS " if cond else "FAIL ") + name + (f"  ({detail})" if detail else ""))
    if not cond:
        failures.append(name)


wait("Jellyfin", lambda: call("GET", "/System/Info/Public"))
# The server answers "starting" (503) for a while after its first page is up: wait for the setup wizard itself.
wait("the setup wizard", lambda: call("POST", "/Startup/Configuration", {"UICulture": "en-US", "MetadataCountryCode": "US", "PreferredMetadataLanguage": "en"}) or True, 240)
call("GET", "/Startup/User")
call("POST", "/Startup/User", {"Name": "reef", "Password": "reef-e2e"})
call("POST", "/Startup/Complete")
auth = call("POST", "/Users/AuthenticateByName", {"Username": "reef", "Pw": "reef-e2e"})
token = auth["AccessToken"]

plugins = call("GET", "/Plugins")
expect("Scribe is loaded", any(p["Name"] == "Scribe" and p.get("Status") == "Active" for p in plugins), ", ".join(f'{p["Name"]}:{p.get("Status")}' for p in plugins))

call("POST", "/Library/VirtualFolders?name=Films&collectionType=movies&refreshLibrary=true", {"LibraryOptions": {"PathInfos": [{"Path": "/media"}]}})
# A first scan sometimes doesn't start or misses the file: ask for one again every 45 s while waiting.
last_refresh = [time.time()]


def film():
    if time.time() - last_refresh[0] > 45:
        call("POST", "/Library/Refresh")
        last_refresh[0] = time.time()
    return (call("GET", "/Items?Recursive=true&IncludeItemTypes=Movie&Fields=MediaStreams,Path").get("Items") or [None])[0]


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

call("POST", "/Scribe/Queue", {"ItemId": iid, "Force": False, "Mode": "make", "Languages": ["it"]})
last = wait("the job", lambda: (lambda s: s["Last"] if s.get("Last") and not s.get("Working") and not s.get("Queued") else None)(call("GET", f"/Scribe/Item/{iid}")), 300)
print("job:", json.dumps(last)[:600])
expect("job ok", last.get("Ok") is True, str(last.get("Message")))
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

print()
if failures:
    print("E2E FAILED:", ", ".join(failures))
    sys.exit(1)
print("E2E OK")
