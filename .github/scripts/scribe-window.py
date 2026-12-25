#!/usr/bin/env python3
"""The "Subtitles" window of a title in a real browser, with answers like the ones Jellyfin's web client passes on
(jellyfin-apiclient: asked for JSON, it takes an empty "done" for a failure). Deleting a file and saving the look must
say so when they fail, and only then. Usage: scribe-window.py [client.js]"""
import http.server, json, sys, threading

from playwright.sync_api import sync_playwright

CLIENT = sys.argv[1] if len(sys.argv) > 1 else "plugins/Scribe/Jellyfin.Plugin.Scribe/Web/client.js"
ID = "b" * 32
FILE = {"Name": "Film.it.scribe.srt", "Where": "media", "Language": "it", "Format": "srt", "Kind": "made", "Modified": "2026-01-01T10:00:00Z"}
LOOK = {"Font": "Arial", "SizePercent": 5, "Bold": False, "Color": "#FFFFFF", "OutlineColor": "#000000", "OutlinePercent": 0.2, "ShadowPercent": 0.1, "Box": False, "BoxColor": "#000000", "BoxOpacity": 60, "BottomPercent": 7}
PAGE = """<!doctype html><html lang="it"><meta charset="utf-8"><body><div class="page"><div class="mainDetailButtons"></div></div><script>
location.hash = '#/details?id=%s';
window.ApiClient = { getUrl: p => '/' + p, ajax: q => fetch(q.url, { method: q.type, headers: q.contentType ? { 'Content-Type': q.contentType } : {}, body: q.data }).then(r => {
  if (r.status >= 400) return Promise.reject(r);
  if (q.dataType === 'json') return r.json();
  if (q.dataType === 'text' || (r.headers.get('Content-Type') || '').toLowerCase().indexOf('text/') === 0) return r.text();
  return r;
}) };
</script><script src="/client.js"></script></body></html>""" % ID
now = {"files": [], "answer": 204, "working": None, "heard": None, "asked": []}


class Server(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def send(self, code, body=b"", kind=None):
        self.send_response(code)
        if kind:
            self.send_header("Content-Type", kind + "; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        if self.path == "/":
            self.send(200, PAGE.encode(), "text/html")
        elif self.path == "/client.js":
            self.send(200, open(CLIENT, "rb").read(), "text/javascript")
        elif self.path.endswith("/Languages"):
            self.send(200, json.dumps([{"Code": "it", "NameEn": "Italian", "NameIt": "Italiano"}]).encode(), "application/json")
        elif "/File?" in self.path:
            now["wanted"] = self.path.split("?")[1]
            self.send(200, "1\n00:00:01,000 --> 00:00:02,000\nCos\u00ec \u00e8\n".encode(), "text/plain") if now["answer"] == 204 else self.send(404)
        elif "/Item/" in self.path:
            self.send(200, json.dumps({"ItemId": ID, "Name": "Film", "Kind": "Movie", "Button": True, "Episodes": 0, "Have": ["it"], "Defaults": ["it"], "Ready": True, "Translator": False,
                                       "Working": now["working"], "Heard": now["heard"], "Queued": 0, "Ahead": 0, "Last": None, "CanStop": True, "Look": LOOK, "LookName": "netflix", "Files": now["files"], "Stale": False}).encode(), "application/json")
        else:
            self.send(404)

    def do_POST(self):
        body = self.rfile.read(int(self.headers.get("Content-Length") or 0))
        if self.path.endswith("/Queue"):
            now["asked"].append(json.loads(body))
        if self.path.endswith("/Files/Delete") and now["answer"] != 500:
            now["files"] = []
        self.send(now["answer"], b'{"title":"no"}' if now["answer"] == 500 else b"", "application/problem+json" if now["answer"] == 500 else None)


http.server.ThreadingHTTPServer.allow_reuse_address = True
server = http.server.ThreadingHTTPServer(("127.0.0.1", 8833), Server)
threading.Thread(target=server.serve_forever, daemon=True).start()
failures = []


def expect(name, ok, detail=""):
    print(("PASS " if ok else "FAIL ") + name + (f"  ({detail})" if detail else ""))
    if not ok:
        failures.append(name)


with sync_playwright() as p:
    browser = p.chromium.launch(channel="chrome")
    for answer, what, alerts, left in ((204, "deleted", 0, 0), (404, "already gone", 0, 0), (500, "not allowed", 1, 1)):
        now.update(files=[FILE], answer=answer)
        page = browser.new_context(locale="it-IT").new_page()
        said, errors = [], []
        page.on("dialog", lambda d: (said.append(d.message) if d.type == "alert" else None, d.accept()))
        page.on("pageerror", lambda e: errors.append(str(e)))
        page.goto("http://127.0.0.1:8833/")
        page.locator(".scribeBtn").click()
        if answer == 204:
            with page.expect_download() as got:
                page.locator("[data-a=download]").click()
            text = open(got.value.path(), encoding="utf-8").read()
            expect("the subtitles downloaded", got.value.suggested_filename == FILE["Name"] and "Cos\u00ec \u00e8" in text and now["wanted"] == "where=media&name=Film.it.scribe.srt" and not said, got.value.suggested_filename)
        elif answer == 404:
            page.locator("[data-a=download]").click()
            page.wait_for_timeout(500)
            expect("a file that is gone can't be downloaded, and it says so", len(said) == 1, str(said))
            said.clear()
        page.locator("[data-a=delete]").click()
        page.wait_for_timeout(1000)
        files = page.locator("[data-a=delete]").count()
        expect(f"bin, {what}", len(said) == alerts and files == left and not errors, f"{len(said)} errors shown, {files} files listed {errors}")
        page.locator(".lookedit summary").click()
        page.locator("[data-a=savelook]").click()
        page.wait_for_timeout(500)
        message = page.locator(".lookmsg").inner_text()
        expect(f"save the look, {what}", message.startswith("Salvato") == (answer == 204), message)
    # What it says while Scribe works: how much is left as the server tells it, rounder when it is long.
    now.update(files=[])
    for stage, detail, left, timing, said in (
            ("dossier", "", None, False, "cerco trama e nomi \u00b7 12%"),
            ("reading_audio", "", None, True, "leggo l\u2019audio \u00b7 12% \u00b7 calcolo quanto manca\u2026"),
            ("listening", "3/25", 9130.0, False, "ascolto (3/25) \u00b7 12% \u00b7 mancano circa 2 h 30 min"),
            ("filling_gaps", "45%", 1750.0, False, "riascolto i silenzi (45%) \u00b7 12% \u00b7 mancano circa 30 min"),
            ("checking_languages", "90%", 170.0, False, "riascolto le battute dubbie (90%) \u00b7 12% \u00b7 mancano circa 3 min"),
            ("writing", "it", 5.0, False, "scrivo \u00b7 12% \u00b7 manca meno di un minuto")):
        now["working"] = {"Name": "Film", "Stage": stage, "Detail": detail, "Fraction": 0.121, "Left": left, "Timing": timing, "Started": "2026-01-01T10:00:00Z"}
        page = browser.new_context(locale="it-IT").new_page()
        page.goto("http://127.0.0.1:8833/")
        page.locator(".scribeBtn").click()
        page.wait_for_timeout(700)
        text = page.locator(".state .small").first.inner_text()
        expect("time left, " + stage, text == "Al lavoro: " + said, text)
    # A title already heard: made again from there, or from the start if asked. And the draft says what it is.
    now.update(working=None, answer=204, heard="2026-12-24T21:00:00Z", files=[FILE | {"Name": "Film.it.scribe-bozza.srt", "Kind": "draft"}])
    page = browser.new_context(locale="it-IT").new_page()
    page.goto("http://127.0.0.1:8833/")
    page.locator(".scribeBtn").click()
    page.wait_for_timeout(700)
    text = page.locator(".scribeDlg").inner_text()
    expect("a draft and a title already heard", "Italiano (bozza)" in text and "puoi gi\u00e0 guardare il film" in text and "ha gi\u00e0 ascoltato questo titolo (24/12/2026)" in text)
    page.locator("[data-a=redo]").click()
    page.wait_for_timeout(400)
    page.locator(".fresh").check()
    page.locator("[data-a=redo]").click()
    page.wait_for_timeout(400)
    expect("again from there, or from the start", [a["Fresh"] for a in now["asked"]] == [False, True] and all(a["Force"] for a in now["asked"]), str(now["asked"]))
    browser.close()
print("WINDOW FAILED: " + ", ".join(failures) if failures else "WINDOW OK")
sys.exit(1 if failures else 0)
