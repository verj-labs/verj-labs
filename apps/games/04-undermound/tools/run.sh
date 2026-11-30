#!/usr/bin/env bash
# Build the C# and launch the game from source (Godot 4.7 .NET edition + .NET 8 SDK).
set -euo pipefail
cd "$(dirname "$0")/../godot"
export PATH="/usr/local/share/dotnet:$PATH"
GODOT="${GODOT:-$(command -v godot-mono || echo /Applications/Godot_mono.app/Contents/MacOS/Godot)}"
dotnet build Undermound.csproj -nologo -v q
[ -d .godot/imported ] || "$GODOT" --headless --import >/dev/null 2>&1 || true
exec "$GODOT" --path . "$@"
