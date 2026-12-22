#!/usr/bin/env python3
"""Checks Jellyfin settings pages: every block is closed and every script sits inside the page block
(div data-role="page"). Jellyfin keeps only that block, so a script left outside never runs and the page
shows up empty.

Usage: check_page.py page.html [page.html ...]
"""
import sys
from html.parser import HTMLParser


class Page(HTMLParser):
    def __init__(self):
        super().__init__()
        self.stack = []
        self.scripts_outside = 0
        self.scripts = 0
        self.has_page = False

    def handle_starttag(self, tag, attrs):
        a = dict(attrs)
        if tag == "div":
            is_page = a.get("data-role") == "page"
            self.has_page |= is_page
            self.stack.append(is_page)
        if tag == "script":
            self.scripts += 1
            if not any(self.stack):
                self.scripts_outside += 1

    def handle_endtag(self, tag):
        if tag == "div" and self.stack:
            self.stack.pop()


ok = True
for path in sys.argv[1:]:
    p = Page()
    p.feed(open(path, encoding="utf-8").read())
    problems = []
    if not p.has_page:
        problems.append('no div data-role="page"')
    if p.scripts_outside:
        problems.append(f"{p.scripts_outside} script(s) outside the page block")
    if p.stack:
        problems.append(f"{len(p.stack)} block(s) not closed")
    print(f"{path}: " + ("; ".join(problems) if problems else f"ok ({p.scripts} script(s) inside the page)"))
    ok &= not problems
sys.exit(0 if ok else 1)
