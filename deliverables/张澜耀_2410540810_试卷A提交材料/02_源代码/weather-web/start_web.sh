#!/usr/bin/env bash
# Run from this folder on the Linux master: bash start_web.sh
set -Eeuo pipefail
cd "$(dirname "$0")"
PYTHON="${PYTHON:-python3}"
command -v "$PYTHON" >/dev/null || { echo "python3 was not found"; exit 1; }
echo "Open http://master:8000/temperature.html (or use an SSH tunnel to port 8000)."
exec "$PYTHON" -m http.server 8000 --bind 0.0.0.0
