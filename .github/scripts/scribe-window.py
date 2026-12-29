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
now = {"last": None, "files": [], "queued": 0, "answer": 204, "working": None, "heard": None, "asked": [], "lines": [], "corrected": None, "light": False}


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
        elif "/Lines?" in self.path:
            self.send(200, json.dumps({"Language": "it", "Words": 0, "Lines": now["lines"]}).encode(), "application/json")
        elif "/Sound?" in self.path:
            now["heard at"] = self.path.split("?")[1]
            self.send(200, b"RIFF", "audio/mpeg")
        elif "/Item/" in self.path and now["answer"] == 503:
            self.send(503)
        elif "/Item/" in self.path:
            self.send(200, json.dumps({"ItemId": ID, "Name": "Film", "Kind": "Movie", "Button": True, "Episodes": 0, "Have": ["it"], "Defaults": ["it"], "Ready": True, "Translator": False,
                                       "Working": now["working"], "Highlight": now["light"], "HighlightColor": "#FFD23F", "HighlightStyle": "text", "Heard": now["heard"], "Queued": now["queued"], "Ahead": 0, "Last": now["last"], "CanStop": True, "Look": LOOK, "LookName": "netflix", "Files": now["files"], "Stale": False}).encode(), "application/json")
        else:
            self.send(404)

    def do_POST(self):
        body = self.rfile.read(int(self.headers.get("Content-Length") or 0))
        if self.path.endswith("/Look"):
            now["look"] = json.loads(body)
        if self.path.endswith("/Queue"):
            now["asked"].append(json.loads(body))
        if self.path.endswith("/Lines"):
            now["corrected"] = ask = json.loads(body)
            if now["answer"] == 204:
                for l in now["lines"]:
                    if l["Start"] == ask["Lines"][0]["Start"]:
                        l["Text"] = ask["Lines"][0]["Now"]
                        l["Ask"] = [a for a in l.get("Ask") or [] if a["From"] != ask.get("Settled") and a["From"] in l["Text"]] or None
                        for a in l["Ask"] or []:
                            a["At"] = l["Text"].index(a["From"])
                    elif ask["Fix"]:
                        l["Text"] = l["Text"].replace(ask["Fix"]["From"], ask["Fix"]["To"])
                self.send(200, json.dumps({"Language": "it", "Words": 2 if ask["Fix"] else 0, "Lines": now["lines"]}).encode(), "application/json")
                return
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
        plain = page.locator(".pv [data-word]").count()
        page.locator("[data-l=word]").check()
        page.locator("[data-l=wordColor]").fill("#12d4a0")
        lit = set()
        for _ in range(30):
            page.wait_for_timeout(60)
            lit |= set(page.evaluate("[...document.querySelectorAll('.pv i')].filter(x => x.style.color === 'rgb(18, 212, 160)').map(x => x.textContent)"))
        page.locator("[data-l=wordStyle]").select_option("box")
        behind = set()
        for _ in range(30):
            page.wait_for_timeout(60)
            behind |= set(page.evaluate("[...document.querySelectorAll('.pv i')].filter(x => x.style.backgroundColor === 'rgb(18, 212, 160)' && x.style.color === 'rgb(17, 17, 17)').map(x => x.textContent)"))
        page.locator("[data-a=savelook]").click()
        page.wait_for_timeout(500)
        message = page.locator(".lookmsg").inner_text()
        expect(f"save the look, {what}", message.startswith("Salvato") == (answer == 204), message)
        expect("the word being said, tried in the preview and saved with the look", plain == 0 and len(lit) >= 1 and len(behind) >= 1 and now["look"]["HighlightStyle"] == "box" and now["look"]["Highlight"] is True and now["look"]["HighlightColor"] == "#12d4a0" and now["look"]["Preset"] == "netflix", f'{lit} {now["look"].get("HighlightColor")} {now["look"].get("Preset")}')
    # What it says while Scribe works: how much is left as the server tells it, rounder when it is long.
    now.update(files=[])
    for stage, detail, left, timing, said in (
            ("dossier", "", None, False, "cerco trama e nomi \u00b7 12%"),
            ("reading_audio", "", None, True, "leggo l\u2019audio \u00b7 12% \u00b7 calcolo quanto manca\u2026"),
            ("listening", "3/25", 9130.0, False, "ascolto (3/25) \u00b7 12% \u00b7 mancano circa 2 h 30 min"),
            ("second_ear", "40%", 400.0, False, "ascolto con il secondo motore (40%) \u00b7 12% \u00b7 mancano circa 7 min"),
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
    # Why the last job failed: the server says it in English, an Italian reads it in Italian.
    now.update(working=None)
    for lang, message, said in (
            ("it-IT", "No speech found in the audio.", "Ultimo lavoro non riuscito: nell\u2019audio non \u00e8 stato trovato parlato"),
            ("it-IT", "whisper.cpp failed (3): bad file", "Ultimo lavoro non riuscito: whisper.cpp si \u00e8 fermato con un errore (3): bad file"),
            ("en-GB", "No speech found in the audio.", "Last job failed: No speech found in the audio.")):
        now["last"] = {"Ok": False, "Message": message, "Languages": []}
        page = browser.new_context(locale=lang).new_page()
        page.add_init_script(f"new MutationObserver(() => document.documentElement && (document.documentElement.lang = '{lang[:2]}')).observe(document, {{childList: true}})")
        page.goto("http://127.0.0.1:8833/")
        page.locator(".scribeBtn").click()
        page.wait_for_timeout(700)
        text = page.locator(".ko.msg").first.inner_text()
        expect("why it failed, " + lang + " " + message[:12], said in text, text)
    now["last"] = None
    # A Jellyfin that doesn't answer: the request that isn't made and the window that can't open both say so.
    now.update(working=None, answer=500)
    page = browser.new_context(locale="it-IT").new_page()
    said = []
    page.on("dialog", lambda d: (said.append(d.message), d.accept()))
    page.goto("http://127.0.0.1:8833/")
    page.locator(".scribeBtn").click()
    page.locator("[data-a=make], [data-a=redo]").first.click()
    page.wait_for_timeout(500)
    expect("a request that isn't made", len(said) == 1 and said[0].startswith("Non riuscito"), str(said))
    now.update(answer=204)
    page.goto("http://127.0.0.1:8833/")
    page.locator(".scribeBtn").wait_for()
    now.update(answer=503)
    page.locator(".scribeBtn").click()
    page.wait_for_timeout(500)
    text = page.locator(".scribeDlg .body").inner_text()
    page.locator(".scribeDlg .body button").click()
    expect("a window that can't open", text.startswith("Non riuscito") and page.locator(".scribeDlg").count() == 0, text)
    now.update(answer=204, asked=[])
    # While Scribe works the draft is told about, not listed: the files are the finished ones, if there are any.
    DRAFT = FILE | {"Name": "Film.it.scribe-bozza.srt", "Kind": "draft"}
    working = {"Name": "Film", "Stage": "checking_languages", "Detail": "1%", "Fraction": 0.67, "Left": 4800.0, "Timing": False, "Started": "2026-01-01T10:00:00Z"}
    for files, queued, listed in (([DRAFT], 0, 0), ([DRAFT, FILE], 0, 1), ([DRAFT], 1, 0)):
        now.update(working=None if queued else working, queued=queued, files=files)
        page = browser.new_context(locale="it-IT", viewport={"width": 390, "height": 844}).new_page()
        page.goto("http://127.0.0.1:8833/")
        page.locator(".scribeBtn").click()
        page.wait_for_timeout(700)
        state = page.locator(".state").inner_text()
        expect(f"with a draft and {listed} finished, {'waiting' if queued else 'working'}: only the finished", page.locator(".file").count() == listed and page.locator("[data-a=download]").count() == listed
               and ("File di Scribe" in state) == bool(listed) and "(bozza)" not in state and "puoi gi\u00e0 guardare il film" in state, state)
        page.locator(".scribeDlg .box").screenshot(path=f"/tmp/draft-{listed}-{queued}.png")
    now["queued"] = 0
    # A title already heard: made again from there, or from the start if asked. A draft left by a job that was stopped can
    # only be deleted.
    now.update(working=None, answer=204, heard="2026-12-24T21:00:00Z", files=[DRAFT])
    page = browser.new_context(locale="it-IT").new_page()
    page.goto("http://127.0.0.1:8833/")
    page.locator(".scribeBtn").click()
    page.wait_for_timeout(700)
    text = page.locator(".scribeDlg").inner_text()
    expect("a draft left behind and a title already heard", "Italiano (bozza)" in text and page.locator("[data-a=download]").count() == 0 and page.locator("[data-a=delete]").count() == 1 and "puoi gi\u00e0 guardare il film" not in text and "ha gi\u00e0 ascoltato questo titolo (24/12/2026)" in text)
    page.locator("[data-a=redo]").click()
    page.wait_for_timeout(400)
    page.locator(".fresh").check()
    page.locator("[data-a=redo]").click()
    page.wait_for_timeout(400)
    expect("again from there, or from the start", [a["Fresh"] for a in now["asked"]] == [False, True] and all(a["Force"] for a in now["asked"]), str(now["asked"]))

    # The word being said is on: the window says on which subtitle it is seen, or what is missing; off, it says nothing.
    MADE, OTHER = dict(FILE, Lights=True), dict(FILE, Name="Film.en.scribe.srt", Language="en", Lights=False)
    for name, light, some, width, has, hasnt in (
            ("one that lights up and one that doesn't", True, [MADE, OTHER], 1280, ["Parola evidenziata: attiva. Nel lettore scegli il sottotitolo di Scribe in Italiano:", "sulle TV serve il file .ass", "\u00b7 le parole si accendono", "\u00b7 le parole non si accendono"], ["non c\u2019\u00e8 ancora"]),
            ("the same on a phone", True, [MADE, OTHER], 390, ["scegli il sottotitolo di Scribe in Italiano:"], []),
            ("with the file for TVs too", True, [MADE, dict(MADE, Name="Film.it.scribe.ass", Format="ass")], 1280, ["scegli il sottotitolo di Scribe in Italiano:"], ["sulle TV"]),
            ("none that lights up", True, [OTHER], 390, ["attiva, ma per questo titolo non c\u2019\u00e8 ancora un sottotitolo adatto", "\u00abCrea con Scribe\u00bb", "\u00b7 le parole non si accendono"], ["Nel lettore scegli"]),
            ("no file at all", True, [], 1280, ["non c\u2019\u00e8 ancora un sottotitolo adatto"], []),
            ("turned off", False, [MADE, OTHER], 1280, [], ["si accendono", "Parola evidenziata:"])):
        now.update(heard=None, light=light, files=some)
        page = browser.new_context(locale="it-IT", viewport={"width": width, "height": 800}).new_page()
        page.goto("http://127.0.0.1:8833/")
        page.locator(".scribeBtn").click()
        page.wait_for_timeout(700)
        state = page.locator(".scribeDlg .state").inner_text()
        wide = page.evaluate("document.querySelector('.scribeDlg .box').scrollWidth <= document.querySelector('.scribeDlg .box').clientWidth + 1")
        expect("the word being said, " + name, all(h in state for h in has) and not any(h in state for h in hasnt) and wide, state)
        page.locator(".scribeDlg .box").screenshot(path=f"/tmp/light-{len(some)}-{int(light)}-{width}.png")
    now["light"] = False
    # The lines of a file: found by word or by minute, heard, corrected; a name everywhere at once, if asked.
    now.update(heard=None, files=[FILE], corrected=None, lines=[{"Start": 60.0 * i + 0.5, "End": 60.0 * i + 2.5, "Text": f"Battuta numero {i}"} for i in range(90)])
    now["lines"][24]["Text"] = "Kavadon \u00e8 vicina\ne nessuno lo sa"
    now["lines"][30]["Text"] = "Andiamo su Kavadon!"
    now["lines"][31]["Text"] = "Kavadoniani, tutti qui"
    now["lines"][70]["Text"] = "Kavadon <b>brucia</b>"
    page = browser.new_context(locale="it-IT", viewport={"width": 390, "height": 760}).new_page()
    said, errors = [], []
    page.on("dialog", lambda d: (said.append(d.message), d.accept()))
    page.on("pageerror", lambda e: errors.append(str(e)))
    page.goto("http://127.0.0.1:8833/")
    page.locator(".scribeBtn").click()
    page.locator("[data-a=lines]").click()
    page.wait_for_timeout(500)
    expect("every line is there, as written", page.locator(".ln").count() == 90 and page.locator(".ln b").count() == 0 and "1:10:00" in page.locator(".ln").nth(70).inner_text())
    page.locator(".find").fill("kavadon")
    found = page.locator(".ln").count()
    page.locator(".find").fill("24:01")
    page.wait_for_timeout(200)
    at = page.locator(".ln.at")
    expect("looked for by word and by minute", found == 4 and at.count() == 1 and "Kavadon" in at.inner_text() and at.bounding_box()["y"] < 700 and page.locator(".ln").count() == 90, f"{found} found, {at.count()} at")
    at.click()
    page.locator("[data-b=wide]").click()
    page.wait_for_timeout(300)
    expect("the film heard there", now["heard at"] == "lang=it&from=1436.50&to=1446.50" and page.locator(".player audio").count() == 1, now["heard at"])
    page.locator(".open textarea").fill("Kavadon \u00e8 vicina\ne nessuno lo dice")
    hidden = page.locator(".all").is_hidden()
    page.locator(".open textarea").fill("Kaladan \u00e8 vicina\ne nessuno lo sa")
    offer = page.locator(".all").inner_text()
    expect("a name changed can be put right everywhere", hidden and "\u00abKaladan\u00bb al posto di \u00abKavadon\u00bb" in offer and "altre 2" in offer, offer)
    page.screenshot(path="/tmp/lines.png")
    page.locator(".all input").check()
    now["answer"] = 500
    page.locator("[data-b=save]").click()
    page.wait_for_timeout(300)
    told, kept = page.locator(".told").inner_text(), page.locator(".open textarea").input_value()
    now["answer"] = 409
    page.locator("[data-b=save]").click()
    page.wait_for_timeout(300)
    again = page.locator(".told").inner_text()
    expect("not saved: it says why, and what was typed stays", "non riesce a scrivere" in told and kept.startswith("Kaladan") and "cambiati nel frattempo" in again and not page.locator(".open").count(), told + " / " + again)
    now["answer"] = 204
    page.locator(".ln").nth(24).click()
    page.locator(".open textarea").fill("Kaladan \u00e8 vicina\ne nessuno lo sa")
    page.locator(".all input").check()
    page.locator("[data-b=save]").click()
    page.wait_for_timeout(300)
    sent = now["corrected"]
    expect("saved, there and everywhere", sent == {"Where": "media", "Name": FILE["Name"], "Lines": [{"Start": 1440.5, "Was": "Kavadon \u00e8 vicina\ne nessuno lo sa", "Now": "Kaladan \u00e8 vicina\ne nessuno lo sa"}], "Fix": {"From": "Kavadon", "To": "Kaladan"}}
           and page.locator(".told").inner_text() == "Salvato. Corrette anche altre 2." and "Kaladan brucia" not in page.locator(".ln").nth(70).inner_text() and "Kaladan" in page.locator(".ln").nth(70).inner_text(), json.dumps(sent))
    page.locator(".ln").nth(2).click()
    page.locator(".open textarea").fill("Bella battuta numero 2")
    never = page.locator(".all").is_hidden()
    page.keyboard.press("Control+Enter")
    page.wait_for_timeout(300)
    expect("one line only, from the keyboard", never and now["corrected"]["Fix"] is None and "Bella battuta" in page.locator(".ln").nth(2).inner_text())
    page.keyboard.press("Escape")
    page.wait_for_timeout(200)
    expect("closed, with the title's window still there", page.locator(".find").count() == 0 and page.locator("[data-a=close]").count() == 1 and not errors and not said, str(errors + said))
    # What Scribe isn't sure of: one tap to choose.
    def ask(text, frm, to):
        return {"From": frm, "To": to, "At": text.index(frm), "Length": len(frm)}
    texts = {3: ("Grazie per la scena.\nCi vediamo domani", [("scena", "cena")]), 10: ("Beh, vieni con me.", [("Beh", "")]), 20: ("Vado al mulino <b>domani</b>", [("mulino", None)]),
             40: ("Hai rivolto un amico\ne nessuno lo sa", [("rivolto un", "raccolto il"), ("nessuno", "nessuna")])}
    now["lines"] = [{"Start": k * 60 + 0.5, "End": k * 60 + 3, "Text": f"Battuta {k}", "Ask": None} for k in range(60)]
    for k, (text, asks) in texts.items():
        now["lines"][k].update(Text=text, Ask=[ask(text, *a) for a in asks])
    for width, height in ((1280, 800), (390, 780)):
        page.set_viewport_size({"width": width, "height": height})
        page.locator("[data-a=lines]").click()
        page.locator(".ln").first.wait_for()
        check = page.locator("[data-b=check]")
        if width == 1280:
            expect("how many places to check", check.inner_text() == "Da controllare (5)" and page.locator(".ln").count() == 60, check.inner_text())
        check.click()
        if len(sys.argv) > 2:
            page.screenshot(path=f"{sys.argv[2]}-{width}.png")
        wide = page.evaluate("document.querySelector('.scribeDlg .list').scrollWidth <= document.querySelector('.scribeDlg .list').clientWidth + 1")
        expect(f"only those lines, words in doubt marked ({width})", page.locator(".askrow").count() == 4 and page.locator(".ln").count() == 0 and page.locator("mark").first.inner_text() == "scena" and page.locator(".askrow b").count() == 0 and wide)
        if width == 1280:
            page.keyboard.press("Escape")
            page.wait_for_timeout(200)
    row = lambda k: page.locator(f'.askrow[data-i="{k}"]')
    row(3).locator("[data-b=hear]").click()
    page.wait_for_timeout(300)
    expect("heard with a little of what is around it", now.get("heard at") == "lang=it&from=179.70&to=183.80" and row(3).locator("audio").count() == 1, str(now.get("heard at")))
    row(3).locator("[data-b=take]").click()
    page.wait_for_timeout(300)
    expect("the other words, one tap", now["corrected"] == {"Where": "media", "Name": FILE["Name"], "Lines": [{"Start": 180.5, "Was": "Grazie per la scena.\nCi vediamo domani", "Now": "Grazie per la cena.\nCi vediamo domani"}], "Fix": None, "Settled": "scena"} and row(3).count() == 0 and page.locator(".told").inner_text() == "Fatto. Ne restano 4.", json.dumps(now["corrected"]))
    row(10).locator("[data-b=take]").click()
    page.wait_for_timeout(300)
    expect("words nobody said, taken out with their comma", now["corrected"]["Lines"][0]["Now"] == "Vieni con me.", now["corrected"]["Lines"][0]["Now"])
    row(20).locator("[data-b=keep]").click()
    page.wait_for_timeout(300)
    expect("right as it is", now["corrected"]["Lines"][0]["Now"] == now["corrected"]["Lines"][0]["Was"] and now["corrected"]["Settled"] == "mulino" and row(20).count() == 0)
    row(40).locator("[data-b=take]").click()
    page.wait_for_timeout(300)
    second = row(40).locator("mark").inner_text()
    row(40).locator("[data-b=fix]").click()
    page.locator(".open textarea").fill("Hai raccolto il cane\ne nessuno lo sa")
    page.locator("[data-b=save]").click()
    page.wait_for_timeout(300)
    expect("two in a line, one after the other, the second typed by hand", second == "nessuno" and now["corrected"]["Lines"][0]["Was"] == "Hai raccolto il amico\ne nessuno lo sa" and now["corrected"]["Settled"] == "nessuno", json.dumps(now["corrected"]))
    expect("nothing left, all the lines again", page.locator(".chkbar").is_hidden() and page.locator(".askrow").count() == 0 and page.locator(".ln").count() == 60 and not errors and not said, str(errors + said))
    browser.close()
print("WINDOW FAILED: " + ", ".join(failures) if failures else "WINDOW OK")
sys.exit(1 if failures else 0)
