#!/usr/bin/env bash
# Capture the standard graphics-lab camera set into a run directory.
# Usage: ./scripts/graphics-lab-capture.sh docs/graphics-lab/runs/NNNN_slug [-- extra harness flags]
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${1:?Usage: $0 <out-dir> [-- extra harness flags]}"
shift || true

if [[ "${1:-}" == "--" ]]; then
  shift
fi
PASS_THROUGH=("$@")

if [[ -x "${HOME}/.dotnet/dotnet" ]]; then
  DOTNET="${DOTNET:-$HOME/.dotnet/dotnet}"
else
  DOTNET="${DOTNET:-dotnet}"
fi

mkdir -p "$OUT"
cd "$ROOT"

echo "Building OpenSandbox2D…"
"$DOTNET" build -c Release --nologo -v q

run_shot() {
  local map="$1" center="$2" name="$3"
  local path="$OUT/${name}.png"
  echo "  shot $name ($map @ $center) → $path"
  local -a cmd=(
    "$DOTNET" run --project src/OpenSandbox2D -c Release --no-build --
    --shot "$map" "$center" "$path" --hour 12 --scale 2
  )
  if ((${#PASS_THROUGH[@]} > 0)); then
    cmd+=("${PASS_THROUGH[@]}")
  fi
  "${cmd[@]}"
}

echo "Capturing cameras into $OUT"
# town_center is 96x64; cameras listed in docs/graphics-lab/CAMERAS.md
run_shot town_center 384,260 plaza
run_shot town_center 240,200 street
run_shot town_center 96,96 trees
run_shot town_center 1040,680 water
run_shot interior_home 96,80 interior

echo "Done."
ls -la "$OUT"
