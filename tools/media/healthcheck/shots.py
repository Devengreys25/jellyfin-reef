"""Pictures of Health Check. Needs srv.py on 8790"""
import os
HERE=os.path.dirname(os.path.abspath(__file__));ROOT=os.path.abspath(HERE+'/../../..');OUT=os.environ.get('REEF_OUT','/tmp/reef-media');os.makedirs(OUT,exist_ok=True)
import asyncio, json, urllib.request
from playwright.async_api import async_playwright
BASE='http://127.0.0.1:8790'
def ctl(**kw):
    q='&'.join(f"{k}={urllib.parse.quote(json.dumps(v))}" for k,v in kw.items())
    urllib.request.urlopen(urllib.request.Request(BASE+'/ctl?'+q, data=b'', method='POST')).read()
import urllib.parse
CSS='''body{padding:24px 28px}
.hc-table-wrap{background:transparent}
'''
async def page_for(b, lang, w=1280, h=900, mobile=False):
    ctx=await b.new_context(viewport={'width':w,'height':h}, device_scale_factor=2 if not mobile else 3, locale='it-IT' if lang=='it' else 'en-GB', is_mobile=mobile, has_touch=mobile)
    pg=await ctx.new_page()
    await pg.goto(BASE+'/')
    await pg.evaluate("localStorage.setItem('jellyfin_credentials', JSON.stringify({Servers:[{ManualAddress:'%s',AccessToken:'tok'}]}));localStorage.setItem('healthcheck.hideInfo','0');localStorage.setItem('healthcheck.group','1')"%BASE)
    pg.on('pageerror',lambda e:print('E',e))
    await pg.goto(BASE+'/HealthCheck/Page'); await pg.wait_for_timeout(1200)
    await pg.add_style_tag(content=CSS)
    return ctx, pg
async def main():
    async with async_playwright() as p:
        b=await p.chromium.launch()
        for lang in ['it','en']:
            ctl(lang=lang, live=None, job=None)
            ctx,pg=await page_for(b,lang)
            out=lambda n: OUT+f'/healthcheck-{n}-{lang}.jpg'
            await pg.screenshot(path=out('overview'), type='jpeg', quality=85)
            res=await pg.query_selector('h3[data-hc="results"]'); await res.scroll_into_view_if_needed()
            box=await res.bounding_box()
            await pg.screenshot(path=out('list'), type='jpeg', quality=85, clip={'x':0,'y':box['y']-10,'width':1280,'height':900}) if False else None
            # list: from results heading to pager
            pager=await pg.query_selector('.hc-pager'); pb=await pager.bounding_box(); y0=(await res.bounding_box())['y']
            await pg.screenshot(path=out('list'), type='jpeg', quality=85, full_page=True, clip={'x':0,'y':(await pg.evaluate('scrollY'))+y0-12,'width':1280,'height':(pb['y']+pb['height'])-y0+24})
            # filters open
            await pg.click('#hcFKind .hc-multi-btn')
            for k in ['unreadable','decode_errors','compat_audio']: await pg.check(f'#hcFKind input[value={k}]')
            await pg.wait_for_timeout(200)
            await pg.evaluate("document.querySelectorAll('#hcFKind *').forEach(e=>e.scrollTop=0)")
            fb=await (await pg.query_selector('.hc-filters')).bounding_box()
            await pg.screenshot(path=out('filters'), type='jpeg', quality=85, full_page=True, clip={'x':0,'y':(await pg.evaluate('scrollY'))+fb['y']-50,'width':1280,'height':560})
            await pg.click('#hcFKind [data-multi]'); await pg.click('h2')
            # fix dialog (unreadable)
            await pg.click('[data-fix="1"]'); await pg.wait_for_timeout(300)
            await pg.screenshot(path=out('fix'), type='jpeg', quality=85)
            await pg.click('#hcFixCancel')
            # fix many dialog
            await pg.click('#hcFixMany'); await pg.wait_for_timeout(300)
            await pg.screenshot(path=out('fixmany'), type='jpeg', quality=85)
            await pg.click('#hcFixCancel')
            # language dialog
            ctl(tracks={"Name":"Amélie (2001)","EmbeddedMethod":"mkvpropedit","FileSize":4.2e9,"EnoughSpace":True,"Tracks":[
                {"Index":1,"Type":"audio","Number":1,"Codec":"ac3","Channels":6,"IsDefault":True,"External":False},
                {"Index":2,"Type":"audio","Number":2,"Codec":"aac","Channels":2,"Title":"Commento" if lang=='it' else "Commentary","External":False},
                {"Index":5,"Type":"subtitle","Number":1,"Codec":"subrip","External":False}]})
            await pg.click('[data-lang="6"]'); await pg.wait_for_timeout(400)
            await pg.select_option('[data-track="1"]','fre'); await pg.select_option('[data-track="5"]','ita' if lang=='it' else 'eng')
            await pg.screenshot(path=out('language'), type='jpeg', quality=85)
            await pg.click('#hcLangCancel')
            # todo note
            await pg.click('[data-note="7"]'); await pg.wait_for_timeout(300)
            await pg.screenshot(path=out('todo'), type='jpeg', quality=85)
            await pg.click('#hcNoteCancel')
            # settings
            fr=await pg.query_selector('h3[data-hc="settings"]'); await fr.scroll_into_view_if_needed(); await pg.wait_for_timeout(200)
            sb=await fr.bounding_box(); y=await pg.evaluate('scrollY')
            await pg.screenshot(path=out('settings'), type='jpeg', quality=85, full_page=True, clip={'x':0,'y':y+sb['y']-10,'width':1280,'height':1500})
            ab=await (await pg.query_selector('h4[data-hc="secAuto"]')).bounding_box(); y=await pg.evaluate('scrollY')
            await pg.screenshot(path=out('autofix'), type='jpeg', quality=85, full_page=True, clip={'x':0,'y':y+ab['y']-10,'width':1280,'height':760})
            await ctx.close()

            # live scan
            ctl(live={"Quick":"running","Deep":"idle","Live":{"Mode":"quick","Total":2847,"Done":1312,"Found":9,"Current":"Il Gattopardo (1963)" ,"Started":"2026-12-20T16:00:00Z","Worked":660}})
            ctx,pg=await page_for(b,lang,h=620)
            await pg.evaluate("document.querySelector('#hcLive') && 0")
            await pg.wait_for_timeout(2500)
            await pg.screenshot(path=out('live'), type='jpeg', quality=85)
            await ctx.close()
            ctl(live=None)

            # single file report
            ctl(job={"Id":5,"Kind":"check","Title":"Alien (1979)","Running":False,"Done":1,"Total":1,"Results":[],"Report":{
                "Name":"Alien (1979)","Path":"/media/film/Alien (1979)/Alien (1979).mkv","Library":"Film" if lang=='it' else "Movies","Exists":True,"Size":8.7e9,"Container":"matroska,webm","FileDuration":7020,"MetaDuration":7020,"BitRate":9900000,"Modified":"2026-11-02T21:14:00Z",
                "DeepRan":True,"DeepFinished":True,
                "Tracks":[{"Type":"video","Codec":"h264","Width":1920,"Height":816},{"Type":"audio","Codec":"dts","Channels":6,"Language":"eng","IsDefault":True},{"Type":"audio","Codec":"ac3","Channels":6,"Language":"ita"},{"Type":"subtitle","Codec":"subrip","Language":"ita","External":True,"FileName":"Alien (1979).it.srt"},{"Type":"subtitle","Codec":"pgssub","Language":None}],
                "Issues":[{"Id":2,"Kind":"decode_errors","Severity":"error","Detail":"14 decoding errors: [h264 @ 0x55d] error while decoding MB 67 41","Name":"Alien (1979)","Mode":"deep"},{"Id":30,"Kind":"no_language","Severity":"info","Detail":"subtitle #4","Name":"Alien (1979)"}]}})
            ctx,pg=await page_for(b,lang,h=1100)
            await pg.wait_for_timeout(500)
            await pg.evaluate("document.querySelector('#hcJob').classList.add('on')")
            await pg.fill('#hcOneSearch','alien'); await pg.wait_for_timeout(600); await pg.click('[data-one="x2"]')
            await pg.click('#hcOneDeep'); await pg.wait_for_timeout(1500)
            jb=await (await pg.query_selector('#hcJob')).bounding_box(); y=await pg.evaluate('scrollY')
            ob=await (await pg.query_selector('.hc-one')).bounding_box()
            await pg.screenshot(path=out('report'), type='jpeg', quality=85, full_page=True, clip={'x':0,'y':y+jb['y']-10,'width':1280,'height':(ob['y']+ob['height'])-jb['y']+20})
            await ctx.close()

            # fix results
            R=[("fixed","subtitle_encoding","Amélie (2001)","converted","windows-1252"),("fixed","metadata_missing","Sherlock","metadata_found",None),("fixed","probe_timeout","Avatar (2009)","probe_more_time",None),
               ("not_fixed","decode_errors","Alien (1979)","decode_still",None),("no_fix","no_language","The Office - S03E04","lang_unknown",None),("fixed","compat_audio","Dune (2021)","aac_added",None),("failed","unreadable","La grande bellezza (2013)","no_permission","jellyfin|/media/film/La grande bellezza (2013)")]
            ctl(job={"Id":6,"Kind":"fix","Title":"Dune (2021)","Running":False,"Done":7,"Total":7,"Results":[{"IssueId":i,"Name":n,"Kind":k,"Status":s,"Code":c,"Detail":d} for i,(s,k,n,c,d) in enumerate(R)]})
            ctx,pg=await page_for(b,lang,h=1000)
            await pg.evaluate("1")
            await pg.click('#hcFixMany'); await pg.click('#hcFixGo'); await pg.wait_for_timeout(1800)
            jb=await (await pg.query_selector('#hcJob')).bounding_box(); y=await pg.evaluate('scrollY')
            await pg.screenshot(path=out('fixresults'), type='jpeg', quality=85, full_page=True, clip={'x':0,'y':y+jb['y']-10,'width':1280,'height':jb['height']+20})
            await ctx.close()
            ctl(job=None)

            # phone
            ctx,pg=await page_for(b,lang,w=390,h=844,mobile=True)
            await pg.add_style_tag(content='body{padding:14px}')
            await pg.screenshot(path=out('phone'), type='jpeg', quality=85)
            res=await pg.query_selector('h3[data-hc="results"]'); await res.scroll_into_view_if_needed(); await pg.evaluate('scrollBy(0,-8)')
            await pg.screenshot(path=out('phonelist'), type='jpeg', quality=85)
            await ctx.close()
        await b.close()
asyncio.run(main())
