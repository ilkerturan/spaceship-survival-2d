#!/usr/bin/env bash
set -euo pipefail

PROJECT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-/Applications/Godot_mono.app/Contents/MacOS/Godot}"
TARGET="${1:-all}" # all | windows | macos
FORCE_FLAG="${2:-}"

GAME_VERSION="v1.1.0-2D"
FILE_VER="v1.1.0"
SAVE_VERSION="4"
BUILD_UTC="$(date -u +"%Y-%m-%dT%H:%M:%SZ")"

if git -C "$PROJECT_DIR" rev-parse --short HEAD >/dev/null 2>&1; then
  GIT_SHORT="$(git -C "$PROJECT_DIR" rev-parse --short HEAD)"
  BUILD_TAG="${GAME_VERSION} (commit ${GIT_SHORT}, ${BUILD_UTC})"
else
  GIT_SHORT="uncommitted"
  BUILD_TAG="${GAME_VERSION} (uncommitted, ${BUILD_UTC})"
fi

OUT_ROOT="$PROJECT_DIR/builds/playtest"
DOCS_DIR="$PROJECT_DIR/docs/playtest"
WIN_ZIP_NAME="SpaceshipSurvival2D-${FILE_VER}-win-x64.zip"
MAC_ZIP_NAME="SpaceshipSurvival2D-${FILE_VER}-macos-universal.zip"

echo "=== SpaceshipSurvival2D Playtest Packager ==="
echo "Project : $PROJECT_DIR"
echo "Target  : $TARGET"
echo "Build   : $BUILD_TAG"

check_overwrite() {
  local target_zip="$1"
  if [[ -f "$target_zip" && "$FORCE_FLAG" != "--force" ]]; then
    echo "ERROR: Existing archive found: $target_zip" >&2
    echo "Refusing to overwrite without explicit --force flag." >&2
    exit 2
  fi
}

if [[ "$TARGET" == "all" || "$TARGET" == "windows" ]]; then
  check_overwrite "$OUT_ROOT/$WIN_ZIP_NAME"
fi
if [[ "$TARGET" == "all" || "$TARGET" == "macos" ]]; then
  check_overwrite "$OUT_ROOT/$MAC_ZIP_NAME"
fi

mkdir -p "$OUT_ROOT"

render_guide() {
  local dest="$1"
  sed "s|__BUILD_TAG__|${BUILD_TAG}|g" "$DOCS_DIR/PLAYTEST_REHBERI.md" > "$dest"
}

WIN_ARCH="not_built"
MAC_ARCH="not_built"

package_windows() {
  echo ""
  echo ">>> [Windows x86_64] Exporting Standalone build..."
  GODOT_BIN="$GODOT_BIN" "$PROJECT_DIR/tools/build_release.sh" windows

  local win_dir="$PROJECT_DIR/builds/windows"
  local stage_name="SpaceshipSurvival2D-${FILE_VER}-win-x64"
  local stage_dir="$OUT_ROOT/_stage_win/$stage_name"

  if [[ ! -f "$win_dir/SpaceshipSurvival2D.exe" || ! -f "$win_dir/SpaceshipSurvival2D.pck" ]]; then
    echo "ERROR: Windows export outputs missing in $win_dir" >&2
    exit 1
  fi

  rm -rf "$OUT_ROOT/_stage_win"
  mkdir -p "$stage_dir"
  cp "$win_dir/SpaceshipSurvival2D.exe" "$stage_dir/"
  cp "$win_dir/SpaceshipSurvival2D.pck" "$stage_dir/"

  # Copy .NET self-contained data folder (Godot 4 Mono exports data_<Assembly>_windows_x86_64)
  shopt -s nullglob
  local data_dirs=("$win_dir"/data_*)
  shopt -u nullglob
  if [[ ${#data_dirs[@]} -eq 0 ]]; then
    echo "ERROR: Missing .NET data_* runtime directory in $win_dir" >&2
    exit 1
  fi
  for d in "${data_dirs[@]}"; do
    cp -R "$d" "$stage_dir/"
  done

  # Helper Windows launcher that writes log next to the executable (CRLF line endings)
  printf '@echo off\r\ncd /d "%%~dp0"\r\necho Baslatiliyor: Uzayda Hayatta Kal 2D (%s)...\r\n"%%~dp0SpaceshipSurvival2D.exe" --log-file "%%~dp0playtest_log.txt"\r\nif errorlevel 1 (\r\n  echo Oyun hata ile kapandi. Lutfen playtest_log.txt dosyasini paylasin.\r\n  pause\r\n)\r\n' "$GAME_VERSION" > "$stage_dir/calistir_loglu.bat"

  cp "$DOCS_DIR/KURULUM_PC.txt" "$stage_dir/KURULUM_PC.txt"
  render_guide "$stage_dir/PLAYTEST_REHBERI.md"

  echo ">>> [Windows x86_64] Archiving -> $OUT_ROOT/$WIN_ZIP_NAME"
  rm -f "$OUT_ROOT/$WIN_ZIP_NAME"
  (cd "$OUT_ROOT/_stage_win" && zip -r -q "$OUT_ROOT/$WIN_ZIP_NAME" "$stage_name")
  rm -rf "$OUT_ROOT/_stage_win"
  WIN_ARCH="x86_64"
}

package_macos() {
  echo ""
  echo ">>> [macOS] Exporting Standalone build..."
  GODOT_BIN="$GODOT_BIN" "$PROJECT_DIR/tools/build_release.sh" macos

  local mac_app="$PROJECT_DIR/builds/macos/SpaceshipSurvival2D.app"
  local mac_zip_export="$PROJECT_DIR/builds/macos/SpaceshipSurvival2D.zip"
  local stage_name="SpaceshipSurvival2D-${FILE_VER}-macos-universal"
  local stage_dir="$OUT_ROOT/_stage_mac/$stage_name"

  rm -rf "$OUT_ROOT/_stage_mac"
  mkdir -p "$stage_dir"

  if [[ -d "$mac_app" ]]; then
    ditto "$mac_app" "$stage_dir/SpaceshipSurvival2D.app"
  elif [[ -f "$mac_zip_export" ]]; then
    ditto -x -k "$mac_zip_export" "$stage_dir/"
  else
    echo "ERROR: macOS .app export not found at $mac_app" >&2
    exit 1
  fi

  local main_bin
  main_bin="$(find "$stage_dir/SpaceshipSurvival2D.app/Contents/MacOS" -maxdepth 1 -type f -perm +111 | head -n 1 || true)"
  if [[ -n "$main_bin" && -x /usr/bin/lipo ]]; then
    MAC_ARCH="$(/usr/bin/lipo -archs "$main_bin" 2>/dev/null || echo "unknown")"
    echo ">>> [macOS] Verified binary arch(s): $MAC_ARCH"
  else
    MAC_ARCH="unknown"
  fi

  cat << 'EOF' > "$stage_dir/karantinayi_kaldir_ve_baslat.command"
#!/usr/bin/env bash
set -euo pipefail
DIR="$(cd "$(dirname "$0")" && pwd)"
APP="$DIR/SpaceshipSurvival2D.app"
echo "Karantina etiketi kaldiriliyor: $APP"
xattr -dr com.apple.quarantine "$APP" 2>/dev/null || true
echo "Oyun baslatiliyor..."
open "$APP"
EOF
  chmod +x "$stage_dir/karantinayi_kaldir_ve_baslat.command"

  cp "$DOCS_DIR/KURULUM_MAC.txt" "$stage_dir/KURULUM_MAC.txt"
  render_guide "$stage_dir/PLAYTEST_REHBERI.md"

  echo ">>> [macOS] Archiving with ditto -> $OUT_ROOT/$MAC_ZIP_NAME"
  rm -f "$OUT_ROOT/$MAC_ZIP_NAME"
  ditto -c -k --sequesterRsrc --keepParent "$stage_dir" "$OUT_ROOT/$MAC_ZIP_NAME"
  rm -rf "$OUT_ROOT/_stage_mac"
}

case "$TARGET" in
  windows) package_windows ;;
  macos)   package_macos ;;
  all)
    package_windows
    package_macos
    ;;
  *)
    echo "Unknown target: $TARGET (use: all | windows | macos)" >&2
    exit 1
    ;;
esac

echo ""
echo ">>> Generating SHA256SUMS.txt and MANIFEST.json..."
(
  cd "$OUT_ROOT"
  shopt -s nullglob
  zips=(SpaceshipSurvival2D-*.zip)
  shopt -u nullglob
  if [[ ${#zips[@]} -gt 0 ]]; then
    shasum -a 256 "${zips[@]}" > SHA256SUMS.txt
  fi
)

python3 - "$OUT_ROOT" "$GAME_VERSION" "$GIT_SHORT" "$BUILD_UTC" "$SAVE_VERSION" "$WIN_ZIP_NAME" "$WIN_ARCH" "$MAC_ZIP_NAME" "$MAC_ARCH" << 'PY'
import hashlib, json, os, sys
out_root, ver, git_short, build_utc, save_ver, win_zip, win_arch, mac_zip, mac_arch = sys.argv[1:]

def entry(fname, platform, arch):
    p = os.path.join(out_root, fname)
    if not os.path.isfile(p):
        return None
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return {
        "file": fname,
        "platform": platform,
        "architecture": arch,
        "size_bytes": os.path.getsize(p),
        "sha256": h.hexdigest()
    }

artifacts = [a for a in [
    entry(win_zip, "Windows", win_arch),
    entry(mac_zip, "macOS", mac_arch)
] if a is not None]

manifest = {
    "product": "Uzayda Hayatta Kal 2D (KSG AEGIS-IV)",
    "version": ver,
    "git_commit": git_short,
    "built_utc": build_utc,
    "distribution_mode": "Standalone (Playtest, Unsigned)",
    "save_schema_version": int(save_ver),
    "asset_policy": {
        "use_audio": False,
        "use_external_images": False
    },
    "artifacts": artifacts
}

with open(os.path.join(out_root, "MANIFEST.json"), "w", encoding="utf-8") as f:
    json.dump(manifest, f, indent=2, ensure_ascii=False)
PY

echo ""
echo "=== Playtest Packaging Complete ==="
ls -lh "$OUT_ROOT"
cat "$OUT_ROOT/SHA256SUMS.txt"
