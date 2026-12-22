#!/usr/bin/env bash
# catalog-push.sh <message> <release.py command and args...>: updates manifest.json on main, retrying when
# another release pushed in the meantime.
set -euo pipefail
MSG="$1"; shift
for attempt in 1 2 3 4 5 6; do
  git fetch origin main
  git checkout -q -B catalog-update origin/main
  python3 scripts/release.py "$@"
  git config user.name "github-actions[bot]"
  git config user.email "41898282+github-actions[bot]@users.noreply.github.com"
  git add manifest.json
  git commit -m "$MSG" || { echo "Nothing to commit"; exit 0; }
  git push origin HEAD:main && exit 0
  sleep $((attempt * 5))
done
exit 1
