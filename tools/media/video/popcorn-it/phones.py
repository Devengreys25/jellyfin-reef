"""Step 2: the two phones, filmed from the real page with a pretend server"""
import os
HERE=os.path.dirname(os.path.abspath(__file__));ROOT=os.path.abspath(HERE+'/../../../..');OUT=os.environ.get('REEF_OUT','/tmp/reef-media');W0=OUT+'/popcorn-it'
for q0 in('txt','tv','tvs','tvn','m','g'): os.makedirs(W0+'/'+q0,exist_ok=True)
os.chdir(W0)
import json,re,sys
from playwright.sync_api import sync_playwright
W=ROOT+'/plugins/PopcornMatch/Jellyfin.Plugin.PopcornMatch/Web/'
JS=open(W+'client.js',encoding='utf8').read();CSS=open(W+'client.css',encoding='utf8').read()
STOP=float(sys.argv[1]) if len(sys.argv)>1 else 16.6
def card(i,t,y,m,g,o,r,c): return {"Id":i,"Title":t,"Year":y,"RuntimeMinutes":m,"Genres":g,"Overview":o,"Rating":r,"CriticRating":c}
D=[card('id1',"Il treno del nord",2019,112,['Drammatico'],"All'ultimo viaggio un capotreno ritrova la passeggera lasciata a terra.",7.2,81),card('id2',"Stagione di limoni",2021,98,['Commedia'],"Due cugine rivali ereditano lo stesso limoneto, e la stessa cucina.",6.9,74),card('id3',"Motel Saturno",2024,117,['Fantascienza'],"L'ultimo motel prima delle stelle ha una stanza libera, e due ospiti.",8.3,94),card('id4',"Orbita Zero",2023,128,['Fantascienza'],"Una stazione orbitante perde i contatti con la Terra.",8.1,92)]
votes={}
class U:
    def __init__(s,me): s.me=me;s.ev=[];s.seq=0
    def deck(s): return [{"Card":c,"MyVote":votes.get((s.me,c['Id'])),"Matched":False,"Saved":False,"SuperFrom":[]} for c in D]
    def state(s,since=0):
        o='Giulia' if s.me=='Marco' else 'Marco'; L=lambda n:sum(v=='like' for (a,_),v in votes.items() if a==n)
        ps=[{"Name":n,"IsMe":n==s.me,"IsHost":n=='Marco',"Voted":0,"Likes":L(n)} for n in ('Marco','Giulia')]
        return {"Code":"K7Q2","Mode":"group","Filters":{"ItemType":"Movie","MaxRuntimeMinutes":150},"LastSeq":s.seq,"Events":[e for e in s.ev if e['Seq']>since],"Matches":[],"UndoLeft":3,"SuperLikesLeft":1,"Participants":ps}
users={}
def handle(u,route):
    r=route.request;path=re.sub(r'^https?://[^/]+','',r.url)
    ok=lambda o:route.fulfill(status=200,content_type='application/json',body=json.dumps(o))
    if path.startswith('/web/'): return route.fulfill(content_type='text/html',body='<!DOCTYPE html><html lang="it"><meta charset="utf-8"><body style="margin:0;background:#0b0e14"><script>window.ApiClient={getUrl:p=>location.origin+"/"+p,accessToken:()=>"t",deviceId:()=>"d",serverId:()=>"s",serverAddress:()=>location.origin,getCurrentUserId:()=>"u"}</script><script src="/client.js"></script></body></html>')
    if 'client.js' in path: return route.fulfill(content_type='application/javascript',body=JS)
    if 'client.css' in path: return route.fulfill(content_type='text/css',body=CSS)
    m=re.search(r'Items/(id\d)/Images',path)
    if m: return route.fulfill(content_type='image/jpeg',body=open(f"{m[1]}{'s' if int(re.search(r'fillHeight=(\d+)',path)[1])<250 else ''}.jpg",'rb').read())
    if path.endswith('/Config'): return ok({"Language":"it","EnableSoloMode":True,"EnableSuperLike":True,"MaxUndo":3,"DefaultMaxRuntimeMinutes":150,"PollSeconds":1})
    if '/Genres' in path or '/Evenings' in path: return ok([])
    if path.endswith('/Sessions') and r.method=='GET': return ok([])
    if '/Join' in path: return ok(u.state())
    if '/Deck' in path: return ok(u.deck())
    if '/Devices' in path: return ok([{"SessionId":"tv","Name":"TV del salotto","Client":"Jellyfin Android TV"},{"SessionId":"b","Name":"Camera","Client":"Jellyfin Web"}])
    if '/Play' in path: return ok(None)
    if '/Vote' in path:
        b=json.loads(r.post_data);votes[(u.me,b['ItemId'])]=b['Kind'];o=users['Giulia' if u.me=='Marco' else 'Marco']
        new=b['Kind']=='like' and votes.get((o.me,b['ItemId']))=='like'
        if new: o.seq+=1;o.ev.append({"Seq":o.seq,"Type":"match","From":u.me,"ItemId":b['ItemId'],"Title":''})
        return ok({"SuperLikesLeft":1,"UndoLeft":3,"NewMatch":new})
    if 'since=' in path: return ok(u.state(int(path.split('since=')[-1].split('&')[0])))
    return ok(None)
STEP='''()=>{for(const a of document.getAnimations()){if(a._t===undefined){a._t=+a.currentTime||0;try{a.pause()}catch(e){}}a._t+=1000/30;const end=a.effect.getComputedTiming().endTime;if(a._t>=end){try{a.finish()}catch(e){}}else a.currentTime=a._t}}'''
DOT='''([x,y,o])=>{let d=document.getElementById('dot');if(!d){d=document.createElement('div');d.id='dot';d.style.cssText='position:fixed;width:46px;height:46px;margin:-23px;border-radius:50%;background:rgba(255,255,255,.34);border:2px solid rgba(255,255,255,.8);box-sizing:border-box;z-index:2147483647;pointer-events:none';document.documentElement.appendChild(d)}d.style.left=x+'px';d.style.top=y+'px';d.style.opacity=o}'''
def ease(k): return k*k*(3-2*k)
with sync_playwright() as p:
    b=p.chromium.launch(channel='chrome',args=['--no-sandbox'])
    pg={}
    for n in ('Marco','Giulia'):
        u=users[n]=U(n);c=b.new_context(viewport={'width':390,'height':812},device_scale_factor=430/390,locale='it-IT');q=pg[n]=c.new_page();q.on('pageerror',lambda e:print('ERR',e))
        q.route('**/*',lambda r,_q,u=u:handle(u,r));q.clock.install();q.goto('http://localhost:8096/web/index.html#/home');q.wait_for_function('window.PopcornMatch');q.evaluate('PopcornMatch.open()');q.wait_for_selector('#sn-code');q.fill('#sn-code','K7Q2');q.click('[data-a=joinTyped]');q.wait_for_selector('[data-a=toSwipe]');q.click('[data-a=toSwipe]');q.wait_for_selector('.sn-card.top')
        q.wait_for_timeout(1500);q.clock.pause_at(__import__('datetime').datetime.now()+__import__('datetime').timedelta(seconds=30));q.wait_for_timeout(300)
        q.evaluate('document.getAnimations().forEach(a=>{try{a.finish()}catch(e){}})')
    # (chi, inizio, direzione)
    swipes=[('Marco',3.1,-1),('Giulia',3.7,-1),('Giulia',5.2,-1),('Marco',5.7,-1),('Giulia',7.3,1),('Marco',8.8,1)]
    taps=[('Marco',13.7,'[data-a=devices]'),('Marco',15.1,'[data-n="TV del salotto"]')]
    DUR=.8;done=set()
    for f in range(int(STOP*30)):
        t=f/30
        for n,q in pg.items():
            for w,s,d in swipes:
                if w!=n: continue
                k=(t-s)/DUR
                x0=195-d*40
                if -0.2<=k<0: q.evaluate(DOT,[x0,430,1+k/0.2])
                if 0<=k<1/(DUR*30): q.mouse.move(x0,430);q.mouse.down()
                if 0<=k<=1:
                    x=x0+d*175*ease(k);q.mouse.move(x,430-10*ease(k));q.evaluate(DOT,[x,430-10*ease(k),1])
                if 1<k<=1+1/(DUR*30): q.mouse.up();q.evaluate(DOT,[0,0,0])
            for w,s,sel in taps:
                if w!=n: continue
                k=t-s
                if -.35<=k<.12:
                    if abs(k+.35)<.02: bx=q.locator(sel).bounding_box();q._c=(bx['x']+bx['width']*.62,bx['y']+bx['height']/2)
                    q.evaluate(DOT,[*q._c,min(1,(k+.35)/.2)])
                if k>=0 and sel not in done: done.add(sel);q.locator(sel).evaluate('e=>e.click()')
                if .12<=k<.12+1/30: q.evaluate(DOT,[0,0,0])
            q.clock.run_for(33 if f%3 else 34);q.evaluate(STEP);q.evaluate('new Promise(r=>r())')
            q.screenshot(path=f'{n[0].lower()}/{f:04d}.jpg',type='jpeg',quality=92,animations='allow')
        if f%60==0: print(t,flush=True)
    b.close()
