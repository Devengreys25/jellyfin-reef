#!/usr/bin/env python3
"""Popcorn Match's page in a real browser, against a pretend server: what a person sees when the network is slow, a
session opens while they type, the page has no https (most servers at home), the wheel turns on the big screen.
Needs playwright and Chrome.  Usage: popcorn-page.py [client.js]"""
import json, re, sys
from playwright.sync_api import sync_playwright
WEB = 'plugins/PopcornMatch/Jellyfin.Plugin.PopcornMatch/Web/'
JS = open(sys.argv[1] if len(sys.argv) > 1 else WEB + 'client.js', encoding='utf-8').read()
CSS = open(WEB + 'client.css', encoding='utf-8').read()
CODE = 'ABCD'
card = lambda n, t=None: {"Id": f"id{n}", "Title": t or f"Film {n}", "Year": 2000+n, "RuntimeMinutes": 100, "Genres": ["Drama"], "Overview": "x"}
class Srv:
    def __init__(s):
        s.open = []; s.board = None; s.deck = [{"Card": card(i), "MyVote": None, "Matched": False, "Saved": False, "SuperFrom": []} for i in range(1, 8)]
        s.events = []; s.seq = 0; s.fail = {}; s.log = []; s.genres = {"Movie": [f"Genre {i}" for i in range(14)], "Series": ["Soap"]}
    def state(s, since=0):
        return {"Code": CODE, "Mode": "group", "Filters": {"ItemType": "Movie"}, "LastSeq": s.seq, "Events": [e for e in s.events if e["Seq"] > since], "Matches": [], "UndoLeft": 3, "SuperLikesLeft": 1,
                "Participants": [{"Name": "Io", "IsMe": True, "IsHost": True, "Voted": 0}, {"Name": "Anna", "IsMe": False, "Voted": 0}]}
def handle(srv, route):
    r = route.request; path = re.sub(r'^https?://[^/]+', '', r.url); srv.log.append((r.method, path))
    def ok(o, status=200): route.fulfill(status=status, content_type='application/json', body=json.dumps(o))
    for k, v in list(srv.fail.items()):
        if k in path and v > 0:
            srv.fail[k] -= 1; return route.abort()
    if path.startswith('/web/'): return route.fulfill(content_type='text/html', body='<!DOCTYPE html><html lang="it"><body style="margin:0"><script>window.ApiClient={getUrl:p=>location.origin+"/"+p,accessToken:()=>"t",deviceId:()=>"d",serverId:()=>"s",serverAddress:()=>location.origin}</script><script src="/PopcornMatch/client.js"></script></body></html>')
    if 'client.js' in path: return route.fulfill(content_type='application/javascript', body=JS)
    if 'client.css' in path: return route.fulfill(content_type='text/css', body=CSS)
    if 'Images' in path: return route.fulfill(status=404, body='')
    if path.endswith('/Config'): return ok({"Language": "it", "EnableSoloMode": True, "EnableSuperLike": True, "MaxUndo": 3, "DefaultMaxRuntimeMinutes": 150, "PollSeconds": 1})
    if '/Genres' in path: return ok(srv.genres['Series' if 'Series' in path else 'Movie'])
    if path.endswith('/Sessions') and r.method == 'GET': return ok(srv.open)
    if '/Evenings' in path: return ok([])
    if '/Board' in path: return ok(srv.board)
    if '/Join' in path: return ok(srv.state())
    if '/Deck' in path: return ok(srv.deck)
    if '/Vote' in path: return ok({"SuperLikesLeft": 1, "UndoLeft": 3})
    if '?since=' in path: return ok(srv.state(int(path.split('=')[-1])))
    return ok(None)
res = []
def check(what, good, more=''):
    res.append(good); print(('PASS ' if good else 'FAIL ') + what, more if not good else '')
with sync_playwright() as p:
    b = p.chromium.launch(channel='chrome', args=['--no-sandbox', '--use-fake-device-for-media-stream', '--use-fake-ui-for-media-stream'])
    def page(host='http://192.168.1.20:8096'):
        srv = Srv(); c = b.new_context(viewport={'width': 390, 'height': 700}, has_touch=True); pg = c.new_page()
        pg.set_default_timeout(8000); pg.on('pageerror', lambda e: print('   page error', e)); pg.route('**/*', lambda r: handle(srv, r)); pg.goto(host + '/web/index.html#/home'); pg.wait_for_function('window.PopcornMatch'); pg.evaluate('PopcornMatch.open()'); pg.wait_for_selector('.sn-screen .sn-chip'); return srv, pg
    # scroll
    srv, pg = page()
    pg.evaluate("document.querySelector('.sn-scroll').scrollTop = 400"); was = pg.evaluate("document.querySelector('.sn-scroll').scrollTop")
    pg.evaluate("document.querySelectorAll('[data-a=genre]')[5].click()"); now = pg.evaluate("document.querySelector('.sn-scroll').scrollTop")
    check('choosing a genre leaves the page where it was', was > 0 and abs(now - was) < 40, f'{was} -> {now}')
    # typing
    pg.evaluate("document.querySelector('.sn-scroll').scrollTop = 0"); pg.click('#sn-code'); pg.keyboard.type('AB')
    srv.open = [{"Code": "WXYZ", "Host": "Anna", "Names": ["Anna"], "ItemType": "Movie", "CanClose": False, "InIt": False, "Solo": False}]
    for ch in 'CD': pg.wait_for_timeout(2600); pg.keyboard.type(ch)
    check('while someone types a code the page waits', 'Anna' not in pg.inner_text('.sn-screen'))
    pg.wait_for_function("document.body.innerText.includes('Anna')", timeout=12000); pg.keyboard.type('E')
    check('a session opened by someone else does not stop who is typing the code', pg.evaluate("document.querySelector('#sn-code').value") == 'ABCDE', pg.evaluate("document.querySelector('#sn-code').value"))
    # genres race
    pg.evaluate("document.querySelector('[data-a=type][data-v=Series]').click(); document.querySelector('[data-a=type][data-v=Movie]').click()"); pg.wait_for_timeout(600)
    check('genres are those of what is chosen', 'Soap' not in pg.inner_text('.sn-screen'))
    # share on http
    pg.evaluate("document.querySelector('[data-a=joinOpen]').click()"); pg.wait_for_selector('[data-a=share]')
    pg.click('[data-a=share]'); pg.wait_for_timeout(300)
    check('the link is copied without https too', pg.evaluate("!!document.querySelector('.sn-toast')"))
    # polls that overlap
    srv, pg = page(); srv.open = []; pg.fill('#sn-code', CODE); pg.click('[data-a=joinTyped]'); pg.wait_for_selector('[data-a=toSwipe]'); pg.click('[data-a=toSwipe]')
    pg.evaluate("""() => { const f = window.fetch; window.fetch = (u, o) => /since=/.test(u) ? f(u, o).then(r => new Promise(d => setTimeout(() => d(r), 2500))) : f(u, o); }""")
    srv.seq = 1; srv.events = [{"Seq": 1, "Type": "heartbreak", "From": "Anna", "Title": "Film 1", "ItemId": "id1"}]
    pg.wait_for_timeout(6500); n = 0
    while pg.query_selector('.sn-layer') and n < 6:
        n += 1; pg.evaluate("document.querySelector('.sn-layer [data-a=closeLayer], .sn-layer [data-a]').click()"); pg.wait_for_timeout(250)
    check('on a slow network the same news comes once', n == 1, f'{n} times')
    # leaving with a poll in flight
    pg.wait_for_timeout(1100); pg.evaluate("document.querySelector('[data-a=menu]').click()"); pg.wait_for_timeout(200); pg.evaluate("document.querySelector('[data-a=askEnd]').click()"); pg.wait_for_timeout(200); pg.evaluate("document.querySelector('[data-a=endSession]').click()"); pg.wait_for_timeout(3200)
    pg.evaluate('PopcornMatch.close(); PopcornMatch.open()'); pg.wait_for_timeout(500)
    check('a session that was ended stays ended', pg.evaluate("!!document.querySelector('[data-a=create]')"))
    # resume after a network failure
    srv, pg = page(); pg.fill('#sn-code', CODE); pg.click('[data-a=joinTyped]'); pg.wait_for_selector('[data-a=toSwipe]'); pg.reload(); pg.wait_for_function('window.PopcornMatch'); pg.evaluate('PopcornMatch.open()'); pg.wait_for_selector('[data-a=join]')
    srv.fail['/Join'] = 1; pg.click('[data-a=join]'); pg.wait_for_timeout(600)
    check('without network for a moment you can still go back in', pg.evaluate("!!document.querySelector('[data-a=join]')"))
    # deck that fails after joining
    srv, pg = page(); srv.fail['/Deck'] = 1; pg.fill('#sn-code', CODE); pg.click('[data-a=joinTyped]'); pg.wait_for_timeout(800); pg.evaluate('PopcornMatch.close(); PopcornMatch.open()'); pg.wait_for_timeout(400)
    check('titles that do not arrive do not leave an empty session', pg.evaluate("!!document.querySelector('[data-a=create]')"))
    # scan
    srv, pg = page('http://localhost:8096'); pg.evaluate("document.querySelector('[data-a=scan]').click()"); pg.wait_for_function("(v => v && v.videoWidth > 0)(document.querySelector('.sn-scan-video'))", timeout=8000)
    srv.open = [{"Code": "WXYZ", "Host": "Anna", "Names": ["Anna"], "ItemType": "Movie", "CanClose": False, "InIt": False, "Solo": False}]; pg.wait_for_timeout(6000)
    check('the camera keeps showing when someone opens a session', pg.evaluate("(v => !!v && v.videoWidth > 0 && !v.paused)(document.querySelector('.sn-scan-video'))"))
    # a vote while the titles are being read again
    srv, pg = page(); pg.fill('#sn-code', CODE); pg.click('[data-a=joinTyped]'); pg.wait_for_selector('[data-a=toSwipe]'); pg.click('[data-a=toSwipe]')
    pg.evaluate("""() => { const f = window.fetch; window.fetch = (u, o) => /Deck/.test(u) ? f(u, o).then(r => new Promise(d => setTimeout(() => d(r), 1500))) : f(u, o); }""")
    srv.seq = 1; srv.events = [{"Seq": 1, "Type": "titles", "From": "Anna", "Message": "in"}]; pg.wait_for_timeout(1600); pg.click('[data-a=like].like'); pg.wait_for_timeout(2200)
    check('a title voted while the list is read again does not come back', pg.evaluate("document.querySelector('.sn-card.top').dataset.id") == 'id2', pg.evaluate("document.querySelector('.sn-card.top').dataset.id"))
    # big screen
    srv, pg = page(); srv.open = [{"Code": CODE, "Host": "Anna", "Names": ["Anna"], "ItemType": "Movie", "CanClose": False, "InIt": False, "Solo": False}]
    items = [card(1), card(2), card(3)]
    srv.board = {"Host": "Anna", "Code": CODE, "Participants": [{"Name": "Anna", "Voted": 1}], "DeckSize": 7, "Matches": items, "Wheel": {"Id": 5, "Items": items, "Winner": -1, "Turns": 5, "Waiting": ["Anna"], "Pushes": {}}}
    pg.wait_for_selector('[data-a=boardOpen]', timeout=9000); pg.click('[data-a=boardOpen]'); pg.wait_for_selector('.sn-wheel', timeout=5000)
    srv.board["Wheel"]["Winner"] = 1; pg.wait_for_timeout(1800)
    check('the big screen shows the wheel turning', pg.evaluate("(g => !!g && /rotate/.test(g.style.transform))(document.querySelector('.sn-wheel-rot'))"))
    pg.wait_for_timeout(6500); check('then the film that came out', 'Film 2' in (pg.query_selector('.sn-board-winner').inner_text() if pg.query_selector('.sn-board-winner') else ''))
    srv.board["Wheel"] = None; srv.board["Matches"] = items + [card(4, "Quarto")]; pg.wait_for_timeout(4500)
    check('and goes on with what comes next', 'Quarto' in pg.inner_text('.sn-board'))
    b.close()
print('PAGE OK' if all(res) else 'PAGE FAILED')
sys.exit(0 if all(res) else 1)
