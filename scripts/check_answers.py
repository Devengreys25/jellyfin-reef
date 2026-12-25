#!/usr/bin/env python3
"""An answer that says "not found" while the browser gets "200 fine": in a method giving back ActionResult<object>,
"x ? NotFound() : something" is an object like any other, and is sent as the content. The two need their own return."""
import glob, os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ANSWER = r"(?:NotFound|Conflict|BadRequest|NoContent|Unauthorized|Forbid|StatusCode|Problem)\("
wrong = []
for path in sorted(glob.glob(os.path.join(ROOT, "plugins", "*", "Jellyfin.Plugin.*", "**", "*.cs"), recursive=True)):
    loose = False
    for n, line in enumerate(open(path, encoding="utf-8"), 1):
        if re.search(r"\b(?:public|private|internal|protected)\b.*\(", line):
            loose = "ActionResult<object>" in line
        if loose and re.search(r"[?:]\s*" + ANSWER, line):
            wrong.append(f"{os.path.relpath(path, ROOT)}:{n}: {line.strip()}")
for w in wrong:
    print("an answer lost in its content:", w)
print("answers: " + ("wrong" if wrong else "ok"))
sys.exit(1 if wrong else 0)
