#!/usr/bin/env python3
"""No release without its tests: for the plugin asked, looks at the last commit that changed its code and wants every
test workflow that ran on it (or on a later commit) to have passed. Waits for the ones still going.
Usage: tests-passed.py <slug>   (GITHUB_REPOSITORY, GH_TOKEN; optional WAIT_MINUTES, 60 by default)"""
import json, os, subprocess, sys, time, urllib.request

SLUG = sys.argv[1]
REPO = os.environ.get("GITHUB_REPOSITORY", "Devengreys25/jellyfin-reef")
TOKEN = os.environ.get("GH_TOKEN", "")
UNTIL = time.time() + 60 * float(os.environ.get("WAIT_MINUTES", "60"))
FOLDER = next(p["dir"] for p in json.load(open("plugins.json", encoding="utf-8")) if p["slug"] == SLUG)
# Workflow file -> whether it must have run. The engine's test runs only when the listening changes.
WANTED = {"ci.yml": True, "plugins-e2e.yml": True}
if SLUG == "scribe":
    WANTED |= {"jellyfin-e2e.yml": True, "engine-test.yml": False}


def git(*args):
    return subprocess.run(["git", *args], capture_output=True, text=True)


def runs(workflow):
    req = urllib.request.Request(f"https://api.github.com/repos/{REPO}/actions/workflows/{workflow}/runs?branch=main&per_page=60")
    if TOKEN:
        req.add_header("Authorization", "Bearer " + TOKEN)
    for attempt in range(4):
        try:
            with urllib.request.urlopen(req, timeout=60) as r:
                return json.load(r)["workflow_runs"]
        except OSError as e:
            if attempt == 3:
                raise SystemExit(f"GitHub doesn't say how {workflow} went: {e}")
            time.sleep(10)


changed = git("log", "-1", "--format=%H", "--", FOLDER, "plugins/Shared", f":(exclude){FOLDER}/*.md").stdout.strip()
after = set(git("rev-list", f"{changed}..HEAD").stdout.split()) | {changed}
print(f"{SLUG}: the code last changed in {changed[:9]}; tests on it or on the {len(after) - 1} commits after it count.")


def look():
    """What each workflow says: ok, going, failed, or missing."""
    out = {}
    for workflow, must in WANTED.items():
        # One that was cancelled says nothing: a later push took its place.
        mine = [r for r in runs(workflow) if r["head_sha"] in after and r["conclusion"] not in ("cancelled", "skipped")]
        last = max(mine, key=lambda r: r["run_number"], default=None)
        if last is None:
            out[workflow] = ("missing" if must else "ok", "")
        elif last["status"] != "completed":
            out[workflow] = ("going", last["html_url"])
        else:
            out[workflow] = ("ok" if last["conclusion"] == "success" else "failed", last["html_url"])
    return out


while True:
    state = look()
    print("  " + ", ".join(f"{w}: {s}" for w, (s, _) in state.items()), flush=True)
    failed = [(w, u) for w, (s, u) in state.items() if s == "failed"]
    if failed:
        raise SystemExit(f"NOT PUBLISHED: these tests of {SLUG} failed: " + ", ".join(f"{w} {u}" for w, u in failed) + ". Fix them, or run them again if they failed for a reason of their own, then start this workflow again.")
    if all(s == "ok" for s, _ in state.values()):
        print(f"{SLUG}: every test passed.")
        break
    if time.time() > UNTIL:
        raise SystemExit("NOT PUBLISHED: " + ", ".join(f"{w} is {s}" for w, (s, _) in state.items() if s != "ok") + " after waiting. Start this workflow again when they are done.")
    time.sleep(30)
