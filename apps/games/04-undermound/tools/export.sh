#!/usr/bin/env bash
# Build the beta for Windows and Linux into builds/, plus a zip of each.
#   ./tools/export.sh [windows|linux|macos|all]     (default: all)
# Needs the Godot 4.7 .NET editor (GODOT_BIN or `godot` on PATH), its export templates
# (Editor > Manage Export Templates, or unpack the .tpz into the templates folder), and the .NET 8 SDK.
set -eu
cd "$(dirname "$0")/.."
WHICH="${1:-all}"
GODOT_BIN="${GODOT_BIN:-$(command -v godot || true)}"
DOTNET="${DOTNET:-$(command -v dotnet || echo "$HOME/.dotnet/dotnet")}"
[ -x "$GODOT_BIN" ] || { echo "Set GODOT_BIN to the Godot 4.7 .NET binary"; exit 1; }
VERSION="$(sed -n 's/^config\/version="\(.*\)"/\1/p' godot/project.godot)"
(cd godot && "$DOTNET" build Undermound.csproj --nologo -v q -c ExportRelease)
build() {
  local preset="$1" dir="$2"
  rm -rf "builds/$dir" && mkdir -p "builds/$dir"
  "$GODOT_BIN" --headless --path godot --export-release "$preset" 2>&1 | grep -vE '^\s*$' | tail -5
  cp docs/BETA_README.txt "builds/$dir/README.txt"
  (cd builds && rm -f "Undermound-$VERSION-$dir.zip" && zip -qr "Undermound-$VERSION-$dir.zip" "$dir")
  echo "builds/Undermound-$VERSION-$dir.zip  ($(du -h "builds/Undermound-$VERSION-$dir.zip" | cut -f1))"
}
[ "$WHICH" = all ] || [ "$WHICH" = windows ] && build "Windows Desktop" windows
[ "$WHICH" = all ] || [ "$WHICH" = linux ] && build "Linux" linux
if [ "$WHICH" = all ] || [ "$WHICH" = macos ]; then
  # macOS: Godot writes a zip holding Undermound.app (universal: Apple Silicon and Intel, ad-hoc signed).
  rm -rf builds/macos && mkdir -p builds/macos
  "$GODOT_BIN" --headless --path godot --export-release "macOS" 2>&1 | grep -vE '^\s*$' | tail -3
  rm -rf builds/macos/pkg && mkdir -p builds/macos/pkg && (cd builds/macos/pkg && unzip -q ../Undermound.zip)
  cp docs/BETA_README_MAC.txt builds/macos/pkg/README.txt
  (cd builds/macos/pkg && rm -f "../../Undermound-$VERSION-macos.zip" && zip -qry "../../Undermound-$VERSION-macos.zip" Undermound.app README.txt)
  echo "builds/Undermound-$VERSION-macos.zip  ($(du -h "builds/Undermound-$VERSION-macos.zip" | cut -f1))"
fi
exit 0
