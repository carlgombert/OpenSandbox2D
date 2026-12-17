# Arena neural bot trainer

Trains `BotDifficulty.Neural`, the recurrent policy in `content/data/arena_neural_policy.json`, on the
real C# game code running headless (`tools/OpenSandbox2D.ArenaGym`). The method is described in
[docs/arena-ml-guide.md](../../docs/arena-ml-guide.md); results are in the paper
([docs/arena-ml-paper](../../docs/arena-ml-paper)).

## Pipeline

1. **Imitation.** Behavioural cloning on the scripted Veteran's decisions, projected onto the neural
   action space, then three DAgger rounds (β = 0.5, 0.25, 0) in which the network plays and the scripted
   bot labels every state it reaches.
2. **Critic warm-up.** The privileged critic learns to predict returns while the policy is frozen.
3. **Curriculum PPO.** 1M decisions each against Recruit, Regular, Hardened and Veteran lobbies, with a
   KL anchor to the imitation policy on the move and aim heads that decays to zero by the end.
4. **League.** Twelve generations of self-play: the main agent plays the Veteran bot (15%), its latest
   snapshot (35%) and a PFSP-weighted pool (50%); an exploiter trains against the latest snapshot and
   joins the pool.
5. **Selection and evaluation.** Quick score for every checkpoint, re-scoring of the best on fresh
   matches, then 13 suites × 200 matches and a Bradley–Terry league on a third seed set.

## Usage

From the repository root:

```bash
# Build the headless gym (Release)
~/.dotnet/dotnet build tools/OpenSandbox2D.ArenaGym/OpenSandbox2D.ArenaGym.csproj -c Release

# Check that every stage runs (about 4 minutes)
python3 tools/arena_rl/train.py --smoke

# One full run (about 3.5 hours on an 8-core laptop)
python3 tools/arena_rl/train.py --seed 1 --install

# The full experiment: seeds 1-3, cross-seed league, installs the best champion (about 10-11 hours)
tools/arena_rl/run_seeds.sh

# Resume an interrupted run from its last completed block
python3 tools/arena_rl/train.py --resume tools/arena_rl/runs/<run>
```

Requirements: .NET 8 SDK, Python 3.10+, PyTorch 2.x, NumPy.

## Files

| File | Purpose |
|---|---|
| `train.py` | orchestrates a run; every hyperparameter is a command-line flag (`--help`) |
| `env.py` | binary protocol to the C# gym workers, vectorised environment |
| `model.py` | actor (exported to the game) and privileged critic; JSON export |
| `imitation.py` | behavioural cloning and DAgger, balanced-accuracy validation |
| `ppo.py` | recurrent PPO: truncation bootstrapping, per-task reward scaling, hidden-state refresh, imitation anchor, critic warm-up |
| `tasks.py` | the training task mix and adaptive task sampling |
| `evaluate.py` | match runner, test suites, Wilson and bootstrap intervals, Bradley–Terry league |
| `aggregate.py` | cross-seed statistics, champion league, installs the best champion |
| `visualize.py` | builds a run's `report.html` |
| `run_seeds.sh` | trains several seeds and aggregates them |

## Outputs

Everything a run produces is in `tools/arena_rl/runs/<run>/` (ignored by git; `runs/LATEST` names the
newest run): `config.json`, `metrics.jsonl`, `checkpoints/`, `scores.json`, `eval/`, `telemetry/`,
`champion.json`, `summary.json` (headline numbers) and `report.html`. Cross-seed results go to
`runs/aggregate_<group>/`. The table in section 8 of the guide lists every file.
