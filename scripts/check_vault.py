#!/usr/bin/env python3
"""The maintainers' notebook (vault/) must not lie: every link leads somewhere, every file of the repository it names
exists, and every page can be reached from another. Usage: check_vault.py"""
import os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
VAULT = os.path.join(ROOT, "vault")
TOP = ("plugins/", ".github/", "scripts/", "docs/", "engine/", "tools/", "tests/", "vault/")
problems, linked, pages = [], set(), []

for folder, _, names in os.walk(VAULT):
    pages += [os.path.join(folder, n) for n in names if n.endswith(".md")]
for page in sorted(pages) + [os.path.join(ROOT, "CLAUDE.md")]:
    text = open(page, encoding="utf-8").read()
    where = os.path.relpath(page, ROOT)
    prose = re.sub(r"```.*?```", "", text, flags=re.S)
    for target in re.findall(r"\]\(([^)\s]+)\)", prose):
        if re.match(r"https?:|#", target):
            continue
        path = os.path.normpath(os.path.join(os.path.dirname(page), target.split("#")[0]))
        linked.add(path)
        if not os.path.exists(path):
            problems.append(f"{where}: the link {target} leads nowhere")
    # A page about one plugin names the plugin's folder once ("Tutto sta in `...`"), then the files inside it.
    base = re.search(r"[Tt]utto (?:sta )?in `(plugins/[^`]+)`", prose)
    for name in re.findall(r"`([^`\s]+)`", prose):
        if any(c in name for c in "<>*…"):
            continue
        if name.startswith(TOP):
            if name.startswith("plugins/configurations"):  # a folder of Jellyfin, not of this repository
                continue
            if not os.path.exists(os.path.join(ROOT, name)):
                problems.append(f"{where}: {name} doesn't exist")
        elif base and re.fullmatch(r"[\w./-]+\.(?:cs|js|html|css)", name):
            inside = os.path.join(ROOT, base[1])
            if not os.path.exists(os.path.join(inside, name)) and not any(os.path.basename(name) in f for _, _, f in os.walk(os.path.join(ROOT, "plugins"))):
                problems.append(f"{where}: {name} isn't in {base[1]}")
for page in pages:
    if page not in linked and page != os.path.join(VAULT, "README.md"):
        problems.append(f"{os.path.relpath(page, ROOT)}: no other page leads here")

print("\n".join(problems) if problems else f"Notebook fine: {len(pages)} pages")
sys.exit(1 if problems else 0)
