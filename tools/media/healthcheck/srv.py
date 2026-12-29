"""A pretend Jellyfin for the pictures of Health Check: srv.py 8790"""
import os
HERE=os.path.dirname(os.path.abspath(__file__));ROOT=os.path.abspath(HERE+'/../../..');OUT=os.environ.get('REEF_OUT','/tmp/reef-media');os.makedirs(OUT,exist_ok=True)
import http.server, json, sys, urllib.parse
PORT=int(sys.argv[1])
S={'lang':'it','live':None,'job':None,'tracks':None}
def iso(d,h=3,m=12): return f"2026-12-{d:02d}T{h:02d}:{m:02d}:00Z"
def I(i,kind,sev,name,path,lib,detail,mode='quick',sub='',item=None,todo=False,note='',ign=False,d=20):
    return {"Id":i,"Kind":kind,"Severity":sev,"Name":name,"Path":path,"SubPath":sub,"Library":lib,"LibraryId":"a" if lib in("Film","Movies") else "b","Detail":detail,"Mode":mode,
            "FirstSeen":iso(d-3),"LastSeen":iso(d),"ItemId":item or ("%032x"%i),"Ignored":ign,"Todo":todo,"Note":note,"TodoAt":iso(d-1) if todo else None}
def issues():
    it=S['lang']=='it'; F='Film' if it else 'Movies'; T='Serie TV' if it else 'TV shows'
    return [
     I(1,'unreadable','error','La grande bellezza (2013)','/media/film/La grande bellezza (2013)/La grande bellezza (2013).mkv',F,'Invalid data found when processing input'),
     I(2,'decode_errors','error','Alien (1979)','/media/film/Alien (1979)/Alien (1979).mkv',F,'14 decoding errors: [h264 @ 0x55d] error while decoding MB 67 41, bytestream -7','deep'),
     I(3,'file_missing','error','Interstellar (2014)','/media/film/Interstellar (2014)/Interstellar (2014).mkv',F,''),
     I(4,'duration_mismatch','warning','Il Gattopardo (1963)','/media/film/Il Gattopardo (1963)/Il Gattopardo (1963).mp4',F,'file 1:41:12 / metadata 3:05:40'),
     I(5,'subtitle_encoding','warning','Amélie (2001)','/media/film/Amelie (2001)/Amelie (2001).mkv',F,'Amelie (2001).it.srt: not UTF-8',sub='/media/film/Amelie (2001)/Amelie (2001).it.srt'),
     I(6,'no_language','info','Amélie (2001)','/media/film/Amelie (2001)/Amelie (2001).mkv',F,'audio #1, subtitle #3'),
     I(7,'compat_audio','info','Dune (2021)','/media/film/Dune (2021)/Dune (2021).mkv',F,'TRUEHD 7.1, DTS 5.1',todo=True,note='Cercare la versione con audio AC3' if it else 'Look for the version with AC3 audio'),
     I(8,'compat_subtitle','info','Dune (2021)','/media/film/Dune (2021)/Dune (2021).mkv',F,'PGSSUB \u00d73'),
     I(9,'missing_episodes','warning','Breaking Bad','/media/serie/Breaking Bad',T,'S02: E06\u2013E07 \u00b7 S05: E09\u2013E16','library'),
     I(10,'duplicate','info','Akira (1988)','/media/film/Akira (1988)/Akira (1988).mkv',F,'1080p HEVC \u00b7 AC3 5.1 \u00b7 4.2 GB \u2605  \u21c4  /media/film/vecchi/Akira.avi (480p MPEG4 \u00b7 MP3 2.0 \u00b7 0.7 GB)','library'),
     I(11,'duplicate','info','Akira (1988)','/media/film/vecchi/Akira.avi',F,'480p MPEG4 \u00b7 MP3 2.0 \u00b7 0.7 GB  \u21c4  /media/film/Akira (1988)/Akira (1988).mkv (1080p HEVC \u00b7 AC3 5.1 \u00b7 4.2 GB) \u2605','library'),
     I(12,'metadata_missing','info','Sherlock','/media/serie/Sherlock',T,'poster,overview','library'),
     I(13,'probe_timeout','warning','Avatar (2009)','/media/film/Avatar (2009)/Avatar (2009) 4K REMUX.mkv',F,''),
     I(14,'no_audio','warning','Nosferatu (1922)','/media/film/Nosferatu (1922)/Nosferatu (1922).mp4',F,''),
     I(15,'subtitle_garbled','warning','Il postino (1994)','/media/film/Il postino (1994)/Il postino (1994).mkv',F,'Il postino (1994).it.srt: 37\u00d7 "\u00c3\u00a8"',sub='/media/film/Il postino (1994)/Il postino (1994).it.srt',todo=True),
     I(16,'compat_video','info','Metropolis (1927)','/media/film/Metropolis (1927)/Metropolis (1927).avi',F,'MPEG2VIDEO'),
     I(17,'no_language','info','The Office - S03E04','/media/serie/The Office/Season 03/The Office S03E04.mkv',T,'audio #1'),
     I(18,'no_language','info','The Office - S03E05','/media/serie/The Office/Season 03/The Office S03E05.mkv',T,'audio #1'),
     I(19,'subtitle_format','warning','Her (2013)','/media/film/Her (2013)/Her (2013).mkv',F,'Her (2013).en.srt: no "-->" timings',sub='/media/film/Her (2013)/Her (2013).en.srt'),
     I(20,'metadata_missing','info','Vacanze 2019','/media/film/Vacanze 2019/Vacanze 2019.mp4',F,'poster,overview,year,ids','library'),
    ]
def summary():
    L=issues(); c={'error':0,'warning':0,'info':0}
    for i in L: c[i['Severity']]+=1
    it=S['lang']=='it'
    libs=[{"Id":"a","Name":"Film" if it else "Movies"},{"Id":"b","Name":"Serie TV" if it else "TV shows"}]
    return {"Counts":{**c,"todo":2,"ignored":3,"files":2847,"deepChecked":412},
      "Quick":{"Started":iso(20,3,0),"Finished":iso(20,3,24),"Files":2847,"Issues":len(L),"NewIssues":3,"Status":"ok"},
      "Deep":{"Started":iso(14,1,0),"Finished":iso(14,6,58),"Files":50,"Issues":2,"NewIssues":1,"Status":"ok"},
      "LibrariesWithIssues":libs,"Libraries":libs+[{"Id":"c","Name":"Concerti" if it else "Concerts"}]}
def config():
    return {"Language":S['lang'],"WantedSubtitles":[],"SubtitlesOnlyIfForeign":False,"PauseWhilePlaying":True,"TelegramBotToken":"","TelegramChatId":"","DiscordWebhook":"","NtfyServer":"","NtfyTopic":"","NtfyToken":"","ExcludedLibraries":["c"],"QuickUseFfprobe":True,"FfprobeTimeoutSeconds":120,"DurationTolerancePercent":10,"DurationToleranceSeconds":120,
      "ReportMissingLanguage":True,"CheckExternalSubtitles":True,"CheckCompatibility":True,"CheckDuplicates":True,"CheckMissingEpisodes":True,"CheckMetadata":True,
      "QuickFrequency":"monthly","QuickHour":3,"DeepOnlyNewOrChanged":True,"DeepMaxFilesPerRun":50,"DeepMaxHours":6,"DeepTimeoutMinutes":240,
      "WebhookUrl":"","WebhookFormat":"json","WebhookMinSeverity":"warning","AllowedUserIds":["u2"],
      "AutoFixKinds":["subtitle_encoding","subtitle_garbled","metadata_missing"],"DefaultAudioLanguage":"ita" if S['lang']=='it' else "eng","FixKeepBackup":True,"SubtitleFallbackEncoding":"auto"}
CULT=[("ita","it","Italian"),("eng","en","English"),("jpn","ja","Japanese"),("fre","fr","French"),("ger","de","German"),("spa","es","Spanish"),("por","pt","Portuguese"),("rus","ru","Russian"),("kor","ko","Korean"),("chi","zh","Chinese")]
def page():
    d=ROOT+'/plugins/HealthCheck/Jellyfin.Plugin.HealthCheck/';c=open(d+'Configuration/configPage.html',encoding='utf-8').read();b=c[c.index('<div id="HealthCheckConfigPage"'):c.rindex('</body>')]
    return open(d+'Web/page.html',encoding='utf-8').read().replace('<!--HC_BODY-->',b).replace('system-ui, -apple-system','Inter, system-ui, -apple-system').encode()
class H(http.server.BaseHTTPRequestHandler):
    def j(self,o,code=200):
        b=json.dumps(o).encode(); self.send_response(code); self.send_header('Content-Type','application/json'); self.end_headers(); self.wfile.write(b)
    def do_POST(self):
        p=urllib.parse.urlparse(self.path); n=int(self.headers.get('Content-Length') or 0); self.rfile.read(n)
        if p.path=='/ctl':
            q=dict(urllib.parse.parse_qsl(p.query)); 
            for k,v in q.items(): S[k]=json.loads(v)
            return self.j({})
        self.send_response(204); self.end_headers()
    def do_GET(self):
        p=urllib.parse.urlparse(self.path).path
        if p=='/HealthCheck/Page':
            b=page(); self.send_response(200); self.send_header('Content-Type','text/html'); self.end_headers(); self.wfile.write(b); return
        if p=='/': self.send_response(200); self.end_headers(); self.wfile.write(b'ok'); return
        if p=='/HealthCheck/Me': return self.j({"Allowed":True,"Admin":True,"Language":S['lang']})
        if p.startswith('/Plugins/') or p=='/HealthCheck/ViewConfig': return self.j(config())
        if p=='/Users': return self.j([{"Id":"u1","Name":"Pino","Policy":{"IsAdministrator":True}},{"Id":"u2","Name":"Giulia","Policy":{"IsAdministrator":False}},{"Id":"u3","Name":"Bambini","Policy":{"IsAdministrator":False}}])
        if p=='/HealthCheck/Summary': return self.j(summary())
        if p=='/HealthCheck/Issues': return self.j(issues())
        if p=='/HealthCheck/Status': return self.j(S['live'] or {"Quick":"idle","Deep":"idle","Live":None})
        if p=='/HealthCheck/Job':
            if not S['job']: self.send_response(204); self.end_headers(); return
            return self.j(S['job'])
        if p=='/HealthCheck/Search': return self.j([{"Id":"x1","Name":"Akira (1988)","Path":"/media/film/Akira (1988)/Akira (1988).mkv"},{"Id":"x2","Name":"Alien (1979)","Path":"/media/film/Alien (1979)/Alien (1979).mkv"}])
        if p.endswith('/Tracks'): return self.j(S['tracks'])
        if p=='/Localization/Cultures': return self.j([{"ThreeLetterISOLanguageName":a,"TwoLetterISOLanguageName":b,"DisplayName":c} for a,b,c in CULT])
        self.j({},404)
    def log_message(self,*a): pass
http.server.ThreadingHTTPServer(('127.0.0.1',PORT),H).serve_forever()
