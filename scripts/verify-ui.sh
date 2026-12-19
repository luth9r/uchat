#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUT_DIR="${UCHAT_UI_SNAPSHOT_DIR:-$ROOT_DIR/artifacts/ui-snapshots}"
FILTER_ARG="${1:-}"

if [[ -n "$FILTER_ARG" ]]; then
  TEST_FILTER="Category=VisualSnapshot&FullyQualifiedName~$FILTER_ARG"
else
  TEST_FILTER="Category=VisualSnapshot"
fi

rm -rf "$OUT_DIR"
mkdir -p "$OUT_DIR"

cd "$ROOT_DIR"
nix develop --command env \
  UCHAT_CAPTURE_SCREENSHOTS=1 \
  UCHAT_UI_SNAPSHOT_DIR="$OUT_DIR" \
  dotnet test tests/uchat.App.Tests/uchat.App.Tests.csproj --filter "$TEST_FILTER"

echo ""
echo "Generated UI snapshots in: $OUT_DIR"
ls -1 "$OUT_DIR"
