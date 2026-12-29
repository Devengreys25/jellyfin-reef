"""Pictures of the Subtitles window of a title. MATERIAL_ICONS: path of material-icons.woff2 (npm install material-icons)"""
import os
HERE=os.path.dirname(os.path.abspath(__file__));ROOT=os.path.abspath(HERE+'/../../..');OUT=os.environ.get('REEF_OUT','/tmp/reef-media');os.makedirs(OUT,exist_ok=True)
import http.server, json, sys, threading

from playwright.sync_api import sync_playwright

CLIENT = sys.argv[1] if len(sys.argv) > 1 else ROOT + "/plugins/Scribe/Jellyfin.Plugin.Scribe/Web/client.js"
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
now = {"files": [], "queued": 0, "answer": 204, "working": None, "heard": None, "asked": [], "lines": [], "corrected": None}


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
            self.send(200, PAGE.replace('lang="it"', 'lang="%s"' % now.get("ui","it")).encode(), "text/html")
        elif self.path == "/client.js":
            self.send(200, open(CLIENT, "rb").read(), "text/javascript")
        elif self.path.endswith("/Languages"):
            self.send(200, json.dumps([{"Code": "it", "NameEn": "Italian", "NameIt": "Italiano"},{"Code": "en", "NameEn": "English", "NameIt": "Inglese"}]).encode(), "application/json")
        elif "/File?" in self.path:
            now["wanted"] = self.path.split("?")[1]
            self.send(200, "1\n00:00:01,000 --> 00:00:02,000\nCos\u00ec \u00e8\n".encode(), "text/plain") if now["answer"] == 204 else self.send(404)
        elif "/Lines?" in self.path:
            self.send(200, json.dumps({"Language": "it", "Words": 0, "Lines": now["lines"]}).encode(), "application/json")
        elif "/Sound?" in self.path:
            now["heard at"] = self.path.split("?")[1]
            self.send(200, b"RIFF", "audio/mpeg")
        elif "/Item/" in self.path:
            self.send(200, json.dumps({"ItemId": ID, "Name": now["title"], "Kind": "Movie", "Button": True, "Episodes": 0, "Have": now.get("have",["it","en"]), "Defaults": ["it","en"], "Ready": True, "Translator": False,
                                       "Highlight": False, "HighlightColor": "#FFD23F", "HighlightStyle": "text", "Working": now["working"], "Heard": now["heard"], "Queued": now["queued"], "Ahead": 0, "Last": now["last"], "CanStop": True, "Look": LOOK, "LookName": "netflix", "Files": now["files"], "Stale": False}).encode(), "application/json")
        else:
            self.send(404)

    def do_POST(self):
        body = self.rfile.read(int(self.headers.get("Content-Length") or 0))
        if self.path.endswith("/Queue"):
            now["asked"].append(json.loads(body))
        if self.path.endswith("/Lines"):
            now["corrected"] = ask = json.loads(body)
            if now["answer"] == 204:
                for l in now["lines"]:
                    if l["Start"] == ask["Lines"][0]["Start"]:
                        l["Text"] = ask["Lines"][0]["Now"]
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



import base64
FONT = base64.b64encode(open(os.environ['MATERIAL_ICONS'],'rb').read()).decode()
def fl(name, lang, fmt, kind, when): return {"Name": name, "Where": "media", "Language": lang, "Format": fmt, "Kind": kind, "Modified": when}
with sync_playwright() as p:
    browser = p.chromium.launch(channel="chrome")
    for vid in (0,1):
     for lang, loc, title in (("it","it-IT","Le dune di sale (2024)"),("en","en-US","The Salt Dunes (2024)")):
         now.update(ui=lang, title=title, files=[fl("F.it.scribe.srt","it","srt","made","2026-12-25T11:10:00Z"), fl("F.en.scribe.styled.ass","en","ass","styled","2026-12-25T11:12:00Z")],
                    last={"Ok": True, "Message": "", "Languages": ["it"], "Id": "1"}, answer=204, working=None, queued=0, have=["it","en"])
         if vid: now.update(files=[], last=None, have=[])
         page = browser.new_context(locale=loc, timezone_id="Europe/Rome", viewport={"width": 640, "height": 900}, device_scale_factor=2).new_page()
         page.goto("http://127.0.0.1:8833/")
         page.evaluate("l => { document.documentElement.lang = l; document.body.style.cssText='background:#101010;font-family:Roboto,Arial,sans-serif' }", lang)
         page.add_style_tag(content="@font-face{font-family:'Material Icons';src:url(data:font/woff2;base64,"+FONT+")} .material-icons{font-family:'Material Icons';font-style:normal;line-height:1;display:inline-block;-webkit-font-feature-settings:'liga';font-feature-settings:'liga'} .material-icons.delete::before{content:'delete'} .material-icons.edit::before{content:'edit'} .material-icons.file_download::before,.material-icons.download::before{content:'file_download'} .scribeDlg,.scribeDlg button,.scribeDlg select{font-family:Roboto,Arial,sans-serif}")
         page.locator(".scribeBtn").click()
         page.wait_for_timeout(700)
         page.locator(".scribeDlg .box").first.screenshot(path=OUT+f"/scribe-dialog{'v' if vid else ''}-{lang}.png")
         if not vid:
            T={"it":[("23:58","Spegni quella lampada","" ),("24:01","Chi va l\u00e0?",""),("24:04","Sono io, Marta. Abbassa la lanterna",""),("24:08","Il traghetto per Portoverde\nparte all'alba",""),("24:13","Allora dobbiamo avvisare Kaldren",""),("24:17","- E se non ci crede?\n- Ci creder\u00e0",""),("24:22","Porta il quaderno, non la mappa",""),("24:40","Kaldren non risponde","")],
               "en":[("23:58","Put that lamp out",""),("24:01","Who's there?",""),("24:04","It's me, Martha. Lower the lantern",""),("24:08","The ferry to Greenport\nleaves at dawn",""),("24:13","Then we must warn Kaldren",""),("24:17","- What if he doesn't believe us?\n- He will",""),("24:22","Bring the notebook, not the map",""),("24:40","Kaldren isn't answering","")]}[lang]
            now["lines"]=[{"Start":int(a[:2])*60+int(a[3:])+.4,"End":int(a[:2])*60+int(a[3:])+2.6,"Text":x,"Ask":None} for a,x,_ in T]
            page.set_viewport_size({"width":804,"height":720})
            page.locator("[data-a=lines]").first.click(); page.locator(".ln").first.wait_for(); page.locator(".ln").nth(4).click(); page.wait_for_timeout(200)
            page.locator(".open textarea").fill(T[4][1].replace("Kaldren","Kaldrin")); page.wait_for_timeout(500)
            page.locator(".ln").nth(1).evaluate("e=>e.scrollIntoView({block:'start'})")
            page.locator(".scribeDlg .box").last.screenshot(path=OUT+f"/scribe-lines-{lang}.png")
    browser.close()
