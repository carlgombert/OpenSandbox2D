"""
Evaluation: matches run in parallel C# processes, statistics in Python.

* Suites. A policy controls arena_bot_1 in a lobby of scripted bots, one suite per mode, rule and
  opponent tier. Win rates come with 95% Wilson score intervals; K/D with bootstrap intervals.
* League. Every pair of contenders plays symmetric matches: 2-versus-2 free-for-all in FFA,
  Flashlight and Gun Game (each contender controls two of the four bots; the side owning the
  top-ranked bot wins) and 3-versus-3 Team Deathmatch. Sides swap bot slots every other match.
  Ratings are a Bradley-Terry maximum-likelihood fit (draws count half a win to each side), shown
  on the Elo scale with the Recruit bot fixed at 1000, with 95% bootstrap intervals.
* Checkpoint score. The mean, over the ten suites against the Veteran bot, of the win rate divided by the
  chance win rate of that suite (1.0 = an average player in that lobby). Manhunt is played one hunter against
  one hunted, where the round is decided by play, so both Manhunt roles count (chance 0.5 each).
  Manhunt suites also report survival rate (matches without a death) and catches per match.
* The league adds a Manhunt 1-versus-1 match type: each contender plays both roles against every other.

All neural contenders sample at the in-game temperature (0.40 unless set otherwise).
"""

from __future__ import annotations

import json
import math
import subprocess
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
from pathlib import Path
from typing import Dict, List, Optional, Sequence, Tuple

import numpy as np

from env import (
    DIFF_HARDENED,
    DIFF_RECRUIT,
    DIFF_REGULAR,
    DIFF_VETERAN,
    MODE_FFA,
    MODE_FLASHLIGHT,
    MODE_GUNGAME,
    MODE_MANHUNT,
    MODE_TDM,
    RULE_KNIVES_CROSSBOW,
    RULE_RPG,
    RULE_SHOTGUNS,
    RULE_SNIPERS,
    RULE_STANDARD,
)
from tasks import chance_win

DIFF_NAMES = {DIFF_RECRUIT: "Recruit", DIFF_REGULAR: "Regular", DIFF_HARDENED: "Hardened", DIFF_VETERAN: "Veteran"}
MODE_NAMES = {MODE_TDM: "TeamDeathmatch", MODE_FFA: "FreeForAll", MODE_GUNGAME: "GunGame", MODE_FLASHLIGHT: "Flashlight", MODE_MANHUNT: "Manhunt"}
RULE_NAMES = {RULE_STANDARD: "Standard", RULE_SNIPERS: "SnipersOnly", RULE_SHOTGUNS: "ShotgunsOnly",
              RULE_KNIVES_CROSSBOW: "KnivesAndCrossbows", RULE_RPG: "RpgMayhem"}


@dataclass(frozen=True)
class Suite:
    name: str
    mode: int
    rule: int
    hunter: bool
    opp: int
    bots: int

    @property
    def chance(self) -> float:
        return chance_win(self.mode, self.bots)


SUITES: List[Suite] = [
    Suite("FFA vs Recruit", MODE_FFA, RULE_STANDARD, False, DIFF_RECRUIT, 4),
    Suite("FFA vs Regular", MODE_FFA, RULE_STANDARD, False, DIFF_REGULAR, 4),
    Suite("FFA vs Hardened", MODE_FFA, RULE_STANDARD, False, DIFF_HARDENED, 4),
    Suite("FFA vs Veteran", MODE_FFA, RULE_STANDARD, False, DIFF_VETERAN, 4),
    Suite("TDM vs Veteran", MODE_TDM, RULE_STANDARD, False, DIFF_VETERAN, 6),
    Suite("Gun Game vs Veteran", MODE_GUNGAME, RULE_STANDARD, False, DIFF_VETERAN, 4),
    Suite("Flashlight vs Veteran", MODE_FLASHLIGHT, RULE_STANDARD, False, DIFF_VETERAN, 4),
    Suite("Manhunt (Hunter) vs Veteran", MODE_MANHUNT, RULE_STANDARD, True, DIFF_VETERAN, 2),
    Suite("Manhunt (Hunted) vs Veteran", MODE_MANHUNT, RULE_STANDARD, False, DIFF_VETERAN, 2),
    Suite("SnipersOnly vs Veteran", MODE_FFA, RULE_SNIPERS, False, DIFF_VETERAN, 4),
    Suite("ShotgunsOnly vs Veteran", MODE_FFA, RULE_SHOTGUNS, False, DIFF_VETERAN, 4),
    Suite("Knives+Crossbow vs Veteran", MODE_FFA, RULE_KNIVES_CROSSBOW, False, DIFF_VETERAN, 4),
    Suite("RpgMayhem vs Veteran", MODE_FFA, RULE_RPG, False, DIFF_VETERAN, 4),
]
SCORE_SUITES = [s for s in SUITES if s.opp == DIFF_VETERAN]
_LEAGUE_FORMAT = {"half": "2v2 free-for-all", "team": "3v3 teams", "learner": "1v1 (both roles)"}

LEAGUE_MODES = [(MODE_FFA, 4, "half"), (MODE_FLASHLIGHT, 4, "half"), (MODE_GUNGAME, 4, "half"), (MODE_TDM, 6, "team"),
                (MODE_MANHUNT, 2, "learner")]


# --------------------------------------------------------------------------------------------------
# Running matches
# --------------------------------------------------------------------------------------------------

class MatchRunner:
    def __init__(self, gym_cmd: Sequence[str], repo_root: Path, work_dir: Path, procs: int, match_seconds: int) -> None:
        self.gym_cmd = list(gym_cmd)
        self.repo_root = repo_root
        self.work_dir = work_dir
        self.procs = max(1, procs)
        self.match_seconds = match_seconds
        self.work_dir.mkdir(parents=True, exist_ok=True)
        self._batch = 0

    def run(self, jobs: List[dict]) -> List[dict]:
        """Plays every job and returns results in job order."""
        if not jobs:
            return []
        self._batch += 1
        shards = [jobs[i :: self.procs] for i in range(self.procs)]
        shards = [s for s in shards if s]

        def run_shard(k: int) -> List[dict]:
            jf = self.work_dir / f"jobs_{self._batch}_{k}.jsonl"
            rf = self.work_dir / f"results_{self._batch}_{k}.jsonl"
            jf.write_text("\n".join(json.dumps(j) for j in shards[k]) + "\n", encoding="utf-8")
            proc = subprocess.run(self.gym_cmd + ["--matches", str(jf), str(rf)], cwd=str(self.repo_root),
                                  capture_output=True, text=True)
            if proc.returncode != 0:
                raise RuntimeError(f"--matches failed ({proc.returncode}): {proc.stderr[-2000:]}")
            out = [json.loads(l) for l in rf.read_text(encoding="utf-8").splitlines() if l.strip()]
            jf.unlink(missing_ok=True)
            rf.unlink(missing_ok=True)
            return out

        with ThreadPoolExecutor(max_workers=len(shards)) as ex:
            results = [r for part in ex.map(run_shard, range(len(shards))) for r in part]
        by_id = {r["id"]: r for r in results}
        missing = [j["id"] for j in jobs if j["id"] not in by_id]
        if missing:
            raise RuntimeError(f"{len(missing)} matches returned no result (first: {missing[0]})")
        return [by_id[j["id"]] for j in jobs]


def _job(jid: str, a: str, b: str, assign: str, mode: int, bots: int, rule: int, hunter: bool,
         map_idx: int, seed: int, seconds: int, temp: float) -> dict:
    return {"id": jid, "a": a, "b": b, "assign": assign, "mode": mode, "map": map_idx, "rule": rule,
            "hunter": hunter, "bots": bots, "seconds": seconds, "seed": seed, "temp": temp, "weapon": -1}


# --------------------------------------------------------------------------------------------------
# Statistics
# --------------------------------------------------------------------------------------------------

def wilson(k: float, n: int, z: float = 1.96) -> Tuple[float, float]:
    """95% Wilson score interval for a proportion k/n."""
    if n == 0:
        return (0.0, 1.0)
    p = k / n
    den = 1 + z * z / n
    centre = (p + z * z / (2 * n)) / den
    half = z * math.sqrt(p * (1 - p) / n + z * z / (4 * n * n)) / den
    return (max(0.0, centre - half), min(1.0, centre + half))


def bootstrap_ratio(num: np.ndarray, den: np.ndarray, rng: np.random.Generator, b: int = 1000) -> Tuple[float, float]:
    """95% percentile bootstrap interval of sum(num)/sum(den) over matches."""
    n = len(num)
    if n == 0:
        return (0.0, 0.0)
    idx = rng.integers(0, n, size=(b, n))
    ratios = num[idx].sum(1) / np.maximum(den[idx].sum(1), 1)
    return (float(np.percentile(ratios, 2.5)), float(np.percentile(ratios, 97.5)))


def bradley_terry(score: np.ndarray, games: np.ndarray, prior_games: float = 1.0, iters: int = 20000) -> np.ndarray:
    """
    Maximum-likelihood Bradley-Terry strengths by the minorise-maximise algorithm (Hunter, 2004).
    score[i, j] = points i scored against j (win 1, draw 0.5), games[i, j] = matches between them.
    A weak prior of `prior_games` virtual draws per pair keeps strengths finite for perfect records.
    Returns log-strengths beta with P(i beats j) = 1 / (1 + exp(beta_j - beta_i)), mean zero.
    """
    n = score.shape[0]
    off = ~np.eye(n, dtype=bool)
    W = score + 0.5 * prior_games * off
    G = games + prior_games * off
    w_tot = W.sum(1)
    pi = np.ones(n)
    for _ in range(iters):
        denom = (G / (pi[:, None] + pi[None, :])).sum(1)
        new = w_tot / denom
        new /= np.exp(np.mean(np.log(new)))
        if np.max(np.abs(np.log(new) - np.log(pi))) < 1e-10:
            pi = new
            break
        pi = new
    beta = np.log(pi)
    return beta - beta.mean()


def to_elo(beta: np.ndarray, anchor: int) -> np.ndarray:
    return 1000.0 + (400.0 / math.log(10.0)) * (beta - beta[anchor])


# --------------------------------------------------------------------------------------------------
# Suites
# --------------------------------------------------------------------------------------------------

def evaluate_suites(runner: MatchRunner, spec: str, suites: List[Suite], matches: int, seed_base: int, temp: float,
                    label: str = "", generation: Optional[int] = None) -> dict:
    jobs = []
    for si, s in enumerate(suites):
        for m in range(matches):
            jobs.append(_job(f"{si}:{m}", spec, f"scripted:{s.opp}", "learner", s.mode, s.bots, s.rule, s.hunter,
                             m % 3, seed_base + si * 100_003 + m * 7919, runner.match_seconds, temp))
    results = runner.run(jobs)
    rng = np.random.default_rng(seed_base)

    out_suites = []
    all_w = all_n = 0
    all_k = all_d = 0
    all_dealt = all_taken = 0.0
    rel = []
    for si, s in enumerate(suites):
        rs = [r for j, r in zip(jobs, results) if j["id"].startswith(f"{si}:")]
        wins = sum(1 for r in rs if r["outcome"] >= 1.0)
        draws = sum(1 for r in rs if r["outcome"] == 0.5)
        n = len(rs)
        lo, hi = wilson(wins, n)
        survived = sum(1 for r in rs if r["deaths"] == 0)
        s_lo, s_hi = wilson(survived, n)
        k = np.array([r["kills"] for r in rs], dtype=np.float64)
        d = np.array([r["deaths"] for r in rs], dtype=np.float64)
        dealt = sum(r["dmgDealt"] for r in rs)
        taken = sum(r["dmgTaken"] for r in rs)
        kd_lo, kd_hi = bootstrap_ratio(k, d, rng)
        hist = lambda key: np.sum([r[key] for r in rs], axis=0).astype(int).tolist()
        out_suites.append({
            "name": s.name, "mode": MODE_NAMES[s.mode], "rule": RULE_NAMES.get(s.rule, str(s.rule)),
            "hunter": s.hunter, "oppDiff": DIFF_NAMES[s.opp], "bots": s.bots, "chance": round(s.chance, 4),
            "matches": n, "wins": wins, "draws": draws,
            "winPct": round(100 * wins / n, 2), "winLo": round(100 * lo, 2), "winHi": round(100 * hi, 2),
            "relWin": round(wins / n / s.chance, 3),
            "survivalPct": round(100 * survived / n, 2), "survivalLo": round(100 * s_lo, 2), "survivalHi": round(100 * s_hi, 2),
            "avgKills": round(float(k.mean()), 3), "avgDeaths": round(float(d.mean()), 3),
            "kd": round(float(k.sum() / max(1.0, d.sum())), 3), "kdLo": round(kd_lo, 3), "kdHi": round(kd_hi, 3),
            "dmgRatio": round(dealt / max(1.0, taken), 3),
            "moveHist": hist("moveHist"), "aimHist": hist("aimHist"), "combatHist": hist("combatHist"),
        })
        all_w += wins
        all_n += n
        all_k += int(k.sum())
        all_d += int(d.sum())
        all_dealt += dealt
        all_taken += taken
        rel.append(wins / n / s.chance)

    lo, hi = wilson(all_w, all_n)
    return {
        "label": label,
        "policy": spec,
        "generation": generation,
        "temp": temp,
        "matchSeconds": runner.match_seconds,
        "episodesPerSuite": matches,
        "overall": {
            "winPct": round(100 * all_w / max(1, all_n), 2), "winLo": round(100 * lo, 2), "winHi": round(100 * hi, 2),
            "relWin": round(float(np.mean(rel)), 3),
            "avgKills": round(all_k / max(1, all_n), 3), "avgDeaths": round(all_d / max(1, all_n), 3),
            "kd": round(all_k / max(1, all_d), 3), "dmgRatio": round(all_dealt / max(1.0, all_taken), 3),
        },
        "suites": out_suites,
    }


def checkpoint_score(runner: MatchRunner, spec: str, matches: int, seed_base: int, temp: float) -> dict:
    ev = evaluate_suites(runner, spec, SCORE_SUITES, matches, seed_base, temp)
    return {"score": ev["overall"]["relWin"], "winPct": ev["overall"]["winPct"], "kd": ev["overall"]["kd"],
            "suites": {s["name"]: s["relWin"] for s in ev["suites"]}, "matchesPerSuite": matches}


# --------------------------------------------------------------------------------------------------
# League
# --------------------------------------------------------------------------------------------------

def run_league(runner: MatchRunner, contenders: List[Tuple[str, str]], matches_per_pair: int, seed_base: int,
               temp: float, bootstrap: int = 300, progress=print) -> dict:
    n = len(contenders)
    jobs, meta = [], []
    for i in range(n):
        for j in range(i + 1, n):
            for m in range(matches_per_pair):
                mode, bots, assign = LEAGUE_MODES[m % len(LEAGUE_MODES)]
                i_is_a = (m // len(LEAGUE_MODES)) % 2 == 0
                # Manhunt: side A (arena_bot_1) hunts in every other pair of Manhunt matches, so each
                # contender plays both roles from both slots
                a_hunts = mode == MODE_MANHUNT and (m // (2 * len(LEAGUE_MODES))) % 2 == 1
                a, b = (contenders[i][1], contenders[j][1]) if i_is_a else (contenders[j][1], contenders[i][1])
                jobs.append(_job(f"{i}:{j}:{m}", a, b, assign, mode, bots, RULE_STANDARD, a_hunts,
                                 (m // 2) % 3, seed_base + i * 7_000_003 + j * 70_001 + m * 101, runner.match_seconds, temp))
                meta.append((i, j, i_is_a, mode))
    progress(f"  league: {n} contenders, {len(jobs):,} matches")
    results = runner.run(jobs)

    # Per-match points for the lower-index contender i of each pair
    pair_points: Dict[Tuple[int, int], List[float]] = {}
    pair_kills: Dict[Tuple[int, int], List[Tuple[int, int]]] = {}
    for (i, j, i_is_a, mode), r in zip(meta, results):
        pts = r["outcome"] if i_is_a else 1.0 - r["outcome"]
        ki, kj = (r["aKills"], r["bKills"]) if i_is_a else (r["bKills"], r["aKills"])
        pair_points.setdefault((i, j), []).append(pts)
        pair_kills.setdefault((i, j), []).append((ki, kj))

    def matrices(points: Dict[Tuple[int, int], np.ndarray]):
        S = np.zeros((n, n))
        G = np.zeros((n, n))
        for (i, j), p in points.items():
            S[i, j] += p.sum()
            S[j, i] += len(p) - p.sum()
            G[i, j] = G[j, i] = len(p)
        return S, G

    pts_arr = {k: np.array(v) for k, v in pair_points.items()}
    S, G = matrices(pts_arr)
    anchor = next((k for k, (name, spec) in enumerate(contenders) if spec == f"scripted:{DIFF_RECRUIT}"), 0)
    elo = to_elo(bradley_terry(S, G), anchor)

    rng = np.random.default_rng(seed_base)
    boots = []
    for _ in range(bootstrap):
        res = {k: v[rng.integers(0, len(v), len(v))] for k, v in pts_arr.items()}
        Sb, Gb = matrices(res)
        boots.append(to_elo(bradley_terry(Sb, Gb, iters=4000), anchor))
    boots = np.array(boots)
    lo, hi = np.percentile(boots, 2.5, axis=0), np.percentile(boots, 97.5, axis=0)

    win = np.full((n, n), 50.0)
    kd = np.ones((n, n))
    for (i, j), p in pts_arr.items():
        win[i, j] = 100 * p.mean()
        win[j, i] = 100 * (1 - p.mean())
        kk = np.array(pair_kills[(i, j)], dtype=np.float64)
        kd[i, j] = kk[:, 0].sum() / max(1.0, kk[:, 1].sum())
        kd[j, i] = kk[:, 1].sum() / max(1.0, kk[:, 0].sum())

    return {
        "contenders": [
            {"name": name, "spec": spec, "isNeural": not spec.startswith("scripted:"),
             "elo": round(float(elo[k]), 1), "eloLo": round(float(lo[k]), 1), "eloHi": round(float(hi[k]), 1)}
            for k, (name, spec) in enumerate(contenders)
        ],
        "winMatrix": np.round(win, 1).tolist(),
        "kdMatrix": np.round(kd, 2).tolist(),
        "gamesMatrix": G.astype(int).tolist(),
        "episodesPerPair": matches_per_pair,
        "modes": [f"{MODE_NAMES[m]} {_LEAGUE_FORMAT[a]}" for m, _, a in LEAGUE_MODES],
        "temp": temp,
        "matchSeconds": runner.match_seconds,
        "anchor": contenders[anchor][0],
        "bootstrap": bootstrap,
    }
