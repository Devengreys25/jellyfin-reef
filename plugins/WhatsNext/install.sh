#!/usr/bin/env bash
# Builds What's Next from source, installs it (or updates it) and restarts Jellyfin.
# Most people should install from the plugin repository instead (see README.md).
#
# Usage:  bash install.sh                   (finds the plugins folder by itself)
#         bash install.sh /path/to/plugins  (Docker: the config/plugins folder you mounted)
set -euo pipefail
cd "$(dirname "$0")"

NAME="What's Next"
LEGACY_NAME="Newsletter settimanale"   # earlier name of this plugin
# The version is the latest one in the changelog, with four numbers as Jellyfin writes them.
VERSION="$(sed -n 's/^## \([0-9][0-9.]*\).*/\1/p' CHANGELOG.md | head -n1)"
if [ -z "$VERSION" ]; then
  echo "Can't find the version in CHANGELOG.md"
  exit 1
fi
while [ "$(tr -cd . <<< "$VERSION" | wc -c)" -lt 3 ]; do VERSION="$VERSION.0"; done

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
BUILD=(dotnet publish Jellyfin.Plugin.WhatsNext -c Release -o build -p:Version="$VERSION" -p:AssemblyVersion="$VERSION" -p:FileVersion="$VERSION")
if command -v dotnet >/dev/null 2>&1; then
  "${BUILD[@]}"
elif command -v docker >/dev/null 2>&1; then
  # The whole repository: the plugins share some code (plugins/Shared).
  docker run --rm -v "$(cd ../.. && pwd)":/src -w /src/plugins/WhatsNext mcr.microsoft.com/dotnet/sdk:10.0 "${BUILD[@]}"
else
  echo "The .NET 10 SDK is needed to build:  sudo apt install -y dotnet-sdk-10.0"
  exit 1
fi

DEST="$PLUGINS_DIR/${NAME}_${VERSION}"

# Remove earlier versions (also under the old name), so Jellyfin doesn't find two copies
while IFS= read -r -d '' old; do
  if [ "$old" != "$DEST" ]; then
    echo "==> Removing the earlier version: $(basename "$old")"
    sudo rm -rf -- "$old"
  fi
done < <(sudo find "$PLUGINS_DIR" -mindepth 1 -maxdepth 1 -type d \( -name "${NAME}_*" -o -name "${LEGACY_NAME}_*" \) -print0)

echo "==> Copying to: $DEST"
sudo mkdir -p "$DEST"
sed -E "s/(\"version\": *\")[^\"]*/\1$VERSION/" meta.json > build/meta.json
sudo cp build/Jellyfin.Plugin.WhatsNext.dll build/meta.json images/whats-next.png "$DEST/"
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
