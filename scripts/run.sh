#!/usr/bin/env bash
# Prefer the user-local .NET 8 SDK (~/.dotnet). System /usr/local/share/dotnet
# on this machine only has 6/7 and fails global.json (8.0.428).
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
if [[ -x "${HOME}/.dotnet/dotnet" ]]; then
  DOTNET="${HOME}/.dotnet/dotnet"
elif command -v dotnet >/dev/null 2>&1; then
  DOTNET="$(command -v dotnet)"
else
  echo "No dotnet SDK found. Install .NET 8 or ensure ~/.dotnet/dotnet exists." >&2
  exit 1
fi
exec "$DOTNET" run --project "$ROOT/src/OpenSandbox2D" "$@"
