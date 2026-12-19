#!/usr/bin/env bash
# Builds Popcorn Match from source, installs it (or updates it) and restarts Jellyfin.
# Most people should install from the plugin repository instead (see README.md).
#
# Usage:  bash install.sh                   (finds the plugins folder by itself)
#         bash install.sh /path/to/plugins  (Docker: the config/plugins folder you mounted)
set -euo pipefail
cd "$(dirname "$0")"

NAME="Popcorn Match"
LEGACY_NAMES=("SwipeNight" "PopcornMatch")   # folder names used by early manual installs
VERSION="$(sed -n 's/.*"version": *"\([0-9.]*\)".*/\1/p' meta.json | head -n1)"
if [ -z "$VERSION" ]; then
  echo "Can't find the version in meta.json"
  exit 1
fi

PLUGINS_DIR="${1:-}"
if [ -z "$PLUGINS_DIR" ]; then
  for d in /var/lib/jellyfin/plugins /config/plugins; do
    if sudo test -d "$d"; then PLUGINS_DIR="$d"; break; fi
  done
fi
if [ -z "$PLUGINS_DIR" ] || ! sudo test -d "$PLUGINS_DIR"; then
  echo "Can't find the Jellyfin plugins folder. Pass it: bash install.sh /path/to/jellyfin/plugins"
  exit 1
fi

echo "==> Building version $VERSION"
rm -rf build
if command -v dotnet >/dev/null 2>&1; then
  dotnet publish Jellyfin.Plugin.PopcornMatch -c Release -o build -p:Version="$VERSION"
elif command -v docker >/dev/null 2>&1; then
  docker run --rm -v "$PWD":/src -w /src mcr.microsoft.com/dotnet/sdk:10.0 \
    dotnet publish Jellyfin.Plugin.PopcornMatch -c Release -o build -p:Version="$VERSION"
else
  echo "The .NET 10 SDK is needed to build:  sudo apt install -y dotnet-sdk-10.0"
  exit 1
fi

DEST="$PLUGINS_DIR/${NAME}_${VERSION}"

# Remove earlier versions (also under older folder names), so Jellyfin doesn't find two copies
FIND_ARGS=(-name "${NAME}_*")
for legacy in "${LEGACY_NAMES[@]}"; do FIND_ARGS+=(-o -name "${legacy}_*"); done
while IFS= read -r -d '' old; do
  if [ "$old" != "$DEST" ]; then
    echo "==> Removing the earlier version: $(basename "$old")"
    sudo rm -rf -- "$old"
  fi
done < <(sudo find "$PLUGINS_DIR" -mindepth 1 -maxdepth 1 -type d \( "${FIND_ARGS[@]}" \) -print0)

echo "==> Copying to: $DEST"
sudo mkdir -p "$DEST"
sudo cp build/Jellyfin.Plugin.PopcornMatch.dll meta.json "$DEST/"
sudo cp assets/thumb.png "$DEST/thumb.png"
sudo chown -R --reference="$PLUGINS_DIR" "$DEST"

echo
if command -v systemctl >/dev/null 2>&1 && systemctl is-active --quiet jellyfin; then
  echo "==> Restarting Jellyfin"
  sudo systemctl restart jellyfin
  echo "Done: version $VERSION installed. Jellyfin will be back in a few seconds."
else
  echo "Done: version $VERSION installed. Now restart Jellyfin, for example:"
  echo "  docker restart <container-name>"
fi
