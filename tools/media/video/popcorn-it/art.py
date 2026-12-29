"""Popcorn Match film, step 1: posters, the film on the TV, the texts"""
import os
HERE=os.path.dirname(os.path.abspath(__file__));ROOT=os.path.abspath(HERE+'/../../../..');OUT=os.environ.get('REEF_OUT','/tmp/reef-media');W0=OUT+'/popcorn-it'
for q0 in('txt','tv','tvs','tvn','m','g'): os.makedirs(W0+'/'+q0,exist_ok=True)
os.chdir(W0)
import json
from playwright.sync_api import sync_playwright
from PIL import Image
def small(k): Image.open(f'{k}.jpg').resize((20,30),Image.LANCZOS).save(f'{k}s.jpg',quality=92)
F='file://'+ROOT+'/docs/'
FONT=f"@font-face{{font-family:Fira;src:url({F}fonts/fira-sans-900.woff2);font-weight:900}}@font-face{{font-family:DM;src:url({F}fonts/dm-sans.woff2);font-weight:100 1000}}"
def poster(bg,art,title,col,sub):
    lines=''.join(f'<div>{l}</div>' for l in title)
    return f'<style>{FONT}*{{margin:0}}body{{width:600px;height:900px;position:relative;overflow:hidden;background:{bg}}}svg{{position:absolute;inset:0}}#t{{position:absolute;left:44px;bottom:40px;font:900 76px/.95 Fira;color:{col};text-transform:uppercase}}#s{{font:600 21px DM;margin-top:16px;opacity:.85}}</style><svg viewBox="0 0 600 900">{art}</svg><div id=t>{lines}<div id=s style="text-transform:none">{sub}</div></div>'
stars=''.join(f'<circle cx="{(i*197)%600}" cy="{(i*131)%470}" r="{1+i%3*.7}" fill="#fff" opacity="{.35+i%4*.15}"/>' for i in range(46))
SIGN='''<g><rect x="0" y="0" width="14" height="250" fill="#120b22"/><rect x="-62" y="-20" width="140" height="92" rx="10" fill="#1d1033" stroke="#ff5f8f" stroke-width="5"/><text x="8" y="22" text-anchor="middle" font-family="Fira" font-size="27" fill="#ffd9a0">MOTEL</text><text x="8" y="55" text-anchor="middle" font-family="Fira" font-size="27" fill="#ff7aa2">SATURNO</text></g>'''
SAT='''<g transform="rotate(-18)"><path d="M-245 0a245 58 0 0 1 490 0" fill="none" stroke="#ffcf87" stroke-width="20" opacity=".65"/><circle r="140" fill="#f2a65a"/><path d="M-138 -22a140 140 0 0 1 276 0zM-131 48a140 140 0 0 0 262 0z" fill="#d97f4b" opacity=".5"/><path d="M-245 0a245 58 0 0 0 490 0" fill="none" stroke="#ffdca6" stroke-width="20"/></g>'''
P={
'id1':poster('linear-gradient(#cfe3ea,#7fa9b8 60%,#4e7d8f)','<path d="M0 520L130 330 240 470 350 260 600 540V900H0z" fill="#f4f8fa"/><path d="M0 560L150 440 300 560 460 430 600 560V900H0z" fill="#b9d1da"/><rect y="600" width="600" height="300" fill="#234552"/><g transform="translate(60 530)"><rect width="190" height="62" rx="12" fill="#c8412f"/><rect x="200" width="150" height="62" rx="8" fill="#e0b04a"/><rect x="360" width="150" height="62" rx="8" fill="#e0b04a"/><g fill="#fff7dc"><rect x="16" y="14" width="34" height="22"/><rect x="62" y="14" width="34" height="22"/><rect x="216" y="14" width="28" height="22"/><rect x="256" y="14" width="28" height="22"/><rect x="300" y="14" width="28" height="22"/><rect x="376" y="14" width="28" height="22"/><rect x="416" y="14" width="28" height="22"/><rect x="460" y="14" width="28" height="22"/></g></g><rect y="594" width="600" height="8" fill="#132d37"/>',['Il treno','del nord'],'#fff','Un film inventato'),
'id2':poster('#f7d44c','<g transform="translate(330 270) rotate(-24)"><ellipse rx="205" ry="150" fill="#fff3b0"/><path d="M-230 0q28-24 32 0-4 24-32 0zM230 0q-28-24-32 0 4 24 32 0z" fill="#fff3b0"/></g><g transform="translate(180 480) rotate(14)"><ellipse rx="130" ry="96" fill="#ef9f27"/></g><path d="M300 110q90-90 190-30-70 90-190 30z" fill="#2f7d4f"/>',['Stagione','di limoni'],'#23402c','Un film inventato'),
'id3':poster('linear-gradient(#140c2e,#43205c 48%,#c4506b 72%,#f2a65a)',stars+f'<g transform="translate(320 250)">{SAT}</g><path d="M0 610Q150 580 300 606T600 590V900H0z" fill="#1a0f2a"/><g transform="translate(470 420)">{SIGN}</g>',['Motel','Saturno'],'#ffe9c9','Un film inventato'),
'id4':poster('#17132f','<circle cx="300" cy="300" r="170" fill="none" stroke="#f0a25c" stroke-width="40"/><circle cx="300" cy="300" r="30" fill="#f0a25c"/>',['Orbita','Zero'],'#fff','Un film inventato'),
}
TV=f'''<style>{FONT}*{{margin:0}}body{{width:1120px;height:630px;overflow:hidden;background:#000}}</style><svg width="1120" height="630" viewBox="0 0 1120 630"><defs><linearGradient id="s" x2="0" y2="1"><stop stop-color="#0d0822"/><stop offset=".5" stop-color="#43205c"/><stop offset=".8" stop-color="#c4506b"/><stop offset="1" stop-color="#f2a65a"/></linearGradient></defs><rect width="1120" height="630" fill="url(#s)"/><g id="st">{''.join(f'<circle cx="{(i*263)%1160}" cy="{(i*97)%330}" r="{1+i%3*.6}" fill="#fff" opacity="{.3+i%4*.15}"/>' for i in range(70))}</g><g id="sat">{SAT}</g><path id="h1" d="M-60 470Q200 420 520 455T1200 430V640H-60z" fill="#3a1a45"/><path id="h2" d="M-60 520Q300 490 640 512T1240 500V640H-60z" fill="#170d26"/><g id="sg">{SIGN}</g><path d="M430 640L548 512h22L760 640z" fill="#0e0818"/><g id="car"><ellipse cx="0" cy="0" rx="26" ry="7" fill="#ffe9b0" opacity=".55"/><circle cx="-8" r="4.5" fill="#fff6d8"/><circle cx="8" r="4.5" fill="#fff6d8"/></g><g id="ti" font-family="Fira" fill="#ffe9c9" text-anchor="middle"><text x="462" y="412" font-size="74" letter-spacing="6">MOTEL SATURNO</text></g><rect width="1120" height="630" id="bk" fill="#000"/></svg><script>
function draw(t){{const s=(i,v)=>document.getElementById(i).setAttribute('transform',v);s('sat',`translate(${{330+t*9}} ${{205-t*8}}) scale(.76)`);s('st',`translate(${{-t*4}} 0)`);s('h1',`translate(${{-t*7}} 0)`);s('h2',`translate(${{-t*13}} 0)`);s('sg',`translate(${{900-t*13}} 300) scale(1.05)`);let k=Math.min(1,t/4);s('car',`translate(${{560+k*30}} ${{516+k*k*70}}) scale(${{.4+k*k*1.6}})`);document.getElementById('ti').setAttribute('opacity',Math.max(0,Math.min(1,(t-1)/.7)));document.getElementById('bk').setAttribute('opacity',Math.max(0,1-t/.7))}}</script>'''
C='#eef1f8';A='#a99bff'
T={'t1':'Cosa guardiamo<br><b>stasera?</b>','t2':'Tutti scorrono<br>gli stessi film,<br><b>ognuno dal suo<br>telefono.</b>','t3':'Quando uno piace<br>a tutti e due,<br><b>è un match.</b>','t5':'Poi scegliete<br><b>dove guardarlo.</b>','t4':'E il film <b>parte sulla TV.</b>'}
with sync_playwright() as p:
    b=p.chromium.launch(channel='chrome',args=['--no-sandbox','--allow-file-access-from-files'])
    g=b.new_page(viewport={'width':600,'height':900})
    def go(pg,h,n): open(f'{n}.html','w').write('<!doctype html><meta charset=utf-8>'+h); pg.goto(f'file://{os.getcwd()}/{n}.html'); pg.evaluate('document.fonts.ready'); pg.wait_for_timeout(150)
    for k,h in P.items(): go(g,h,k); g.screenshot(path=f'{k}.jpg',type='jpeg',quality=92);small(k)
    g=b.new_page(viewport={'width':1120,'height':630}); go(g,TV,'tv')
    for i in range(126): g.evaluate(f'draw({i/30})'); g.screenshot(path=f'tv/{i:03d}.jpg',type='jpeg',quality=92)
    # The same film without its title (for Scribe's video), and without the car, for the subtitles over it.
    g.add_style_tag(content='#ti{display:none}')
    for i in range(260): g.evaluate(f'draw({i/30})'); g.screenshot(path=f'tvs/{i:03d}.jpg',type='jpeg',quality=92)
    g.add_style_tag(content='#car{display:none}')
    for i in range(190): g.evaluate(f'draw({1.2+i/30})'); g.screenshot(path=f'tvn/{i:03d}.jpg',type='jpeg',quality=92)
    g=b.new_page(viewport={'width':1920,'height':1080})
    for k,h in T.items():
        w,s=(760,86) if k!='t4' else (1200,64)
        if k=='t5': s=74
        go(g,f'<style>{FONT}body{{margin:0;background:transparent}}#x{{display:inline-block;padding:10px;font:600 {s}px/1.12 DM;letter-spacing:-.025em;color:{C};white-space:nowrap}}b{{font-weight:800;color:{A}}}</style><div id=x>{h}</div>',k); g.locator('#x').screenshot(path=f'txt/{k}.png',omit_background=True)
    go(g,f'<style>{FONT}body{{margin:0;background:transparent;width:1920px;height:1080px;display:flex;flex-direction:column;align-items:center;justify-content:center;font-family:DM;color:{C}}}img{{width:190px;border-radius:44px}}h1{{font:800 116px/1 DM;letter-spacing:-.035em;margin:44px 0 26px}}p{{margin:0;font-size:44px;font-weight:500;color:#c3c9d8}}u{{text-decoration:none;margin-top:58px;font-size:36px;font-weight:600;color:{A}}}</style><img src="{F}popcorn-match/img/logo.png"><h1>Popcorn Match</h1><p>Un plugin per Jellyfin 12, parte di Reef</p><u>github.com/Devengreys25/jellyfin-reef</u>','end'); g.screenshot(path='txt/end.png',omit_background=True)
    b.close()
