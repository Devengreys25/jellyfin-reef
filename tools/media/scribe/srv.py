"""A pretend Jellyfin for the pictures of Scribe's page: srv.py <port> <it|en>"""
import os
HERE=os.path.dirname(os.path.abspath(__file__));ROOT=os.path.abspath(HERE+'/../../..');OUT=os.environ.get('REEF_OUT','/tmp/reef-media');os.makedirs(OUT,exist_ok=True)
import http.server, json, sys, urllib.parse, datetime
PORT=int(sys.argv[1]); LANG=sys.argv[2]
PAGE=ROOT+'/plugins/Scribe/Jellyfin.Plugin.Scribe/Configuration/configPage.html'
CFG={"Language":LANG,"Engine":"bundled","Model":"large-v3-turbo-q5_0","Targets":["it","en"],"AudioPreference":["it"],"Translator":"llm","TranslatorUrl":"http://192.168.1.20:11434/v1","TranslatorModel":"qwen2.5","Formality":"auto","EnglishFromEngine":True,"UseTvMaze":True,"UseWikipedia":True,"MaxCharsPerLine":42,"MaxCps":17,"MaxDuration":7,"Format":"srt","Threads":0,"Speed":"balanced","Ears":"both","Gpu":"auto","ReuseSubtitles":True,"MarkForeign":True,"DialogueFocus":True,"FillGaps":True,"Draft":True,"InternetFirst":True,"StyledCopy":True,"SyncCopies":True,"DropFinalPeriod":True,"ShowButton":True,"YieldToPlayback":True,"SkipIntros":True,"NotifyDone":True,"NotifyFailed":True,"AllowedUsers":["u1"],"HighlightWord":False,"HighlightColor":"#FFD23F","HighlightStyle":"text","StylePreset":"netflix","StyleWeb":True,
 "Style":{"Font":"Arial","SizePercent":4.6,"Bold":False,"Color":"#FFFFFF","OutlineColor":"#000000","OutlinePercent":0.18,"ShadowPercent":0.12,"Box":False,"BoxColor":"#000000","BoxOpacity":60,"BottomPercent":7}}
PRESETS={"netflix":{"Font":"Helvetica Neue","SizePercent":4.6,"Bold":False,"Color":"#FFFFFF","OutlineColor":"#000000","OutlinePercent":0.16,"ShadowPercent":0.12,"Box":False,"BoxColor":"#000000","BoxOpacity":60,"BottomPercent":7},
 "cinema":{"Font":"Arial","SizePercent":5.2,"Bold":True,"Color":"#F5F5F5","OutlineColor":"#000000","OutlinePercent":0.24,"ShadowPercent":0.1,"Box":False,"BoxColor":"#000000","BoxOpacity":60,"BottomPercent":5.5},
 "large":{"Font":"Arial","SizePercent":6.4,"Bold":True,"Color":"#FFFFFF","OutlineColor":"#000000","OutlinePercent":0.1,"ShadowPercent":0,"Box":True,"BoxColor":"#000000","BoxOpacity":65,"BottomPercent":6},
 "contrast":{"Font":"Arial","SizePercent":5.6,"Bold":True,"Color":"#FFE600","OutlineColor":"#000000","OutlinePercent":0.1,"ShadowPercent":0,"Box":True,"BoxColor":"#000000","BoxOpacity":90,"BottomPercent":6}}
LANGS=[{"Code":c,"NameEn":e,"NameIt":i,"Native":n,"DeepL":True} for c,e,i,n in [("it","Italian","Italiano","Italiano"),("en","English","Inglese","English"),("fr","French","Francese","Français"),("de","German","Tedesco","Deutsch"),("es","Spanish","Spagnolo","Español"),("pt","Portuguese","Portoghese","Português"),("nl","Dutch","Olandese","Nederlands"),("pl","Polish","Polacco","Polski"),("sv","Swedish","Svedese","Svenska"),("el","Greek","Greco","Ελληνικά")]]
def css(s):
    N=lambda v: ('%.3f'%v).rstrip('0').rstrip('.')
    o=N(max(0.02,s['OutlinePercent']/max(1,s['SizePercent'])*0.9)); sh=N(s['ShadowPercent']/max(1,s['SizePercent'])*1.2); oc=s['OutlineColor']
    shadow='none' if s['Box'] else f"{o}em 0 0 {oc}, -{o}em 0 0 {oc}, 0 {o}em 0 {oc}, 0 -{o}em 0 {oc}, {o}em {o}em 0 {oc}, -{o}em -{o}em 0 {oc}, 0 {sh}em {sh}em rgba(0,0,0,.6)"
    h=s['BoxColor'].lstrip('#'); box=f"rgba({int(h[:2],16)},{int(h[2:4],16)},{int(h[4:],16)},{s['BoxOpacity']/100})" if s['Box'] else 'transparent'
    out=''
    for sel in ['.videoSubtitlesInner','.videoSecondarySubtitlesInner']:
        out+=f"{sel} {{ font-family: \"{s['Font']}\", Arial, sans-serif !important; font-size: {N(s['SizePercent'])}vh !important; font-weight: {'700' if s['Bold'] else '500'} !important; color: {s['Color']} !important; text-shadow: {shadow} !important; background: {box} !important; line-height: 1.25 !important; padding: {'.1em .45em' if s['Box'] else '0'} !important; border-radius: {'.15em' if s['Box'] else '0'} !important; }}\n"
    out+=f".videoSecondarySubtitlesInner {{ font-size: {N(s['SizePercent']*0.72)}vh !important; opacity: .92; }}\n.videoSubtitles {{ bottom: {N(s['BottomPercent'])}vh !important; }}\n"
    return out
now=datetime.datetime.utcnow()
STATUS={"Current":{"ItemId":"a1","Name":"The Bear S03E10 · Forever","Languages":["it","en"],"By":"marco","Stage":"listening","Detail":"4/6","Fraction":0.47,"Left":300,"Timing":False,"Started":(now-datetime.timedelta(minutes=4)).isoformat()+"Z"},
 "Queue":[{"ItemId":"q1","Name":"Severance S02E01 · Hello, Ms. Cobel","Languages":[],"By":"giulia"},{"ItemId":"q2","Name":"Dune: Part Two (2024)","Languages":["it"],"By":"marco"}],
 "History":[{"ItemId":"h1","Name":"Slow Horses S05E02 · Bad Actors","At":(now-datetime.timedelta(hours=5)).isoformat()+"Z","Ok":True,"Languages":["en","it"],"Message":"","Id":"1","Version":"1.0.31","Ears":"both","EarFixes":41,"Report":True,"Seconds":262,"AudioSeconds":2640,"Cues":612,"NameFixes":14,"Skipped":95,"By":"marco","Source":"audio","Device":"gpu:NVIDIA GeForce RTX 3060","Resumed":0},
            {"ItemId":"h2","Name":"Il Gattopardo (1963)","At":(now-datetime.timedelta(hours=7)).isoformat()+"Z","Ok":True,"Languages":["it"],"Message":"","Id":"2","Version":"1.0.31","Report":True,"Seconds":9800,"AudioSeconds":11160,"Cues":1840,"NameFixes":6,"Source":"audio","Device":"cpu","Resumed":0.42},
            {"ItemId":"h4","Name":"The Bear S03E09 · Apologies","At":(now-datetime.timedelta(hours=3)).isoformat()+"Z","Ok":True,"Languages":["it"],"Message":"","Id":"3","Version":"1.0.31","Report":True,"Seconds":41,"AudioSeconds":1980,"Cues":503,"NameFixes":0,"Source":"subtitles","Device":"","Resumed":0},
            {"ItemId":"h3","Name":"Old Home Video (1998)","At":(now-datetime.timedelta(days=1)).isoformat()+"Z","Ok":False,"Languages":[],"Message":"No speech found in the audio.","Id":"4","Report":False,"Seconds":120,"AudioSeconds":0,"Cues":0,"NameFixes":0}],
 "Engine":{"Engine":"bundled","Binary":True,"Model":True,"Vad":True,"Platform":"linux-x64","EarsWanted":True,"Parakeet":True,"Version":"1.9.5-r3","Downloading":None,"DownloadProgress":0,"DownloadError":None,"Ready":True,"GpuBuild":True,"GpuInstalled":True,"GpuName":"NVIDIA GeForce RTX 3060","GpuNote":None,"Cores":8},"Translator":True}
GLOSS={"Key":"g","Title":"The Bear","Plot":"…","Found":["Carmy","Carmen Berzatto","Sydney","Richie","Natalie","Marcus","Tina","Ebraheim","The Beef","Chicago","Claire","Luca"],"Sources":["Jellyfin","TVmaze","Wikipedia (it)"],"Added":["Cousin"],"Removed":["Luca"],"Updated":now.isoformat()+"Z"}
PROFILE=['gpu']
ITEM=[0]; QUEUED=[False]; LASTQ=[None]
def adv(level,engine,model,speed,gpu,thr,night,scope,lo,hi,reasons,wp=''):
    return {"Level":level,"Engine":engine,"Model":model,"Speed":speed,"Gpu":gpu,"Threads":thr,"MaxPerNight":night,"Scope":scope,"MinutesLow":lo,"MinutesHigh":hi,"Reasons":reasons,"WhisperPath":wp}
ADVICE={
 'gpu':{"Hardware":{"Platform":"windows-x64","Cores":16,"RamGb":32,"Avx2":True,"Arm":False,"Gpu":"NVIDIA GeForce RTX 3060","GpuHints":[],"Os":"windows"},"Advice":adv('great','bundled','large-v3-turbo-q5_0','accurate','auto',0,30,'all',3,12,["hw|16|32","gpu|NVIDIA GeForce RTX 3060","ears","reuse"]),"EngineReady":True,"GpuBuildReady":True},
 'cpu':{"Hardware":{"Platform":"linux-x64","Cores":4,"RamGb":8,"Avx2":True,"Arm":False,"Gpu":"","GpuHints":["NVIDIA"],"Os":"linux"},"Advice":adv('slow','bundled','large-v3-turbo-q5_0','fast','auto',4,2,'recent',90,180,["hw|4|8","gpuNotUsable|NVIDIA","cpuSmall","tryServer","scopeRecent","reuse"]),"EngineReady":True,"GpuBuildReady":True},
 'pi':{"Hardware":{"Platform":"linux-arm64","Cores":4,"RamGb":8,"Avx2":False,"Arm":True,"Gpu":None,"GpuHints":[],"Os":"linux"},"Advice":adv('slow','bundled','small','fast','auto',4,1,'recent',120,240,["hw|4|8","gpuUncheckedNone","arm","tryServer","scopeRecent","reuse"]),"EngineReady":False,"GpuBuildReady":False},
 'old':{"Hardware":{"Platform":"linux-x64","Cores":2,"RamGb":4,"Avx2":False,"Arm":False,"Gpu":None,"GpuHints":[],"Os":"linux"},"Advice":adv('server','asr','large-v3-turbo-q5_0','balanced','auto',0,6,'recent',5,120,["noAvx2","useServer","reuse"]),"EngineReady":False,"GpuBuildReady":False},
}
class H(http.server.BaseHTTPRequestHandler):
    def log_message(self,*a): pass
    def j(self,o,ct='application/json'):
        b=(json.dumps(o) if ct=='application/json' else o).encode(); self.send_response(200); self.send_header('Content-Type',ct); self.end_headers(); self.wfile.write(b)
    def do_GET(self):
        p=urllib.parse.urlparse(self.path).path
        if p=='/': return self.j(open(HERE+'/harness.html').read(),'text/html')
        if p=='/page': return self.j(open(PAGE).read(),'text/html')
        if p=='/cfg.json': return self.j(CFG)
        if p.startswith('/Items/'): b=open(HERE+'/bd.jpg','rb').read(); self.send_response(200); self.send_header('Content-Type','image/jpeg'); self.end_headers(); self.wfile.write(b); return
        if p=='/none': b=open(HERE+'/bd.jpg','rb').read(); self.send_response(200); self.send_header('Content-Type','image/jpeg'); self.end_headers(); self.wfile.write(b); return
        if p=='/mock/idle': STATUS['Current']=None; return self.j({})
        if p=='/Scribe/Status': return self.j(STATUS)
        if p=='/mock/lastq': return self.j(LASTQ[0])
        if p=='/Scribe/Advice': return self.j(ADVICE[PROFILE[0]])
        if p=='/mock/profile': PROFILE[0]=urllib.parse.parse_qs(urllib.parse.urlparse(self.path).query)['n'][0]; return self.j({})
        if p=='/Scribe/Languages': return self.j(LANGS)
        if p=='/Scribe/Users': return self.j([{"Id":"u1","Name":"giulia"},{"Id":"u2","Name":"nonna"}])
        if p.startswith('/Scribe/Item/'):
            ITEM[0]+=1
            st={"ItemId":"m1","Name":"Il Gattopardo (1963)","Kind":"Movie","Button":True,"Episodes":0,"Have":["en"],"Defaults":CFG["Targets"],"Ready":True,"Translator":True,"Working":None,"Queued":0,"Ahead":0,"Last":None,"CanStop":True}
            if QUEUED[0]: st.update({"Working":{"Name":"Il Gattopardo (1963)","Stage":"listening","Detail":"2/12","Fraction":0.21,"Started":(datetime.datetime.utcnow()-datetime.timedelta(minutes=9)).isoformat()+"Z"}})
            return self.j(st)
        if p=='/details': return self.j(open(HERE+'/details.html').read(),'text/html')
        if p=='/client.js': return self.j(open(ROOT+'/plugins/Scribe/Jellyfin.Plugin.Scribe/Web/client.js').read(),'application/javascript')
        if p.startswith('/Scribe/Style/'): return self.j(PRESETS.get(p.split('/')[-1],CFG['Style']))
        if p.startswith('/Scribe/Glossary/'): return self.j(GLOSS)
        if p=='/Scribe/Search': return self.j([{"ItemId":"m1","Name":"Il Gattopardo (1963)","Type":"Movie","Subtitles":["en"],"Missing":["it"]}])
        self.send_response(404); self.end_headers()
    def do_POST(self):
        n=int(self.headers.get('Content-Length') or 0); body=json.loads(self.rfile.read(n) or b'null') if n else None
        p=urllib.parse.urlparse(self.path).path
        if p=='/Scribe/StylePreview':
            s=PRESETS.get(body['Preset'],body['Style']); return self.j(css(s),'text/css')
        if p=='/Scribe/Engine/Test': return self.j({"Ok":True,"Ms":4140,"ListenMs":610,"CheckMs":3400,"Device":"gpu:NVIDIA GeForce RTX 3060"})
        if p=='/Scribe/Translator/Test': return self.j({"Ok":True,"To":"en","Text":"Hi Daenerys, are you ready to leave for Winterfell?"})
        if p=='/Scribe/Scan': return self.j({"Added":3})
        if p=='/Scribe/Queue': QUEUED[0]=True; LASTQ[0]=body; return self.j({"Added":1})
        if p=='/mock/lastq': return self.j(LASTQ[0])
        self.send_response(204); self.end_headers()
http.server.ThreadingHTTPServer(('127.0.0.1',PORT),H).serve_forever()
