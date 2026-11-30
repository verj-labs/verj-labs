#!/usr/bin/env bash
# Click through the real game (new colony, pause, save, title, continue, a year, a daughter,
# the tutorial, quick save and load) and check every step. Prints FLOW OK or FLOW FAIL.
# Uses its own save files (user://flowcheck_*), never the player's.
#   ./tools/flow_check.sh
set -eu
cd "$(dirname "$0")/.."
GODOT_BIN="${GODOT_BIN:-$(command -v godot || true)}"
DOTNET="${DOTNET:-$(command -v dotnet || echo "$HOME/.dotnet/dotnet")}"
[ -x "$GODOT_BIN" ] || { echo "Set GODOT_BIN to the Godot 4.7 .NET binary"; exit 1; }
(cd godot && "$DOTNET" build Undermound.csproj --nologo -v q)
RUN=()
if [ -z "${DISPLAY:-}" ] && command -v xvfb-run > /dev/null; then RUN=(xvfb-run -a -s "-screen 0 1600x900x24"); fi
"${RUN[@]}" "$GODOT_BIN" --path godot --resolution 1600x900 -- --flow-check 2>&1 | grep --line-buffered -E "flow check|FLOW|SCRIPT ERROR|Exception"
exit "${PIPESTATUS[0]}"
