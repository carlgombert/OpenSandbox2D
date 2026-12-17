#!/usr/bin/env python3
"""
Combines several finished training runs (normally the same configuration with different seeds).

* aggregate.json: for every run its champion's final evaluation, the imitation policy, the Veteran
  baseline and its league Elo; across runs the mean, sample standard deviation and range of each.
* --cross-league N: a Bradley-Terry league of every run's champion against the four scripted bots,
  N matches per pair (cross_league.json).
* --install-best: copies the champion with the highest selection score (measured on the selection seed
  set, not on the final-evaluation seeds, so the reported test numbers stay unbiased) to
  content/data/arena_neural_policy.json, and that run's report to tools/arena_rl/report.html.

Usage:
    python3 tools/arena_rl/aggregate.py tools/arena_rl/runs/final_seed1 tools/arena_rl/runs/final_seed2 ...
    python3 tools/arena_rl/aggregate.py --prefix final_seed --cross-league 200 --install-best
"""

from __future__ import annotations

import argparse
import json
import os
import shutil
import sys
from pathlib import Path
from typing import Dict, List

import numpy as np

from env import DIFF_HARDENED, DIFF_RECRUIT, DIFF_REGULAR, DIFF_VETERAN, resolve_gym_cmd
from evaluate import DIFF_NAMES, MatchRunner, run_league

ARENA_RL = Path(__file__).resolve().parent
RUNS_DIR = ARENA_RL / "runs"
LEAGUE_SEED = 50_000_000


def read_json(p: Path):
    return json.loads(p.read_text(encoding="utf-8")) if p.exists() else None


def stats(values: List[float]) -> dict:
    v = np.array([x for x in values if x is not None], dtype=np.float64)
    if v.size == 0:
        return {"n": 0}
    return {"n": int(v.size), "mean": round(float(v.mean()), 4), "sd": round(float(v.std(ddof=1)), 4) if v.size > 1 else 0.0,
            "min": round(float(v.min()), 4), "max": round(float(v.max()), 4), "values": [round(float(x), 4) for x in v]}


def league_elo(league: dict, prefix: str):
    for c in league.get("contenders", []):
        if c["name"].startswith(prefix):
            return c["elo"]
    return None


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("runs", nargs="*", help="run directories")
    ap.add_argument("--prefix", default="", help="use every finished run in tools/arena_rl/runs whose name starts with this")
    ap.add_argument("--out", default="", help="output directory (default tools/arena_rl/runs/aggregate_<prefix or 'runs'>)")
    ap.add_argument("--cross-league", type=int, default=0, help="matches per pair for a league of all champions (0 = skip)")
    ap.add_argument("--install-best", action="store_true")
    ap.add_argument("--eval-procs", type=int, default=0)
    args = ap.parse_args()

    run_dirs = [Path(r).resolve() for r in args.runs]
    if args.prefix:
        run_dirs += sorted(p for p in RUNS_DIR.iterdir() if p.is_dir() and p.name.startswith(args.prefix))
    run_dirs = [d for d in dict.fromkeys(run_dirs) if (d / "summary.json").exists()]
    if not run_dirs:
        print("No finished runs (with summary.json) found.", file=sys.stderr)
        return 1
    out_dir = Path(args.out) if args.out else RUNS_DIR / f"aggregate_{args.prefix.rstrip('_') or 'runs'}"
    out_dir.mkdir(parents=True, exist_ok=True)

    per_run = []
    for d in run_dirs:
        s = read_json(d / "summary.json")
        ev = s["evaluation"]
        lg = s.get("league") or {}
        per_run.append({
            "run": d.name,
            "dir": str(d),
            "seed": s["config"]["args"]["seed"],
            "champion": s["selection"]["champion"],
            "selectionScore": max(c["score"] for c in s["selection"]["candidates"]),
            "hours": s["wallClockHours"],
            "champion_eval": ev["champion"],
            "imitation_eval": ev["imitation"],
            "veteran_eval": ev["veteran"],
            "expert_eval": ev["expert"],
            "eloChampion": league_elo(lg, "Champion"),
            "eloVeteran": league_elo(lg, "Veteran"),
            "eloImitation": league_elo(lg, "Imitation"),
            "imitationBalancedAcc": {h: (s["imitation"].get("final", {}).get("val", {}).get(h, {}) or {}).get("balanced_accuracy")
                                     for h in ("move", "aim", "combat")},
        })

    def across(key: str, field: str) -> dict:
        return stats([r[key]["overall"][field] if r[key] else None for r in per_run])

    suite_names = [n for n in per_run[0]["champion_eval"]["suites"].keys()]
    agg = {
        "runs": [r["run"] for r in per_run],
        "overall": {
            who: {f: across(f"{who}_eval", f) for f in ("winPct", "relWin", "kd", "dmgRatio")}
            for who in ("champion", "imitation", "veteran", "expert")
        },
        "suites": {
            name: {who: {f: stats([r[f"{who}_eval"]["suites"][name][f] for r in per_run])
                         for f in ("winPct", "relWin", "kd", "avgKills", "survivalPct")}
                   for who in ("champion", "imitation", "veteran")}
            for name in suite_names
        },
        "elo": {
            "champion": stats([r["eloChampion"] for r in per_run]),
            "veteran": stats([r["eloVeteran"] for r in per_run]),
            "imitation": stats([r["eloImitation"] for r in per_run]),
            "championMinusVeteran": stats([None if r["eloChampion"] is None or r["eloVeteran"] is None
                                           else r["eloChampion"] - r["eloVeteran"] for r in per_run]),
        },
        "imitationBalancedAcc": {h: stats([r["imitationBalancedAcc"][h] for r in per_run]) for h in ("move", "aim", "combat")},
        "hours": stats([r["hours"] for r in per_run]),
        "perRun": [{k: v for k, v in r.items() if not k.endswith("_eval")} |
                   {"championOverall": r["champion_eval"]["overall"]} for r in per_run],
    }
    (out_dir / "aggregate.json").write_text(json.dumps(agg, indent=1), encoding="utf-8")

    o = agg["overall"]
    print(f"{len(per_run)} runs: {', '.join(agg['runs'])}")
    for who in ("champion", "imitation", "veteran", "expert"):
        rw, kd = o[who]["relWin"], o[who]["kd"]
        print(f"  {who:10s} relWin {rw.get('mean')} ± {rw.get('sd')} | K/D {kd.get('mean')} ± {kd.get('sd')}")
    d = agg["elo"]["championMinusVeteran"]
    print(f"  Elo(champion) - Elo(Veteran): {d.get('mean')} ± {d.get('sd')}")

    repo = ARENA_RL.parents[1]
    if args.cross_league > 0:
        runner = MatchRunner(resolve_gym_cmd(repo), repo, out_dir / "tmp", args.eval_procs or (os.cpu_count() or 4), 60)
        contenders = [(DIFF_NAMES[k], f"scripted:{k}") for k in (DIFF_RECRUIT, DIFF_REGULAR, DIFF_HARDENED, DIFF_VETERAN)]
        contenders += [(f"Champion seed {r['seed']}", str(Path(r["dir"]) / "champion.json")) for r in per_run]
        lg = run_league(runner, contenders, args.cross_league, LEAGUE_SEED, 0.40)
        (out_dir / "cross_league.json").write_text(json.dumps(lg, indent=1), encoding="utf-8")
        for c in lg["contenders"]:
            print(f"  {c['name']:22s} Elo {c['elo']:7.1f} [{c['eloLo']:.0f}, {c['eloHi']:.0f}]")

    if args.install_best:
        best = max(per_run, key=lambda r: r["selectionScore"])
        dst = repo / "content" / "data" / "arena_neural_policy.json"
        shutil.copyfile(Path(best["dir"]) / "champion.json", dst)
        if (Path(best["dir"]) / "report.html").exists():
            shutil.copyfile(Path(best["dir"]) / "report.html", ARENA_RL / "report.html")
        (out_dir / "installed.json").write_text(json.dumps({"run": best["run"], "champion": best["champion"],
                                                            "selectionScore": best["selectionScore"]}, indent=1), encoding="utf-8")
        print(f"Installed {best['run']} ({best['champion']}, selection score {best['selectionScore']:.3f}) -> {dst}")
    print(f"Wrote {out_dir}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
