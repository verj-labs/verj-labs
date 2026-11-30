#!/usr/bin/env bash
# Play whole years without drawing and print the colony season by season.
#   ./tools/balance.sh [years] [seeds] [profile]   (default: 1 year, 4 seeds, all profiles: idle, good, founding)
set -eu
cd "$(dirname "$0")/../tests"
DOTNET="${DOTNET:-$(command -v dotnet || echo "$HOME/.dotnet/dotnet")}"
export DOTNET_ROOT="${DOTNET_ROOT:-$(dirname "$(readlink -f "$DOTNET")")}"
"$DOTNET" build --nologo -v q -o ../.test-bin > /dev/null
"$DOTNET" ../.test-bin/Undermound.Tests.dll --balance "${1:-1}" "${2:-4}" ${3:-}
