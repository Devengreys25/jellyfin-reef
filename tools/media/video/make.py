"""The videos of Health Check, Series Radar, What's Next and Scribe: the pictures of the guides moved by a camera, with texts.
make.py prev scribe-it    a sheet of the main moments (always first)
make.py go scribe-it ...  the videos, 1920x1080
Scribe's needs popcorn-<lang>/art.py (the film) and ../scribe/window.py (the window) run before."""
import os
HERE=os.path.dirname(os.path.abspath(__file__));ROOT=os.path.abspath(HERE+'/../../..');OUT=os.environ.get('REEF_OUT','/tmp/reef-media');os.makedirs(OUT+'/video',exist_ok=True);os.chdir(OUT+'/video')
import cv2,numpy as np,subprocess,sys,os
from playwright.sync_api import sync_playwright
sys.argv,av=['x','p'],sys.argv
D=ROOT+'/docs/';F='file://'+D
src='import cv2'+open(HERE+'/popcorn-en/comp.py').read().split('import cv2',1)[1].split("pd,pa,po,pm=device")[0]
exec(src)
PX,PY,QW,QH=745,110,1070,860
def P(n,p,l):
    i=cv2.imread(OUT+f'/scribe-dialogv-{l}.png' if n=='dialog' else f'{D}{p}/img/{n}-{l}.jpg')
    if n=='fixresults':
        c=np.zeros((2000,2560,3),np.uint8);c[:]=i[4,4];k=870 if l=='en' else 850;c[560:560+k]=i[:k];i=c
    return i
def cam(ks,t):
    if t<=ks[0][0]: return ks[0][1:]
    for a,b in zip(ks,ks[1:]):
        if t<=b[0]:
            k=io((t-a[0])/(b[0]-a[0]));return tuple(x+(y-x)*k for x,y in zip(a[1:],b[1:]))
    return ks[-1][1:]
MIP={}
def view(key,img,c,w=QW,h=QH):
    x,y,vw=c;s=w/vw;lv=0
    while s*2**(lv+1)<=1.0001: lv+=1
    m=MIP.setdefault(key,[img])
    while len(m)<=lv: m.append(cv2.resize(m[-1],None,fx=.5,fy=.5,interpolation=cv2.INTER_AREA))
    q=s*2**lv
    return cv2.warpAffine(m[lv],np.float32([[q,0,-x*s],[0,q,-y*s]]),(w,h),flags=cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)
C=lambda en,it:{'en':en,'it':it}
V={
'healthcheck':dict(name='Health Check',col='#e6b184',shots=[
 ('overview',0,3.5,[(0,0,0,2280),(3.6,30,120,1700)]),('live',3.5,7.7,[(3.5,20,0,1560),(7.8,30,250,1240)]),
 ('list',7.7,12.6,[(7.7,20,360,1750),(8.6,20,360,1750),(12.6,20,1350,1750)]),('fix',12.6,17.2,[(12.6,0,0,2280),(14.4,560,400,1440),(17.2,560,400,1440)]),
 ('fixresults',17.2,21.2,[(17.2,10,0,2540),(17.9,10,0,2540),(19.4,40,520,1600),(21.2,40,520,1600)])],
 caps=[(.25,3.2,C('Is your library<br><b>in good shape?</b>','La tua libreria<br><b>è a posto?</b>')),(3.6,7.5,C('Health Check<br>looks at<br><b>every file.</b>','Health Check<br>controlla<br><b>ogni file.</b>')),(7.8,12.4,C('It tells you<br><b>what’s wrong</b><br>and where.','Ti dice<br><b>cosa non va</b><br>e dove.')),(12.7,17,C('Nothing changes<br><b>until you say so.</b>','Non tocca niente<br><b>finché non vuoi tu.</b>')),(17.3,21,C('Then it checks<br><b>the result again.</b>','Poi ricontrolla<br><b>il risultato.</b>'))],
 clicks=[('fix',16.2,(1725,1130),(1725,1130))],end=21.2),
'seriesradar':dict(name='Series Radar',col='#8fb2f2',shots=[
 ('soon',0,3.5,[(0,0,0,2300),(3.6,0,60,2150)]),('soon',3.5,7.7,[(3.5,0,60,2150),(5.2,20,560,1760),(7.7,20,560,1760)]),
 ('series',7.7,14.2,[(7.7,0,0,1880),(8.8,0,0,1880),(10.6,100,430,1060),(14.2,100,430,1060)]),('month',14.2,19.2,[(14.2,0,0,2288),(19.2,0,0,2288)])],
 caps=[(.25,3.2,C('Did you miss<br><b>an episode?</b>','Ti sei perso<br><b>un episodio?</b>')),(3.6,7.5,C('Series Radar shows<br><b>what just<br>came out,</b>','Series Radar mostra<br><b>cosa è<br>appena uscito,</b>')),(7.8,11.4,C('<b>what you’re<br>missing,</b><br>one by one,','<b>cosa ti manca,</b><br>episodio<br>per episodio,')),(11.6,14,C('ready to ask for<br><b>with a click,</b>','da chiedere<br><b>con un clic,</b>')),(14.3,19,C('and what’s coming,<br><b>month by month.</b>','e cosa arriva,<br><b>mese per mese.</b>'))],
 clicks=[('series',12.9,(879,842),(879,842))],end=19.2),
'whatsnext':dict(name='What’s Next',col='#b9a4f7',shots=[],
 caps=[(.25,3.1,C('So many films,<br><b>and you never know<br>what to watch?</b>','Tanti film,<br><b>e non sai mai<br>cosa guardare?</b>')),(3.4,7.6,C('What’s Next writes<br><b>to each of you</b>','What’s Next scrive<br><b>a ognuno di voi</b>')),(7.9,12.2,C('with titles you<br>already have, picked<br><b>from your taste.</b>','con titoli che<br>avete già, scelti<br><b>sui vostri gusti.</b>')),(12.5,16.6,C('In the look<br><b>you like.</b>','Con l’aspetto<br><b>che preferite.</b>')),(16.9,20.4,C('By email, Telegram,<br><b>Discord or ntfy.</b>','Per email, Telegram,<br><b>Discord o ntfy.</b>'))],clicks=[],end=20.6),
'scribe':dict(name='Scribe',col='#f2ae6c',shots=[
 ('FILM0',0,3.6,None),('dialog',3.6,7.8,[(3.6,0,0,1128),(5.4,0,233,1128),(7.8,0,233,1128)]),('status',7.8,12,[(7.8,0,240,2280),(12,40,320,1800)]),
 ('FILM1',12,18.2,None),('FILM2',18.2,27.4,None),('check',27.4,31.8,[(27.4,0,0,1448),(31.8,10,190,1230)])],
 caps=[(.25,3.3,C('A film with<br><b>no subtitles?</b>','Un film<br><b>senza sottotitoli?</b>')),(3.7,7.6,C('Look for them<br><b>online,</b> or have<br><b>Scribe make them.</b>','Cercali <b>online</b><br>o falli creare<br><b>a Scribe.</b>')),(7.9,11.8,C('It listens to it<br><b>on your server.</b><i>It takes from minutes to hours:<br>it depends a lot on the computer.</i>','Lo ascolta<br><b>sul tuo server.</b><i>Ci vogliono da pochi minuti a ore:<br>dipende molto dal computer.</i>')),(12.1,18,C('Then it writes them,<br><b>good to look at.</b><i>Each word can light up as it is said:<br>coloured, or on a background.</i>','Poi li scrive,<br><b>belli da vedere.</b><i>Ogni parola può accendersi quando<br>viene detta: colorata o con lo sfondo.</i>')),(27.5,31.6,C('Not sure<br>of a word?<br><b>It asks you.</b>','Non è sicuro<br>di una parola?<br><b>Lo chiede a te.</b>'))],
 clicks=[('dialog',6.7,(411,981),(411,981))],end=31.8)}
FONT=f"@font-face{{font-family:DM;src:url({F}fonts/dm-sans.woff2);font-weight:100 1000}}"
LOOKS=[('Netflix','Netflix',dict(z=4.6,b=500,c='#FFFFFF',o=.16,s=.12,y=7)),('Cinema','Cinema',dict(z=5.2,b=700,c='#F5F5F5',o=.24,s=.1,y=5.5)),('Large, on a box','Grande, con riquadro',dict(z=6.4,b=700,c='#FFFFFF',box=65,y=6)),('High contrast','Alto contrasto',dict(z=5.6,b=700,c='#FFE600',box=90,y=6)),('Custom','Personalizzato',dict(z=5.4,b=700,c='#8FE3FF',o=.22,s=.1,y=8,f='Georgia,Gelasio,serif')),('Two languages','Due lingue insieme',dict(z=4.6,b=500,c='#FFFFFF',o=.16,s=.12,y=7,two=1))]
def css(k):
    z=k['z']
    if 'box' in k: sh='none';bx=f"background:rgba(0,0,0,{k['box']/100});padding:.1em .45em;border-radius:.15em;"
    else:
        o=max(.02,k['o']/z*.9);q=k['s']/z*1.2;bx='';sh=','.join(f'{x*o:.3f}em {y*o:.3f}em 0 #000' for x in(-1,0,1) for y in(-1,0,1) if x or y)+f',0 {q:.3f}em {q*1.5:.3f}em rgba(0,0,0,.6)'
    return f"font-family:{k.get('f','Liberation Sans,Arial,sans-serif')};font-size:{z*8.6:.1f}px;font-weight:{k['b']};color:{k['c']};text-shadow:{sh};line-height:1.25;letter-spacing:.01em;{bx}"
SA,SB,SD=18.2,27.4,1.5
SUB={'en':[['There’s one room left.'],['It faces Saturn,','so you won’t sleep much.']],'it':[['È rimasta una sola stanza.'],['Guarda su Saturno,','quindi dormirete poco.']]}
def texts(p,l):
    v=V[p];o=f'txt/{p}-{l}';os.makedirs(o,exist_ok=True);T=[]
    with sync_playwright() as pw:
        b=pw.chromium.launch(channel='chrome',args=['--no-sandbox','--allow-file-access-from-files']);g=b.new_page(viewport={'width':W,'height':H})
        def go(h):
            open('t.html','w').write('<!doctype html><meta charset=utf-8>'+h);g.goto(f'file://{os.getcwd()}/t.html');g.evaluate('document.fonts.ready');g.wait_for_timeout(80)
        for i,c in enumerate(v['caps']):
            go(f'<style>{FONT}body{{margin:0;background:transparent}}#x{{display:inline-block;padding:10px;font:600 60px/1.13 DM;letter-spacing:-.025em;color:#eef1f8;white-space:nowrap}}b{{font-weight:800;color:{v["col"]}}}i{{display:block;font:500 29px/1.35 DM;letter-spacing:0;color:#aeb6c8;margin-top:26px}}</style><div id=x>{c[2][l]}</div>');n=f'{o}/{i}.png';g.locator('#x').screenshot(path=n,omit_background=True);im=cv2.imread(n,-1);T.append(im)
            if im.shape[1]>590: print('LARGO',p,l,i,im.shape[1])
        go(f'<style>{FONT}body{{margin:0;background:transparent;width:1920px;height:1080px;display:flex;flex-direction:column;align-items:center;justify-content:center;font-family:DM;color:#eef1f8}}img{{width:190px;border-radius:44px}}h1{{font:800 116px/1 DM;letter-spacing:-.035em;margin:44px 0 26px}}p{{margin:0;font-size:44px;font-weight:500;color:#c3c9d8}}u{{text-decoration:none;margin-top:58px;font-size:36px;font-weight:600;color:{v["col"]}}}</style><img src="{F}{p}/img/logo.png"><h1>{v["name"]}</h1><p>{"A plugin for Jellyfin 12, part of Reef" if l=="en" else "Un plugin per Jellyfin 12, parte di Reef"}</p><u>github.com/Devengreys25/jellyfin-reef</u>');g.screenshot(path=o+'/end.png',omit_background=True);T.append(cv2.imread(o+'/end.png',-1))
        S=[]
        if p=='scribe':
            for ls in SUB[l]:
                ws=' '.join(ls).split();R=[]
                for k in range(-1,len(ws)):
                    n=0;h=''
                    for q in ls:
                        for w in q.split(): h+=(f'<span style="background:#ffd23f;color:#111;text-shadow:none;border-radius:.15em;box-shadow:0 0 0 .1em #ffd23f">{w}</span> ' if ls is SUB[l][1] else f'<span style="color:#ffd23f">{w}</span> ') if n==k else f'<span>{w}</span> ';n+=1
                        h+='<br>'
                    go(f'<style>{FONT}body{{margin:0;background:transparent}}#x{{width:1070px;text-align:center;padding:10px 0;box-sizing:border-box;{css(LOOKS[1][2])}}}</style><div id=x>{h}</div>');g.locator('#x').screenshot(path='s.png',omit_background=True);R.append(cv2.imread('s.png',-1))
                S.append(R)
        X=[];Y=[]
        if p=='scribe':
            head={'en':'In the look<br><b>you like.</b>','it':'Nello stile<br><b>che vuoi tu.</b>'}[l]
            for n,k in enumerate(LOOKS):
                li=''.join(f'<div style="font:{700 if j==n else 500} 33px/1.5 DM;letter-spacing:0;color:{v["col"] if j==n else "#7d8598"}">{q[0 if l=="en" else 1]}</div>' for j,q in enumerate(LOOKS))
                go(f'<style>{FONT}body{{margin:0;background:transparent}}#x{{display:inline-block;padding:10px;font:600 60px/1.13 DM;letter-spacing:-.025em;color:#eef1f8;white-space:nowrap}}b{{font-weight:800;color:{v["col"]}}}</style><div id=x>{head}<div style="margin-top:30px">{li}</div></div>');g.locator('#x').screenshot(path='x.png',omit_background=True);X.append(cv2.imread('x.png',-1))
                a='<br>'.join(SUB[l][1]);o='<br>'.join(SUB['it' if l=='en' else 'en'][1]) if k[2].get('two') else ''
                st=css(k[2]);z2=st.replace(f"font-size:{k[2]['z']*8.6:.1f}px",f"font-size:{k[2]['z']*8.6*.72:.1f}px") if o else ''
                bl=lambda t,c:''.join(f'<div><span style="display:inline-block;{c}">{q}</span></div>' for q in ([t] if 'box' in k[2] else t.split('<br>')))
                go(f'<style>body{{margin:0;background:transparent}}#x{{position:relative;width:1070px;height:860px}}#y{{position:absolute;left:0;right:0;bottom:{k[2]["y"]}%;text-align:center}}</style><div id=x><div id=y>{bl(o.replace("<br>"," "),z2)+"<div style=height:8px></div>" if o else ""}{bl(a,st)}</div></div>');g.locator('#x').screenshot(path='y.png',omit_background=True);Y.append(cv2.imread('y.png',-1))
        b.close()
    return T,S,X,Y
cur=np.zeros((60*4,46*4,4),np.uint8);pts=(np.array([[4,3],[4,43],[14,34],[21,50],[29,47],[22,31],[36,31]])*4).astype(np.int32)
cv2.fillPoly(cur,[pts],(255,255,255,255),cv2.LINE_AA);cv2.polylines(cur,[pts],True,(20,16,14,255),9,cv2.LINE_AA);cur=cv2.resize(cur,(46,60),interpolation=cv2.INTER_AREA)
def build(p,l,prev=None):
    v=V[p];T,S,X,Y=texts(p,l);MIP.clear();wn=p=='whatsnext';IM={s[0]:P(s[0],p,l) for s in v['shots'] if 'FILM' not in s[0]}
    if wn:
        PW,PH=410,862;d1=device(PW,PH,11,42,(88,74,70));E={n:P('email-'+n,p,l) for n in('light','dark','custom','list','full')}
    else: d1=device(QW,QH,9,20,(80,68,62))
    filmdir=OUT+f'/popcorn-{l}';END=v['end'];DUR=END+4
    def shot(s,t):
        n=s[0]
        if 'FILM' in n:
            k=(min(t,3.6)+.9) if n=='FILM0' else t-12+1.2
            im=cv2.imread(f'{filmdir}/tvs/{min(259,int(k*30)):03d}.jpg' if n=='FILM0' else f'{filmdir}/tvn/{min(189,int((t-12)*30/(1 if n=='FILM1' else 2.6)) if n=='FILM1' else 186-0):03d}.jpg');h=QH;y0=0;out=cv2.resize(im,(1480,QH),interpolation=cv2.INTER_CUBIC)[:,205:205+QW].copy()
            if n=='FILM2':
                q=(t-SA-.1)/SD;j=max(0,min(5,int(q)));i=Y[j].astype(np.float32);k=io((q-j)*SD/.18) if 0<=q<6 else (1 if q>0 else 0)
                if j and k<1: i=i*k+Y[j-1]*(1-k)
                A=i[...,3:]/255.
                if q>0: out=(i[...,:3]*A+out*(1-A)).astype(np.uint8)
            if n=='FILM1':
                for (a,b),R in zip(((12.7,14.7),(15,17.9)),S):
                    if a<=t<b:
                        N=len(R)-1;q=int((t-a-.1)/((b-a-.35)/N));q=max(-1,min(N-1,q));i=R[q+1];hh=i.shape[0];yy=y0+h-hh-44;A=i[...,3:]/255.;z=out[yy:yy+hh,:i.shape[1]];z[:]=(i[...,:3]*A+z*(1-A)).astype(np.uint8)
            return out
        return view(n,IM[n],cam(s[3],t))
    def frame(f):
        t=f/30;d=bg.copy();out=io((t-END+.35)/.45)
        if wn:
            a,b,o,m=d1
            for j,(dl,x) in enumerate(((.7,905),(1.0,1405))):
                y=108+(1-ez((t-dl)/.9))*1080+out*1100
                if y>=H: continue
                if j==0:
                    y1=float(cam([(3.4,0),(7.6,1500),(7.9,1500),(12.3,3600)],t)[0]);i=view('full',E['full'],(0,y1,780),PW,PH)
                    seq=[(12.5,'light'),(14.6,'list')]
                else:
                    y1=float(cam([(7.9,0),(12.3,620)],t)[0]);i=view('dark',E['dark'],(0,min(y1,E['dark'].shape[0]-PH*780/PW-1) if E['dark'].shape[0]>PH*780/PW else 0,780),PW,PH);seq=[(13.0,'custom'),(15.1,'dark')]
                for s0,n in seq:
                    k=io((t-s0)/.45)
                    if k>0: i=cv2.addWeighted(view(n+'b',E[n],(0,0,780),PW,PH),k,i,1-k,0)
                blend(d,a,b,x-o,y-o);blend(d,i,m,x,y)
        else:
            a,b,o,m=d1;x=PX+(1-ez((t-.35)/.9))*1250;y=PY+out*1100
            if y<H and x<W:
                sh=v['shots'];ix=max(i for i,s in enumerate(sh) if t>=s[1]) if t<END+1 else len(sh)-1;s=sh[ix];i=shot(s,t);k=io((t-s[1])/.4)
                if ix and k<1 and sh[ix-1][0]!=s[0]: i=cv2.addWeighted(i,k,shot(sh[ix-1],t),1-k,0)
                blend(d,a,b,x-o,y-o);blend(d,i,m,x,y)
                for n,tc,pe,pi in v['clicks']:
                    if s[0]==n and tc-1.4<t<tc+.9:
                        c=cam(s[3],t);z=QW/c[2];q=pe if l=='en' else pi;tx,ty=x+(q[0]-c[0])*z,y+(q[1]-c[1])*z;k=ez((t-tc+1.3)/1.1);cx,cy=tx+(1-k)*230,ty+(1-k)*200
                        if t>tc:
                            r=(t-tc)/.5
                            if r<1:
                                ov=d.copy();cv2.circle(ov,(int(tx),int(ty)),int(10+46*r),(255,255,255),4,cv2.LINE_AA);cv2.addWeighted(ov,1-r,d,r,0,d)
                        blend(d,cur[...,:3],cur[...,3],cx-4,cy-3,min(io((t-tc+1.4)/.25),1-io((t-tc-.6)/.3)))
        for i,(a,b,_) in enumerate(v['caps']):
            o=min(io((t-a)/.4),1-io((t-b)/.25))
            if o>0: im=T[i];blend(d,im[...,:3],im[...,3],100,(H-im.shape[0])/2+(1-ez((t-a)/.6))*34,o)
        if X:
            o=min(io((t-SA-.1)/.4),1-io((t-SB+.2)/.25))
            if o>0: im=X[max(0,min(5,int((t-SA-.1)/SD)))];blend(d,im[...,:3],im[...,3],100,(H-im.shape[0])/2+(1-ez((t-SA-.1)/.6))*34,o)
        o=io((t-END)/.5)
        if o>0: blend(d,T[-1][...,:3],T[-1][...,3],0,(1-ez((t-END)/.7))*30,o)
        return d
    if prev:
        ts=[1.8]+[(a+b)/2+.5 for a,b,_ in v['caps'][1:]]+[c[1]+.1 for c in v['clicks']]+[END+1.5];n=len(ts);s=np.zeros((((n+3)//4)*360,4*640,3),np.uint8)
        for i,t in enumerate(ts): s[i//4*360:i//4*360+360,i%4*640:i%4*640+640]=cv2.resize(frame(int(t*30)),(640,360),interpolation=cv2.INTER_AREA)
        cv2.imwrite(f'prev-{p}-{l}.jpg',s,[1,88]);return
    q=subprocess.Popen(f'ffmpeg -y -loglevel error -f rawvideo -pix_fmt bgr24 -s {W}x{H} -r 30 -i - -vf format=yuv420p -c:v libx264 -crf 18 -preset medium -movflags +faststart tmp-{p}-{l}.mp4'.split(),stdin=subprocess.PIPE)
    for f in range(int(DUR*30)): q.stdin.write(frame(f).tobytes())
    q.stdin.close()
    if q.wait()==0: os.rename(f'tmp-{p}-{l}.mp4',f'{p}-{l}.mp4');print(p,l,DUR,flush=True)
for a in av[2:]:
    p,l=a.split('-');build(p,l,av[1]=='prev')
