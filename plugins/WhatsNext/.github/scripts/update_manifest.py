#!/usr/bin/env python3
"""Adds a released version to manifest.json, the plugin repository file Jellyfin reads.

Usage:
  update_manifest.py <manifest.json> <meta.json> <version> <sourceUrl> <zip file> <changelog file>

The plugin entry (name, description, owner…) is refreshed from meta.json, the new version is put
first, and an older entry with the same version is replaced. Other plugins in the file are kept.
"""
import hashlib
import json
import sys
from datetime import datetime, timezone


def main() -> None:
    manifest_path, meta_path, version, source_url, zip_path, changelog_path = sys.argv[1:7]

    with open(meta_path, encoding="utf-8") as f:
        meta = json.load(f)
    try:
        with open(manifest_path, encoding="utf-8") as f:
            manifest = json.load(f)
    except (FileNotFoundError, json.JSONDecodeError):
        manifest = []

    with open(zip_path, "rb") as f:
        checksum = hashlib.md5(f.read()).hexdigest()
    with open(changelog_path, encoding="utf-8") as f:
        changelog = f.read().strip() or f"Version {version}"

    entry = next((p for p in manifest if p.get("guid") == meta["guid"]), None)
    if entry is None:
        entry = {"guid": meta["guid"], "versions": []}
        manifest.append(entry)

    for key in ("name", "description", "overview", "owner", "category"):
        entry[key] = meta[key]
    if meta.get("imageUrl"):
        entry["imageUrl"] = meta["imageUrl"]

    versions = [v for v in entry.get("versions", []) if v.get("version") != version]
    versions.insert(0, {
        "version": version,
        "changelog": changelog,
        "targetAbi": meta["targetAbi"],
        "sourceUrl": source_url,
        "checksum": checksum,
        "timestamp": datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
    })
    entry["versions"] = versions

    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
        f.write("\n")
    print(f"manifest.json: {meta['name']} {version} ({checksum})")


if __name__ == "__main__":
    main()
