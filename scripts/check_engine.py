#!/usr/bin/env python3
"""Compares the fingerprints Scribe checks its downloads against (EngineFiles.cs) with those of the published files:
both engines and the tables of phrases on this repository's releases, and the models on Hugging Face. A difference would stop every new install.
Usage: check_engine.py  (GH_TOKEN optional, for GitHub's limits)"""
import json, os, re, sys, urllib.error, urllib.request

SOURCE = "plugins/Scribe/Jellyfin.Plugin.Scribe/Engines/EngineFiles.cs"
text = open(SOURCE, encoding="utf-8").read()
known = dict(re.findall(r'\["([^"]+)"\] = "([0-9a-f]{64})"', text))
version = re.search(r'WhisperVersion = "([^"]+)"', text).group(1)
built = open("engine/whispercpp.version", encoding="utf-8").read().strip()
errors = []
newer = built if version != built else None
second = re.search(r'ParakeetVersion = "([^"]+)"', text).group(1)
built = open("engine/parakeet.version", encoding="utf-8").read().strip()
if second != built:
    errors.append(f"EngineFiles.ParakeetVersion is {second}, engine/parakeet.version is {built}")
phrases = re.search(r'PhrasesVersion = "([^"]+)"', text).group(1)
built = open("engine/phrases/version", encoding="utf-8").read().strip()
if phrases != built:
    errors.append(f"EngineFiles.PhrasesVersion is {phrases}, engine/phrases/version is {built}")


def get(url, headers=None):
    return json.load(urllib.request.urlopen(urllib.request.Request(url, headers=headers or {}), timeout=60))


def compare(where, published, wanted):
    for name in wanted:
        if name not in published:
            errors.append(f"{where}: {name} is not there")
        elif published[name] != known[name]:
            errors.append(f"{where}: {name} is {published[name]}, Scribe expects {known[name]}")
        else:
            print(f"ok  {name}")


token = os.environ.get("GH_TOKEN")
repo = re.search(r"github\.com/([^/]+/[^/]+)/releases", text).group(1)
if newer:
    # A new engine is built first and used after: a mistake only once it is published.
    try:
        get(f"https://api.github.com/repos/{repo}/releases/tags/engine-whispercpp-{newer}", {"Authorization": f"Bearer {token}"} if token else None)
        errors.append(f"EngineFiles.WhisperVersion is {version}, engine/whispercpp.version is {newer}")
    except urllib.error.HTTPError as e:
        if e.code != 404:
            raise
        print(f"engine {newer} is not published yet: Scribe still uses {version}")
for tag, files in ((f"engine-whispercpp-{version}", "whisper-cli-"), (f"engine-parakeet-{second}", "parakeet-"), (f"phrases-{phrases}", "phrases-")):
    release = get(f"https://api.github.com/repos/{repo}/releases/tags/{tag}", {"Authorization": f"Bearer {token}"} if token else None)
    compare(tag, {a["name"]: (a.get("digest") or "").removeprefix("sha256:") for a in release["assets"]}, [n for n in known if n.startswith(files)])

for model_repo, revision in re.findall(r"huggingface\.co/([^/]+/[^/]+)/resolve/([0-9a-f]{40})/", text):
    try:
        files = {f["path"]: (f.get("lfs") or {}).get("oid") for f in get(f"https://huggingface.co/api/models/{model_repo}/tree/{revision}")}
    except (urllib.error.URLError, TimeoutError) as e:
        # Hugging Face not answering is no fault of a push here.
        print(f"skipped  {model_repo}: {e}")
        continue
    compare(model_repo, files, [n for n in known if n.startswith("ggml-") and ("silero" in n) == ("vad" in model_repo)])

if errors:
    print("\n".join("ERROR  " + e for e in errors))
    sys.exit(1)
print("Scribe's downloads match the published files.")
