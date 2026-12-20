#!/usr/bin/env python3
"""Builds the release files for Series Radar.

  meta.json      -> read by Jellyfin when the plugin is installed by hand
  manifest.json  -> the plugin catalog (add its raw URL in Jellyfin > Plugins > Repositories)

Usage:
  python3 scripts/package.py meta     --version 1.0.0.0 --out pkg/meta.json
  python3 scripts/package.py zip      --folder pkg --out seriesradar_1.0.0.0.zip
  python3 scripts/package.py manifest --version 1.0.0.0 --zip seriesradar_1.0.0.0.zip \
      --repo owner/name --tag v1.0.0 [--manifest manifest.json]
"""
import argparse
import datetime
import hashlib
import json
import os

GUID = "b92bdf52-86ab-4bb3-9098-7d99cfebb808"
NAME = "Series Radar"
TARGET_ABI = "12.0.0.0"
OVERVIEW = "Serie incomplete, nuovi episodi e stagioni in arrivo / Incomplete series, new episodes and upcoming seasons"
DESCRIPTION = (
    "Series Radar riconosce da solo le serie delle tue librerie e, con i dati di TVmaze, ti dice quali sono incomplete, "
    "quali episodi nuovi sono usciti, quali stagioni stanno arrivando e quali serie sono concluse. Scegli tu quali seguire. "
    "Series Radar recognises the series in your libraries by itself and, with TVmaze data, tells you which are incomplete, "
    "which new episodes are out, which seasons are coming and which series have ended. You choose which to follow. Italian and English."
)
CATEGORY = "General"


def now():
    return datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def changelog_for(version):
    """Returns the CHANGELOG.md section for this version, or a short default."""
    short = ".".join(version.split(".")[:3])
    try:
        lines = open("CHANGELOG.md", encoding="utf-8").read().splitlines()
    except OSError:
        return "Release " + short
    out, on = [], False
    for line in lines:
        if line.startswith("## "):
            if on:
                break
            on = short in line
            continue
        if on and line.strip():
            out.append(line.strip())
    return "\n".join(out) or "Release " + short


def cmd_meta(a):
    meta = {
        "category": CATEGORY,
        "changelog": changelog_for(a.version),
        "description": DESCRIPTION,
        "guid": GUID,
        "name": NAME,
        "overview": OVERVIEW,
        "owner": a.owner,
        "targetAbi": TARGET_ABI,
        "timestamp": now(),
        "version": a.version,
        "status": "Active",
        "autoUpdate": True,
        "imagePath": "thumb.png",
        "assemblies": ["Jellyfin.Plugin.SeriesRadar.dll"],
    }
    os.makedirs(os.path.dirname(a.out) or ".", exist_ok=True)
    with open(a.out, "w", encoding="utf-8") as f:
        json.dump(meta, f, indent=2, ensure_ascii=False)


def cmd_manifest(a):
    owner, repo = a.repo.split("/", 1)
    with open(a.zip, "rb") as f:
        checksum = hashlib.md5(f.read()).hexdigest()
    try:
        with open(a.manifest, encoding="utf-8") as f:
            manifest = json.load(f)
    except (OSError, ValueError):
        manifest = []
    package = next((p for p in manifest if p.get("guid") == GUID), None)
    if package is None:
        package = {"guid": GUID, "versions": []}
        manifest.append(package)
    package.update({
        "name": NAME,
        "description": DESCRIPTION,
        "overview": OVERVIEW,
        "owner": owner,
        "category": CATEGORY,
        "imageUrl": f"https://raw.githubusercontent.com/{a.repo}/main/assets/thumb.png",
    })
    package["versions"] = [v for v in package.get("versions", []) if v.get("version") != a.version]
    package["versions"].insert(0, {
        "version": a.version,
        "changelog": changelog_for(a.version),
        "targetAbi": TARGET_ABI,
        "sourceUrl": f"https://github.com/{a.repo}/releases/download/{a.tag}/{os.path.basename(a.zip)}",
        "checksum": checksum,
        "timestamp": now(),
    })
    with open(a.manifest, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
        f.write("\n")


def cmd_zip(a):
    """Zips the files of a folder (no subfolders), without needing the zip tool."""
    import zipfile
    with zipfile.ZipFile(a.out, "w", zipfile.ZIP_DEFLATED) as z:
        for name in sorted(os.listdir(a.folder)):
            path = os.path.join(a.folder, name)
            if os.path.isfile(path):
                z.write(path, name)
    print(f"{a.out}: {os.path.getsize(a.out)} bytes")


def main():
    p = argparse.ArgumentParser()
    sub = p.add_subparsers(dest="cmd", required=True)
    m = sub.add_parser("meta")
    m.add_argument("--version", required=True)
    m.add_argument("--owner", default="Devengreys25")
    m.add_argument("--out", default="meta.json")
    n = sub.add_parser("manifest")
    n.add_argument("--version", required=True)
    n.add_argument("--zip", required=True)
    n.add_argument("--repo", required=True)
    n.add_argument("--tag", required=True)
    n.add_argument("--manifest", default="manifest.json")
    z = sub.add_parser("zip")
    z.add_argument("--folder", required=True)
    z.add_argument("--out", required=True)
    a = p.parse_args()
    {"meta": cmd_meta, "manifest": cmd_manifest, "zip": cmd_zip}[a.cmd](a)


if __name__ == "__main__":
    main()
