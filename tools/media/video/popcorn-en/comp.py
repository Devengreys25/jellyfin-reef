"""Step 3: puts everything together into popcorn-match-video.mp4"""
import os
HERE=os.path.dirname(os.path.abspath(__file__));ROOT=os.path.abspath(HERE+'/../../../..');OUT=os.environ.get('REEF_OUT','/tmp/reef-media');W0=OUT+'/popcorn-en'
for q0 in('txt','tv','tvs','tvn','m','g'): os.makedirs(W0+'/'+q0,exist_ok=True)
os.chdir(W0)
import cv2,numpy as np,subprocess,sys
W,H=1920,1080;PW,PH=430,895
def ez(k): k=min(1,max(0,k)); return 1-(1-k)**3
def io(k): k=min(1,max(0,k)); return k*k*(3-2*k)
yy,xx=np.mgrid[0:H,0:W].astype(np.float32)
bg=np.zeros((H,W,3),np.float32)+np.array([20,14,11],np.float32)
for cx,cy,r,c in((1500,250,900,(92,46,58)),(250,1000,800,(48,24,34))): bg+=np.exp(-(((xx-cx)**2+(yy-cy)**2)/(r*r*.35)))[...,None]*np.array(c,np.float32)*.62
bg=np.clip(bg+np.random.default_rng(1).normal(0,1.1,(H,W,1)),0,255).astype(np.uint8)
def rr(w,h,r,s=4):
    m=np.zeros((h*s,w*s),np.uint8);R=r*s
    cv2.rectangle(m,(R,0),(w*s-R,h*s),255,-1);cv2.rectangle(m,(0,R),(w*s,h*s-R),255,-1)
    for x in(R,w*s-R-1):
        for y in(R,h*s-R-1): cv2.circle(m,(x,y),R,255,-1)
    return cv2.resize(m,(w,h),interpolation=cv2.INTER_AREA)
def blend(d,s,a,x,y,o=1.):
    h,w=s.shape[:2];x,y=int(round(x)),int(round(y));x0,y0,x1,y1=max(0,x),max(0,y),min(W,x+w),min(H,y+h)
    if x0>=x1 or y0>=y1 or o<=0: return
    r=d[y0:y1,x0:x1];S=s[y0-y:y1-y,x0-x:x1-x].astype(np.uint16);A=(a[y0-y:y1-y,x0-x:x1-x]*o).astype(np.uint16)[...,None]
    r[:]=((S*A+r*(255-A)+127)//255).astype(np.uint8)
def device(iw,ih,b,r,edge):
    w,h=iw+2*b,ih+2*b;P=60
    out=np.zeros((h+2*P,w+2*P,3),np.uint8);al=np.zeros((h+2*P,w+2*P),np.uint8);body=rr(w,h,r+b)
    sh=np.zeros_like(al);sh[P+18:P+18+h,P:P+w]=body;q=cv2.resize(sh,None,fx=.25,fy=.25);sh=(cv2.resize(cv2.GaussianBlur(q,(0,0),7),(sh.shape[1],sh.shape[0]))*.5).astype(np.uint8)
    out[P:P+h,P:P+w]=(np.array(edge)*(body[...,None]/255)).astype(np.uint8);al=np.maximum(sh,0);al[P:P+h,P:P+w]=np.maximum(al[P:P+h,P:P+w],body)
    inn=rr(w-4,h-4,r+b-2);z=out[P+2:P+h-2,P+2:P+w-2];z[:]=(z*(1-inn[...,None]/255)+np.array([16,11,9])*(inn[...,None]/255)).astype(np.uint8)
    return out,al,P+b,rr(iw,ih,r)
pd,pa,po,pm=device(PW,PH,11,44,(88,74,70));TW,TH=1120,630;td,ta,to,tm=device(TW,TH,14,8,(70,60,58))
def scr(d,img,m,x,y): blend(d,img,m,x,y)
T={k:cv2.imread(f'txt/{k}.png',-1) for k in('t1','t2','t3','t4','t5','end')}
CAP=[('t1',.25,2.65,110,None),('t2',2.95,9.4,110,None),('t3',9.75,13.2,110,None),('t5',13.4,15.45,110,None),('t4',15.75,19.6,110,92)]
END=19.8;DUR=23.8
last={}
def rd(d,f):
    f=min(f,497);i=cv2.imread(f'{d}/{f:04d}.jpg');return i[:PH,:PW] if i is not None else last[d]
def frame(f):
    t=f/30;d=bg.copy();v=io((t-15.6)/.9);out=io((t-19.45)/.45)
    for n,dl,x in(('g',.95,1410),('m',.75,900)):
        y=92+(1-ez((t-dl)/.9))*1080
        if n=='g': x+=v*700
        else: x+=v*(1410-900)
        y+=out*1100
        if y<H and x<W:
            i=rd(n,f)
            blend(d,pd,pa,x-po,y-po);blend(d,i,pm[:i.shape[0],:i.shape[1]],x,y)
    if t>15.6:
        X=110+(1-ez((t-15.75)/.9))*-1400;Y=230+out*1000
        if Y<H: blend(d,td,ta,X-to,Y-to);k=max(0,min(125,int((t-16.3)*30)));blend(d,cv2.imread(f'tv/{k:03d}.jpg'),tm,X,Y)
    for k,a,b,x,y in CAP:
        o=min(io((t-a)/.4),1-io((t-b)/.25))
        if o>0:
            i=T[k];yy=(y if y else (H-i.shape[0])/2)+(1-ez((t-a)/.6))*34;blend(d,i[...,:3],i[...,3],x,yy,o)
    o=io((t-END)/.5)
    if o>0: blend(d,T['end'][...,:3],T['end'][...,3],0,(1-ez((t-END)/.7))*30,o)
    return d
if len(sys.argv)>1:
    s=np.zeros((3*540,3*960,3),np.uint8)
    for i,t in enumerate([2.7,4.2,8.9,9.7,10.2,14.6,16.0,18.4,19.7]): s[i//3*540:i//3*540+540,i%3*960:i%3*960+960]=cv2.resize(frame(int(t*30)),(960,540),interpolation=cv2.INTER_AREA)
    cv2.imwrite('prev.jpg',cv2.resize(s,(2100,1181),interpolation=cv2.INTER_AREA),[1,85])
else:
    o='popcorn-match-video.mp4'
    p=subprocess.Popen(f'ffmpeg -y -loglevel error -f rawvideo -pix_fmt bgr24 -s {W}x{H} -r 30 -i - -vf format=yuv420p -c:v libx264 -crf 18 -preset medium -movflags +faststart tmp.mp4'.split(),stdin=subprocess.PIPE)
    for f in range(int(DUR*30)): p.stdin.write(frame(f).tobytes())
    p.stdin.close()
    if p.wait()==0: import os;os.rename('tmp.mp4',o)
