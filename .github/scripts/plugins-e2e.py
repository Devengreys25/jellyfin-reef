#!/usr/bin/env python3
"""Health Check, Series Radar, What's Next and Popcorn Match on a real Jellyfin 12, all installed together with
Scribe and File Transformation (from its own catalog, as a user would): each one loads, is closed to who may not use
it, and does the thing it is for. Usage: plugins-e2e.py <base url> <media folder> <docker container>"""
import email, email.policy, json, os, re, socketserver, subprocess, sys, threading, time

from reef_test import Server

BASE, MEDIA, CONTAINER = sys.argv[1:4]
expect, wait = Server.expect, Server.wait
NEXT = "What's Next"
IDS = {p["name"]: p["guid"] for p in json.load(open("plugins.json", encoding="utf-8"))}


class Mailbox(socketserver.ThreadingTCPServer):
    """A mail server that keeps what it gets."""

    allow_reuse_address = daemon_threads = True
    mails = []

    class Handler(socketserver.StreamRequestHandler):
        def handle(self):
            say = lambda t: self.wfile.write((t + "\r\n").encode())
            to = []
            say("220 reef test")
            while line := self.rfile.readline():
                word = line[:4].upper().strip()
                if word == b"EHLO":
                    say("250 reef test")
                elif word == b"RCPT":
                    to.append(line.decode().strip())
                    say("250 ok")
                elif word == b"DATA":
                    say("354 go")
                    data = b""
                    while (part := self.rfile.readline()) not in (b".\r\n", b""):
                        data += part[1:] if part.startswith(b"..") else part
                    Mailbox.mails.append((to, data))
                    say("250 kept")
                elif word == b"QUIT":
                    say("221 bye")
                    return
                else:
                    say("250 ok")


def probe(path):
    return json.loads(subprocess.run(["ffprobe", "-v", "error", "-show_streams", "-of", "json", path], capture_output=True, text=True, check=True).stdout)["streams"]


def content(path):
    """Fingerprint of the picture and the sound themselves, whatever the container says about them."""
    return subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-map", "0", "-c", "copy", "-f", "streamhash", "-hash", "md5", "-"], capture_output=True, text=True, check=True).stdout.split()


admin = Server(BASE).first_run()
call = admin.call

# ---- installed together, with File Transformation from its own catalog
call("POST", "/Repositories", [{"Name": "File Transformation", "Url": "https://www.iamparadox.dev/jellyfin/plugins/manifest.json", "Enabled": True}])
call("POST", "/Packages/Installed/File%20Transformation")
wait("File Transformation", lambda: any("Transformation" in p["Name"] for p in admin.plugins()), 240)
subprocess.run(["docker", "restart", CONTAINER], check=True, capture_output=True)
wait("Jellyfin after the restart", lambda: call("GET", "/System/Info") and admin.plugins(), 240)
loaded = {p["Name"]: p.get("Status") for p in admin.plugins()}
print("plugins:", loaded)
for name in IDS:
    expect(f"{name} is loaded", loaded.get(name) == "Active", str(loaded.get(name)))
page = wait("the scripts in the web interface", lambda: (lambda h: h if h.count("/client.js?v=") >= 4 else None)(admin.raw("GET", "/web/index.html")[1].decode("utf-8")), 150)
for path in ("HealthCheck", "PopcornMatch", "Scribe", "SeriesRadar"):
    expect(f"{path} adds its script to the web interface, once", page.count(f'src="../{path}/client.js?v=') == 1)
    status, script = Server(BASE).raw("GET", f"/{path}/client.js")
    expect(f"{path}'s script is served", status == 200 and len(script) > 500, f"{status}, {len(script)} bytes")
expect("the page still says it is UTF-8, first of all", re.search(r"<head[^>]*>\s*<meta charset=\"?utf-8", page, re.I) is not None)

# ---- the library, and a user who isn't an administrator
for name, kind, folder in (("Films", "movies", "movies"), ("Shows", "tvshows", "shows")):
    call("POST", f"/Library/VirtualFolders?name={name}&collectionType={kind}&refreshLibrary=true", {"LibraryOptions": {"PathInfos": [{"Path": f"/media/{folder}"}]}})
asked = [time.time()]


def library():
    if time.time() - asked[0] > 45:
        call("POST", "/Library/Refresh")
        asked[0] = time.time()
    films, episodes = admin.items("Movie", "Path,MediaStreams"), admin.items("Episode")
    return films if len(films) == 11 and len(episodes) == 3 and sum(bool(f.get("MediaStreams")) for f in films) >= 10 else None


films = {f["Name"]: f["Id"] for f in wait("the library", library, 480)}
print("films:", ", ".join(films))
wait("the scan to end", lambda: all(t["State"] == "Idle" for t in call("GET", "/ScheduledTasks") if t["Key"] == "RefreshLibrary"), 240)
call("POST", "/Users/New", {"Name": "anna", "Password": "anna-e2e"})
anna = Server(BASE, "anna-phone").sign_in("anna", "anna-e2e")

# ---- Health Check: finds what is wrong, and fixing a file changes only what it should
print("\n== Health Check")
expect("closed to a user not enabled", anna.raw("GET", "/HealthCheck/Issues")[0] == 403)
expect("closed to nobody in particular", Server(BASE).raw("GET", "/HealthCheck/Issues")[0] == 401)
call("POST", "/HealthCheck/Scan/quick")
time.sleep(3)
wait("the quick scan", lambda: call("GET", "/HealthCheck/Status")["Quick"] == "idle" and call("GET", "/HealthCheck/Summary").get("Quick"), 300)
issues = call("GET", "/HealthCheck/Issues")
found = {}
for i in issues:
    found.setdefault(os.path.basename(i["Path"]), {})[i["Kind"]] = i
print("found:", {k: sorted(v) for k, v in found.items()})
expect("the file that isn't a video", "unreadable" in found.get("Not A Video (2006).mkv", {}))
expect("the film without audio", "no_audio" in found.get("Silent By Mistake (2003).mkv", {}))
expect("the track without a language", "no_language" in found.get("Track Without Language (2002).mkv", {}))
serious = [i["Path"] for i in issues if i["Severity"] == "error" and not any(x in i["Path"] for x in ("Not A Video", "Silent By Mistake"))]
expect("no serious problem in the good files", not serious, ", ".join(serious))

target = os.path.join(MEDIA, "movies", "Track Without Language (2002)", "Track Without Language (2002).mkv")
others = {f: content(f) for f in (os.path.join(MEDIA, "movies", d, d + ".mkv") for d in ("The Red Lantern (2001)", "Quiet Harbour (2004)"))}
before, untagged = content(target), [s for s in probe(target) if s["codec_type"] == "audio"][0]
expect("before: the track has no language", untagged.get("tags", {}).get("language", "und") == "und")
fixed = call("POST", f"/HealthCheck/Issues/{found['Track Without Language (2002).mkv']['no_language']['Id']}/Language", {"Languages": {str(untagged["index"]): "ita"}})
expect("the fix says it worked", fixed.get("Ok") is True, json.dumps(fixed))
after = [s for s in probe(target) if s["codec_type"] == "audio"][0]
expect("after: the track is Italian", after.get("tags", {}).get("language") == "ita", str(after.get("tags")))
expect("picture and sound are the same, bit for bit", content(target) == before)
expect("the other films weren't touched", all(content(f) == h for f, h in others.items()))
left = [f for f in os.listdir(os.path.dirname(target)) if not f.endswith((".mkv", ".nfo"))]
expect("nothing left behind in the folder", not left, ", ".join(left))

# ---- Series Radar: knows the series and what is missing, and its calendar opens only with the secret
print("\n== Series Radar")
expect("closed to a user not enabled", anna.raw("GET", "/SeriesRadar/Series")[0] == 403)
call("POST", "/SeriesRadar/Refresh")
time.sleep(3)
wait("the update from TVmaze", lambda: (lambda s: s.get("LastRun") and not s["Running"])(call("GET", "/SeriesRadar/Summary")), 300)
series = call("GET", "/SeriesRadar/Series")
show = next((s for s in series if "Breaking Bad" in s["Name"]), {})
print("series:", {k: show.get(k) for k in ("Name", "Match", "TvmazeId", "Status", "Owned", "Aired", "MissingCount", "Missing", "Ended", "Error")})
expect("the series is recognised", show.get("TvmazeId") == 169, str(show.get("Match")))
expect("it knows how many episodes are here", show.get("Owned") == 3, str(show.get("Owned")))
expect("and how many are missing", show.get("Aired", 0) >= 60 and show.get("MissingCount") == show.get("Aired", 0) - 3, f'{show.get("MissingCount")} of {show.get("Aired")}')
expect("and that it has ended", show.get("Ended") is True)
calendar = call("GET", "/SeriesRadar/Ics")["Path"]
status, ics = Server(BASE).raw("GET", "/" + calendar)
expect("the calendar opens with its secret address", status == 200 and ics.startswith(b"BEGIN:VCALENDAR"), str(status))
expect("and not with another one", Server(BASE).raw("GET", "/SeriesRadar/Calendar/" + "0" * 32 + "/seriesradar.ics")[0] == 404)

# ---- Popcorn Match: two people like the same film, and a guest comes in only when the host says so
print("\n== Popcorn Match")
host, friend = {"X-PopcornMatch-Client": "tv"}, {"X-PopcornMatch-Client": "phone"}
session = call("POST", "/PopcornMatch/Sessions", {"Mode": "group", "ItemType": "Movie", "UnwatchedOnly": True}, headers=host)
code = session["Code"]
expect("a session has the films of the library", session["DeckSize"] == 11, str(session["DeckSize"]))
joined = anna.call("POST", f"/PopcornMatch/Sessions/{code}/Join", headers=friend)
expect("a second person joins", len(joined["Participants"]) == 2)
decks = [[c["Card"]["Id"] for c in who.call("GET", f"/PopcornMatch/Sessions/{code}/Deck", headers=h)] for who, h in ((admin, host), (anna, friend))]
expect("both see the same films", sorted(decks[0]) == sorted(decks[1]))
yes, no = decks[0][:2]
vote = lambda who, h, item, kind: who.call("POST", f"/PopcornMatch/Sessions/{code}/Vote", {"ItemId": item, "Kind": kind}, headers=h)
vote(admin, host, yes, "like")
vote(admin, host, no, "like")
one = vote(anna, friend, yes, "like")
other = vote(anna, friend, no, "nope")
expect("the same like is a match", one["NewMatch"] is True)
expect("a like and a no are not", other["NewMatch"] is False)
matches = call("GET", f"/PopcornMatch/Sessions/{code}", headers=host)["Matches"]
expect("the session has that match alone", [m.replace("-", "") for m in matches] == [yes.replace("-", "")], str(matches))
outside = Server(BASE, "guest")
expect("guests are off until an administrator turns them on", call("GET", "/PopcornMatch/Config")["EnableGuests"] is False and admin.raw("POST", f"/PopcornMatch/Sessions/{code}/Guests/Open", headers=host)[0] == 403)
settings = call("GET", f"/Plugins/{IDS['Popcorn Match']}/Configuration")
call("POST", f"/Plugins/{IDS['Popcorn Match']}/Configuration", settings | {"EnableGuests": True})
expect("a guest with a made-up invite stays out", outside.raw("POST", "/PopcornMatch/Guest/Join", {"Invite": "A" * 43, "Name": "Eve"})[0] == 404)
invite = call("POST", f"/PopcornMatch/Sessions/{code}/Guests/Open", headers=host)["Invite"]
guest = {"X-PopcornMatch-Guest": outside.call("POST", "/PopcornMatch/Guest/Join", {"Invite": invite, "Name": "Luca"})["Secret"]}
expect("a guest with the invite waits", outside.call("GET", "/PopcornMatch/Guest/State", headers=guest)["Status"] == "waiting")
expect("and sees no film meanwhile", outside.raw("GET", "/PopcornMatch/Guest/Deck", headers=guest)[0] >= 400)
waiting = call("GET", f"/PopcornMatch/Sessions/{code}", headers=host)["PendingGuests"]
call("POST", f"/PopcornMatch/Sessions/{code}/Guests/{waiting[0]['Id']}?accept=true", headers=host)
expect("the host lets the guest in", outside.call("GET", "/PopcornMatch/Guest/State", headers=guest)["Status"] == "in")
expect("who then sees the films", len(outside.call("GET", "/PopcornMatch/Guest/Deck", headers=guest)) == 11)

# ---- What's Next: a preview and a real email, with films not watched yet
print("\n== What's Next")
expect("closed to who isn't an administrator", anna.raw("GET", "/WhatsNext/Status")[0] == 403)
watched = ["The Red Lantern", "Quiet Harbour"]
for title in watched:
    call("POST", f"/UserPlayedItems/{films[title]}")
mailbox = Mailbox(("0.0.0.0", 2525), Mailbox.Handler)
threading.Thread(target=mailbox.serve_forever, daemon=True).start()
config = call("GET", f"/Plugins/{IDS[NEXT]}/Configuration")
config.update({"SmtpHost": "host.docker.internal", "SmtpPort": 2525, "SmtpUseTls": False, "FromAddress": "jellyfin@example.test", "PublicUrl": BASE,
               "Recipients": [{"UserId": admin.user, "Email": "reef@example.test", "Enabled": True}]})
call("POST", f"/Plugins/{IDS[NEXT]}/Configuration", config)
fresh = [t for t in films if t not in watched]
preview = admin.raw("GET", f"/WhatsNext/Preview/{admin.user}")
shown = [t for t in fresh if t in preview[1].decode("utf-8")]
expect("the preview suggests films not watched yet", preview[0] == 200 and len(shown) >= 3, ", ".join(shown))
expect("it knows Series Radar is there", call("GET", "/WhatsNext/Status")["SeriesRadar"] is True)
sent = call("POST", f"/WhatsNext/Send/{admin.user}")
print("sent:", sent)
expect("the email arrives", len(Mailbox.mails) == 1 and "reef@example.test" in Mailbox.mails[0][0][0], str([m[0] for m in Mailbox.mails]))
if Mailbox.mails:
    mail = email.message_from_bytes(Mailbox.mails[0][1], policy=email.policy.default)
    html = mail.get_body(("html",)).get_content()
    plain = mail.get_body(("plain",)).get_content()
    expect("with a subject, the films and a plain copy", bool(mail["Subject"]) and sum(t in html for t in fresh) >= 3 and sum(t in plain for t in fresh) >= 3, mail["Subject"])
    link = re.search(r"/WhatsNext/Unsubscribe\?[^>\s]+", mail["List-Unsubscribe"] or "")
    expect("and a way out", link is not None, str(mail["List-Unsubscribe"]))
    if link:
        Server(BASE).raw("POST", link.group(0))
        after = call("GET", f"/Plugins/{IDS[NEXT]}/Configuration")["Recipients"]
        expect("that works with one click", after and after[0].get("Enabled") is False, json.dumps(after)[:200])

Server.finish()
