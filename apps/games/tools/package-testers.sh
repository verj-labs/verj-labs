#!/usr/bin/env bash
# Build tester packages for Undermound and Quiverhold into apps/games/releases/:
#   <Game>-<version>-macOS.dmg      the app with a drag-to-Applications link and a README
#   <Game>-<version>-macOS.zip      the same app and README, zipped
#   <Game>-<version>-Windows.zip    the Windows folder (exe, pck, data) and a README
# Needs (on a Mac): Godot 4.7 .NET (godot-mono), its export templates and the .NET 8 SDK.
#   ./tools/package-testers.sh [undermound|quiverhold|all]
set -euo pipefail
GAMES="$(cd "$(dirname "$0")/.." && pwd)"
OUT="$GAMES/releases"
WHICH="${1:-all}"
export PATH="/usr/local/share/dotnet:$PATH"
GODOT="${GODOT:-$(command -v godot-mono || echo /Applications/Godot_mono.app/Contents/MacOS/Godot)}"
mkdir -p "$OUT"

# package <dir> <Name> <csproj> <mac preset output zip> <windows output dir> <mac readme> <windows readme>
package() {
  local dir="$GAMES/$1" name="$2" proj="$3" maczip="$4" windir="$5" macreadme="$6" winreadme="$7"
  local version stage
  version="$(sed -n 's/^config\/version="\(.*\)"/\1/p' "$dir/godot/project.godot")"
  [ -n "$version" ] || version="$(sed -n 's/^application\/short_version="\(.*\)"/\1/p' "$dir/godot/export_presets.cfg" | head -1)"
  echo "== $name $version"
  (cd "$dir/godot" && dotnet build "$proj" -nologo -v q -c ExportRelease >/dev/null)
  [ -d "$dir/godot/.godot/imported" ] || "$GODOT" --headless --path "$dir/godot" --import >/dev/null 2>&1 || true

  # macOS: Godot writes a zip holding the universal, ad-hoc signed .app.
  mkdir -p "$(dirname "$dir/godot/$maczip")" && rm -f "$dir/godot/$maczip"
  "$GODOT" --headless --path "$dir/godot" --export-release "macOS" "$maczip" 2>&1 | grep -E "ERROR|error" | grep -v "singleton" || true
  stage="$(mktemp -d)"
  (cd "$stage" && unzip -q "$dir/godot/$maczip")
  [ -d "$stage/$name.app" ] || { echo "macOS export failed for $name"; exit 1; }
  # Re-sign ad-hoc with Apple's codesign: Godot's own ad-hoc signature verifies on disk, but
  # macOS kills it at launch on Intel Macs ("Taskgated Invalid Signature"). Keep its entitlements.
  codesign -d --entitlements :- "$stage/$name.app" > "$stage/entitlements.plist" 2>/dev/null
  codesign --force --deep -s - --options runtime --entitlements "$stage/entitlements.plist" "$stage/$name.app" 2>/dev/null
  rm -f "$stage/entitlements.plist"
  codesign -v --deep --strict "$stage/$name.app"
  cp "$macreadme" "$stage/README.txt"
  rm -f "$OUT/$name-$version-macOS.zip"
  (cd "$stage" && zip -qry "$OUT/$name-$version-macOS.zip" "$name.app" README.txt)
  ln -s /Applications "$stage/Applications"
  rm -f "$OUT/$name-$version-macOS.dmg"
  hdiutil create -quiet -volname "$name" -srcfolder "$stage" -fs HFS+ -format UDZO "$OUT/$name-$version-macOS.dmg"
  rm -rf "$stage"

  # Windows: an exe, its pck and the .NET data folder; keep them together.
  rm -rf "$dir/godot/$windir" && mkdir -p "$dir/godot/$windir"
  "$GODOT" --headless --path "$dir/godot" --export-release "Windows Desktop" "$windir/$name.exe" 2>&1 | grep -E "ERROR|error" | grep -v "singleton" || true
  [ -f "$dir/godot/$windir/$name.exe" ] || { echo "Windows export failed for $name"; exit 1; }
  cp "$winreadme" "$dir/godot/$windir/README.txt"
  stage="$(mktemp -d)" && cp -R "$dir/godot/$windir" "$stage/$name"
  rm -f "$OUT/$name-$version-Windows.zip"
  (cd "$stage" && zip -qry "$OUT/$name-$version-Windows.zip" "$name")
  rm -rf "$stage"
  ls -lh "$OUT"/"$name-$version"-* | awk '{print "   " $5 "  " $9}'
}

if [ "$WHICH" = all ] || [ "$WHICH" = undermound ]; then
  package 04-undermound Undermound Undermound.csproj ../builds/macos/Undermound.zip ../builds/windows \
    "$GAMES/04-undermound/docs/BETA_README_MAC.txt" "$GAMES/04-undermound/docs/BETA_README.txt"
fi
if [ "$WHICH" = all ] || [ "$WHICH" = quiverhold ]; then
  package 03-quiverhold Quiverhold Quiverhold.csproj ../out/Quiverhold-macOS.zip ../out/windows \
    "$GAMES/03-quiverhold/docs/TESTER_README.txt" "$GAMES/03-quiverhold/docs/TESTER_README.txt"
fi
