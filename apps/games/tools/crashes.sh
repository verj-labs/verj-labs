#!/usr/bin/env bash
# Why did a game quit? Shows the latest macOS crash reports (cause and crashing stack) and the
# end of the game's own log, for Undermound and Quiverhold.
#   ./tools/crashes.sh [undermound|quiverhold] [how many reports, default 3]
set -uo pipefail
WHICH="${1:-all}"
COUNT="${2:-3}"
REPORTS="$HOME/Library/Logs/DiagnosticReports"

show() {
  local name="$1" log="$2"
  echo "=================== $name"
  local files
  files=$(ls -t "$REPORTS"/"$name"-*.ips 2>/dev/null | head -"$COUNT")
  if [ -z "$files" ]; then echo "No crash reports."; fi
  for f in $files; do
    python3 -I - "$f" <<'EOF'
import json, os, sys
path = sys.argv[1]
head, body = open(path).read().split("\n", 1)
d = json.loads(body)
exc, term = d.get("exception", {}), d.get("termination", {})
print(f"\n{os.path.basename(path)}  started {d.get('procLaunch', '?')}  crashed {d.get('captureTime', '?')}")
print(f"  cause: {exc.get('type', '?')} {exc.get('signal', '')}  ({term.get('indicator', '')})")
thread = d["threads"][d.get("faultingThread", 0)]
images = d.get("usedImages", [])
for frame in thread.get("frames", [])[:12]:
    image = images[frame["imageIndex"]].get("path", "?") if frame.get("imageIndex", -1) < len(images) else "?"
    print("    ", frame.get("symbol") or os.path.basename(image))
EOF
  done
  echo
  if [ -f "$log" ]; then
    echo "--- last errors in $log"
    grep -E "ERROR|SCRIPT ERROR|Unhandled|Exception|CrashHandler|Program crashed" "$log" \
      | grep -vE "Unreferenced static string|Pages in use exist at exit|unref \(core/string" | tail -15
    echo "--- last lines"
    tail -8 "$log"
  else
    echo "No log yet at $log"
  fi
  echo
}

[ "$WHICH" = all ] || [ "$WHICH" = undermound ] && show Undermound "$HOME/Library/Application Support/Undermound/logs/godot.log"
[ "$WHICH" = all ] || [ "$WHICH" = quiverhold ] && show Quiverhold "$HOME/Library/Application Support/Godot/app_userdata/Quiverhold/logs/godot.log"
exit 0
