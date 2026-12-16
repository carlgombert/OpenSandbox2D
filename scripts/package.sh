#!/usr/bin/env bash
# Builds self-contained releases for itch.io: dist/itch/{mac,windows,linux}, one butler channel each.
#
#   scripts/package.sh                         all three platforms
#   scripts/package.sh mac                     just one (mac | mac-intel | windows | linux)
#   scripts/package.sh --push you/your-game    build, then `butler push` every built channel
#
# Runs on macOS (the .app needs iconutil-made icns, already committed, and codesign for the ad-hoc
# signature Apple Silicon requires). Windows and Linux cross-publish from here. No .NET is needed on
# the player's machine: the runtime ships inside each build.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
DIST="$ROOT/dist"
OUT="$DIST/itch"
STAGE="$DIST/stage"
APP_NAME="Kafkaesque Adventures"
EXE="KafkaesqueAdventures"
VERSION="$(git -C "$ROOT" describe --tags --always --dirty 2>/dev/null || date +%Y.%m.%d)"

# The game project is the one csproj under src/; its name is the assembly and apphost name.
PROJECT="$(ls "$ROOT"/src/*/*.csproj | head -1)"
ASSEMBLY="$(basename "$PROJECT" .csproj)"

if [[ -x "${HOME}/.dotnet/dotnet" ]]; then DOTNET="${HOME}/.dotnet/dotnet"; else DOTNET="$(command -v dotnet)"; fi

PUSH_TARGET=""
TARGETS=()
while [[ $# -gt 0 ]]; do
  case "$1" in
    --push) PUSH_TARGET="$2"; shift 2 ;;
    mac|mac-intel|windows|linux) TARGETS+=("$1"); shift ;;
    *) echo "unknown argument: $1" >&2; exit 1 ;;
  esac
done
[[ ${#TARGETS[@]} -eq 0 ]] && TARGETS=(mac windows linux)

rid_for() {
  case "$1" in
    mac) echo osx-arm64 ;;
    mac-intel) echo osx-x64 ;;
    windows) echo win-x64 ;;
    linux) echo linux-x64 ;;
  esac
}

publish() {
  local rid="$1" dest="$2"
  rm -rf "$dest"
  "$DOTNET" publish "$PROJECT" \
    -c Release -r "$rid" --self-contained true \
    -p:DebugType=none -p:DebugSymbols=false \
    -p:InformationalVersion="$VERSION" \
    -o "$dest" -nologo -v quiet
}

copy_content() {
  mkdir -p "$1"
  rsync -a --delete --exclude '.DS_Store' "$ROOT/content/" "$1/content/"
}

itch_manifest() {
  # Tells the itch app what to launch, so players get a Play button instead of a file list.
  printf '[[actions]]\nname = "play"\npath = "%s"\n' "$2" > "$1/.itch.toml"
}

build_folder() {   # windows / linux: executable + runtime + content/ side by side
  local target="$1" rid="$2" ext="$3"
  local dest="$OUT/$target" exe="$EXE$3"
  publish "$rid" "$STAGE/$target"
  rm -rf "$dest" && mkdir -p "$dest"
  cp -R "$STAGE/$target/." "$dest/"
  mv "$dest/$ASSEMBLY$ext" "$dest/$exe"
  copy_content "$dest"
  [[ "$target" == linux ]] && chmod +x "$dest/$exe"
  itch_manifest "$dest" "$exe"
}

build_mac() {      # .app: runtime in Contents/MacOS, content and icon in Contents/Resources
  local target="$1" rid="$2"
  local dest="$OUT/$target"
  local app="$dest/$APP_NAME.app"
  publish "$rid" "$STAGE/$target"
  rm -rf "$dest" && mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
  cp -R "$STAGE/$target/." "$app/Contents/MacOS/"
  mv "$app/Contents/MacOS/$ASSEMBLY" "$app/Contents/MacOS/$EXE"
  copy_content "$app/Contents/Resources"
  cp "$ROOT/packaging/macos/AppIcon.icns" "$app/Contents/Resources/"
  sed "s/@VERSION@/$VERSION/g" "$ROOT/packaging/macos/Info.plist" > "$app/Contents/Info.plist"
  if command -v codesign >/dev/null 2>&1; then
    codesign --force --deep --sign - "$app" 2>/dev/null
  else
    echo "warning: codesign not found; the arm64 build will not launch until it is signed" >&2
  fi
  itch_manifest "$dest" "$APP_NAME.app"
}

mkdir -p "$OUT"
for t in "${TARGETS[@]}"; do
  rid="$(rid_for "$t")"
  echo "==> $t ($rid) $VERSION"
  case "$t" in
    mac|mac-intel) build_mac "$t" "$rid" ;;
    windows) build_folder "$t" "$rid" .exe ;;
    linux) build_folder "$t" "$rid" "" ;;
  esac
  du -sh "$OUT/$t" | awk '{print "    " $1}'
done
rm -rf "$STAGE"

if [[ -n "$PUSH_TARGET" ]]; then
  command -v butler >/dev/null 2>&1 || { echo "butler not on PATH: https://itch.io/docs/butler/" >&2; exit 1; }
  for t in "${TARGETS[@]}"; do
    butler push "$OUT/$t" "$PUSH_TARGET:$t" --userversion "$VERSION"
  done
fi

echo "done: $OUT"
