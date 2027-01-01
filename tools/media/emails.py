#!/usr/bin/env python3
"""The sample emails of What's Next, photographed as on a phone, for docs/whatsnext/img.

  python3 plugins/WhatsNext/tools/EmailPreview/covers/make_covers.py covers     (fonts: Anton, Crimson Text, Fira Sans)
  dotnet run --project plugins/WhatsNext/tools/EmailPreview -- samples          (or "email-samples" from a run of CI)
  python3 tools/media/emails.py samples covers docs/whatsnext/img
"""
import io, os, re, sys

from PIL import Image
from playwright.sync_api import sync_playwright

SAMPLES, COVERS, OUT = sys.argv[1:4]
PICTURES = {"full": "cards-auto", "light": "cards-light", "dark": "cards-dark", "list": "list-light", "custom": "custom", "header-picture": "header-backdrop", "header-colours": "header-solid"}


def cover(route):
    item, kind = re.search(r"/Items/(\w+)/Images/(\w+)", route.request.url).groups()
    route.fulfill(path=os.path.join(COVERS, item + ("-b" if kind == "Backdrop" else "") + ".png"))


with sync_playwright() as pw:
    browser = pw.chromium.launch(channel="chrome")
    for lang in ("en", "it"):
        for name, sample in PICTURES.items():
            page = browser.new_page(viewport={"width": 390, "height": 820}, device_scale_factor=2, color_scheme="light")
            page.route("https://jellyfin.example.com/**", cover)
            page.goto("file://" + os.path.abspath(os.path.join(SAMPLES, f"{sample}-{lang}.html")))
            page.wait_for_timeout(400)
            html = page.content()
            if html.count("/WhatsNext/Feedback?") < 2:
                sys.exit(f"{sample}-{lang}: no links under the picks")
            picture = Image.open(io.BytesIO(page.screenshot(full_page=name == "full"))).convert("RGB")
            picture.save(os.path.join(OUT, f"email-{name}-{lang}.jpg"), quality=88, optimize=True, progressive=True)
            page.close()
    browser.close()
