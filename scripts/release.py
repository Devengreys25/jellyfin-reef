#!/usr/bin/env python3
"""Release helper for every plugin of this repository (the list is in plugins.json).

  tag      <tag>                                   -> prints "slug version" from a tag such as seriesradar-v1.0.7
  package  <slug> <version> <publish dir> <zip>    -> the zip Jellyfin installs (dll, picture, meta.json)
  manifest <slug> <version> <zip> <tag> <repo>     -> adds the version to manifest.json (the catalog)
  check                                            -> checks manifest.json and plugins.json
"""
import datetime
import hashlib
import json
import os
import re
import sys
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TARGET_ABI = "12.0.0.0"
OWNER = "Devengreys25"


# Versions of each plugin the catalog lists.
KEPT = 5


def plugins():
    with open(os.path.join(ROOT, "plugins.json"), encoding="utf-8") as f:
        return json.load(f)


def plugin(slug):
    # A plugin keeps its old names as aliases (Scribe was "echo"), so old release tags still work.
    for p in plugins():
        if p["slug"] == slug or slug in p.get("aliases", []):
            return p
    sys.exit(f"Unknown plugin '{slug}'. Known: " + ", ".join(p["slug"] for p in plugins()))


def now():
    return datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def four(v):
    parts = (v.split(".") + ["0", "0", "0", "0"])[:4]
    if not all(x.isdigit() for x in parts):
        sys.exit(f"Not a version: {v}")
    return ".".join(parts)


def changelog_for(p, version):
    """The plugin's CHANGELOG.md section for this version ("## 1.0.7" or "## 1.0.7.0")."""
    short = ".".join(version.split(".")[:3])
    try:
        lines = open(os.path.join(ROOT, p["dir"], "CHANGELOG.md"), encoding="utf-8").read().splitlines()
    except OSError:
        return "Release " + short
    out, on = [], False
    for line in lines:
        if line.startswith("## "):
            if on:
                break
            head = line[3:].strip()
            on = head in (short, version, "v" + short, "v" + version)
            continue
        if on and line.strip():
            out.append(line.strip())
    return "\n".join(out) or "Release " + short


def cmd_tag(tag):
    m = re.fullmatch(r"([a-z0-9-]+?)-v(\d+(?:\.\d+){1,3})", tag)
    if not m:
        sys.exit(f"The tag must look like seriesradar-v1.0.7 (got {tag}). Plugins: " + ", ".join(p["slug"] for p in plugins()))
    print(plugin(m.group(1))["slug"], four(m.group(2)))


def cmd_package(slug, version, publish, out):
    p = plugin(slug)
    meta = {
        "category": p["category"],
        "changelog": changelog_for(p, version),
        "description": p["description"],
        "guid": p["guid"],
        "name": p["name"],
        "overview": p["overview"],
        "owner": OWNER,
        "targetAbi": TARGET_ABI,
        "timestamp": now(),
        "version": version,
        "status": "Active",
        "autoUpdate": True,
        "imagePath": p["imageName"],
        "assemblies": [p["dll"]],
    }
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
        z.write(os.path.join(publish, p["dll"]), p["dll"])
        z.write(os.path.join(ROOT, p["dir"], p["image"]), p["imageName"])
        z.writestr("meta.json", json.dumps(meta, indent=2, ensure_ascii=False))
    print(f"{out}: {os.path.getsize(out)} bytes")


def load_manifest():
    with open(os.path.join(ROOT, "manifest.json"), encoding="utf-8") as f:
        return json.load(f)


def cmd_manifest(slug, version, zip_path, tag, repo):
    p = plugin(slug)
    manifest = load_manifest()
    with open(zip_path, "rb") as f:
        checksum = hashlib.md5(f.read()).hexdigest()
    entry = next((e for e in manifest if e.get("guid") == p["guid"]), None)
    if entry is None:
        entry = {"guid": p["guid"], "versions": []}
        manifest.append(entry)
    entry.update({
        "name": p["name"],
        "description": p["description"],
        "overview": p["overview"],
        "owner": OWNER,
        "category": p["category"],
        "imageUrl": f"https://raw.githubusercontent.com/{repo}/main/{p['dir']}/{p['image']}",
    })
    versions = [v for v in entry.get("versions", []) if v.get("version") != version]
    versions.insert(0, {
        "version": version,
        "changelog": changelog_for(p, version),
        "targetAbi": TARGET_ABI,
        "sourceUrl": f"https://github.com/{repo}/releases/download/{tag}/{os.path.basename(zip_path)}",
        "checksum": checksum,
        "timestamp": now(),
    })
    versions.sort(key=lambda v: [int(x) for x in v["version"].split(".")], reverse=True)
    # The latest are enough to go back to; the older ones stay in the releases page.
    entry["versions"] = versions[:KEPT]
    order = [x["guid"] for x in plugins()]
    manifest.sort(key=lambda e: order.index(e["guid"]) if e["guid"] in order else 99)
    with open(os.path.join(ROOT, "manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
        f.write("\n")
    cmd_check()


def cmd_prune():
    """Drops from the catalog the versions whose download no longer exists (old repositories), keeping the rest."""
    import urllib.request, urllib.error
    manifest = load_manifest()
    dropped = []
    for e in manifest:
        keep = []
        for v in e.get("versions", []):
            ok = True
            try:
                req = urllib.request.Request(v["sourceUrl"], method="HEAD", headers={"User-Agent": "reef-catalog"})
                urllib.request.urlopen(req, timeout=30)
            except urllib.error.HTTPError as err:
                ok = err.code not in (404, 410)
            except Exception:
                ok = True  # a network hiccup is no reason to drop a version
            if ok:
                keep.append(v)
            else:
                dropped.append(f"{e.get('name')} {v.get('version')}")
        if keep:
            e["versions"] = keep
    with open(os.path.join(ROOT, "manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
        f.write("\n")
    print("dropped: " + (", ".join(dropped) if dropped else "nothing"))


def cmd_check():
    errors = []
    known = {p["guid"]: p for p in plugins()}
    if len(known) != len(plugins()):
        errors.append("plugins.json: two plugins with the same guid")
    for p in plugins():
        for rel in [p["project"], p["image"], *p["pages"]]:
            if not os.path.exists(os.path.join(ROOT, p["dir"], rel)):
                errors.append(f"{p['slug']}: {rel} not found")
    manifest = load_manifest()
    seen = set()
    for e in manifest:
        g = e.get("guid")
        if g in seen:
            errors.append(f"manifest: {e.get('name')} twice")
        seen.add(g)
        if g not in known:
            errors.append(f"manifest: {e.get('name')} is not in plugins.json")
        for key in ("name", "description", "overview", "owner", "category", "versions"):
            if not e.get(key):
                errors.append(f"manifest: {e.get('name')} has no {key}")
        vs = [v.get("version", "") for v in e.get("versions", [])]
        if len(vs) != len(set(vs)):
            errors.append(f"manifest: {e.get('name')} lists a version twice")
        for v in e.get("versions", []):
            for key in ("version", "targetAbi", "sourceUrl", "checksum", "timestamp"):
                if not v.get(key):
                    errors.append(f"manifest: {e.get('name')} {v.get('version')} has no {key}")
            if not re.fullmatch(r"\d+\.\d+\.\d+\.\d+", v.get("version", "")):
                errors.append(f"manifest: {e.get('name')} has a bad version {v.get('version')}")
            if not re.fullmatch(r"[0-9a-f]{32}", v.get("checksum", "")):
                errors.append(f"manifest: {e.get('name')} {v.get('version')} has a bad checksum")
    for msg in errors:
        print("ERROR", msg)
    if errors:
        sys.exit(1)
    print("manifest.json: " + ", ".join(f"{e['name']} {e['versions'][0]['version']}" for e in manifest))


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    cmd, args = sys.argv[1], sys.argv[2:]
    {"tag": cmd_tag, "package": cmd_package, "manifest": cmd_manifest, "prune": cmd_prune, "check": cmd_check}[cmd](*args)
