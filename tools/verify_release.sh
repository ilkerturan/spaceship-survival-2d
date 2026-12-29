#!/usr/bin/env bash
set -euo pipefail

PROJECT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-/Applications/Godot_mono.app/Contents/MacOS/Godot}"

echo "=== SpaceshipSurvival2D Release Verification ==="

echo "[1/4] Checking for forbidden external HTTP/HTTPS URLs in scripts..."
if grep -rnE "https?://" "$PROJECT_DIR/scripts" "$PROJECT_DIR/scenes" 2>/dev/null; then
  echo "ERROR: External URL found in runtime scripts/scenes!" >&2
  exit 1
fi
echo "OK: No runtime external URLs."

echo "[2/4] Building Debug & ExportRelease C# assemblies..."
dotnet build "$PROJECT_DIR/SpaceshipSurvival2D.csproj" -c Debug
dotnet build "$PROJECT_DIR/SpaceshipSurvival2D.csproj" -c ExportRelease

echo "[3/4] Checking asset footprint (excluding assets_raw)..."
du -sh "$PROJECT_DIR/assets" "$PROJECT_DIR/assets/events" "$PROJECT_DIR/assets/sprites"

echo "[4/4] Running Godot headless boot smoke test (30 frames)..."
"$GODOT_BIN" --headless --path "$PROJECT_DIR" --quit-after 30

echo "=== ALL VERIFICATION CHECKS PASSED ==="
