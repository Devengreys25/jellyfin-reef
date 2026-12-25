#!/usr/bin/env python3
"""The settings page of every plugin in a real browser, with a Jellyfin that doesn't always answer. Settings that couldn't
be read must never be written over the saved ones, and a page that couldn't save must say so.
Usage: settings-pages.py [folder of the plugins]"""
import glob, json, os, sys

from playwright.sync_api import sync_playwright

ROOT = sys.argv[1] if len(sys.argv) > 1 else "plugins"
STUB = """<script>
window.said = []; window.saved = 0; window.down = {read: false, save: false, all: false};
window.Dashboard = {alert: m => said.push(typeof m === 'string' ? m : (m.title || '') + ' ' + (m.message || '')), showLoadingMsg() { window.waiting = true; }, hideLoadingMsg() { window.waiting = false; },
  processPluginConfigurationUpdateResult() { window.waiting = false; }, confirm() {}, navigate() {}};
window.ApiClient = {getUrl: p => '/' + p, getCurrentUserId: () => '1', getServerInfo: () => ({}), accessToken: () => '', serverAddress: () => '',
  getPluginConfiguration: () => down.read ? Promise.reject({status: 503}) : Promise.resolve({Language: 'it', EmailLanguage: 'it'}),
  updatePluginConfiguration: () => { if (down.save) return Promise.reject({status: 500}); window.saved++; return Promise.resolve({}); },
  getUsers: () => down.read ? Promise.reject({status: 503}) : Promise.resolve([]), getVirtualFolders: () => Promise.resolve([]), getItems: () => Promise.resolve({Items: []}), getGenres: () => Promise.resolve({Items: []}),
  ajax: q => down.read ? Promise.reject({status: 503}) : Promise.resolve(/Summary|Status|Me$/.test(q.url) ? {Libraries: [], Queue: [], History: [], Engines: {}, Engine: {}, Ready: true, Admin: true} : [])};
</script>"""
failures = []


def check(browser, name, html, module):
    def page(**down):
        p = browser.new_page(locale="it-IT")
        errors = []
        p.on("pageerror", lambda e: errors.append(str(e)))
        body = html.replace("<body>", "<body>" + STUB, 1) if "<body>" in html else STUB + html
        p.route("http://pages.test/**", lambda r: r.fulfill(body=module or "", content_type="text/javascript") if r.request.url.endswith(".js") else r.fulfill(body="<!doctype html><meta charset=utf-8>" + body if "<body>" not in html else body, content_type="text/html; charset=utf-8"))
        p.goto("http://pages.test/")
        p.evaluate("d => Object.assign(window.down, d)", down)
        if module:
            p.evaluate("async () => { const m = await import('/page.js'); m.default(document.querySelector('[data-role=page]')); }")
        p.evaluate("() => ['viewshow', 'pageshow'].forEach(e => document.querySelector('[data-role=page]').dispatchEvent(new Event(e)))")
        p.wait_for_timeout(500)
        return p, errors

    def expect(what, ok, detail):
        print(("PASS " if ok else "FAIL ") + f"{name}: {what}" + ("" if ok else f"  ({detail})"))
        if not ok:
            failures.append(name + ": " + what)

    def save(p):
        p.evaluate("() => { window.said = []; document.querySelector('form').dispatchEvent(new Event('submit', {cancelable: true, bubbles: true})); }")
        p.wait_for_timeout(300)
        return p.evaluate("() => ({said: window.said, saved: window.saved, waiting: !!window.waiting})")

    p, errors = page()
    r = save(p)
    expect("saved", r["saved"] == 1 and not r["waiting"], json.dumps(r) + " ".join(errors[:2]))
    p, errors = page(read=True)
    first = p.evaluate("() => window.said")
    p.evaluate("() => { window.down.read = false; }")  # Jellyfin is back: the page is still empty
    r = save(p)
    expect("settings never read are never written over", r["saved"] == 0 and len(r["said"]) > 0 and len(first) > 0 and not r["waiting"], json.dumps([first, r]) + " ".join(errors[:2]))
    p, errors = page(save=True)
    r = save(p)
    expect("not saved, and it says so", r["saved"] == 0 and len(r["said"]) > 0 and not r["waiting"], json.dumps(r) + " ".join(errors[:2]))


with sync_playwright() as pw:
    browser = pw.chromium.launch(channel="chrome")
    for f in sorted(glob.glob(os.path.join(ROOT, "*/Jellyfin.Plugin.*/Configuration/configPage.html"))):
        check(browser, f.split(os.sep)[-4], open(f, encoding="utf-8").read(), None)
    f = os.path.join(ROOT, "WhatsNext/Jellyfin.Plugin.WhatsNext/Web/config")
    check(browser, "WhatsNext", open(f + ".html", encoding="utf-8").read(), open(f + ".js", encoding="utf-8").read())
    browser.close()

print("SETTINGS " + ("FAILED" if failures else "OK"))
sys.exit(1 if failures else 0)
