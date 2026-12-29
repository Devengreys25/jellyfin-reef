"""Pictures of Scribe's page. Needs srv.py on 8811 (it) and 8812 (en)"""
import os
HERE=os.path.dirname(os.path.abspath(__file__));ROOT=os.path.abspath(HERE+'/../../..');OUT=os.environ.get('REEF_OUT','/tmp/reef-media');os.makedirs(OUT,exist_ok=True)
from playwright.sync_api import sync_playwright
with sync_playwright() as p:
    b=p.chromium.launch(channel='chrome')
    for port,l,loc in((8811,'it','it-IT'),(8812,'en','en-GB')):
        def op(w,s=1.5):
            c=b.new_context(viewport={'width':w,'height':900},device_scale_factor=s,locale=loc,timezone_id='Europe/Rome');g=c.new_page();g.on('pageerror',lambda e:print('ERR',l,e));g.goto(f'http://127.0.0.1:{port}/');g.wait_for_timeout(1500);g.add_style_tag(content='body{font-family:Inter,sans-serif}');return g
        O=lambda n:OUT+f'/scribe-{n}-{l}.jpg'
        def full(g,n):g.wait_for_timeout(600);g.screenshot(path=O(n),full_page=True,type='jpeg',quality=88)
        g=op(1140,2);g.fill('#ecSearch','gatto');g.wait_for_timeout(700);g.click('[data-act=make]');g.select_option('.ec-more','de');full(g,'status')
        g.click('[data-act=glossary] >> nth=0');g.wait_for_timeout(600);g.screenshot(path=O('gloss'),type='jpeg',quality=88)
        g=op(880)
        for t in('engine','langs','rules','requests'):
            g.click(f'[data-tab="{t}"]');g.wait_for_timeout(400)
            if t=='engine':g.click('#ecTestEngine')
            full(g,t)
        g=op(1100,2);g.click('[data-tab="engine"]');g.click('#ecAnalyze');g.wait_for_timeout(600);g.locator('[data-pane=engine] .ec-card').first.screenshot(path=O('advice'),type='jpeg',quality=88)
