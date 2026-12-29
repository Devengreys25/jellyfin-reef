"""Pictures of Series Radar. Needs srv.py on 8801 (it) and 8802 (en)"""
import os
HERE=os.path.dirname(os.path.abspath(__file__));ROOT=os.path.abspath(HERE+'/../../..');OUT=os.environ.get('REEF_OUT','/tmp/reef-media');os.makedirs(OUT,exist_ok=True)
import asyncio
from playwright.async_api import async_playwright
O=OUT+'/seriesradar-'
async def main():
    async with async_playwright() as p:
        b=await p.chromium.launch()
        for port,lang in [(8801,'it'),(8802,'en')]:
            B=f'http://127.0.0.1:{port}'
            async def open_page(w,h,scale=2):
                pg=await b.new_page(viewport={'width':w,'height':h}, device_scale_factor=scale)
                await pg.clock.set_fixed_time('2026-12-20T12:00:00+01:00')
                errs=[]; pg.on('pageerror',lambda e:errs.append(str(e)))
                await pg.goto(B+'/'); await pg.evaluate("localStorage.clear();localStorage.setItem('jellyfin_credentials', JSON.stringify({Servers:[{ManualAddress:'%s',AccessToken:'tok'}]}))"%B)
                await pg.goto(B+'/SeriesRadar/Page'); await pg.wait_for_timeout(1500)
                await pg.add_style_tag(content='body{padding:20px 28px}')
                return pg,errs
            pg,errs=await open_page(1200,1000)
            await pg.screenshot(path=O+f'soon-{lang}.jpg', type='jpeg', quality=82)
            await pg.click('[data-tab="calendar"]'); await pg.click('[data-calview="month"]'); await pg.wait_for_timeout(600)
            el=await pg.query_selector('#srTabCalendar'); await el.screenshot(path=O+f'month-{lang}.jpg', type='jpeg', quality=82)
            await pg.click('[data-tab="series"]'); await pg.wait_for_timeout(300)
            await pg.locator('[data-row="a1"] [data-open]').click(); await pg.wait_for_timeout(700)
            row=await pg.query_selector('[data-row="a1"]'); await row.screenshot(path=O+f'detail-{lang}.jpg', type='jpeg', quality=82)
            el=await pg.query_selector('#srTabSeries'); bb=await el.bounding_box()
            await pg.screenshot(path=O+f'series-{lang}.jpg', type='jpeg', quality=82, clip={'x':bb['x'],'y':bb['y'],'width':bb['width'],'height':min(bb['height'],760)})
            # settings (hidden in the quick view): show them for the picture
            await pg.evaluate("document.querySelector('#SeriesRadarForm').style.display=''")
            await pg.wait_for_timeout(300)
            await pg.click('#srReqTest'); await pg.wait_for_timeout(400)
            el=await pg.query_selector('#srReqSection'); await el.screenshot(path=O+f'requests-{lang}.jpg', type='jpeg', quality=85)
            print(lang, errs)
            await pg.close()
            pg,errs=await open_page(390,800,3)
            await pg.add_style_tag(content='body{padding:12px 14px}')
            await pg.screenshot(path=O+f'phone-{lang}.jpg', type='jpeg', quality=80)
            await pg.close()
        await b.close()
asyncio.run(main())
