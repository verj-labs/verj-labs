#!/usr/bin/env bash
# Play whole years without drawing and print the colony season by season.
#   ./tools/balance.sh [years] [seeds]     (default: 1 year, 4 seeds)
set -eu
cd "$(dirname "$0")/../tests"
DOTNET="${DOTNET:-$(command -v dotnet || echo "$HOME/.dotnet/dotnet")}"
export DOTNET_ROOT="${DOTNET_ROOT:-$(dirname "$(readlink -f "$DOTNET")")}"
"$DOTNET" build --nologo -v q -o ../.test-bin > /dev/null
"$DOTNET" ../.test-bin/Undermound.Tests.dll --balance "${1:-1}" "${2:-4}"
