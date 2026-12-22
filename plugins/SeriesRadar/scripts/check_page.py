"""Checks that the settings page keeps its script inside the page block, as Jellyfin needs."""
import sys
from html.parser import HTMLParser
class P(HTMLParser):
    def __init__(s): super().__init__(); s.stack=[]; s.ok=None
    def handle_starttag(s,t,a):
        if t in('div',): s.stack.append(dict(a).get('id') or dict(a).get('class') or '')
        if t=='script': s.ok='SeriesRadarPage' in s.stack
    def handle_endtag(s,t):
        if t=='div' and s.stack: s.stack.pop()
p=P(); p.feed(open(sys.argv[1]).read()); print('script inside page:', p.ok, '| unclosed blocks:', p.stack)
sys.exit(0 if p.ok and not p.stack else 1)
