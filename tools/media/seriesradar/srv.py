"""A pretend Jellyfin for the pictures of Series Radar: srv.py <port> <it|en>"""
import os
HERE=os.path.dirname(os.path.abspath(__file__));ROOT=os.path.abspath(HERE+'/../../..');OUT=os.environ.get('REEF_OUT','/tmp/reef-media');os.makedirs(OUT,exist_ok=True)
import http.server, json, sys, urllib.parse, datetime as dt
PORT=int(sys.argv[1]); LANG=sys.argv[2]
now=dt.datetime(2026,12,20,12)
def d(days): return (now+dt.timedelta(days=days)).strftime('%Y-%m-%dT%H:%M:%SZ')
def grid(seasons):
    out=[]
    for n,eps in seasons: out.append({"N":n,"P":None,"Eps":[{"E":i+1,"S":s,"T":"Episodio %d"%(i+1),"D":d(-300+i*7) if s in('have','missing') else (d(-5) if s=='new' else d(10+i*7))} for i,s in enumerate(eps)]})
    return out
S=[
 {"SeriesId":"a1","Name":"The Bear","Year":2022,"Library":"Shows","LibraryId":"L1","TvmazeId":1,"Match":"auto","Follow":None,"Followed":True,"FromSeason":1,"SeasonsOnly":False,"Status":"Running","Network":"FX on Hulu","NetworkKind":"web","Url":"https://www.tvmaze.com/shows/1","Missing":"S03: E09\u2013E10","MissingCount":2,"New":[{"Season":3,"Number":10,"Name":"Forever","Airs":d(-4)}],"Next":None,"UpcomingSeason":4,"UpcomingPremiere":d(170),"Ended":False,"Owned":26,"Aired":28,"Analysed":True,
  "Grid":grid([(1,['have']*8),(2,['have']*10),(3,['have']*8+['missing','new'])])},
 {"SeriesId":"a2","Name":"Severance","Year":2022,"Library":"Shows","LibraryId":"L1","TvmazeId":2,"Match":"auto","Follow":1,"Followed":True,"FromSeason":1,"SeasonsOnly":False,"Status":"Running","Network":"Apple TV+","NetworkKind":"web","Url":"https://www.tvmaze.com/shows/2","Missing":"","MissingCount":0,"New":[],"Next":{"Season":3,"Number":1,"Name":"","Airs":d(25)},"UpcomingSeason":3,"UpcomingPremiere":d(25),"Ended":False,"Owned":19,"Aired":19,"Analysed":True},
 {"SeriesId":"a3","Name":"Breaking Bad","Year":2008,"Library":"Shows","LibraryId":"L1","TvmazeId":3,"Match":"auto","Follow":None,"Followed":True,"FromSeason":1,"SeasonsOnly":False,"Status":"Ended","Network":"AMC","NetworkKind":"tv","Country":"US","Url":"","Missing":"S02: E06\u2013E07 \u00b7 S05: E09\u2013E16","MissingCount":10,"New":[],"Next":None,"UpcomingSeason":None,"UpcomingPremiere":None,"Ended":True,"Owned":52,"Aired":62,"Analysed":True},
 {"SeriesId":"a4","Name":"The Office","Year":2005,"Library":"Shows","LibraryId":"L1","TvmazeId":None,"Match":"ambiguous","Candidates":[{"Id":526,"Name":"The Office","Year":2005,"Network":"NBC","Url":"https://www.tvmaze.com/shows/526"},{"Id":1,"Name":"The Office","Year":2001,"Network":"BBC Two","Url":"https://www.tvmaze.com/shows/1"}],"Follow":None,"Followed":True,"FromSeason":1,"SeasonsOnly":False,"Status":"","Network":"","Url":"","Missing":None,"MissingCount":0,"New":None,"Next":None,"Ended":False,"Analysed":False},
 {"SeriesId":"a5","Name":"The Last of Us","Year":2023,"Library":"Shows","LibraryId":"L1","TvmazeId":5,"Match":"auto","Follow":1,"Followed":True,"FromSeason":1,"SeasonsOnly":True,"Status":"Running","Network":"HBO","Url":"","Missing":"","MissingCount":0,"New":[],"Next":None,"UpcomingSeason":3,"UpcomingPremiere":None,"Ended":False,"Owned":16,"Aired":16,"Analysed":True},
 {"SeriesId":"a6","Name":"Peppa Pig","Year":2004,"Library":"Cartoni" if LANG=='it' else "Kids","LibraryId":"L2","TvmazeId":6,"Match":"auto","Follow":0,"Followed":False,"FromSeason":1,"SeasonsOnly":False,"Status":"Running","Network":"Channel 5","Url":"","Missing":"S07: E01\u2013E52","MissingCount":52,"New":[],"Ended":False,"Analysed":True},
 {"SeriesId":"a7","Name":"Dark","Year":2017,"Library":"Shows","LibraryId":"L1","TvmazeId":7,"Match":"auto","Follow":None,"Followed":True,"FromSeason":1,"SeasonsOnly":False,"Status":"Ended","Network":"Netflix","Url":"","Missing":"","MissingCount":0,"New":[],"Ended":True,"Analysed":True},
]
CAL0=[{"Date":d(-12),"SeriesId":"a1","Name":"The Bear","Season":3,"Episode":8,"Title":"","Kind":"episode","State":"have","Network":"FX on Hulu","NetworkKind":"web"},{"Date":d(-4),"SeriesId":"a1","Name":"The Bear","Season":3,"Episode":10,"Title":"Forever","Kind":"episode","State":"new","Network":"FX on Hulu","NetworkKind":"web"},{"Date":d(-9),"SeriesId":"a3","Name":"Slow Horses","Season":5,"Episode":2,"Title":"","Kind":"episode","State":"missing","Network":"Apple TV+","NetworkKind":"web"},{"Date":d(3),"SeriesId":"x","Name":"Slow Horses","Season":5,"Episode":4,"Title":"Missing Pieces","Kind":"episode","State":"future","Network":"Apple TV+","NetworkKind":"web"},{"Date":d(25),"SeriesId":"a2","Name":"Severance","Season":3,"Episode":1,"Title":"","Kind":"premiere","State":"future","Network":"Apple TV+","NetworkKind":"web"},{"Date":d(10),"SeriesId":"y","Name":"Andor","Season":2,"Episode":9,"Title":"","Kind":"episode","State":"future","Network":"Apple TV+","NetworkKind":"web"},{"Date":d(170),"SeriesId":"a1","Name":"The Bear","Season":4,"Episode":0,"Title":"","Kind":"season","State":"future","Network":"HBO","NetworkKind":"tv"},{"Date":None,"SeriesId":"a5","Name":"The Last of Us","Season":3,"Episode":0,"Title":"","Kind":"season","State":"future","Network":"HBO","NetworkKind":"tv"}]
OV={"a1":"Un giovane chef stellato torna a Chicago per mandare avanti la paninoteca di famiglia, tra debiti, urla in cucina e una brigata da rimettere in piedi.","a2":"I dipendenti di una misteriosa azienda hanno la memoria divisa a met\u00e0: chi lavora non ricorda la vita fuori, e chi vive fuori non sa cosa succede in ufficio.","a5":"Vent\u2019anni dopo il crollo della civilt\u00e0, un contrabbandiere deve accompagnare una ragazzina attraverso un\u2019America in rovina.","x":"Una squadra di spie scartate dall\u2019MI5 finisce per risolvere i casi che gli altri non vedono.","y":"Le origini di una ribellione, raccontate da chi l\u2019ha fatta nascere."}
OVEN={"a1":"A young fine-dining chef comes home to Chicago to run his family's sandwich shop, with debts, shouting in the kitchen and a crew to rebuild.","a2":"Employees of a mysterious company have their memories split in two: at work they can't remember life outside, and outside they don't know what happens at the office.","a5":"Twenty years after civilisation fell, a smuggler has to take a teenage girl across a ruined America.","x":"A team of spies dumped by MI5 ends up solving the cases nobody else sees.","y":"The beginnings of a rebellion, told by the people who started it."}
if LANG=='en': OV=OVEN
for x in S: x["Overview"]=OV.get(x["SeriesId"],"")
S.append({"SeriesId":"x","Name":"Slow Horses","Overview":OV["x"],"Followed":True,"Follow":1,"Match":"auto","Analysed":True,"MissingCount":1,"Missing":"S05: E02","Status":"Running","Network":"Apple TV+","NetworkKind":"web","Year":2022,"Library":"Shows","LibraryId":"L1"})
S.append({"SeriesId":"y","Name":"Andor","Overview":OV["y"],"Followed":True,"Follow":1,"Match":"auto","Analysed":True,"MissingCount":0})
CAL=[e for e in CAL0 if e["SeriesId"]!="a3"]+[{"Date":d(-9),"SeriesId":"x","Name":"Slow Horses","Season":5,"Episode":2,"Title":"Bad Actors","Kind":"episode","State":"missing","Network":"Apple TV+","NetworkKind":"web"},{"Date":d(-2),"SeriesId":"x","Name":"Slow Horses","Season":5,"Episode":3,"Title":"","Kind":"episode","State":"have","Network":"Apple TV+","NetworkKind":"web"},{"Date":d(0),"SeriesId":"y","Name":"Andor","Season":2,"Episode":8,"Title":"Who Are You?","Kind":"episode","State":"future","Network":"Disney+","NetworkKind":"web"},{"Date":d(17),"SeriesId":"y","Name":"Andor","Season":2,"Episode":10,"Title":"","Kind":"episode","State":"future","Network":"Disney+","NetworkKind":"web"},{"Date":d(24),"SeriesId":"y","Name":"Andor","Season":2,"Episode":11,"Title":"","Kind":"episode","State":"future","Network":"Disney+","NetworkKind":"web"}]
for e in CAL:
    if e["SeriesId"]=="y": e["Network"]="Disney+"
CAL.sort(key=lambda e:(e["Date"] is None, e["Date"] or ""))
CFG={"RequestTarget":"sonarr","SonarrUrl":"http://192.168.1.10:8989","SonarrApiKey":"abc","Language":LANG,"ExcludedLibraries":[],"FollowMode":"all","Frequency":"daily","Hour":6,"EndedRefreshDays":30,"NewDays":14,"CalendarDays":60,"HideEndedComplete":True,"IncludeSpecials":False,"AllowedUserIds":[]}
def page():
    d=ROOT+'/plugins/SeriesRadar/Jellyfin.Plugin.SeriesRadar/';c=open(d+'Configuration/configPage.html',encoding='utf-8').read();b=c[c.index('<div id="SeriesRadarPage"'):c.rindex('</body>')]
    return open(d+'Web/page.html',encoding='utf-8').read().replace('<!--SR_BODY-->',b).replace('system-ui, -apple-system','Inter, system-ui, -apple-system').encode()
class H(http.server.BaseHTTPRequestHandler):
    def j(self,o,c=200):
        b=json.dumps(o).encode(); self.send_response(c); self.send_header('Content-Type','application/json'); self.end_headers(); self.wfile.write(b)
    def do_POST(self):
        n=int(self.headers.get('Content-Length') or 0); body=json.loads(self.rfile.read(n) or b'null') if n else None
        p=urllib.parse.urlparse(self.path).path
        if p.endswith('/Request'):
            return self.j({"Ok":True,"Code":"sent","Count":3 if not body or 'Season' not in body else 2,"Detail":""})
        if p.endswith('/Request/Test'):
            return self.j({"Ok":True,"Code":"ok","Count":0,"Detail":"Sonarr 4.0.11"})
        if p.endswith('/Follow'):
            sid=p.split('/')[3]; s=[x for x in S if x['SeriesId']==sid][0]; s['Follow']=body['Follow']; s['Followed']=body['Follow']!=0; s['FromSeason']=body['FromSeason']; s['SeasonsOnly']=body['SeasonsOnly']; return self.j(s)
        self.send_response(204); self.end_headers()
    def do_GET(self):
        p=urllib.parse.urlparse(self.path).path
        if p=='/SeriesRadar/Page': b=page(); self.send_response(200); self.send_header('Content-Type','text/html'); self.end_headers(); self.wfile.write(b); return
        if p=='/': self.send_response(200); self.end_headers(); return
        if p=='/SeriesRadar/Me': return self.j({"Allowed":True,"Admin":True,"RequestTarget":"sonarr"})
        if p.startswith('/Plugins/'): return self.j(CFG)
        if p=='/Users': return self.j([{"Id":"u1","Name":"Pino","Policy":{"IsAdministrator":True}},{"Id":"u2","Name":"Giulia","Policy":{"IsAdministrator":False}}])
        if p=='/SeriesRadar/Series': return self.j(S)
        if p.startswith('/SeriesRadar/Series/'): sid=p.split('/')[3]; return self.j([x for x in S if x['SeriesId']==sid][0])
        if p=='/SeriesRadar/Summary': return self.j({"LastRun":"2026-12-20T06:00:12Z","Running":False,"Live":None,"Libraries":[{"Id":"L1","Name":"Shows"},{"Id":"L2","Name":"Cartoni" if LANG=='it' else "Kids"}]})
        if p=='/SeriesRadar/Calendar': return self.j(CAL)
        if p=='/SeriesRadar/Ics': return self.j({"Path":"SeriesRadar/Calendar/abc123/seriesradar.ics"})
        if p.startswith('/Items/'):
            sid=p.split('/')[2]; kind=p.split('/')[4]
            import os
            f=HERE+'/img/%s-%s.jpg'%(sid,kind)
            if not os.path.exists(f): self.send_response(404); self.end_headers(); return
            b=open(f,'rb').read(); self.send_response(200); self.send_header('Content-Type','image/jpeg'); self.end_headers(); self.wfile.write(b); return
        self.j({},404)
    def log_message(self,*a): pass
http.server.ThreadingHTTPServer(('127.0.0.1',PORT),H).serve_forever()
