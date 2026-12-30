"""Pictures for posts, 1920x1080, in English: real screens of the plugins with a line of text beside them.
Needs video/popcorn-en/art.py and phones.py, and the video of Scribe (video/make.py go scribe-en), run before.
posts.py [folder with m/ and g/ of the phones] [scribe-en.mp4]"""
import base64, os, subprocess, sys
from playwright.sync_api import sync_playwright
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(HERE + "/../.."); OUT = os.environ.get("REEF_OUT", "/tmp/reef-media") + "/posts"
os.makedirs(OUT, exist_ok=True)
PHONES = sys.argv[1] if len(sys.argv) > 1 else os.path.dirname(OUT) + "/popcorn-en"
FILM = sys.argv[2] if len(sys.argv) > 2 else os.path.dirname(OUT) + "/video/scribe-en.mp4"
data = lambda p, t="jpeg": f"data:image/{t};base64," + base64.b64encode(open(p, "rb").read()).decode()
img = lambda p, n: data(f"{ROOT}/docs/{p}/img/{n}-en.jpg")
hand = lambda k, n: data(f"{PHONES}/{k}/{n:04d}.jpg")
phone = lambda s, css="", w=400, y=0: f'<div class="ph" style="width:{w}px;{css}"><i style="background-image:url({s});background-position:0 {y}px"></i></div>'
win = lambda s, css, size="cover", pos="0 0": f'<div class="win" style="{css};background-image:url({s});background-size:{size};background-position:{pos}"></div>'

def looks():
    names, out = ["Netflix", "Large, on a box", "High contrast", "Two languages"], ""
    for i, (t, n) in enumerate(zip((19.2, 22.2, 23.7, 26.7), names)):
        f = f"{OUT}/look{i}.png"; subprocess.run(["ffmpeg", "-v", "error", "-y", "-ss", str(t), "-i", FILM, "-frames:v", "1", "-vf", "crop=1050:560:755:405", f], check=True)
        out += f'<div class="look" style="left:{(i % 2) * 548}px;top:{(i // 2) * 360}px"><img src="{data(f, "png")}"><b>{n}</b></div>'; os.remove(f)
    return out

PM, HC, SR, WN, SC = ("popcorn-match", "Popcorn Match", "#a99cf8"), ("healthcheck", "Health Check", "#e6b184"), ("seriesradar", "Series Radar", "#8fb2f2"), ("whatsnext", "What's Next", "#b9a4f7"), ("scribe", "Scribe", "#f2ae6c")
SHOTS = {
    "popcorn-match-1-swipe": (PM, "Swipe on films<br><b>together.</b>", "Everyone on their own phone,<br>on the films you already have.", lambda: phone(hand("m", 276), "left:130px;top:104px;transform:rotate(-4deg)", 410) + phone(hand("g", 220), "left:620px;top:104px;transform:rotate(4deg)", 410)),
    "popcorn-match-2-match": (PM, "You all like it?<br><b>It’s a match.</b>", "Play it on the TV from there,<br>or keep swiping.", lambda: phone(hand("m", 331), "left:130px;top:104px;transform:rotate(-4deg)", 410) + phone(hand("g", 331), "left:620px;top:104px;transform:rotate(4deg)", 410)),
    "popcorn-match-3-join": (PM, "Scan the code<br><b>and you’re in.</b>", "Guests don’t need an account:<br>the host lets them in.", lambda: phone(img(PM[0], "qr"), "left:130px;top:104px;transform:rotate(-4deg)", 410) + phone(img(PM[0], "guest"), "left:620px;top:104px;transform:rotate(4deg)", 410)),
    "popcorn-match-4-undecided": (PM, "Still can’t<br><b>decide?</b>", "Spin the wheel,<br>or go head-to-head.", lambda: phone(img(PM[0], "wheel"), "left:130px;top:104px;transform:rotate(-4deg)", 410) + phone(img(PM[0], "tourney"), "left:620px;top:104px;transform:rotate(4deg)", 410)),
    "popcorn-match-5-tv": (PM, "Follow it<br><b>on the TV.</b>", "Votes, matches and the code<br>to join, on the big screen.", lambda: win(img(PM[0], "board"), "left:0;top:237px;width:1078px;height:606px")),
    "scribe": (SC, "Subtitles in<br><b>the look you like.</b>", "Made from the audio on your<br>own server, or found online.", lambda: '<div style="position:absolute;top:190px;left:0">' + looks() + "</div>"),
    "health-check": (HC, "Finds the files<br><b>that are broken.</b>", "Then fixes what can be fixed,<br>if you say so.", lambda: win(img(HC[0], "list"), "left:0;top:232px;width:1180px;height:614px", "1500px auto")),
    "series-radar": (SR, "What’s missing,<br><b>what’s coming.</b>", "Your series compared<br>with their TV schedule.", lambda: win(img(SR[0], "month"), "left:0;top:244px;width:1078px;height:592px", "1062px auto", "8px 10px")),
    "whats-next": (WN, "What to watch next,<br><b>from your shelf.</b>", "A short message for each user:<br>email, Telegram, Discord, ntfy.", lambda: phone(img(WN[0], "email-dark"), "left:130px;top:104px;transform:rotate(-4deg)", 410) + phone(img(WN[0], "email-light"), "left:620px;top:104px;transform:rotate(4deg)", 410)),
}
CSS = f"""@font-face{{font-family:DM;src:url(data:font/woff2;base64,{base64.b64encode(open(ROOT + '/docs/fonts/dm-sans.woff2', 'rb').read()).decode()});font-weight:100 1000}}
*{{box-sizing:border-box;margin:0}}body{{width:1920px;height:1080px;overflow:hidden;font-family:DM;color:#eef1f8;background:radial-gradient(900px 700px at 82% 8%,#2b2748,transparent),radial-gradient(800px 700px at 8% 100%,#1d1b36,transparent),#0b0e16}}
.t{{position:absolute;left:90px;top:0;height:1080px;width:640px;display:flex;flex-direction:column;justify-content:center}}.n{{display:flex;align-items:center;gap:18px;font:600 34px DM;color:#c3c8d6;margin-bottom:44px}}.n img{{width:64px;height:64px;border-radius:15px}}
h1{{font:600 68px/1.1 DM;letter-spacing:-.03em;white-space:nowrap}}h1 b{{font-weight:800;color:var(--c)}}p{{font:450 33px/1.42 DM;color:#aab1c2;margin-top:34px}}
.v{{position:absolute;left:770px;top:0;width:1150px;height:1080px}}.ph{{position:absolute;aspect-ratio:430/895;border-radius:56px;background:#05060a;padding:12px;box-shadow:0 0 0 2px #3a4056,0 50px 90px #000a}}.ph i{{display:block;width:100%;height:100%;border-radius:45px;background-size:100% auto;background-repeat:no-repeat;background-color:#0E1018}}
.win{{position:absolute;background-color:#101010;border-radius:22px;background-repeat:no-repeat;box-shadow:0 0 0 2px #343a4e,0 50px 100px #000a}}.look{{position:absolute;width:530px}}.look img{{width:530px;height:283px;object-fit:cover;border-radius:18px;box-shadow:0 0 0 2px #343a4e,0 24px 50px #0008;display:block}}.look b{{display:block;font:600 26px DM;color:#c3c8d6;margin:14px 4px}}"""
with sync_playwright() as p:
    b = p.chromium.launch(channel="chrome"); g = b.new_page(viewport={"width": 1920, "height": 1080})
    for name, ((slug, title, colour), head, text, view) in SHOTS.items():
        g.set_content(f'<style>{CSS}</style><body style="--c:{colour}"><div class="t"><div class="n"><img src="{data(f"{ROOT}/docs/{slug}/img/logo.png", "png")}">{title} for Jellyfin</div><h1>{head}</h1><p>{text}</p></div><div class="v">{view()}</div>')
        g.evaluate("document.fonts.ready"); g.wait_for_timeout(250)
        wide = g.evaluate("(()=>{const r=document.createRange();r.selectNodeContents(document.querySelector('h1'));return r.getBoundingClientRect().right})()")
        g.screenshot(path=f"{OUT}/{name}.png"); print(name, round(wide), flush=True)
    b.close()
