# OpenSandbox2D Arena Neural Bot RL Trainer

Trains the pure-C# `BotDifficulty.Neural` Arena policy (`content/data/arena_neural_policy.json`)
across **all Arena modes** (TDM, FFA, Gun Game, Flashlight, and Manhunt as both Piggy Hunter and Hunted),
**all weapon rules & individual Arena weapons**, and **all 3 Arena maps**.

## Pipeline

1. **Stage 1 — Recurrent Behavioral Cloning (BC):** collects per-life trajectories from scripted `Veteran`
   bots across every mode/weapon/map using `OpenSandbox2D.ArenaGym --collect-bc` and warm-starts the
   `Obs(72) → Linear(128)+Tanh → GRUCell(128) → Move(11)+Aim(7)+Combat(5)` policy.
2. **Stage 2 — Curriculum Recurrent PPO:** trains against scripted bots stepping through
   `Recruit → Regular → Hardened → Veteran` across parallel headless C# `OpenSandbox2D.ArenaGym --gym` workers.
3. **Stage 3 — Prioritized Fictitious Self-Play (PFSP):** freezes policy snapshots, loads them natively
   into the C# workers (`LOAD_POLICY`), and trains against a PFSP-weighted league of self snapshots +
   `Veteran` anchor bots.

## Usage

```bash
# 1. Build the headless C# ArenaGym in Release mode
~/.dotnet/dotnet build tools/OpenSandbox2D.ArenaGym/OpenSandbox2D.ArenaGym.csproj -c Release

# 2. Run training (default ~3-5 minutes; scale up --ppo-updates / --sp-gens for longer runs)
python3 tools/arena_rl/train.py

# 3. Open the auto-generated interactive training & neural-brain dashboard
open tools/arena_rl/report.html

# 4. Evaluate head-to-head across all difficulties, modes, and weapon rules
~/.dotnet/dotnet tools/OpenSandbox2D.ArenaGym/bin/Release/net8.0/OpenSandbox2D.ArenaGym.dll \
  --eval content/data/arena_neural_policy.json --episodes 6
```

For the full mathematical background, POMDP/PPO/PFSP derivation, and empirical results, see [docs/arena-ml-guide.md](../../docs/arena-ml-guide.md).
