#!/usr/bin/env bash
# Convert every soundtrack MP3 to the 16-bit WAV the game streams (content/audio/soundtrack/.cache/).
# The macOS build does this by itself; run this on Linux, or to force a redo with --force.
# Uses afconvert (macOS) or ffmpeg. Only MP3s newer than their WAV are converted.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
SRC="$ROOT/content/audio/soundtrack"
OUT="$SRC/.cache"
FORCE=0
[[ "${1:-}" == "--force" ]] && FORCE=1
mkdir -p "$OUT"
shopt -s nullglob
for mp3 in "$SRC"/*.mp3; do
  wav="$OUT/$(basename "${mp3%.*}").wav"
  if [[ $FORCE -eq 0 && -f "$wav" && "$wav" -nt "$mp3" ]]; then
    continue
  fi
  echo "converting $(basename "$mp3")"
  if command -v afconvert >/dev/null 2>&1; then
    afconvert -f WAVE -d LEI16 "$mp3" "$wav.part"
  elif command -v ffmpeg >/dev/null 2>&1; then
    ffmpeg -loglevel error -y -i "$mp3" -acodec pcm_s16le -f wav "$wav.part"
  else
    echo "Need afconvert (macOS) or ffmpeg to convert $mp3" >&2
    exit 1
  fi
  mv -f "$wav.part" "$wav"
done
