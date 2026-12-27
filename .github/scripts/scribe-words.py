#!/usr/bin/env python3
"""The word being said, lit in the player: a real browser, a real video, and subtitles drawn the two ways Jellyfin's web
client does (its own element, written again at every "timeupdate", and the browser's own subtitles). At every look the lit
word must be the one being said, or none in a silence. Usage: scribe-words.py [client.js]"""
import base64, http.server, json, os, sys, threading, time

from playwright.sync_api import sync_playwright

CLIENT = sys.argv[1] if len(sys.argv) > 1 else "plugins/Scribe/Jellyfin.Plugin.Scribe/Web/client.js"
ID = "c" * 32
DASHED = "cccccccc-cccc-cccc-cccc-cccccccccccc"
# Twelve seconds of one colour.
VIDEO = base64.b64decode(
    "GkXfo59ChoEBQveBAULygQRC84EIQoKEd2VibUKHgQJChYECGFOAZwEAAAAAAAUzEU2bdLpNu4tTq4QVSalmU6yBoU27i1OrhBZUrmtTrIHYTbuMU6uEElTDZ1OsggEeTbuMU6uEHFO7"
    "a1OsggTB7AEAAAAAAABZAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAV"
    "SalmsirXsYMPQkBNgI1MYXZmNjAuMTYuMTAwV0GNTGF2ZjYwLjE2LjEwMESJiEDHcAAAAAAAFlSua8GuAQAAAAAAADjXgQFzxYjzHf8xgDSW9pyBACK1nIN1bmSIgQCGhVZfVlA4g4EB"
    "I+ODhB3NZQDgibCBQLqBJJqBAhJUw2f8c3OgY8CAZ8iaRaOHRU5DT0RFUkSHjUxhdmY2MC4xNi4xMDBzc9ZjwItjxYjzHf8xgDSW9mfIoUWjh0VOQ09ERVJEh5RMYXZjNjAuMzEuMTAy"
    "IGxpYnZweGfIoUWjiERVUkFUSU9ORIeTMDA6MDA6MTIuMDAwMDAwMDAwAB9DtnVBbueBAKO3gQAAgBADAJ0BKkAAJAAARwiFhYiFhIgCAgJ1qgIG5jVnmY830gD+/tzw/7gzPq7HD+5s"
    "c4tkMKOWgQH0ANEBAAEQEAAYABhYL/QACIwAAKOWgQPoANEBAAEQEAAYABhYL/QACIwAAKOWgQXcANEBAAEQEAAYABhYL/QACIwAAKO3gQfQgBADAJ0BKkAAJAAARwiFhYiFhIgCAgJ1"
    "qgIG5jVnmY830gD+/tzw/7gzPq7HD+5sc4tkMKOWgQnEANEBAAEQEAAYABhYL/QACIwAAKOWgQu4ANEBAAEQEAAYABhYL/QACIwAAKOWgQ2sANEBAAEQEAAYABhYL/QACIwAAKO3gQ+g"
    "gBADAJ0BKkAAJAAARwiFhYiFhIgCAgJ1qgIG5jVnmY830gD+/tzw/7gzPq7HD+5sc4tkMKOWgRGUANEBAAEQEAAYABhYL/QACIwAAKOWgROIANEBAAEQEAAYABhYL/QACIwAAB9DtnVB"
    "b+eCFXyjloEAAADRAQABEBAAGAAYWC/0AAiMAACjt4EB9IAQAwCdASpAACQAAEcIhYWIhYSIAgICdaoCBuY1Z5mPN9IA/v7c8P+4Mz6uxw/ubHOLZDCjloED6ADRAQABEBAAGAAYWC/0"
    "AAiMAACjloEF3ADRAQABEBAAGAAYWC/0AAiMAACjloEH0ADRAQABEBAAGAAYWC/0AAiMAACjt4EJxIAQAwCdASpAACQAAEcIhYWIhYSIAgICdaoCBuY1Z5mPN9IA/v7c8P+4Mz6uxw/u"
    "bHOLZDCjloELuADRAQABEBAAGAAYWC/0AAiMAACjloENrADRAQABEBAAGAAYWC/0AAiMAACjloEPoADRAQABEBAAGAAYWC/0AAiMAACjt4ERlIAQAwCdASpAACQAAEcIhYWIhYSIAgIC"
    "daoCBuY1Z5mPN9IA/v7c8P+4Mz6uxw/ubHOLZDCjloETiADRAQABEBAAGAAYWC/0AAiMAAAfQ7Z1tOeCKvijloEAAADRAQABEBAAGAAYWC/0AAiMAACjloEB9ADRAQABEBAAGAAYWC/0"
    "AAiMAAAcU7tr7buPs4EAt4r3gQHxggGf8IEDu5CzggfQt4r3gQHxggGf8IGEu5Gzgg+gt4v3gQHxggGf8IIBBbuQs4IXcLeK94EB8YIDE/CBHLuQs4IfQLeK94EB8YIDE/CBnbuRs4In"
    "ELeL94EB8YIDE/CCAR4=")
# start, end, text, times of each word
CUES = [
    (0.5, 2.6, "Se partiamo stanotte,\narriveremo", [(0.5, 0.8), (0.8, 1.4), (1.4, 1.9), (1.9, 2.6)]),
    (3.0, 4.4, "S\u00ec", [(3.0, 3.6)]),
    (4.6, 5.6, "S\u00ec", [(4.9, 5.5)]),
    (6.0, 8.0, "- Perch\u00e9? - Dell'amore & co.", [(6.0, 6.0), (6.0, 6.6), (6.6, 6.6), (6.9, 7.3), (7.3, 7.3), (7.3, 7.9)]),
]
state = {"on": True, "asked": 0, "shift": 0.0, "box": False}
PAGE = """<!doctype html><html lang="it"><meta charset="utf-8"><body><div class="player"></div><script>
window.ApiClient = { getUrl: p => '/' + p, ajax: q => fetch(q.url, { method: q.type }).then(r => r.status >= 400 ? Promise.reject(r) : r) };
</script><script src="/client.js"></script><script>
// The two ways of jellyfin-web's htmlVideoPlayer, as short as they can be.
window.start = async function (own) {
  const box = document.querySelector('.player'); box.innerHTML = '';
  const v = document.createElement('video'); v.className = 'htmlvideoplayer'; v.muted = true; v.width = 640; v.src = '/tiny.webm'; box.appendChild(v);
  const events = (await (await fetch('/Videos/%s/%s/Subtitles/3/0/Stream.js?api_key=x')).json()).TrackEvents;
  if (own) {
    const line = document.createElement('div'); line.className = 'videoSubtitlesInner hide';
    const outer = document.createElement('div'); outer.className = 'videoSubtitles'; outer.appendChild(line); box.appendChild(outer);
    v.addEventListener('timeupdate', () => {
      const e = events.find(x => x.S <= v.currentTime && x.E >= v.currentTime);
      if (e) { line.innerHTML = e.T.split('\\n').map(l => '\\u200E' + l.replace(/&/g, '&amp;')).join('<br>'); line.classList.remove('hide'); } else line.classList.add('hide');
    });
  } else {
    const t = v.addTextTrack('subtitles', 'manualTrack', 'und');
    events.forEach(e => t.addCue(new VTTCue(e.S, e.E, e.T.split('\\n').map(l => '\\u200E' + l).join('\\n'))));
    t.mode = 'showing';
  }
  await v.play();
};
// As it is drawn: after the page's own work for the frame.
window.look = () => new Promise(done => requestAnimationFrame(() => { const c = new MessageChannel(); c.port1.onmessage = () => done(seen()); c.port2.postMessage(0); }));
window.seen = function () {
  const v = document.querySelector('video'), line = document.querySelector('.videoSubtitlesInner');
  if (line) {
    const now = [...line.querySelectorAll('.scribeW.now')];
    return { t: v.currentTime, text: line.classList.contains('hide') ? '' : line.innerText, lit: now.map(x => x.textContent), color: now[0] ? getComputedStyle(now[0]).color : '', behind: now[0] ? getComputedStyle(now[0]).backgroundColor : '' };
  }
  const cue = [...v.textTracks[0].activeCues][0];
  return { t: v.currentTime, text: cue ? cue.text.replace(/<[^>]*>/g, '') : '', lit: cue ? [...cue.text.matchAll(/<c\\.scribenow>(.*?)<\\/c>/g)].map(x => x[1]) : [], left: [...v.textTracks[0].cues].filter(c => c !== cue && /<c/.test(c.text)).length };
};
</script></body></html>""" % (DASHED, ID)


class Server(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def do_GET(self):
        path = self.path.split("?")[0]
        if path == "/":
            code, body, kind = 200, PAGE.encode(), "text/html; charset=utf-8"
        elif path == "/client.js":
            code, body, kind = 200, open(CLIENT, "rb").read(), "text/javascript; charset=utf-8"
        elif path == "/tiny.webm":
            code, body, kind = 200, VIDEO, "video/webm"
        elif path.endswith("/Stream.js"):
            code, body, kind = 200, json.dumps({"TrackEvents": [{"S": s + state["shift"], "E": e + state["shift"], "T": t} for s, e, t, _ in CUES]}).encode(), "application/json"
        elif path == f"/Scribe/Words/{ID}/3":
            state["asked"] += 1
            code, body, kind = (200, json.dumps({"Color": "#12D4A0", "Box": state["box"], "Ink": "#111111", "Cues": [{"S": s, "E": e, "T": t, "W": [x for w in ws for x in w]} for s, e, t, ws in CUES]}).encode(), "application/json") if state["on"] else (204, b"", None)
        elif path == "/Scribe/Style.css":
            code, body, kind = 200, b".videoSubtitlesInner{color:#fff !important}", "text/css"
        else:
            code, body, kind = 404, b"", None
        self.send_response(code)
        if kind:
            self.send_header("Content-Type", kind)
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)


server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Server)
threading.Thread(target=server.serve_forever, daemon=True).start()
failed = 0


def expect(what, ok, more=""):
    global failed
    print(("  ok  " if ok else "  NO  ") + what + ("" if ok else "  " + str(more)))
    failed += not ok


def right(seen, shift, slack):
    """Whether what was lit is what was being said, within the slack, then."""
    t = seen["t"] - shift
    for s, e, text, words in CUES:
        plain = "".join(c for c in seen["text"] if c.isalnum())
        if plain != "".join(c for c in text if c.isalnum()) or not (s - slack <= t <= e + 0.4):
            continue
        tokens = text.split()
        said = [tokens[i] for i, (a, b) in enumerate(words) if a < b and a - slack <= t < b + slack]
        silent = not any(a + slack <= t < b - slack for a, b in words)
        lit = [x.replace("\u200e", "") for x in seen["lit"]]
        return (len(lit) == 1 and lit[0] in said) or (not lit and silent)
    return not seen["lit"]


with sync_playwright() as p:
    browser = p.chromium.launch(channel="chrome")
    for own, name in ((True, "Jellyfin's own subtitles"), (False, "the browser's own subtitles")):
        for on, shift, box, stuck in ((True, 0.0, False, 0), (True, 0.0, False, 600), (True, 0.7, True, 0), (True, 0.7, False, 600), (False, 0.0, False, 0)):
            state.update(on=on, asked=0, shift=shift, box=box)
            page = browser.new_page()
            errors = []
            page.on("pageerror", lambda e: errors.append(str(e)))
            page.goto(f"http://127.0.0.1:{server.server_port}/")
            page.evaluate("start(%s)" % json.dumps(own))
            if stuck:  # the page stops for a moment as the first line comes up: it is seen late, the next ones are not
                page.evaluate("([at, ms]) => new Promise(ok => { const v = document.querySelector('video'), look = () => { if (v.currentTime < at) return setTimeout(look, 5); const end = performance.now() + ms; while (performance.now() < end); ok(); }; look(); })", [0.4 + shift, stuck])
            seen, until = [], time.time() + 9.5
            while time.time() < until:
                seen.append(page.evaluate("look()"))
                page.wait_for_timeout(29)
            lit = [x for x in seen if x["lit"]]
            what = f"{name}, " + ("off" if not on else "moved by hand" if shift else "on") + (", stuck as it starts" if stuck else "")
            expect(f"{what}: asked once, no errors", state["asked"] == 1 and not errors, (state["asked"], errors))
            if not on:
                expect(f"{what}: nothing lights up", not lit and any(x["text"] for x in seen), lit[:2])
                page.close()
                continue
            # Moved by hand, how far is learned from the first subtitles: a quarter of a second at most, as often as the player writes.
            wrong = [x for x in seen if x["text"] and (not stuck or x["t"] - shift > 2.8) and not right(x, shift, 0.32 if shift and own else 0.09)]
            words = {w.replace("\u200e", "") for x in lit for w in x["lit"]}
            expect(f"{what}: the lit word is the one being said ({len(lit)} looks)", len(lit) > 60 and len(wrong) <= len(seen) * 0.02, wrong[:4])
            late = []
            for s, e, text, _ in CUES[1:]:
                there = [x["t"] - shift - s for x in seen if x["t"] - shift >= s and "".join(c for c in x["text"] if c.isalnum()) == "".join(c for c in text if c.isalnum())]
                late.append(round(min(there, default=9), 2))
            expect(f"{what}: each line comes up when it is said ({late} s after)", max(late) <= 0.12, late)
            expect(f"{what}: every word has its moment", bool(stuck) or words == {"Se", "partiamo", "stanotte,", "arriveremo", "S\u00ec", "Perch\u00e9?", "Dell'amore", "co."}, words)
            expect(f"{what}: the text stays as it is", {"".join(x["text"].replace("\u200e", "").split()) for x in seen if x["text"]} == {"".join(t.split()) for _, _, t, _ in CUES}, {x["text"] for x in seen})
            if own:
                green, black = "rgb(18, 212, 160)", "rgb(17, 17, 17)"
                expect(f"{what}: in the colour chosen, " + ("behind it" if box else "itself"), any((x["behind"], x["color"]) == (green, black) if box else (x["behind"], x["color"]) == ("rgba(0, 0, 0, 0)", green) for x in lit), {(x["behind"], x["color"]) for x in lit})
            else:
                expect(f"{what}: gone, a subtitle is as it was", not any(x["left"] for x in seen[-5:]), seen[-1])
            if box:
                # Behind the word, on screen: the colour chosen is there, and as wide as a word.
                page.evaluate("start(%s)" % json.dumps(own))
                page.wait_for_function("document.querySelector('video').currentTime > 1.7")
                page.evaluate("document.querySelector('video').pause()")
                page.wait_for_timeout(300)
                picture = page.screenshot(path=os.environ.get("PICTURE", "") + ("own" if own else "browser") + ".png" if os.environ.get("PICTURE") else None)
                wide = page.evaluate("""async b => { const i = new Image(); i.src = 'data:image/png;base64,' + b; await i.decode(); const c = document.createElement('canvas'); c.width = i.width; c.height = i.height; const x = c.getContext('2d'); x.drawImage(i, 0, 0);
                    const d = x.getImageData(0, 0, c.width, c.height).data; const at = new Set(); for (let p = 0; p < d.length; p += 4) if (d[p] === 18 && d[p + 1] === 212 && d[p + 2] === 160) at.add(p / 4 % c.width); return at.size; }""", base64.b64encode(picture).decode())
                expect(f"{what}: a box as wide as a word is drawn", 30 < wide < 160, wide)
            page.close()
    browser.close()
raise SystemExit(f"{failed} checks failed" if failed else "WORDS OK" and 0)
