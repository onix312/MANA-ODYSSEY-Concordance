#!/usr/bin/env bash
set -euo pipefail

# Build script for MANA ODYSSEY: Concordance
# Usage:
#   RIMWORLD_PATH="/path/to/RimWorld" MANA_ODYSSEY_PATH="/path/to/ManaOdyssey" ./build.sh
# If RIMWORLD_PATH is omitted, dotnet restores Krafs.Rimworld.Ref from NuGet automatically.

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CSPROJ="$ROOT_DIR/Source/ManaOdysseyConcordance/ManaOdysseyConcordance.csproj"

ARGS=(-c Release)
if [[ -n "${RIMWORLD_PATH:-}" ]]; then
    ARGS+=("-p:RimWorldPath=$RIMWORLD_PATH")
fi
if [[ -n "${MANA_ODYSSEY_PATH:-}" ]]; then
    ARGS+=("-p:ManaOdysseyPath=$MANA_ODYSSEY_PATH")
fi

echo "Building ManaOdysseyConcordance.dll..."
dotnet build "$CSPROJ" "${ARGS[@]}"
echo "Done: $ROOT_DIR/Assemblies/ManaOdysseyConcordance.dll"
