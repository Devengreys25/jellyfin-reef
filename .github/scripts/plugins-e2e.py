#!/usr/bin/env python3
"""Health Check, Series Radar, What's Next and Popcorn Match on a real Jellyfin 12, all installed together with
Scribe and File Transformation (from its own catalog, as a user would): each one loads, is closed to who may not use
it, and does the thing it is for. Usage: plugins-e2e.py <base url> <media folder> <docker container>"""
import datetime, email, email.policy, hashlib, json, os, re, socketserver, stat, subprocess, sys, threading, time

from reef_test import Server

BASE, MEDIA, CONTAINER = sys.argv[1:4]
expect, wait = Server.expect, Server.wait
NEXT = "What's Next"
IDS = {p["name"]: p["guid"] for p in json.load(open("plugins.json", encoding="utf-8"))}


class Mailbox(socketserver.ThreadingTCPServer):
    """A mail server that keeps what it gets, except for the addresses it doesn't know."""

    allow_reuse_address = daemon_threads = True
    mails, unknown = [], set()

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
                    if any(x in line.decode() for x in Mailbox.unknown):
                        say("550 no such box")
                        continue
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


def md5(path):
    return hashlib.md5(open(path, "rb").read()).hexdigest()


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
    return films if len(films) == 12 and len(episodes) == 7 and sum(bool(f.get("MediaStreams")) for f in films) >= 11 else None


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
expect("a DVD subtitle made of pictures isn't taken for badly written text", not any(k.startswith("subtitle") for k in found.get("The Long Way Down (2011).mkv", {})))
gaps = {i["Name"]: i["Detail"] for i in issues if i["Kind"] == "missing_episodes"}
expect("the missing episode, and none invented in a series numbered straight through", gaps == {"Breaking Bad": "S01: E03"}, str(gaps))


def deep(title):
    """The problems a deep check of one film finds."""
    call("POST", f"/HealthCheck/Check/{films[title]}?deep=true")
    job = wait("the deep check of " + title, lambda: (lambda j: j if j and not j["Running"] else None)(call("GET", "/HealthCheck/Job")), 180)
    return {i["Kind"]: i for i in job["Report"]["Issues"]}


good = deep("The Red Lantern")
expect("a deep check finds nothing wrong in a good film", "decode_errors" not in good, json.dumps(good.get("decode_errors", {}).get("Detail")))
half = os.path.join(MEDIA, "movies", "Cut In Half (2010)", "Cut In Half (2010).mkv")
damage, whole = deep("Cut In Half"), md5(half)
expect("and finds the film cut in half", "decode_errors" in damage, str(sorted(damage)))
if "decode_errors" in damage:
    call("POST", "/HealthCheck/Fix", {"Ids": [damage["decode_errors"]["Id"]], "Rewrite": True})
    job = wait("the fix", lambda: (lambda j: j if j and not j["Running"] and j["Kind"] == "fix" else None)(call("GET", "/HealthCheck/Job")), 180)
    print("fix:", job["Results"])
    expect("which rebuilding can't mend, and it says so", job["Results"][0]["Status"] == "failed" and job["Results"][0]["Code"] == "cut_short", json.dumps(job["Results"][0]))
    expect("the file is as it was, with nothing next to it", md5(half) == whole and sorted(os.listdir(os.path.dirname(half))) == ["Cut In Half (2010).mkv", "Cut In Half (2010).nfo"], str(os.listdir(os.path.dirname(half))))
    expect("and the problem stays on the list", any(i["Kind"] == "decode_errors" and "Cut In Half" in i["Path"] for i in call("GET", "/HealthCheck/Issues")))



def quick(excluded):
    """A quick scan with some libraries left out."""
    path = f"/Plugins/{IDS['Health Check']}/Configuration"
    call("POST", path, call("GET", path) | {"ExcludedLibraries": excluded})
    was = call("GET", "/HealthCheck/Summary")["Quick"]["Started"]
    call("POST", "/HealthCheck/Scan/quick")
    wait("the quick scan", lambda: (lambda q: q["Started"] != was and q.get("Finished"))(call("GET", "/HealthCheck/Summary")["Quick"]), 300)


silent = found["Silent By Mistake (2003).mkv"]
for kind in ("no_audio", "metadata_missing"):
    call("POST", f"/HealthCheck/Issues/{silent[kind]['Id']}/Ignore?ignored=true")
quick([silent["no_audio"]["LibraryId"]])
expect("a library left out isn't counted", call("GET", "/HealthCheck/Summary")["Counts"]["error"] == 0, str(call("GET", "/HealthCheck/Summary")["Counts"]))
quick([])
expect("back in, what was ignored still is", {i["Kind"] for i in call("GET", "/HealthCheck/Issues?ignored=true") if i["Ignored"]} == {"no_audio", "metadata_missing"})
found = {}
for i in call("GET", "/HealthCheck/Issues"):
    found.setdefault(os.path.basename(i["Path"]), {})[i["Kind"]] = i

target = os.path.join(MEDIA, "movies", "Track Without Language (2002)", "Track Without Language (2002).mkv")
others = {f: content(f) for f in (os.path.join(MEDIA, "movies", d, d + ".mkv") for d in ("The Red Lantern (2001)", "Quiet Harbour (2004)"))}
os.chmod(target, 0o664)
before, first, untagged = content(target), md5(target), [s for s in probe(target) if s["codec_type"] == "audio"][0]
expect("before: the track has no language", untagged.get("tags", {}).get("language", "und") == "und")
fixed = call("POST", f"/HealthCheck/Issues/{found['Track Without Language (2002).mkv']['no_language']['Id']}/Language", {"Languages": {str(untagged["index"]): "ita"}})
expect("the fix says it worked", fixed.get("Ok") is True, json.dumps(fixed))
after = [s for s in probe(target) if s["codec_type"] == "audio"][0]
expect("after: the track is Italian", after.get("tags", {}).get("language") == "ita", str(after.get("tags")))
expect("picture and sound are the same, bit for bit", content(target) == before)
expect("the other films weren't touched", all(content(f) == h for f, h in others.items()))
left = [f for f in os.listdir(os.path.dirname(target)) if not f.endswith((".mkv", ".nfo"))]
expect("the original is kept next to it, and nothing else", left == [os.path.basename(target) + ".hc-backup"] and md5(target + ".hc-backup") == first, ", ".join(left))
expect("the new file has the permissions of the old one", stat.S_IMODE(os.stat(target).st_mode) == 0o664, oct(os.stat(target).st_mode))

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
odd = next((s for s in series if "Zqxw" in s["Name"]), {})
expect("a series TVmaze doesn't know stays without a link", odd.get("TvmazeId") is None and odd.get("Match") in ("none", "ambiguous"), str(odd.get("Match")))


def update():
    was = call("GET", "/SeriesRadar/Summary").get("LastRun")
    call("POST", "/SeriesRadar/Refresh")
    wait("the update from TVmaze", lambda: (lambda s: s.get("LastRun") != was and not s["Running"])(call("GET", "/SeriesRadar/Summary")), 300)
    return {("odd" if "Zqxw" in s["Name"] else "show"): s for s in call("GET", "/SeriesRadar/Series")}


item = call("GET", f"/Items/{odd['SeriesId']}?userId={admin.user}")
item["ProviderIds"] = {"Tvdb": "78874"}
call("POST", f"/Items/{odd['SeriesId']}", item)
now = update()["odd"]
expect("until Jellyfin has its ids: then the next update links it by itself", now.get("TvmazeId") is not None and now["Match"] == "auto", f'{now.get("Match")}, {now.get("TvmazeId")}')
call("POST", f"/SeriesRadar/Series/{odd['SeriesId']}/Link", {"TvmazeId": None})
now = update()["odd"]
expect("unlinked by hand, it stays unlinked", now.get("TvmazeId") is None and not now.get("Url"), str(now.get("TvmazeId")))
radar = f"/Plugins/{IDS['Series Radar']}/Configuration"
call("POST", f"/SeriesRadar/Series/{show['SeriesId']}/Follow", {"Follow": 0, "FromSeason": 2, "SeasonsOnly": True})
call("POST", radar, call("GET", radar) | {"ExcludedLibraries": [show["LibraryId"]]})
update()
expect("a library left out shows no series", call("GET", "/SeriesRadar/Series") == [])
call("POST", radar, call("GET", radar) | {"ExcludedLibraries": [], "AllowedUserIds": [anna.user]})
now = update()["show"]
expect("back in, what was chosen is still there", now["Follow"] == 0 and now["FromSeason"] == 2 and now["SeasonsOnly"] is True and now["TvmazeId"] == 169, str([now.get(k) for k in ("Follow", "FromSeason", "SeasonsOnly", "TvmazeId")]))
expect("a user enabled in the settings sees the series", len(anna.call("GET", "/SeriesRadar/Series")) == 2)


def limit(who, **what):
    """Changes what a user may see in Jellyfin."""
    policy = call("GET", f"/Users/{who.user}")["Policy"]
    call("POST", f"/Users/{who.user}/Policy", policy | what)


folders = {f["Name"]: f["ItemId"] for f in call("GET", "/Library/VirtualFolders")}
limit(anna, EnableAllFolders=False, EnabledFolders=[folders["Films"]])
expect("but only those they can see in Jellyfin", anna.call("GET", "/SeriesRadar/Series") == [] and anna.raw("GET", f"/SeriesRadar/Series/{show['SeriesId']}")[0] == 404)
limit(anna, EnableAllFolders=True)
calendar = call("GET", "/SeriesRadar/Ics")["Path"]
status, ics = Server(BASE).raw("GET", "/" + calendar)
expect("the calendar opens with its secret address", status == 200 and ics.startswith(b"BEGIN:VCALENDAR"), str(status))
expect("and not with another one", Server(BASE).raw("GET", "/SeriesRadar/Calendar/" + "0" * 32 + "/seriesradar.ics")[0] == 404)

# ---- Popcorn Match: two people like the same film, and a guest comes in only when the host says so
print("\n== Popcorn Match")
host, friend = {"X-PopcornMatch-Client": "tv"}, {"X-PopcornMatch-Client": "phone"}
session = call("POST", "/PopcornMatch/Sessions", {"Mode": "group", "ItemType": "Movie", "UnwatchedOnly": True}, headers=host)
code = session["Code"]
expect("a session has the films of the library", session["DeckSize"] == 12, str(session["DeckSize"]))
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
expect("who then sees the films", len(outside.call("GET", "/PopcornMatch/Guest/Deck", headers=guest)) == 12)

# A child with parental control comes into a session of grown-ups
call("POST", "/Users/New", {"Name": "leo", "Password": "leo-e2e"})
leo = Server(BASE, "leo-tablet").sign_in("leo", "leo-e2e")
limit(leo, BlockedTags=["grownups"])
key = lambda i: i.replace("-", "").lower()
adult, plain, late, more = (key(films[t]) for t in ("Glass Orchard", "Paper Moons", "Quiet Harbour", "Northern Lights"))
tablet = {"X-PopcornMatch-Client": "tablet"}
code = call("POST", "/PopcornMatch/Sessions", {"Mode": "group", "ItemType": "Movie", "UnwatchedOnly": False}, headers=host)["Code"]
anna.call("POST", f"/PopcornMatch/Sessions/{code}/Join", headers=friend)
state = lambda who, h: who.call("GET", f"/PopcornMatch/Sessions/{code}", headers=h)
shown = lambda who, h: {key(c["Card"]["Id"]) for c in who.call("GET", f"/PopcornMatch/Sessions/{code}/Deck", headers=h)}
board = lambda who: {key(c["Id"]) for c in who.call("GET", f"/PopcornMatch/Sessions/{code}/Board")["Matches"]}
matched = lambda who, h: {key(m) for m in state(who, h)["Matches"]}
for film in (adult, plain):
    vote(admin, host, film, "like")
    vote(anna, friend, film, "like")
expect("the TV view of a session gives away no hidden title", board(admin) == {adult, plain} and board(leo) == {plain}, str(len(board(leo))))
leo.call("POST", f"/PopcornMatch/Sessions/{code}/Join", headers=tablet)
hidden = {key(films[t]) for t in ("Glass Orchard", "The Ninth Bell")}
expect("who comes in sees only what they can see in Jellyfin", len(shown(leo, tablet)) == 10 and not shown(leo, tablet) & hidden, str(len(shown(leo, tablet))))
expect("and so do the others while they are in", shown(admin, host) == shown(leo, tablet) and state(admin, host)["DeckSize"] == 10 and matched(admin, host) == {plain}, str(state(admin, host)["DeckSize"]))
expect("a hidden title can't be voted either", leo.raw("POST", f"/PopcornMatch/Sessions/{code}/Vote", {"ItemId": films["Glass Orchard"], "Kind": "like"}, headers=tablet)[0] == 400)
for film in (late, more):
    vote(admin, host, film, "like")
    vote(anna, friend, film, "like")
vote(leo, tablet, more, "like")
expect("no match while someone hasn't voted", matched(anna, friend) == {plain, more}, str(len(matched(anna, friend))))
leo.call("POST", f"/PopcornMatch/Sessions/{code}/Leave", headers=tablet)
expect("when they leave, the titles come back and what the others all like is a match", state(admin, host)["DeckSize"] == 12 and matched(admin, host) == {plain, more, late, adult}, str(len(matched(admin, host))))
anna.call("POST", f"/PopcornMatch/Sessions/{code}/Undo", headers=friend)
expect("a vote taken back takes the match back", matched(admin, host) == {plain, late, adult}, str(len(matched(admin, host))))
duel = call("POST", f"/PopcornMatch/Sessions/{code}/Tourney", headers=host)
for _ in range(4):
    if duel.get("Champion"):
        break
    for who, h in ((admin, host), (anna, friend)):
        duel = who.call("POST", f"/PopcornMatch/Sessions/{code}/Tourney/Vote", {"Id": duel["Id"], "Duel": duel["Duel"], "Side": 0}, headers=h)
call("POST", f"/PopcornMatch/Sessions/{code}/Tourney/Close", headers=host)
expect("everyone sees who won the head-to-head, even if someone puts it away first", bool((state(anna, friend).get("Tourney") or {}).get("Champion")), str(duel.get("Champion", {}).get("Title") if duel.get("Champion") else None))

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

# One address in two doesn't work the first time: who got the email doesn't get it twice, the other gets it later
memory = os.path.join(os.path.dirname(MEDIA.rstrip("/")), "config", "plugins", "configurations", "WhatsNext", "state.json")
remembered = lambda: json.load(open(memory, encoding="utf-8")) if os.path.exists(memory) else {}
wait("the first look at the schedule", lambda: remembered().get("ScheduleKey"), 240)
config["Recipients"] = [{"UserId": who.user, "Email": f"{name}@example.test", "Enabled": True} for who, name in ((admin, "reef"), (anna, "anna"))]
call("POST", f"/Plugins/{IDS[NEXT]}/Configuration", config)
time.sleep(5)
due = datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:00:00Z")
state = remembered() | {"PendingDueUtc": due, "DoneFor": [], "Attempts": 1}
json.dump(state, open(memory, "w", encoding="utf-8"))
task = next(t["Id"] for t in call("GET", "/ScheduledTasks") if t["Key"] == "WhatsNextSend")


def send():
    """Runs the scheduled send, and says who got an email."""
    Mailbox.mails.clear()
    call("POST", f"/ScheduledTasks/Running/{task}")
    time.sleep(2)
    wait("the send", lambda: call("GET", f"/ScheduledTasks/{task}")["State"] == "Idle", 120)
    return sorted(re.search(r"<(\w+)@", to[0]).group(1) for to, _ in Mailbox.mails)


Mailbox.unknown.add("anna@example.test")
got = send()
expect("an address that doesn't work doesn't stop the others", got == ["reef"], str(got))
expect("and the send isn't over", remembered().get("PendingDueUtc") is not None and remembered().get("DoneFor") == [admin.user], str(remembered()))
Mailbox.unknown.clear()
got = send()
expect("the next try is only for who got nothing", got == ["anna"], str(got))
expect("then it is over", remembered().get("PendingDueUtc") is None and remembered().get("LastSentUtc") is not None, str(remembered()))

Server.finish()
