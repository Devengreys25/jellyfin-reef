#!/usr/bin/env python3
"""Health Check, Series Radar, What's Next and Popcorn Match on a real Jellyfin 12, all installed together with
Scribe and File Transformation (from its own catalog, as a user would): each one loads, is closed to who may not use
it, and does the thing it is for. Usage: plugins-e2e.py <base url> <media folder> <docker container>"""
import base64, datetime, email, email.policy, hashlib, html as htmllib, json, os, re, shutil, socketserver, sqlite3, ssl, stat, subprocess, sys, threading, time

from reef_test import INBOX, Inbox, Server

BASE, MEDIA, CONTAINER = sys.argv[1:4]
expect, wait = Server.expect, Server.wait
NEXT = "What's Next"
IDS = {p["name"]: p["guid"] for p in json.load(open("plugins.json", encoding="utf-8"))}


class Mailbox(socketserver.ThreadingTCPServer):
    """A mail server that keeps what it gets, except for the addresses it doesn't know."""

    allow_reuse_address = daemon_threads = True
    mails, unknown, accounts = [], set(), None

    class Handler(socketserver.StreamRequestHandler):
        def handle(self):
            say = lambda t: self.wfile.write((t + "\r\n").encode())
            to = []
            say("220 reef test")
            while line := self.rfile.readline():
                word = line[:4].upper().strip()
                if word == b"EHLO" and self.server.accounts is not None:
                    say("250-reef test")
                    say("250 AUTH PLAIN")
                elif word == b"EHLO":
                    say("250 reef test")
                elif word == b"AUTH":
                    self.server.accounts.append(base64.b64decode(line.split()[2]).decode().split("\0")[1:])
                    say("235 come in")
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


class SafeMailbox(Mailbox):
    """The same, but encrypted from the first byte and with a password: port 465."""

    accounts = []

    def get_request(self):
        sock, who = super().get_request()
        tls = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
        tls.load_cert_chain("e2e/ca/mail.pem", "e2e/ca/mail.key")
        return tls.wrap_socket(sock, server_side=True), who


def probe(path):
    return json.loads(subprocess.run(["ffprobe", "-v", "error", "-show_streams", "-of", "json", path], capture_output=True, text=True, check=True).stdout)["streams"]


def md5(path):
    return hashlib.md5(open(path, "rb").read()).hexdigest()


def content(path):
    """Fingerprint of the picture and the sound themselves, whatever the container says about them."""
    return subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-map", "0", "-c", "copy", "-f", "streamhash", "-hash", "md5", "-"], capture_output=True, text=True, check=True).stdout.split()


Inbox.open()
NOBODY = "http://host.docker.internal:2599"  # an address where nobody answers
admin = Server(BASE).first_run()
call = admin.call

# ---- installed together, with File Transformation from its own catalog
call("POST", "/Repositories", [{"Name": "File Transformation", "Url": "https://www.iamparadox.dev/jellyfin/plugins/manifest.json", "Enabled": True}])
call("POST", "/Packages/Installed/File%20Transformation")
wait("File Transformation", lambda: any("Transformation" in p["Name"] for p in admin.plugins()), 240)
# What the settings pages look at to say why the buttons aren't there (reef:buttons).
expect("before the restart: no buttons yet, and the reason can be read", "/client.js" not in admin.raw("GET", "/web/index.html")[1].decode("utf-8") and any(p["Name"] == "File Transformation" and p["Status"] == "Restart" for p in call("GET", "/Plugins")),
       str([(p["Name"], p["Status"]) for p in call("GET", "/Plugins")]))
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
    call("POST", f"/Library/VirtualFolders?name={name}&collectionType={kind}&refreshLibrary=true", {"LibraryOptions": {"EnableRealtimeMonitor": False, "PathInfos": [{"Path": f"/media/{folder}"}]}})
asked = [time.time()]


def library():
    if time.time() - asked[0] > 45:
        call("POST", "/Library/Refresh")
        asked[0] = time.time()
    films, episodes = admin.items("Movie", "Path,MediaStreams"), admin.items("Episode")
    return films if len(films) == 12 and len(episodes) == 7 and sum(bool(f.get("MediaStreams")) for f in films) >= 11 else None


wait("the library", library, 480)
wait("the scan to end", lambda: all(t["State"] == "Idle" for t in call("GET", "/ScheduledTasks") if t["Key"] == "RefreshLibrary"), 240)
# The titles only now: a film just found has the name of its folder, year included, until its .nfo has been read.
films = wait("the titles", lambda: (lambda d: d if len(d) == 12 and not any(n.endswith(")") for n in d) else None)({f["Name"]: f["Id"] for f in admin.items("Movie")}), 120)
print("films:", ", ".join(films))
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
expect("the missing episode, and none invented in a series numbered straight through", list(gaps) == ["Breaking Bad"] and gaps["Breaking Bad"].startswith("S01: E03"), str(gaps)[:200])


def setting(plugin, **what):
    """Changes some settings of a plugin."""
    path = f"/Plugins/{IDS[plugin]}/Configuration"
    call("POST", path, call("GET", path) | what)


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
noise = found.get("Not A Video (2006).mkv", {})
if "unreadable" in noise:
    fake = os.path.join(MEDIA, "movies", "Not A Video (2006)", "Not A Video (2006).mkv")
    bytes_before = md5(fake)
    call("POST", "/HealthCheck/Fix", {"Ids": [noise["unreadable"]["Id"]], "Rewrite": True})
    job = wait("the fix", lambda: (lambda j: j if j and not j["Running"] and j["Kind"] == "fix" else None)(call("GET", "/HealthCheck/Job")), 180)
    expect("bytes that only look like a video aren't rewritten as one", job["Results"][0]["Status"] == "failed" and job["Results"][0]["Code"] == "unreadable_still" and md5(fake) == bytes_before and not os.path.exists(fake + ".hc-backup"), json.dumps(job["Results"][0]))



def quick(excluded=()):
    """A quick scan with some libraries left out."""
    setting("Health Check", ExcludedLibraries=list(excluded))
    was = call("GET", "/HealthCheck/Summary")["Quick"]["Started"]
    call("POST", "/HealthCheck/Scan/quick")
    wait("the quick scan", lambda: (lambda q: q["Started"] != was and q.get("Finished"))(call("GET", "/HealthCheck/Summary")["Quick"]), 300)


silent = found["Silent By Mistake (2003).mkv"]
call("POST", f"/HealthCheck/Issues/{silent['no_audio']['Id']}/Ignore?ignored=true")
expect("several problems are ignored in one go, and counted", call("POST", "/HealthCheck/Ignore", {"Ids": [silent["no_audio"]["Id"], silent["metadata_missing"]["Id"], 999999], "Ignored": True}) == 2)
quick([silent["no_audio"]["LibraryId"]])
expect("a library left out isn't counted", call("GET", "/HealthCheck/Summary")["Counts"]["error"] == 0, str(call("GET", "/HealthCheck/Summary")["Counts"]))
quick([])
expect("back in, what was ignored still is", {i["Kind"] for i in call("GET", "/HealthCheck/Issues?ignored=true") if i["Ignored"]} == {"no_audio", "metadata_missing"})
found = {}
for i in call("GET", "/HealthCheck/Issues"):
    found.setdefault(os.path.basename(i["Path"]), {})[i["Kind"]] = i

# A disk that isn't connected: its folder is there, but empty
setting("Health Check", WebhookUrl=INBOX, WebhookMinSeverity="info")
listed = lambda **k: {(i["Kind"], os.path.basename(i["Path"])) for i in call("GET", "/HealthCheck/Issues?ignored=true") if all(i.get(a) == b for a, b in k.items())}
before, disk = listed(), os.path.join(MEDIA, "movies")
os.rename(disk, disk + "-away")
os.mkdir(disk)
quick()
away = [i for i in call("GET", "/HealthCheck/Issues") if i["Kind"] == "folder_offline"]
expect("a disk that isn't connected is one problem, with how many titles", len(away) == 1 and away[0]["Path"] == "/media/movies" and away[0]["Detail"] == "12", str([(i["Path"], i["Detail"]) for i in away]))
expect("no title on it is called missing", not listed(Kind="file_missing"), str(listed(Kind="file_missing")))
news = Inbox.take()
print("notification:", news)
expect("the notification says it once and in plain words", len(news) == 1 and len(news[0]["newIssues"]) == 1 and "is the disk connected" in news[0]["text"] and "folder_offline" not in news[0]["text"], str(news)[:300])
# The channels: each on its own, Telegram too, with nothing secret in what comes back
channels = {"Language": "it", "NtfyServer": INBOX, "NtfyTopic": "reef", "TelegramBotToken": "123456:AAsecret", "TelegramChatId": "1"}
tried = call("POST", "/HealthCheck/Webhook/Test", channels)
expect("a channel that doesn't work is named, without its secret, and doesn't stop the others", tried["Ok"] is False and "Telegram" in tried["Message"] and "AAsecret" not in tried["Message"] and [n.get("topic") for n in Inbox.take()] == ["reef"], str(tried))
expect("no channel, no message", call("POST", "/HealthCheck/Webhook/Test", {}) == {"Ok": False, "Message": "not_set"})
os.rmdir(disk)
os.rename(disk + "-away", disk)
quick()
expect("connected again, everything is as before, ignored problems included", listed() == before and {i["Kind"] for i in call("GET", "/HealthCheck/Issues?ignored=true") if i["Ignored"]} == {"no_audio", "metadata_missing"}, str(listed() ^ before))
expect("and it isn't news", Inbox.take(4) == [])
lost = os.path.join(disk, "Paper Moons (2008)", "Paper Moons (2008).mkv")
os.rename(lost, lost + ".aside")
setting("Health Check", NtfyServer=INBOX, NtfyTopic="reef", DiscordWebhook=NOBODY)
quick()
time.sleep(2)
both = Inbox.take()
news = [n for n in both if "text" in n]
note = next((n for n in both if n.get("topic") == "reef"), {})
expect("a channel and the webhook for automations work together", note.get("title") == "Health Check: 1 new problem" and "Quick scan: 1 error." in note.get("message", "") and "Paper Moons" in note["message"], str(note))
setting("Health Check", NtfyTopic="")
expect("one file gone is still a missing file, said in plain words", listed(Kind="file_missing") == {("file_missing", "Paper Moons (2008).mkv")} and len(news) == 1 and re.search(r"Paper Moons[^\n]*: file missing", news[0]["text"]), str(news)[:300])
os.rename(lost + ".aside", lost)
quick()
expect("until it is back", not listed(Kind="file_missing") and Inbox.take(4) == [])
lost = os.path.join(disk, "Silent By Mistake (2003)", "Silent By Mistake (2003).mkv")
os.rename(lost, lost + ".aside")
quick()
Inbox.take(8)
setting("Health Check", DiscordWebhook=INBOX)
quick()
late = [n["content"] for n in Inbox.take(8) if "content" in n]
expect("a channel that didn't answer hears it with the next scan, without what is fixed meanwhile", len(late) == 1 and "Silent By Mistake" in late[0] and "Paper Moons" not in late[0], str(late))
quick()
expect("and only once", Inbox.take(4) == [])
os.rename(lost + ".aside", lost)
setting("Health Check", DiscordWebhook="")
quick()
expect("what was ignored about a file is still ignored when it comes back", {k for k, _ in listed(Ignored=True)} == {"no_audio", "metadata_missing"} and Inbox.take(4) == [], str(listed(Ignored=True)))

# A file the disk couldn't give for a moment: not "unreadable" forever, though its size and date never change
lost = os.path.join(disk, "Paper Moons (2008)", "Paper Moons (2008).mkv")
fine, was = open(lost, "rb").read(), os.stat(lost)
open(lost, "wb").write(b"\0" * len(fine))
os.utime(lost, ns=(was.st_atime_ns, was.st_mtime_ns + 60 * 10**9))
quick()
unread = listed(Kind="unreadable")
open(lost, "wb").write(fine)
os.utime(lost, ns=(was.st_atime_ns, was.st_mtime_ns + 60 * 10**9))
quick()
expect("a file that couldn't be read once is tried again", ("unreadable", "Paper Moons (2008).mkv") in unread and ("unreadable", "Paper Moons (2008).mkv") not in listed(), str(unread))
os.utime(lost, ns=(was.st_atime_ns, was.st_mtime_ns))
quick()
Inbox.take(4)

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

# What it fixes by itself is no news: here, a subtitle not written in UTF-8
words = "1\n00:00:01,000 --> 00:00:03,000\nPerch\u00e9 non pi\u00f9 gi\u00e0?\n\n2\n00:00:04,000 --> 00:00:06,000\n\u00c8 cos\u00ec, la citt\u00e0 \u00e8 l\u00e0.\n"
side = os.path.join(MEDIA, "movies", "The Red Lantern (2001)", "The Red Lantern (2001).it.srt")
with open(side, "w", encoding="cp1252") as f:
    f.write(words)
# and two in alphabets of their own, which only their language tells: read as Western or Cyrillic they'd be nonsense
alphabets = {"el": ("cp1253", "\u0394\u03b5\u03bd \u03be\u03ad\u03c1\u03c9 \u03c4\u03b9 \u03bd\u03b1 \u03ba\u03ac\u03bd\u03c9, \u03c0\u03ac\u03bc\u03b5 \u03b1\u03c0\u03cc \u03b5\u03b4\u03ce \u03b1\u03bc\u03ad\u03c3\u03c9\u03c2."), "pl": ("cp1250", "Mo\u017ce p\u00f3\u017aniej, jeste\u015bmy ju\u017c \u0142adnie zm\u0119czeni.")}
foreign = {l: os.path.join(MEDIA, "movies", "Quiet Harbour (2004)", f"Quiet Harbour (2004).{l}.srt") for l in alphabets}
for l, (page, said) in alphabets.items():
    with open(foreign[l], "w", encoding=page) as f:
        f.write(f"1\n00:00:01,000 --> 00:00:03,000\n{said}\n")
# A film with a second version beside it, that can't be read: Jellyfin shows one film, but the files are two
second = os.path.join(MEDIA, "movies", "A Winter Map (2015)", "A Winter Map (2015) - 4K.mkv")
with open(second, "wb") as f:
    f.write(os.urandom(300_000))
call("POST", "/Library/Refresh")
outside_subs = lambda title: sum(bool(x.get("IsExternal")) for f in admin.items("Movie", "MediaStreams") if f["Name"] == title for x in f["MediaStreams"])
wait("Jellyfin to see the subtitles", lambda: outside_subs("The Red Lantern") == 1 and outside_subs("Quiet Harbour") == 2, 120)
versions = lambda: [m["Path"] for f in admin.items("Movie", "MediaSources,Path") if f["Name"] == "A Winter Map" for m in f["MediaSources"]]
wait("Jellyfin to see the second version", lambda: len(versions()) == 2, 120)
setting("Health Check", AutoFixKinds=["subtitle_encoding", "subtitle_garbled"])
Inbox.got.clear()
quick()
news = Inbox.take(6)
expect("a problem it fixes by itself is fixed", open(side, "rb").read().decode("utf-8-sig", "replace").replace("\r\n", "\n").strip() == words.strip() and not listed(Kind="subtitle_encoding"), repr(open(side, "rb").read())[:200])
read = {l: open(foreign[l], "rb").read().decode("utf-8", "replace") for l in foreign}
expect("each in the alphabet of its language", all(alphabets[l][1] in read[l] for l in read), str({l: t[-80:] for l, t in read.items()}))
two = [i for i in call("GET", "/HealthCheck/Issues?ignored=true") if "A Winter Map" in i["Path"]]
expect("the second version of a film is checked too, and isn't a duplicate", {i["Kind"] for i in two if i["Path"].endswith("4K.mkv")} == {"unreadable"} and not any(i["Kind"] == "duplicate" for i in two), str([(i["Kind"], i["Path"]) for i in two]))
setting("Health Check", WantedSubtitles=["el"], WebhookMinSeverity="error")
quick()
greek = {i["Name"].split(" (")[0] for i in call("GET", "/HealthCheck/Issues") if i["Kind"] == "no_subtitles"}
expect("a film with Greek subtitles beside it has them, whatever Jellyfin calls the language", "Quiet Harbour" not in greek and "Paper Moons" in greek, str(sorted(greek)))
setting("Health Check", WantedSubtitles=[], WebhookMinSeverity="info")
os.remove(second)
for l in foreign:
    for f in (foreign[l], foreign[l] + ".hc-backup"):
        os.remove(f)
call("POST", "/Library/Refresh")
wait("the film to be one again", lambda: len(versions()) == 1 and outside_subs("Quiet Harbour") == 0, 120)
expect("and nobody is told about it", not any("Red Lantern" in n["text"] for n in news), str(news)[:300])
setting("Health Check", AutoFixKinds=[])

# Titles without subtitles in the language wanted, and Scribe to make them
setting("Health Check", WantedSubtitles=["it"], WebhookUrl="")
quick()
bare = {os.path.basename(i["Path"]): i for i in call("GET", "/HealthCheck/Issues") if i["Kind"] == "no_subtitles"}
expect("titles without Italian subtitles are listed", "Glass Orchard (2018).mkv" in bare and "Not A Video (2006).mkv" not in bare, str(len(bare)))
call("POST", "/HealthCheck/Fix", {"Ids": [bare["Glass Orchard (2018).mkv"]["Id"]]})
job = wait("the request to Scribe", lambda: (lambda j: j if j and not j["Running"] and j["Kind"] == "fix" else None)(call("GET", "/HealthCheck/Job")), 60)
expect("Scribe is found, and says it has no engine yet", job["Results"][0]["Code"] == "scribe_not_ready", json.dumps(job["Results"][0]))
setting("Health Check", WantedSubtitles=[])
quick()
expect("without a language wanted, the list is empty", not listed(Kind="no_subtitles"))

# A deep scan stands still while someone watches
live = lambda: call("GET", "/HealthCheck/Status").get("Live") or {}
watching = {"ItemId": films["Northern Lights"], "MediaSourceId": films["Northern Lights"], "PlaySessionId": "reef", "CanSeek": True, "PositionTicks": 0, "PlayMethod": "DirectPlay"}
setting("Health Check", DeepOnlyNewOrChanged=False)
anna.call("POST", "/Sessions/Playing", watching)
call("POST", "/HealthCheck/Scan/deep")
wait("the deep scan to wait", lambda: live().get("Waiting"), 60)
time.sleep(12)
still = live()
expect("a deep scan waits while someone watches", still.get("Waiting") is True and still.get("Done") == 0, json.dumps(still))
expect("and the wait doesn't count in the time left", still.get("Worked", 99) < 6, str(still.get("Worked")))
anna.call("POST", "/Sessions/Playing/Stopped", watching)
anna.call("DELETE", f"/UserPlayedItems/{films['Northern Lights']}")
wait("the deep scan to end", lambda: (lambda x: x if x["Deep"] == "idle" and not x.get("Live") else None)(call("GET", "/HealthCheck/Status")), 240)
expect("and goes on when they stop", call("GET", "/HealthCheck/Summary")["Deep"].get("Finished") is not None, str(call("GET", "/HealthCheck/Summary")["Deep"]))

# ---- Scribe: a series asked together is one message, when the last episode is done
print("\n== Scribe")
tried = call("POST", "/Scribe/Notify/Test", {"Language": "it", "NtfyServer": INBOX, "NtfyTopic": "reef"})
expect("Scribe's test message arrives", tried["Ok"] is True and "Scribe" in str(Inbox.take()), str(tried))
setting("Scribe", NtfyServer=INBOX, NtfyTopic="reef", Language="en")
serial = next(e["SeriesId"] for e in admin.items("Episode") if e["SeriesName"] == "Breaking Bad")
call("POST", "/Scribe/Queue", {"ItemId": serial, "Force": False, "Mode": "make", "Languages": ["it"]})
news = Inbox.take(60)
time.sleep(5)
news += Inbox.take(3)
expect("three episodes that can't be made are one message, with the reason", len(news) == 1 and news[0]["title"] == "Scribe: subtitles not made" and news[0]["message"].startswith("• Breaking Bad, 3 episodes: not made, ") and "press \"Install\"" in news[0]["message"], str(news))

# The same film asked twice while the channel doesn't work: two films' lines, not "2 episodes"
history = lambda: len(call("GET", "/Scribe/Status")["History"])
setting("Scribe", NtfyServer=NOBODY)
for _ in range(2):
    had = history()
    call("POST", "/Scribe/Queue", {"ItemId": films["Glass Orchard"], "Force": False, "Mode": "make", "Languages": ["it"]})
    wait("the job", lambda: history() > had, 60)
time.sleep(3)
setting("Scribe", NtfyServer=INBOX)
call("POST", "/Scribe/Queue", {"ItemId": serial, "Force": False, "Mode": "make", "Languages": ["it"]})
news = Inbox.take(60)
time.sleep(5)
lines = "\n".join(n["message"] for n in news + Inbox.take(3)).split("\n")
expect("what couldn't be sent goes with the next message, a film is never episodes", sum("Glass Orchard" in x for x in lines) == 2 and sum(x.startswith("• Breaking Bad, 3 episodes: not made, ") for x in lines) == 1 and len(lines) == 3, str(lines))
setting("Scribe", NtfyTopic="")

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
expect("one that isn't there isn't there", admin.raw("GET", "/SeriesRadar/Series/" + "0" * 32)[0] == 404)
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


setting("Series Radar", NtfyServer=INBOX, NtfyTopic="reef")
tried = call("POST", "/SeriesRadar/Notify/Test", {"Language": "it", "NtfyServer": INBOX, "NtfyTopic": "reef"})
news = Inbox.take()
expect("a test notification arrives", tried["Ok"] is True and len(news) == 1 and news[0]["topic"] == "reef" and "Messaggio di prova" in news[0]["message"], str(news))
expect("without a channel it says so", call("POST", "/SeriesRadar/Notify/Test", {"Language": "it"}) == {"Ok": False, "Message": "not_set"})

for n in (5, 6):
    shutil.copy(os.path.join(MEDIA, "shows", "Zqxw Straight Numbers (2012)", "Season 02", "Zqxw Straight Numbers S02E04.mkv"), os.path.join(MEDIA, "shows", "Zqxw Straight Numbers (2012)", "Season 02", f"Zqxw Straight Numbers S02E{n:02}.mkv"))
call("POST", "/Library/Refresh")
wait("the added episodes", lambda: len(admin.items("Episode")) == 9, 180)
item = call("GET", f"/Items/{odd['SeriesId']}?userId={admin.user}")
item["ProviderIds"] = {"Tvdb": "78874"}
call("POST", f"/Items/{odd['SeriesId']}", item)
now = update()["odd"]
expect("episodes TVmaze doesn't have: it says the numbering is different", now.get("OddNumbers") == 4, str(now.get("OddNumbers")))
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


# Added episodes stop being missing without another update, and what changed on TVmaze is told once. These series have
# their metadata locked (by their .nfo), and Jellyfin gives no number to the episodes added to them.
expect("no news at the first updates", Inbox.take(2) == [])
call("POST", f"/SeriesRadar/Series/{show['SeriesId']}/Follow", {"Follow": 1, "FromSeason": 1, "SeasonsOnly": False})
one = lambda: call("GET", f"/SeriesRadar/Series/{show['SeriesId']}")
was, last = one(), call("GET", "/SeriesRadar/Summary")["LastRun"]
season = os.path.join(MEDIA, "shows", "Breaking Bad (2008)", "Season 01")
shutil.copy(os.path.join(season, "Breaking Bad S01E02.mkv"), os.path.join(season, "Breaking Bad S01E03.mkv"))
call("POST", "/Library/Refresh")
wait("the added episode in Jellyfin", lambda: len(admin.items("Episode")) == 10, 180)
wait("the radar to see the new episode", lambda: one()["Owned"] == 4, 200)
now = one()
expect("an episode just added isn't missing any more, without an update", was["Missing"].startswith("S01: E03, E05") and now["Missing"].startswith("S01: E05") and now["MissingCount"] == was["MissingCount"] - 1 and call("GET", "/SeriesRadar/Summary")["LastRun"] == last, f'{was["Missing"][:20]} -> {now["Missing"][:20]}')
quick()
gaps = {i["Name"]: i["Detail"] for i in call("GET", "/HealthCheck/Issues") if i["Kind"] == "missing_episodes"}
expect("Health Check lists the same missing episodes as Series Radar", gaps.get("Breaking Bad") == now["Missing"], str(gaps)[:200])
file = os.path.join(os.path.dirname(MEDIA.rstrip("/")), "config", "data", "seriesradar", "seriesradar.db")


def running_again():
    """As if the series was still running at the last update."""
    with sqlite3.connect(file, timeout=30) as db:
        row = json.loads(db.execute("SELECT analysis FROM series WHERE tvmaze_id = 169").fetchone()[0])
        row["Told"]["Ended"] = False
        db.execute("UPDATE series SET analysis = ? WHERE tvmaze_id = 169", (json.dumps(row),))
    db.close()


running_again()
update()
news = Inbox.take()
expect("a series that ends is told, by name", len(news) == 1 and "Breaking Bad" in news[0]["message"] and "ended" in news[0]["message"], str(news))
update()
expect("once", Inbox.take(4) == [])
setting("Series Radar", DiscordWebhook=NOBODY)
running_again()
update()
expect("a channel that doesn't work doesn't stop the other", [n.get("topic") for n in Inbox.take()] == ["reef"])
update()
expect("nor make it say the same again", Inbox.take(4) == [])
setting("Series Radar", DiscordWebhook=INBOX)
update()
news = Inbox.take()
expect("and gets its news when it works again", len(news) == 1 and "Breaking Bad" in news[0].get("content", ""), str(news))
setting("Series Radar", DiscordWebhook="")

folders = {f["Name"]: f["ItemId"] for f in call("GET", "/Library/VirtualFolders")}
limit(anna, EnableAllFolders=False, EnabledFolders=[folders["Films"]])
expect("but only those they can see in Jellyfin", anna.call("GET", "/SeriesRadar/Series") == [] and anna.raw("GET", f"/SeriesRadar/Series/{show['SeriesId']}")[0] == 404)
with sqlite3.connect(file, timeout=30) as db:
    # An episode out tomorrow, with a title too long for one line of a calendar and letters of two, three and four bytes.
    row = json.loads(db.execute("SELECT analysis FROM series WHERE tvmaze_id = 169").fetchone()[0])
    title = "Perch\u00e9 \u65b0\u3057\u3044 \U0001f3ac " * 9
    row["Grid"][-1]["Eps"][-1].update({"D": (datetime.datetime.now(datetime.timezone.utc) + datetime.timedelta(days=1)).isoformat(), "S": "future", "T": title.strip()})
    db.execute("UPDATE series SET analysis = ? WHERE tvmaze_id = 169", (json.dumps(row),))
db.close()
calendar, hers = call("GET", "/SeriesRadar/Ics")["Path"], anna.call("GET", "/SeriesRadar/Ics")["Path"]
status, ics = Server(BASE).raw("GET", "/" + calendar)
expect("the calendar opens with its secret address", status == 200 and ics.startswith(b"BEGIN:VCALENDAR"), str(status))
folded = ics.split(b"\r\n")
expect("and is written as calendars want", max(map(len, folded)) <= 75 and title.strip() in ics.replace(b"\r\n ", b"").decode("utf-8"), str(max(map(len, folded))))
nothing = Server(BASE).raw("GET", "/" + hers)
limit(anna, EnableAllFolders=True)
full = Server(BASE).raw("GET", "/" + hers)
expect("each profile has its own address, with only what they see in Jellyfin", hers != calendar and nothing[0] == full[0] == 200 and b"Breaking Bad" not in nothing[1] and b"Breaking Bad" in full[1] and b"Breaking Bad" in ics, f"{nothing[0]} {full[0]}")
forged = hers.replace(anna.user.replace("-", ""), admin.user.replace("-", ""))
call("POST", radar, call("GET", radar) | {"AllowedUserIds": []})
expect("it can't be made up for someone else, and ends when they are disabled", forged != hers and Server(BASE).raw("GET", "/" + forged)[0] == 404 and Server(BASE).raw("GET", "/" + hers)[0] == 404)
call("POST", radar, call("GET", radar) | {"AllowedUserIds": [anna.user]})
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

call("POST", f"/PopcornMatch/Sessions/{code}/End", headers=host)

# Titles nobody in the session has watched, the ones everybody refused, and the evenings that are over
new = lambda **k: call("POST", "/PopcornMatch/Sessions", {"Mode": "group", "ItemType": "Movie", "UnwatchedOnly": True} | k, headers=host)["Code"]
key = lambda i: i.replace("-", "").lower()
inplay = lambda who, h: {key(c["Card"]["Id"]) for c in who.call("GET", f"/PopcornMatch/Sessions/{code}/Deck", headers=h)}
past = lambda who: call("GET", "/PopcornMatch/Evenings") if who is admin else who.call("GET", "/PopcornMatch/Evenings")
evenings = past(anna)
expect("a closed evening keeps its match for who was there", len(evenings) == 1 and [key(t["Id"]) for t in evenings[0]["Titles"]] == [key(yes)] and "Luca" in evenings[0]["Names"], json.dumps(evenings)[:300])
call("DELETE", f"/PopcornMatch/Evenings/{evenings[0]['Id']}")
expect("taken off one list, it stays on the others", past(admin) == [] and len(past(anna)) == 1)
seen = films["A Winter Map"]
anna.call("POST", f"/UserPlayedItems/{seen}")
code = new()
expect("the deck starts with what the host hasn't watched", key(seen) in inplay(admin, host) and len(inplay(admin, host)) == 12)
anna.call("POST", f"/PopcornMatch/Sessions/{code}/Join", headers=friend)
expect("what someone who joins has watched leaves the deck for everybody", key(seen) not in inplay(admin, host) and inplay(admin, host) == inplay(anna, friend) and len(inplay(anna, friend)) == 11, str(len(inplay(admin, host))))
told = [e for e in call("GET", f"/PopcornMatch/Sessions/{code}?since=0", headers=host)["Events"] if e["Type"] == "titles"]
expect("and the others are told why", [e["Message"] for e in told] == ["seen"], str(told))
unwanted = films["Quiet Harbour"]
for who, h in ((admin, host), (anna, friend)):
    who.call("POST", f"/PopcornMatch/Sessions/{code}/Vote", {"ItemId": unwanted, "Kind": "nope"}, headers=h)
call("POST", f"/PopcornMatch/Sessions/{code}/End", headers=host)
expect("an evening without matches leaves nothing", past(admin) == [])
anna.call("DELETE", f"/UserPlayedItems/{seen}")
code = new()
expect("a title everybody refused isn't dealt again", key(unwanted) not in inplay(admin, host) and len(inplay(admin, host)) == 11, str(len(inplay(admin, host))))
call("POST", f"/PopcornMatch/Sessions/{code}/End", headers=host)
setting("Popcorn Match", SkipRefusedDays=0)
code = new()
expect("unless the settings say it can come back", len(inplay(admin, host)) == 12)
call("POST", f"/PopcornMatch/Sessions/{code}/End", headers=host)

# A child with parental control comes into a session of grown-ups
call("POST", "/Users/New", {"Name": "leo", "Password": "leo-e2e"})
leo = Server(BASE, "leo-tablet").sign_in("leo", "leo-e2e")
limit(leo, BlockedTags=["grownups"])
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
expect("no playlist until someone asks for it", call("GET", f"/Plugins/{IDS[NEXT]}/Configuration")["UpdatePlaylist"] is False)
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

    # "Not interested" under a title: it asks first, then that title doesn't come back, until it is undone
    links = {}
    for address in (htmllib.unescape(a) for a in re.findall(r'href="([^"]*/WhatsNext/Feedback[^"]*)"', html)):
        links.setdefault(re.search(r"item=(\w+)", address).group(1), {})[re.search(r"what=(\w+)", address).group(1)] = address.replace(BASE, "")
    expect("each title in the email has its two answers", len(links) >= 3 and all(set(x) == {"no", "seen"} for x in links.values()), str(len(links)))
    # One with a genre of its own if there is: among the many dramas, all alike, the occasion below may take others
    genres = {"Paper Moons": "Comedy", "The Long Way Down": "Thriller", "Northern Lights": "Adventure", "A Winter Map": "Adventure", "Glass Orchard": "Science Fiction", "The Ninth Bell": "Mystery"}
    title = min((t for t in fresh if films[t] in links and t in html), key=lambda t: t not in genres)
    mine, stranger = links[films[title]], Server(BASE)
    suggested = lambda: title in admin.raw("GET", f"/WhatsNext/Preview/{admin.user}")[1].decode("utf-8")
    status, body = stranger.raw("GET", mine["no"])
    expect("opening the link only asks", status == 200 and title in body.decode() and suggested())
    forged = mine["no"].replace(films[title], next(f for f in links if f != films[title]))
    expect("a link changed by hand does nothing", b"not valid" in stranger.raw("POST", forged)[1])
    done = stranger.raw("POST", mine["no"])[1].decode()
    expect("confirmed, the title isn't suggested any more", "won't be suggested" in htmllib.unescape(done) and not suggested())
    # Nor in the section for an occasion, which takes its titles by genre whatever was suggested before
    genre = genres.get(title, "Drama")
    occasion = lambda which: setting(NEXT, CustomOccasions=[{"Name": "Reef week", "Enabled": True, "FromMonth": 1, "FromDay": 1, "ToMonth": 12, "ToDay": 31, "Source": "Genre", "Value": which, "Intro": ""}])
    page = lambda: htmllib.unescape(admin.raw("GET", f"/WhatsNext/Preview/{admin.user}")[1].decode("utf-8"))
    occasion("Drama")
    seen = page()
    occasion(genre)
    expect("not even for an occasion", "Reef week" in seen and not suggested(), f"{title}, {genre}")
    stranger.raw("POST", mine["seen"])
    now = page()
    expect("already seen: for an occasion it is one to see again", title in now and "Worth a rewatch" in now, title)
    setting(NEXT, CustomOccasions=[])
    again = htmllib.unescape(re.search(r'action="([^"]+)"', done).group(1))
    stranger.raw("POST", "/WhatsNext/" + again)
    expect("and undone, it can be again", suggested())

# With a fixed number of days of history the month before is summed up once, in the first email of a month
month = datetime.datetime.now(datetime.timezone.utc).replace(day=1, hour=12) - datetime.timedelta(days=10)
call("POST", f"/UserPlayedItems/{films['Paper Moons']}?datePlayed={month:%Y-%m-%dT%H:%M:%SZ}")
memory = os.path.join(os.path.dirname(MEDIA.rstrip("/")), "config", "plugins", "configurations", "WhatsNext", "state.json")
remembered = lambda: json.load(open(memory, encoding="utf-8")) if os.path.exists(memory) else {}
wait("the first look at the schedule", lambda: remembered().get("ScheduleKey"), 240)
setting(NEXT, AutoHistory=False, DaysBack=60, Stats="Monthly", YearInReview=False)
summed = {}
for when, back in (("this month", datetime.timedelta(minutes=1)), ("last month", datetime.timedelta(days=32))):
    json.dump(remembered() | {"LastSentUtc": (datetime.datetime.now(datetime.timezone.utc) - back).strftime("%Y-%m-%dT%H:%M:%SZ")}, open(memory, "w", encoding="utf-8"))
    summed[when] = f"Your {month:%B} in numbers" in htmllib.unescape(admin.raw("GET", f"/WhatsNext/Preview/{admin.user}")[1].decode("utf-8"))
expect("the month in numbers comes once, also with a fixed number of days of history", summed == {"this month": False, "last month": True}, str(summed))
setting(NEXT, AutoHistory=True, DaysBack=7, YearInReview=True)
json.dump({k: v for k, v in remembered().items() if k != "LastSentUtc"}, open(memory, "w", encoding="utf-8"))
call("DELETE", f"/UserPlayedItems/{films['Paper Moons']}")

# Port 465: encrypted from the start, with a password
safe = SafeMailbox(("0.0.0.0", 465), Mailbox.Handler)
threading.Thread(target=safe.serve_forever, daemon=True).start()
Mailbox.mails.clear()
config = call("GET", f"/Plugins/{IDS[NEXT]}/Configuration")
call("POST", f"/Plugins/{IDS[NEXT]}/Configuration", config | {"SmtpPort": 465, "SmtpUseTls": True, "SmtpUser": "reef", "SmtpPassword": "p\u00e0ss",
     "Recipients": [{"UserId": admin.user, "Email": "reef@example.test", "Enabled": True}]})
sent = admin.raw("POST", f"/WhatsNext/Send/{admin.user}")
expect("an email leaves on port 465 too", sent[0] == 200 and len(Mailbox.mails) == 1 and SafeMailbox.accounts == [["reef", "p\u00e0ss"]], f"{sent[1][:300]} {SafeMailbox.accounts}")
if Mailbox.mails:
    mail = email.message_from_bytes(Mailbox.mails[0][1], policy=email.policy.default)
    whole = mail.get_body(("html",)).get_content()
    expect("whole: subject, films, way out, nothing of ours left inside", bool(mail["Subject"]) and "</html>" in whole and mail["List-Unsubscribe"] and not mail["X-Receiver"] and sum(t in whole for t in fresh) >= 3, str(mail["Subject"]))
config = config | {"SmtpPort": 2525, "SmtpUseTls": False}
Mailbox.mails.clear()

# One address in two doesn't work the first time: who got the email doesn't get it twice, the other gets it later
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
expect("no file of its own is left half written", not [f for f in os.listdir(os.path.dirname(memory)) if f.endswith(".tmp") or f.startswith("outgoing")], str(os.listdir(os.path.dirname(memory))))
expect("then it is over", remembered().get("PendingDueUtc") is None and remembered().get("LastSentUtc") is not None, str(remembered()))

# One channel in two doesn't work: only that one gets it later, with the same titles
config = call("GET", f"/Plugins/{IDS[NEXT]}/Configuration") | {"NtfyEnabled": True, "NtfyServer": NOBODY, "Recipients": [{"UserId": admin.user, "Email": "reef@example.test", "NtfyTopic": "reef", "Enabled": True}]}
call("POST", f"/Plugins/{IDS[NEXT]}/Configuration", config)
time.sleep(5)
json.dump(remembered() | {"PendingDueUtc": due, "DoneFor": [], "DoneChannels": [], "Attempts": 1}, open(memory, "w", encoding="utf-8"))
got = send()
said = [t for t in fresh if t in email.message_from_bytes(Mailbox.mails[0][1], policy=email.policy.default).get_body(("plain",)).get_content()] if Mailbox.mails else []
expect("an email that arrives isn't enough when the other channel doesn't work", got == ["reef"] and remembered().get("DoneChannels") == [f"{admin.user}|Email"] and remembered().get("PendingDueUtc") is not None, str(remembered()))
call("POST", f"/Plugins/{IDS[NEXT]}/Configuration", config | {"NtfyServer": INBOX})
time.sleep(5)
Inbox.got.clear()
got = send()
news = Inbox.take()
expect("the next try is only for that channel, with the same titles", got == [] and len(news) == 1 and said and [t for t in fresh if t in news[0]["message"]] == said, f"{said} / {str(news)[:400]}")
expect("then it is over too", remembered().get("PendingDueUtc") is None and remembered().get("DoneChannels") == [], str(remembered()))

# The day or the hour changed a little after a send: the next one is on time all the same
now = datetime.datetime.now(datetime.timezone.utc)
if now.minute > 55:
    time.sleep(360)
    now = datetime.datetime.now(datetime.timezone.utc)
config = config | {"NtfyServer": INBOX, "Frequency": "Weekly", "SendDay": now.strftime("%A"), "SendHour": now.hour}
call("POST", f"/Plugins/{IDS[NEXT]}/Configuration", config)
wait("the new schedule", lambda: remembered().get("ScheduleKey") == f"Weekly|{now:%A}|{now.hour}", 30)
time.sleep(5)  # on the plugin's own default (Fridays at 9) nothing changes to wait for, and it may still be writing its file
stamp = lambda t: t.strftime("%Y-%m-%dT%H:%M:%SZ")
json.dump(remembered() | {"LastDueUtc": stamp(now - datetime.timedelta(days=7)), "LastAttemptUtc": stamp(now - datetime.timedelta(minutes=10))}, open(memory, "w", encoding="utf-8"))
Inbox.got.clear()
call("POST", f"/Plugins/{IDS[NEXT]}/Configuration", config)
news = Inbox.take(60)
expect("a send on time isn't put off because another went out a little before", len(news) == 1 and wait("its end", lambda: remembered().get("PendingDueUtc") is None, 30) is not None, str(remembered()))

# A user deleted from Jellyfin: nothing about them stays behind
root = os.path.join(os.path.dirname(MEDIA.rstrip("/")), "config", "plugins")
kept = lambda: sorted({os.path.basename(f) for d, _, fs in os.walk(root) for f in (os.path.join(d, x) for x in fs) if f.endswith((".json", ".xml")) and os.path.basename(f) in ("taste.json", "evenings.json", "history.json", "playlists.json", "feedback.json", "Jellyfin.Plugin.WhatsNext.xml") and anna.user in open(f, encoding="utf-8").read().replace("-", "")})
call("POST", f"/Plugins/{IDS[NEXT]}/Configuration", config | {"Recipients": [{"UserId": who.user, "Email": f"{name}@example.test", "Enabled": True} for who, name in ((admin, "reef"), (anna, "anna"))]})
time.sleep(2)
had = kept()
call("DELETE", f"/Users/{anna.user}")
time.sleep(3)
expect("before, something was remembered of them", {"taste.json", "evenings.json", "history.json"} <= set(had), str(had))
expect("after, nothing", kept() == [], str(kept()))
expect("and the others keep theirs", [r["UserId"] for r in call("GET", f"/Plugins/{IDS[NEXT]}/Configuration")["Recipients"]] == [admin.user])

# ---- Series Radar once more, last because the library goes: removed and added again, what was chosen is still there
print("\n== Series Radar, a library removed and added again")
call("POST", f"/SeriesRadar/Series/{show['SeriesId']}/Follow", {"Follow": 0, "FromSeason": 3, "SeasonsOnly": True})
call("DELETE", "/Library/VirtualFolders?name=Shows&refreshLibrary=true")
wait("the series gone from the radar", lambda: call("GET", "/SeriesRadar/Series") == [], 240)
call("POST", "/Library/VirtualFolders?name=Shows&collectionType=tvshows&refreshLibrary=true", {"LibraryOptions": {"EnableRealtimeMonitor": False, "PathInfos": [{"Path": "/media/shows"}]}})
back = wait("the series back", lambda: next((s for s in call("GET", "/SeriesRadar/Series") if "Breaking Bad" in s["Name"]), None), 240)
expect("a library removed and added again: what was chosen for its series is still there", [back.get(k) for k in ("Follow", "FromSeason", "SeasonsOnly")] == [0, 3, True], str([back.get(k) for k in ("Follow", "FromSeason", "SeasonsOnly")]))
wait("both series back", lambda: len(call("GET", "/SeriesRadar/Series")) == 2, 240)
with sqlite3.connect(file, timeout=30) as db:
    rows = db.execute("SELECT name, match, gone FROM series ORDER BY name").fetchall()
db.close()
expect("the one unlinked by hand too", [(m, g) for _, m, g in rows] == [("auto", None), ("unlinked", None)], str(rows))

# A second disk: the next season of the same series in another folder of the library. For Jellyfin it is one series, with
# an item inside for each folder; for the plugins too.
print("\n== a series on two disks")
call("POST", f"/SeriesRadar/Series/{back['SeriesId']}/Follow", {"Follow": 1, "FromSeason": 1, "SeasonsOnly": False})
disk, first = os.path.join(MEDIA, "shows-disk2", "Breaking Bad (2008)"), os.path.join(MEDIA, "shows", "Breaking Bad (2008)")
os.makedirs(os.path.join(disk, "Season 02"))
shutil.copy(os.path.join(first, "tvshow.nfo"), os.path.join(disk, "tvshow.nfo"))
shutil.copy(os.path.join(first, "Season 01", "Breaking Bad S01E02.mkv"), os.path.join(disk, "Season 02", "Breaking Bad S02E01.mkv"))
subprocess.run(["chmod", "-R", "a+rwX", os.path.dirname(disk)], check=True)
call("POST", "/Library/VirtualFolders/Paths?refreshLibrary=true", {"Name": "Shows", "PathInfo": {"Path": "/media/shows-disk2"}})
halves = wait("the season on the second disk", lambda: (lambda e: e if {x["ParentIndexNumber"] for x in e} == {1, 2} and len({x["SeriesId"] for x in e}) == 2 else None)([x for x in admin.items("Episode") if x["SeriesName"] == "Breaking Bad"]), 240)
own = {x["SeriesId"] for x in halves}
shown = [x["Id"] for x in admin.items("Series") if x["Name"] == "Breaking Bad"]
expect("Jellyfin shows one series, with two items inside", len(shown) == 1 and shown[0] in own, f"{shown} of {own}")
both = wait("the radar to put them together", lambda: (lambda l: l if len(l) == 1 and "S02: E02" in l[0]["Missing"] else None)([x for x in call("GET", "/SeriesRadar/Series") if x["Name"] == "Breaking Bad"]), 180)[0]
expect("Series Radar has it once, the one Jellyfin shows, with the episodes of both disks", both["SeriesId"] == shown[0] and "S01: E05" in both["Missing"] and both["TvmazeId"] == 169 and both["FromSeason"] == 1, json.dumps(both)[:300])
quick()
gaps = [(i["Name"], i["Detail"]) for i in call("GET", "/HealthCheck/Issues?ignored=true") if i["Kind"] == "missing_episodes"]
expect("and so does Health Check, with the same episodes missing", gaps == [("Breaking Bad", both["Missing"])], str(gaps)[:300])
call("POST", f"/UserPlayedItems/{next(x['Id'] for x in halves if x['ParentIndexNumber'] == 2)}?userId={admin.user}")
asked = call("POST", "/Scribe/Queue", {"ItemId": shown[0], "Mode": "web", "Languages": ["fi"]})["Added"]
expect("Scribe takes the episodes of both", asked == len(halves), f"{asked} of {len(halves)}")

# The same film in two libraries (HD and 4K): two titles for Jellyfin, one for who chooses what to watch. And a saga whose
# films have nothing in common in their names.
print("\n== a film in two libraries, a saga")
# Room for every title: with fewer places than films, chance would decide which ones are left out.
setting(NEXT, PublicUrl=BASE, SkipKnownSagas=True, CustomOccasions=[], AvoidRepeatWeeks=0, Recommendations=20)
suggested = lambda: set(re.findall(r"/WhatsNext/Feedback[^\"]*item=(\w+)", htmllib.unescape(admin.raw("GET", f"/WhatsNext/Preview/{admin.user}")[1].decode("utf-8"))))


def ids_of(item, **ids):
    dto = call("GET", f"/Users/{admin.user}/Items/{item}")
    dto["ProviderIds"] = ids
    call("POST", f"/Items/{item}", dto)
    wait("the ids saved", lambda: call("GET", f"/Users/{admin.user}/Items/{item}").get("ProviderIds") == ids, 60)


now = suggested()
names = {i: t for t, i in films.items()}
other, twice = [i for i in now if i in names][:2]
print("suggested:", [names.get(i, i) for i in now], "- the saga:", names[other], "- in two libraries:", names[twice])
ids_of(films["The Red Lantern"], TmdbCollection="900777")
ids_of(other, TmdbCollection="900777")
expect("a film of a saga already started isn't suggested, whatever it is called", other not in suggested() and twice in suggested(), names[other])
folder = f"{names[twice]} ({next(f['ProductionYear'] for f in admin.items('Movie') if f['Id'] == twice)})"
shutil.copytree(os.path.join(MEDIA, "movies", folder), os.path.join(MEDIA, "movies4k", folder))
subprocess.run(["chmod", "-R", "a+rwX", os.path.join(MEDIA, "movies4k")], check=True)
call("POST", "/Library/VirtualFolders?name=Films4K&collectionType=movies&refreshLibrary=true", {"LibraryOptions": {"EnableRealtimeMonitor": False, "PathInfos": [{"Path": "/media/movies4k"}]}})
copies = lambda: [f["Id"] for f in admin.items("Movie") if f["Name"] == names[twice]]
wait("the second copy", lambda: len(copies()) == 2, 240)
copy = next(i for i in copies() if i != twice)
for i in (twice, copy):
    ids_of(i, Tmdb="900111")
expect("in two libraries, suggested once", len(suggested() & {twice, copy}) == 1, str(suggested() & {twice, copy}))
setting("Popcorn Match", SkipRefusedDays=0)
code = new()
cards = [c["Card"]["Title"] for c in call("GET", f"/PopcornMatch/Sessions/{code}/Deck", headers=host)]
expect("and one card in Popcorn Match", cards.count(names[twice]) == 1 and len(cards) == len(set(cards)), str(sorted(cards)))
call("POST", f"/PopcornMatch/Sessions/{code}/End", headers=host)
call("POST", f"/UserPlayedItems/{copy}")
expect("watched in one, not suggested from the other", not suggested() & {twice, copy})
code = new()
expect("nor dealt", names[twice] not in [c["Card"]["Title"] for c in call("GET", f"/PopcornMatch/Sessions/{code}/Deck", headers=host)])
call("POST", f"/PopcornMatch/Sessions/{code}/End", headers=host)
call("DELETE", f"/UserPlayedItems/{copy}")
call("POST", "/Users/New", {"Name": "bea", "Password": "bea-e2e"})
bea = Server(BASE, "bea").sign_in("bea", "bea-e2e")
bea.call("POST", f"/UserPlayedItems/{copy}")
code = new()
before = [c["Card"]["Title"] for c in call("GET", f"/PopcornMatch/Sessions/{code}/Deck", headers=host)]
bea.call("POST", f"/PopcornMatch/Sessions/{code}/Join", headers=friend)
after = [c["Card"]["Title"] for c in call("GET", f"/PopcornMatch/Sessions/{code}/Deck", headers=host)]
expect("and it leaves the deck when who joins has watched the other copy", names[twice] in before and names[twice] not in after, f"{len(before)} cards, then {len(after)}")
call("POST", f"/PopcornMatch/Sessions/{code}/End", headers=host)

Server.finish()
