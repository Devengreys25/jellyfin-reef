#!/usr/bin/env bash
# release-one.sh <tag> <source folder>: builds the plugin of a release tag from the given source folder,
# packages it and attaches the zip to the release. Leaves .release-slug/.release-version/.release-zip behind.
set -euo pipefail
TAG="$1"; SRC="$2"
read SLUG VERSION < <(python3 scripts/release.py tag "$TAG")
P=$(python3 -c "import json; p=[x for x in json.load(open('plugins.json')) if x['slug']=='$SLUG'][0]; print(p['dir'] + '/' + p['project'] + '|' + p['zip'])")
PROJECT="${P%%|*}"
ZIP="${P#*|}_$VERSION.zip"
rm -rf out
dotnet publish "$SRC/$PROJECT" -c Release -o out -p:Version=$VERSION -p:AssemblyVersion=$VERSION -p:FileVersion=$VERSION
python3 scripts/release.py package "$SLUG" "$VERSION" out "$ZIP"
test -s "$ZIP"
gh release view "$TAG" > /dev/null 2>&1 || gh release create "$TAG" --verify-tag --title "$TAG" --notes ""
gh release upload "$TAG" "$ZIP" --clobber
echo "$SLUG" > .release-slug; echo "$VERSION" > .release-version; echo "$ZIP" > .release-zip
