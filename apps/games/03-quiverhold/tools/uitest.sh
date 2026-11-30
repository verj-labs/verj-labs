#!/usr/bin/env bash
# Drive the real game with simulated mouse and keys and check it reacts (exit 0 on pass).
#   ./tools/uitest.sh
# Needs the Godot 4.7 .NET editor (GODOT_BIN or `godot` on PATH) and the .NET 8 SDK.
set -euo pipefail
cd "$(dirname "$0")/.."
GODOT_BIN="${GODOT_BIN:-$(command -v godot || true)}"
DOTNET="${DOTNET:-$(command -v dotnet || echo "$HOME/.dotnet/dotnet")}"
[ -x "$GODOT_BIN" ] || { echo "Set GODOT_BIN to the Godot 4.7 .NET binary"; exit 1; }
(cd godot && "$DOTNET" build --nologo -v q > /dev/null)
RUN=()
if [ -z "${DISPLAY:-}" ] && command -v xvfb-run > /dev/null; then RUN=(xvfb-run -a -s "-screen 0 1600x900x24"); fi
"${RUN[@]}" "$GODOT_BIN" --path godot --resolution 1600x900 -- --uitest 2>&1 | grep -E "^  (ok|FAIL)|UI TEST|Exception"
