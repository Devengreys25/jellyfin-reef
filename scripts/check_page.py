#!/usr/bin/env python3
"""Checks Jellyfin settings pages: every block is closed and every script sits inside the page block
(div data-role="page"). Jellyfin keeps only that block, so a script left outside never runs and the page
shows up empty. Every field a script names ('hcDiscord') must be in the page. A few lines are the same in several pages
(reef:channels, reef:buttons): it says when one of them is different.

Usage: check_page.py page.html [page.html ...]   (a .js file is only compared)
"""
import re
import sys
from collections import Counter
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


def shared(text, block):
    """The lines several plugins have in common, whatever their indentation; None without them."""
    if f"// reef:{block}" not in text or f"// /reef:{block}" not in text:
        return None
    return [line.strip() for line in text.split(f"// reef:{block}", 1)[1].split(f"// /reef:{block}", 1)[0].splitlines() if line.strip()]


def unknown_fields(text):
    """The fields a script names that aren't in the page. A page's ids share their first letters: "hc", "sr"..."""
    text = re.sub(r"""\bclass=\\?["'][^"']*["']""", "", text)
    ids = set(re.findall(r"""\b(?:id|name)=["'](\w+)["']""", text)) | set(re.findall(r"""\.id = ["'](\w+)["']""", text))
    starts = Counter(m.group(1) for m in (re.match(r"([a-z]+)[A-Z]", i) for i in ids) if m)
    if not starts:
        return []
    return sorted(set(re.findall(r"""["'#](""" + starts.most_common(1)[0][0] + r"""[A-Z]\w*)\b""", text)) - ids)


ok, first = True, {}
for path in sys.argv[1:]:
    p = Page()
    text = open(path, encoding="utf-8").read()
    problems = []
    for block in ("channels", "buttons"):
        lines = shared(text, block)
        if lines and lines != first.setdefault(block, (path, lines))[1]:
            problems.append(f"its reef:{block} lines aren't those of {first[block][0]}")
    if path.endswith(".js"):
        print(f"{path}: " + ("; ".join(problems) if problems else "ok"))
        ok &= not problems
        continue
    p.feed(text)
    if not p.has_page:
        problems.append('no div data-role="page"')
    if p.scripts_outside:
        problems.append(f"{p.scripts_outside} script(s) outside the page block")
    if unknown_fields(text):
        problems.append("fields that aren't in the page: " + ", ".join(unknown_fields(text)))
    if p.stack:
        problems.append(f"{len(p.stack)} block(s) not closed")
    print(f"{path}: " + ("; ".join(problems) if problems else f"ok ({p.scripts} script(s) inside the page)"))
    ok &= not problems
sys.exit(0 if ok else 1)
