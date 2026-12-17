#!/usr/bin/env bash
# Trains one run per seed (resuming any that were interrupted), then aggregates them, plays a league
# of all champions against the scripted bots and installs the best champion into the game.
#
#   tools/arena_rl/run_seeds.sh                  # seeds 1 2 3, runs named final_seed1 ...
#   SEEDS="1 2" GROUP=test tools/arena_rl/run_seeds.sh --selfplay-gens 8
#
# Extra arguments are passed to train.py for new runs (a resumed run keeps its saved configuration).
set -euo pipefail
cd "$(dirname "$0")/../.."

SEEDS="${SEEDS:-1 2 3}"
GROUP="${GROUP:-final}"
DOTNET="${DOTNET:-$HOME/.dotnet/dotnet}"
[ -x "$DOTNET" ] || DOTNET=dotnet

"$DOTNET" build tools/OpenSandbox2D.ArenaGym/OpenSandbox2D.ArenaGym.csproj -c Release -nologo -v q

for s in $SEEDS; do
  dir="tools/arena_rl/runs/${GROUP}_seed${s}"
  if [ -f "$dir/summary.json" ]; then
    echo "== ${GROUP}_seed${s}: already finished"
  elif [ -d "$dir" ]; then
    echo "== ${GROUP}_seed${s}: resuming"
    python3 tools/arena_rl/train.py --resume "$dir"
  else
    echo "== ${GROUP}_seed${s}: training"
    python3 tools/arena_rl/train.py --seed "$s" --run-name "${GROUP}_seed${s}" "$@"
  fi
done

python3 tools/arena_rl/aggregate.py --prefix "${GROUP}_seed" --cross-league 200 --install-best
