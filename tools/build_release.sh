#!/usr/bin/env bash
set -euo pipefail

PROJECT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-/Applications/Godot_mono.app/Contents/MacOS/Godot}"
TARGET="${1:-all}" # all | windows | linux | macos
STEAM_FLAG="${2:-}"

echo "=== SpaceshipSurvival2D Release Builder ==="
echo "Project : $PROJECT_DIR"
echo "Godot   : $GODOT_BIN"
echo "Target  : $TARGET"

if [[ ! -x "$GODOT_BIN" ]]; then
  echo "ERROR: Godot binary not found at $GODOT_BIN (override with GODOT_BIN=...)" >&2
  exit 1
fi

BUILD_ARGS=(-c ExportRelease)
if [[ "$STEAM_FLAG" == "--steam" ]]; then
  echo "Mode    : STEAM_BUILD enabled"
  BUILD_ARGS+=("-p:DefineConstants=STEAM_BUILD")
else
  echo "Mode    : Standalone (non-Steam)"
fi

echo "[1/3] Compiling C# project..."
dotnet build "$PROJECT_DIR/SpaceshipSurvival2D.csproj" "${BUILD_ARGS[@]}"

echo "[2/3] Refreshing Godot resource imports (.import)..."
"$GODOT_BIN" --headless --path "$PROJECT_DIR" --import

export_target() {
  local preset="$1"
  local out_dir="$2"
  local out_file="$3"
  mkdir -p "$PROJECT_DIR/$out_dir"
  echo "[3/3] Exporting preset '$preset' -> $out_file"
  "$GODOT_BIN" --headless --path "$PROJECT_DIR" --export-release "$preset" "$PROJECT_DIR/$out_file"
}

case "$TARGET" in
  windows)
    export_target "Windows Desktop" "builds/windows" "builds/windows/SpaceshipSurvival2D.exe"
    ;;
  linux)
    export_target "Linux/SteamOS" "builds/linux" "builds/linux/SpaceshipSurvival2D.x86_64"
    ;;
  macos)
    export_target "macOS" "builds/macos" "builds/macos/SpaceshipSurvival2D.app"
    ;;
  all)
    export_target "Windows Desktop" "builds/windows" "builds/windows/SpaceshipSurvival2D.exe"
    export_target "Linux/SteamOS" "builds/linux" "builds/linux/SpaceshipSurvival2D.x86_64"
    export_target "macOS" "builds/macos" "builds/macos/SpaceshipSurvival2D.app"
    ;;
  *)
    echo "Unknown target: $TARGET (use: all | windows | linux | macos)" >&2
    exit 1
    ;;
esac

echo "=== Release build completed successfully ==="
