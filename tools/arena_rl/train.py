#!/usr/bin/env python3
"""
Trains the Arena neural bot end to end and evaluates it.

Pipeline (each stage is described in docs/arena-ml-guide.md):

  1. Imitation    behavioural cloning on the scripted Veteran's projected actions, then DAgger rounds
  2. Warm-up      critic-only PPO updates with the imitation policy frozen
  3. Curriculum   PPO against scripted Recruit -> Regular -> Hardened -> Veteran lobbies, with a KL anchor
                  to the imitation policy (move and aim heads) that decays to zero over the curriculum
  4. League       PPO self-play: the main agent trains against a pool of its own snapshots (PFSP), the
                  latest snapshot and the Veteran bot; an exploiter agent trains only against the latest
                  main snapshot and its snapshots join the pool
  5. Selection    every checkpoint gets a quick score; the best few are re-scored on fresh seeds and the
                  winner becomes the champion
  6. Evaluation   13 suites for the champion, the imitation policy, the Veteran bot and the projected
                  expert on a third seed set; a Bradley-Terry league of scripted and neural contenders
  7. Telemetry    heatmaps, replays, the HTML report and summary.json

Everything a run produces lives in tools/arena_rl/runs/<run_id>/ (runs/LATEST names the newest run).
A run can be resumed after an interruption from its last completed block with --resume.

Usage (from the repository root):
    ~/.dotnet/dotnet build tools/OpenSandbox2D.ArenaGym/OpenSandbox2D.ArenaGym.csproj -c Release
    python3 tools/arena_rl/train.py --seed 1
    python3 tools/arena_rl/train.py --smoke                 # a few minutes, exercises every stage
    python3 tools/arena_rl/train.py --resume tools/arena_rl/runs/<run_id>
"""

from __future__ import annotations

import argparse
import copy
import gc
import json
import math
import os
import platform
import random
import shutil
import subprocess
import sys
import time
from dataclasses import dataclass, field
from datetime import datetime
from pathlib import Path
from typing import Callable, Dict, List, Optional

import numpy as np
import torch

from env import (
    DIFF_HARDENED,
    DIFF_RECRUIT,
    DIFF_REGULAR,
    DIFF_VETERAN,
    MODE_FFA,
    MODE_FLASHLIGHT,
    MODE_MANHUNT,
    VecArenaEnv,
    resolve_gym_cmd,
)
from evaluate import DIFF_NAMES, SUITES, MatchRunner, checkpoint_score, evaluate_suites, run_league
from imitation import run_imitation
from model import HIDDEN_DIM, OBS_DIM, ArenaActorCritic
from ppo import Agent, PPOConfig, Schedule, TaskRewardScaler, train_phase
from tasks import TaskSampler, relative_score

ARENA_RL = Path(__file__).resolve().parent
RUNS_DIR = ARENA_RL / "runs"

# Seed bases for the three disjoint evaluation seed sets (plus the league). They do not depend on the
# training seed, so runs with different training seeds are evaluated on the same matches.
QUICK_SEED = 10_000_000
SELECT_SEED = 20_000_000
FINAL_SEED = 30_000_000
LEAGUE_SEED = 40_000_000

CURRICULUM = [(DIFF_RECRUIT, "recruit"), (DIFF_REGULAR, "regular"), (DIFF_HARDENED, "hardened"), (DIFF_VETERAN, "veteran")]
EXPLOITER_LR = 2e-4
EXPLOITER_ENT = 0.005
EXPLOITER_RESET_SCORE = 0.7
EXPLOITER_MAX_AGE = 3
PARITY_TOL = 1e-4


# ==================================================================================================
# Run directory, logging, status
# ==================================================================================================

def write_json(path: Path, data) -> None:
    tmp = path.with_suffix(path.suffix + ".tmp")
    tmp.write_text(json.dumps(data, indent=1), encoding="utf-8")
    tmp.replace(path)


def read_json(path: Path, default=None):
    return json.loads(path.read_text(encoding="utf-8")) if path.exists() else default


class Run:
    def __init__(self, run_dir: Path) -> None:
        self.dir = run_dir
        self.ckpt = run_dir / "checkpoints"
        self.eval = run_dir / "eval"
        self.tel = run_dir / "telemetry"
        for d in (self.dir, self.ckpt, self.eval, self.tel):
            d.mkdir(parents=True, exist_ok=True)
        self.metrics_path = run_dir / "metrics.jsonl"
        self.log_path = run_dir / "train.log"
        self.t_start = time.time()

    def log(self, rec: dict) -> None:
        rec = dict(rec)
        rec.setdefault("time", round(time.time() - self.t_start, 1))
        with self.metrics_path.open("a", encoding="utf-8") as f:
            f.write(json.dumps(rec, separators=(",", ":")) + "\n")

    def metrics_lines(self) -> int:
        if not self.metrics_path.exists():
            return 0
        with self.metrics_path.open("r", encoding="utf-8") as f:
            return sum(1 for _ in f)

    def truncate_metrics(self, lines: int) -> None:
        """Drops records written by a block that was interrupted before it completed."""
        if not self.metrics_path.exists():
            return
        kept = self.metrics_path.read_text(encoding="utf-8").splitlines()[:lines]
        self.metrics_path.write_text("".join(l + "\n" for l in kept), encoding="utf-8")

    def say(self, msg: str) -> None:
        line = f"[{datetime.now().strftime('%H:%M:%S')}] {msg}"
        print(line, flush=True)
        with self.log_path.open("a", encoding="utf-8") as f:
            f.write(line + "\n")

    def status(self, stage: str, detail: str = "") -> None:
        write_json(self.dir / "status.json", {"stage": stage, "detail": detail,
                                              "updated": datetime.now().isoformat(timespec="seconds"),
                                              "elapsedHours": round((time.time() - self.t_start) / 3600, 3)})


def find_repo_root() -> Path:
    for p in [ARENA_RL, *ARENA_RL.parents]:
        if (p / "content" / "data" / "weapons.json").exists():
            return p
    raise FileNotFoundError("Could not locate the repository root (content/data/weapons.json)")


def git_commit(repo: Path) -> str:
    try:
        rev = subprocess.check_output(["git", "rev-parse", "--short", "HEAD"], cwd=repo, text=True).strip()
        dirty = subprocess.run(["git", "diff", "--quiet", "HEAD"], cwd=repo).returncode != 0
        return rev + ("+dirty" if dirty else "")
    except Exception:
        return "unknown"


# ==================================================================================================
# Model helpers
# ==================================================================================================

def save_checkpoint(run: Run, model: ArenaActorCritic, name: str, generation: int, notes: str) -> Path:
    """Exports the actor for the game (JSON) and saves the full model, critic included (.pt)."""
    path = run.ckpt / f"{name}.json"
    model.export_to_json(path, generation=generation, notes=notes)
    torch.save(model.state_dict(), run.ckpt / f"{name}.pt")
    return path


def load_model(run: Run, name: str, device: torch.device) -> ArenaActorCritic:
    m = ArenaActorCritic().to(device)
    m.load_state_dict(torch.load(run.ckpt / f"{name}.pt", map_location=device))
    m.eval()
    return m


def frozen_copy(model: ArenaActorCritic) -> ArenaActorCritic:
    m = copy.deepcopy(model)
    m.eval()
    for p in m.parameters():
        p.requires_grad_(False)
    return m


def verify_parity(model: ArenaActorCritic, gym_cmd: List[str], repo: Path, tmp_json: Path) -> float:
    """Exports the actor, runs it in C# on fixed inputs and returns the largest logit difference to PyTorch."""
    model.export_to_json(tmp_json, generation=0, notes="parity-check")
    out = subprocess.check_output(gym_cmd + ["--verify-parity", str(tmp_json)], cwd=str(repo), text=True)
    tmp_json.unlink(missing_ok=True)
    cs_rows = [[float(x) for x in ln.split(",")] for ln in out.splitlines() if ln.strip()]
    if len(cs_rows) != 4:
        raise RuntimeError(f"--verify-parity returned {len(cs_rows)} rows, expected 4")
    device = next(model.parameters()).device
    h = torch.zeros((1, HIDDEN_DIM), device=device)
    err = 0.0
    with torch.no_grad():
        for t, row in enumerate(cs_rows):
            obs = torch.tensor([[math.sin((t + 1) * 0.37 + i * 0.13) for i in range(OBS_DIM)]], dtype=torch.float32, device=device)
            ml, al, cl, h = model.actor_step(obs, h)
            py = torch.cat([ml[0], al[0], cl[0]]).cpu().numpy()
            err = max(err, float(np.max(np.abs(py - np.array(row, dtype=np.float32)))))
    return err


def count_weapons(gym_cmd: List[str], repo: Path) -> int:
    out = subprocess.check_output(gym_cmd + ["--list-weapons"], cwd=str(repo), text=True)
    return max(1, len([ln for ln in out.splitlines() if ln.strip()]))


def add_critic_values(replay_path: Path, model: ArenaActorCritic, device: torch.device) -> None:
    """Adds the critic's value estimate to each replay frame and drops the raw observation vectors."""
    data = json.loads(replay_path.read_text(encoding="utf-8"))
    h = torch.zeros((1, HIDDEN_DIM), device=device)
    with torch.no_grad():
        for fr in data.get("frames", []):
            obs, priv = fr.pop("obs", None), fr.pop("priv", None)
            if obs is not None and priv is not None:
                _, _, _, h = model.actor_step(torch.tensor([obs], dtype=torch.float32, device=device), h)
                fr["v"] = round(float(model.value(h, torch.tensor([priv], dtype=torch.float32, device=device)).item()), 3)
    replay_path.write_text(json.dumps(data, separators=(",", ":")), encoding="utf-8")


# ==================================================================================================
# Opponent pool (prioritised fictitious self-play)
# ==================================================================================================

@dataclass
class PoolEntry:
    key: str          # unique name, also the checkpoint file stem
    path: str
    slot: int         # LOAD_POLICY slot in every gym worker
    kind: str         # "curriculum", "main" or "exploiter"
    ema: float = 0.5  # main agent's chance-normalised score against this opponent (0.5 = parity)
    games: int = 0


@dataclass
class OpponentPool:
    entries: List[PoolEntry] = field(default_factory=list)
    latest_main: Optional[str] = None
    ema_alpha: float = 0.05

    def add(self, env: VecArenaEnv, key: str, path: Path, kind: str) -> PoolEntry:
        e = PoolEntry(key, str(path), len(self.entries), kind)
        env.broadcast_policy(e.slot, e.path)
        self.entries.append(e)
        if kind in ("curriculum", "main"):
            self.latest_main = key
        return e

    def reload_into(self, env: VecArenaEnv) -> None:
        for e in self.entries:
            env.broadcast_policy(e.slot, e.path)

    def get(self, key: str) -> PoolEntry:
        return next(e for e in self.entries if e.key == key)

    def record(self, key: str, score: float) -> None:
        for e in self.entries:
            if e.key == key:
                e.ema += self.ema_alpha * (score - e.ema)
                e.games += 1
                return

    def pfsp_weights(self) -> List[float]:
        # Opponents the main agent does not yet beat get most of the games; beaten ones keep a small share.
        return [(1.0 - e.ema) ** 2 + 0.05 for e in self.entries]

    def pfsp(self, rng: random.Random) -> PoolEntry:
        return rng.choices(self.entries, weights=self.pfsp_weights(), k=1)[0]

    def state(self) -> List[dict]:
        w = self.pfsp_weights()
        z = sum(w) or 1.0
        return [{"key": e.key, "kind": e.kind, "ema": round(e.ema, 4), "games": e.games, "pfsp": round(wi / z, 4)}
                for e, wi in zip(self.entries, w)]


# ==================================================================================================
# Arguments
# ==================================================================================================

def build_parser() -> argparse.ArgumentParser:
    p = argparse.ArgumentParser(description="Train and evaluate the OpenSandbox2D Arena neural bot.")
    g = p.add_argument_group("run")
    g.add_argument("--seed", type=int, default=1)
    g.add_argument("--run-name", type=str, default="", help="run directory name (default: <timestamp>_seed<seed>)")
    g.add_argument("--resume", type=str, default="", help="resume the run in this directory from its last completed block")
    g.add_argument("--num-envs", type=int, default=8, help="parallel C# gym workers")
    g.add_argument("--device", type=str, default="cpu", choices=["cpu", "mps", "cuda"])
    g.add_argument("--torch-threads", type=int, default=0, help="0 = half the CPU cores")
    g.add_argument("--match-seconds", type=int, default=60)
    g.add_argument("--install", action="store_true", help="copy the champion to content/data/arena_neural_policy.json")
    g.add_argument("--skip-telemetry", action="store_true")
    g.add_argument("--smoke", action="store_true", help="tiny settings that run every stage in a few minutes")

    g = p.add_argument_group("imitation")
    g.add_argument("--bc-steps", type=int, default=300_000, help="expert-executed decisions in round 0")
    g.add_argument("--bc-epochs", type=int, default=10)
    g.add_argument("--dagger-betas", type=str, default="0.5,0.25,0", help="expert-execution probability per DAgger round")
    g.add_argument("--dagger-steps", type=int, default=150_000, help="decisions collected per DAgger round")
    g.add_argument("--dagger-epochs", type=int, default=4)
    g.add_argument("--val-fraction", type=float, default=0.1)
    g.add_argument("--human-recordings", type=str, default="",
                   help="folder of the game's arena recordings (recordings/arena): converted and imitated alongside the expert")
    g.add_argument("--human-repeat", type=int, default=2, help="times each human match is repeated in the imitation pool")
    g.add_argument("--human-val-fraction", type=float, default=0.15, help="human matches held out to score imitation of the player")

    g = p.add_argument_group("reinforcement learning")
    g.add_argument("--warmup-steps", type=int, default=200_000, help="critic-only steps before PPO")
    g.add_argument("--curriculum-steps", type=int, default=4_000_000, help="split evenly over the four scripted tiers")
    g.add_argument("--selfplay-steps", type=int, default=6_000_000, help="main + exploiter steps in the league stage")
    g.add_argument("--selfplay-gens", type=int, default=12)
    g.add_argument("--exploiter-share", type=float, default=0.25, help="fraction of league steps given to the exploiter")
    g.add_argument("--rollout-steps", type=int, default=512)
    g.add_argument("--chunk-len", type=int, default=128, help="truncated-BPTT window in decisions (128 = 12.8 s)")
    g.add_argument("--lr", type=float, default=3e-4)
    g.add_argument("--lr-final", type=float, default=1e-4, help="reached at the end of the curriculum, then held through the league")
    g.add_argument("--ent", type=float, default=0.006)
    g.add_argument("--ent-final", type=float, default=0.002, help="reached at the end of the curriculum, then held")
    g.add_argument("--kl-coef", type=float, default=0.05, help="initial BC-anchor weight, decays to 0 by the end of the curriculum")
    g.add_argument("--baseline", type=str, default="",
                   help="a previous champion policy JSON (any layout): joins the league pool, the final evaluation and the Elo league")
    g.add_argument("--opp-temp", type=float, default=0.40, help="sampling temperature of neural opponents")

    g = p.add_argument_group("evaluation")
    g.add_argument("--eval-temp", type=float, default=0.40, help="temperature of the evaluated policy (the in-game value)")
    g.add_argument("--quick-matches", type=int, default=24, help="matches per suite for checkpoint scores")
    g.add_argument("--select-top", type=int, default=4)
    g.add_argument("--select-matches", type=int, default=100)
    g.add_argument("--eval-matches", type=int, default=200, help="matches per suite in the final evaluation")
    g.add_argument("--league-matches", type=int, default=200, help="matches per pair in the league")
    g.add_argument("--eval-procs", type=int, default=0, help="0 = number of CPU cores")
    g.add_argument("--heatmap-episodes", type=int, default=4)
    return p


SMOKE = dict(
    num_envs=4, bc_steps=3000, bc_epochs=1, dagger_betas="0.5", dagger_steps=1500, dagger_epochs=1,
    warmup_steps=512, curriculum_steps=4 * 1024, selfplay_steps=2 * 1536, selfplay_gens=2, rollout_steps=64, chunk_len=32,
    quick_matches=2, select_top=2, select_matches=2, eval_matches=2, league_matches=8, heatmap_episodes=1,
)


# ==================================================================================================
# Trainer
# ==================================================================================================

class Trainer:
    def __init__(self, args: argparse.Namespace, run: Run, repo: Path) -> None:
        self.args = args
        self.run = run
        self.repo = repo
        self.device = torch.device(args.device)
        self.gym_cmd = resolve_gym_cmd(repo)
        self.cfg = PPOConfig(rollout_steps=args.rollout_steps, chunk_len=args.chunk_len)
        self.rng = random.Random(args.seed * 7919 + 1)
        self.state_path = run.dir / "state.pt"
        self.completed: List[str] = []
        self.timings: Dict[str, float] = {}
        self.scores: List[dict] = []
        self.pool = OpponentPool()
        self.main: Optional[Agent] = None
        self.exploiter: Optional[Agent] = None
        self.expl_age = 0
        self.expl_resets = 0
        self.imitation_summary: dict = {}
        self.num_weapons = count_weapons(self.gym_cmd, repo)
        self.sampler = TaskSampler(self.num_weapons, args.seed * 31 + 3, args.match_seconds)
        self.expl_sampler = TaskSampler(self.num_weapons, args.seed * 31 + 5, args.match_seconds)
        procs = args.eval_procs or (os.cpu_count() or 4)
        self.runner = MatchRunner(self.gym_cmd, repo, run.eval / "tmp", procs, args.match_seconds)
        self.env: Optional[VecArenaEnv] = None

        sp_per_gen = args.selfplay_steps / max(1, args.selfplay_gens)
        self.main_sp_steps = int(round(sp_per_gen * (1 - args.exploiter_share)))
        self.expl_sp_steps = int(round(sp_per_gen * args.exploiter_share))
        self.main_total = args.curriculum_steps + self.main_sp_steps * args.selfplay_gens

    # ---------------------------------------------------------------------------------------------
    # Persistence
    # ---------------------------------------------------------------------------------------------

    def _make_agent(self, name: str, model: ArenaActorCritic, lr: float) -> Agent:
        opt = torch.optim.Adam(model.parameters(), lr=lr, eps=1e-5)
        return Agent(name, model, opt, TaskRewardScaler(self.args.num_envs, self.cfg.gamma, self.cfg.reward_clip))

    @staticmethod
    def _agent_state(a: Optional[Agent]) -> Optional[dict]:
        if a is None:
            return None
        return {"name": a.name, "model": a.model.state_dict(), "opt": a.optimizer.state_dict(), "scaler": a.scaler,
                "steps": a.steps, "updates": a.updates, "episodes": a.episodes}

    def _restore_agent(self, st: Optional[dict], lr: float) -> Optional[Agent]:
        if st is None:
            return None
        m = ArenaActorCritic().to(self.device)
        m.load_state_dict(st["model"])
        a = self._make_agent(st["name"], m, lr)
        a.optimizer.load_state_dict(st["opt"])
        a.scaler = st["scaler"]
        a.steps, a.updates, a.episodes = st["steps"], st["updates"], st["episodes"]
        return a

    def save_state(self) -> None:
        st = {
            "completed": self.completed,
            "timings": self.timings,
            "scores": self.scores,
            "metrics_lines": self.run.metrics_lines(),
            "main": self._agent_state(self.main),
            "exploiter": self._agent_state(self.exploiter),
            "expl_age": self.expl_age,
            "expl_resets": self.expl_resets,
            "sampler": self.sampler,
            "expl_sampler": self.expl_sampler,
            "pool": self.pool,
            "imitation_summary": self.imitation_summary,
            "rng": self.rng.getstate(),
            "np_rng": np.random.get_state(),
            "torch_rng": torch.get_rng_state(),
            "elapsed": time.time() - self.run.t_start,
        }
        tmp = self.state_path.with_suffix(".tmp")
        torch.save(st, tmp)
        tmp.replace(self.state_path)

    def load_state(self) -> None:
        st = torch.load(self.state_path, map_location=self.device, weights_only=False)
        self.completed = st["completed"]
        self.timings = st["timings"]
        self.scores = st["scores"]
        write_json(self.run.dir / "scores.json", self.scores)
        self.run.truncate_metrics(st["metrics_lines"])
        self.main = self._restore_agent(st["main"], self.args.lr)
        self.exploiter = self._restore_agent(st["exploiter"], EXPLOITER_LR)
        self.expl_age, self.expl_resets = st["expl_age"], st["expl_resets"]
        self.sampler, self.expl_sampler = st["sampler"], st["expl_sampler"]
        self.pool = st["pool"]
        self.imitation_summary = st["imitation_summary"]
        self.rng.setstate(st["rng"])
        np.random.set_state(st["np_rng"])
        torch.set_rng_state(st["torch_rng"])
        self.run.t_start = time.time() - st["elapsed"]
        if self.main is not None and f"cur{len(CURRICULUM)}" not in self.completed:
            self.main.bc_prior = frozen_copy(load_model(self.run, "imitation", self.device))

    def block(self, name: str, fn: Callable[[], None]) -> None:
        """Runs a named pipeline block once; completed blocks are skipped on resume."""
        if name in self.completed:
            return
        t0 = time.time()
        self.run.status(name)
        fn()
        self.timings[name] = round(time.time() - t0, 1)
        self.completed.append(name)
        self.save_state()

    def ensure_env(self) -> VecArenaEnv:
        if self.env is None:
            self.env = VecArenaEnv(self.gym_cmd, self.repo, self.args.num_envs)
            self.pool.reload_into(self.env)
        return self.env

    def close_env(self) -> None:
        if self.env is not None:
            self.env.close()
            self.env = None

    # ---------------------------------------------------------------------------------------------
    # Scoring
    # ---------------------------------------------------------------------------------------------

    def score(self, name: str, kind: str, path: Path, step: int) -> dict:
        t0 = time.time()
        sc = checkpoint_score(self.runner, str(path), self.args.quick_matches, QUICK_SEED, self.args.eval_temp)
        rec = {"name": name, "kind": kind, "path": str(path), "step": step, **sc, "seconds": round(time.time() - t0, 1)}
        self.scores.append(rec)
        write_json(self.run.dir / "scores.json", self.scores)
        self.run.log({**rec, "kind": "score", "checkpointKind": kind})
        suites = " ".join(f"{k.split(' vs ')[0]} {v:.2f}" for k, v in sc["suites"].items())
        self.run.say(f"  score {name}: {sc['score']:.3f} (win {sc['winPct']}%, K/D {sc['kd']}) | {suites}")
        return rec

    def champion(self) -> dict:
        return read_json(self.run.eval / "selection.json")

    # ---------------------------------------------------------------------------------------------
    # Stages
    # ---------------------------------------------------------------------------------------------

    def stage_parity_init(self) -> None:
        torch.manual_seed(self.args.seed)
        err = verify_parity(ArenaActorCritic(), self.gym_cmd, self.repo, self.run.ckpt / "_parity.json")
        self.run.say(f"Parity (random init): max |logit_py - logit_cs| = {err:.2e}")
        write_json(self.run.eval / "parity_init.json", {"maxAbsError": err, "tolerance": PARITY_TOL})
        if err > PARITY_TOL:
            raise RuntimeError(f"C#/PyTorch forward pass mismatch {err:.3e} > {PARITY_TOL}")

    def stage_imitation(self) -> None:
        a = self.args
        self.run.say("=== Stage 1: imitation (behavioural cloning + DAgger) ===")
        torch.manual_seed(a.seed)
        model = ArenaActorCritic().to(self.device)
        env = self.ensure_env()
        sampler = TaskSampler(self.num_weapons, a.seed * 31 + 1, a.match_seconds, adaptive=False)
        betas = [float(x) for x in a.dagger_betas.split(",") if x.strip()]
        human = None
        if a.human_recordings:
            import human_data
            meta = human_data.convert(self.gym_cmd, self.repo, Path(a.human_recordings), self.run.dir / "human")
            seqs, _ = human_data.load(self.run.dir / "human")
            human = human_data.split(seqs, a.human_val_fraction, a.seed)
            self.run.say(f"  Converted {meta['decisions']:,} human decisions from {len(meta['matches'])} recordings")
        data, history = run_imitation(model, env, sampler, self.device, a.seed, a.bc_steps, a.bc_epochs, betas,
                                      a.dagger_steps, a.dagger_epochs, a.val_fraction, self.run.log, self.run.say,
                                      temperature=a.eval_temp, human=human, human_repeat=a.human_repeat)
        self.imitation_summary = {
            "trainSteps": data.steps("train"), "valSteps": data.steps("val"),
            "trainLives": len(data.train), "valLives": len(data.val),
            "humanTrainSteps": int(sum(len(x.obs) for x in data.human_train)),
            "humanValMatches": len(data.human_val),
            "rounds": [h for h in history if h.get("kind") == "dagger_collect"],
            "final": next((h for h in reversed(history) if h.get("kind") == "bc"), {}),
        }
        del data
        gc.collect()
        path = save_checkpoint(self.run, model, "imitation", 0, f"imitation (BC + {len(betas)} DAgger rounds)")
        self.main = self._make_agent("main", model, a.lr)
        self.main.bc_prior = frozen_copy(model)
        self.score("imitation", "imitation", path, 0)

    def schedule_main(self, agent: Agent) -> Schedule:
        a = self.args
        # Decay over the curriculum only: the league keeps a learning rate that still moves the policy.
        frac = min(1.0, agent.steps / max(1, a.curriculum_steps))
        lr = a.lr + (a.lr_final - a.lr) * frac
        ent = a.ent + (a.ent_final - a.ent) * frac
        kl = a.kl_coef * max(0.0, 1.0 - agent.steps / max(1, a.curriculum_steps))
        return Schedule(lr, ent, kl)

    def on_main_episode(self, spec, won: bool) -> None:
        self.sampler.record(spec, won)
        if not spec.opp_key.startswith("scripted"):
            self.pool.record(spec.opp_key, relative_score(won, spec.chance))

    def stage_warmup(self) -> None:
        a = self.args
        self.run.say(f"=== Stage 2: critic warm-up ({a.warmup_steps:,} steps, policy frozen) ===")
        env = self.ensure_env()
        spec_fn = lambda: self.sampler.sample(opp_diff=self.rng.choice([DIFF_RECRUIT, DIFF_REGULAR]), opp_key="scripted")
        train_phase(self.main, env, spec_fn, a.warmup_steps, self.cfg, lambda ag: Schedule(a.lr, 0.0, 0.0), self.device,
                    self.run.log, "Warm-up", 0, value_only=True, progress=self.run.say)
        save_checkpoint(self.run, self.main.model, "warmup", 0, "imitation actor + warmed critic")

    def stage_curriculum(self, k: int) -> None:
        a = self.args
        diff, label = CURRICULUM[k]
        steps = a.curriculum_steps // len(CURRICULUM)
        self.run.say(f"=== Stage 3.{k + 1}: curriculum vs {DIFF_NAMES[diff]} ({steps:,} steps) ===")
        env = self.ensure_env()
        spec_fn = lambda: self.sampler.sample(opp_diff=diff, opp_key=f"scripted:{diff}")
        res = train_phase(self.main, env, spec_fn, steps, self.cfg, self.schedule_main, self.device, self.run.log,
                          DIFF_NAMES[diff], k + 1, on_episode_end=lambda s, w: self.sampler.record(s, w), progress=self.run.say)
        self.run.say(f"  stage done: win {100 * res['win_rate']:.1f}% K/D {res['kd']:.2f} over {res['episodes']} matches "
                     f"in {res['seconds'] / 60:.1f} min")
        self.run.log({"kind": "tasks", "gen": k + 1, **self.sampler.state()})
        name = f"cur{k + 1}_{label}"
        path = save_checkpoint(self.run, self.main.model, name, k + 1, f"curriculum stage {k + 1} ({DIFF_NAMES[diff]})")
        self.pool.add(env, name, path, "curriculum")
        self.score(name, "main", path, self.main.steps)
        if k == len(CURRICULUM) - 1:
            self.main.bc_prior = None  # the anchor weight is zero from here on

    def _new_exploiter(self) -> Agent:
        m = load_model(self.run, "warmup", self.device)  # imitation actor, warmed critic
        m.train()
        return self._make_agent("exploiter", m, EXPLOITER_LR)

    def stage_selfplay(self, g: int) -> None:
        a = self.args
        gen = len(CURRICULUM) + g
        env = self.ensure_env()
        latest = self.pool.get(self.pool.latest_main)
        if a.baseline and not any(e.kind == "baseline" for e in self.pool.entries):
            self.pool.add(env, "baseline", Path(a.baseline), "baseline")
            self.run.say(f"  baseline {a.baseline} joins the opponent pool")
        self.run.say(f"=== Stage 4.{g}: league generation {g}/{a.selfplay_gens} (main {self.main_sp_steps:,} steps, "
                     f"exploiter {self.expl_sp_steps:,} steps, pool of {len(self.pool.entries)}) ===")

        # Main agent: 15% Veteran bot, 35% latest main snapshot, 50% PFSP over the whole pool
        def main_spec():
            r = self.rng.random()
            if r < 0.15:
                return self.sampler.sample(opp_diff=DIFF_VETERAN, opp_key=f"scripted:{DIFF_VETERAN}")
            e = latest if r < 0.50 else self.pool.pfsp(self.rng)
            return self.sampler.sample(opp_diff=DIFF_VETERAN, opp_policy_slot=e.slot, opp_key=e.key, neural_temp=a.opp_temp)

        res = train_phase(self.main, env, main_spec, self.main_sp_steps, self.cfg, self.schedule_main, self.device,
                          self.run.log, f"SP{g}", gen, on_episode_end=self.on_main_episode, progress=self.run.say)
        self.run.say(f"  main: win {100 * res['win_rate']:.1f}% K/D {res['kd']:.2f} over {res['episodes']} matches")

        # Exploiter: plays only the snapshot the main agent just trained against
        if self.expl_sp_steps > 0:
            if self.exploiter is None:
                self.exploiter = self._new_exploiter()
                self.expl_age = 0
            rel: List[float] = []

            def expl_episode(spec, won):
                self.expl_sampler.record(spec, won)
                rel.append(relative_score(won, spec.chance))

            expl_spec = lambda: self.expl_sampler.sample(opp_diff=DIFF_VETERAN, opp_policy_slot=latest.slot,
                                                         opp_key=latest.key, neural_temp=a.opp_temp)
            train_phase(self.exploiter, env, expl_spec, self.expl_sp_steps, self.cfg,
                        lambda ag: Schedule(EXPLOITER_LR, EXPLOITER_ENT, 0.0), self.device, self.run.log, f"SP{g}", gen,
                        on_episode_end=expl_episode, progress=self.run.say)
            self.expl_age += 1
            score = float(np.mean(rel)) if rel else 0.0
            ename = f"exp{g:02d}"
            epath = save_checkpoint(self.run, self.exploiter.model, ename, gen, f"exploiter after league generation {g}")
            self.pool.add(env, ename, epath, "exploiter")
            reset = score >= EXPLOITER_RESET_SCORE or self.expl_age >= EXPLOITER_MAX_AGE
            self.run.log({"kind": "exploiter", "gen": g, "score_vs_main": round(score, 4), "episodes": len(rel),
                          "age": self.expl_age, "reset": reset, "vs": latest.key})
            self.run.say(f"  exploiter vs {latest.key}: normalised score {score:.2f} over {len(rel)} matches"
                         f"{' -> reset to the imitation policy' if reset else ''}")
            if reset:
                self.exploiter = None
                self.expl_resets += 1

        name = f"sp{g:02d}"
        path = save_checkpoint(self.run, self.main.model, name, gen, f"league generation {g}")
        self.pool.add(env, name, path, "main")
        self.run.log({"kind": "pool", "gen": g, "pool": self.pool.state()})
        self.run.log({"kind": "tasks", "gen": gen, **self.sampler.state()})
        self.score(name, "main", path, self.main.steps)

    def stage_select(self) -> None:
        a = self.args
        self.run.say("=== Stage 5: champion selection ===")
        mains = [s for s in self.scores if s["kind"] == "main"]
        cands = sorted(mains, key=lambda s: s["score"], reverse=True)[: a.select_top]
        if mains and mains[-1]["name"] not in {c["name"] for c in cands}:
            cands.append(mains[-1])
        rows = []
        for c in cands:
            sc = checkpoint_score(self.runner, c["path"], a.select_matches, SELECT_SEED, a.eval_temp)
            rows.append({"name": c["name"], "path": c["path"], "step": c["step"], "quickScore": c["score"], **sc})
            self.run.say(f"  {c['name']}: selection score {sc['score']:.3f} (quick {c['score']:.3f})")
        best = max(rows, key=lambda r: r["score"])
        champ = load_model(self.run, best["name"], self.device)
        gen = int(read_json(Path(best["path"]))["generation"])
        champ.export_to_json(self.run.dir / "champion.json", generation=gen, notes=f"champion {best['name']} of run {self.run.dir.name}")
        err = verify_parity(champ, self.gym_cmd, self.repo, self.run.ckpt / "_parity.json")
        write_json(self.run.eval / "parity_champion.json", {"maxAbsError": err, "tolerance": PARITY_TOL})
        write_json(self.run.eval / "selection.json", {"candidates": rows, "champion": best["name"], "generation": gen,
                                                       "matchesPerSuite": a.select_matches})
        self.run.say(f"  champion: {best['name']} | parity {err:.2e}")
        if err > PARITY_TOL:
            raise RuntimeError(f"Champion C#/PyTorch mismatch {err:.3e}")

    def stage_final_eval(self) -> None:
        a = self.args
        self.run.say(f"=== Stage 6: final evaluation ({a.eval_matches} matches per suite, {len(SUITES)} suites) ===")
        champ = self.champion()["champion"]
        targets = [
            ("champion", str(self.run.dir / "champion.json"), f"Champion ({champ})"),
            ("imitation", str(self.run.ckpt / "imitation.json"), "Imitation"),
            ("veteran", f"scripted:{DIFF_VETERAN}", "Veteran (scripted)"),
            ("expert", "expert", "Projected expert"),
        ]
        if a.baseline:
            targets.insert(2, ("baseline", a.baseline, "Baseline"))
        for key, spec, label in targets:
            t0 = time.time()
            ev = evaluate_suites(self.runner, spec, SUITES, a.eval_matches, FINAL_SEED, a.eval_temp, label=label)
            write_json(self.run.eval / f"{key}.json", ev)
            o = ev["overall"]
            self.run.say(f"  {label}: win {o['winPct']}% [{o['winLo']}, {o['winHi']}] relWin {o['relWin']} K/D {o['kd']} "
                         f"({time.time() - t0:.0f}s)")

    def stage_league(self) -> None:
        a = self.args
        self.run.say(f"=== Stage 7: league ({a.league_matches} matches per pair) ===")
        champ = self.champion()["champion"]
        sp = [s["name"] for s in self.scores if s["kind"] == "main" and s["name"].startswith("sp")]
        cur = [s["name"] for s in self.scores if s["kind"] == "main" and s["name"].startswith("cur")]
        contenders = [(DIFF_NAMES[d], f"scripted:{d}") for d in (DIFF_RECRUIT, DIFF_REGULAR, DIFF_HARDENED, DIFF_VETERAN)]
        contenders.append(("Imitation", str(self.run.ckpt / "imitation.json")))
        if a.baseline:
            contenders.append(("Baseline", a.baseline))
        picks = []
        if cur:
            picks.append(("Curriculum end", cur[-1]))
        if len(sp) >= 3:
            picks.append((f"League mid ({sp[len(sp) // 2 - 1]})", sp[len(sp) // 2 - 1]))
        if sp:
            picks.append((f"League end ({sp[-1]})", sp[-1]))
        exps = [e.key for e in self.pool.entries if e.kind == "exploiter"]
        if exps:
            picks.append((f"Exploiter ({exps[-1]})", exps[-1]))
        for label, name in picks:
            if name != champ:
                contenders.append((label, str(self.run.ckpt / f"{name}.json")))
        contenders.append((f"Champion ({champ})", str(self.run.dir / "champion.json")))
        lg = run_league(self.runner, contenders, a.league_matches, LEAGUE_SEED, a.eval_temp, progress=self.run.say)
        write_json(self.run.eval / "league.json", lg)
        for c in lg["contenders"]:
            self.run.say(f"  {c['name']:32s} Elo {c['elo']:7.1f} [{c['eloLo']:.0f}, {c['eloHi']:.0f}]")

    def stage_telemetry(self) -> None:
        a = self.args
        self.run.say("=== Stage 8: telemetry (heatmaps, replays) ===")
        champ = self.champion()["champion"]
        champ_json = self.run.dir / "champion.json"
        cur = [s["name"] for s in self.scores if s["kind"] == "main" and s["name"].startswith("cur")]

        hm_targets = [("imitation", "Imitation", self.run.ckpt / "imitation.json")]
        if cur:
            hm_targets.append(("curriculum", "Curriculum end", self.run.ckpt / f"{cur[-1]}.json"))
        hm_targets.append(("champion", f"Champion ({champ})", champ_json))
        manifest = []
        for key, label, path in hm_targets:
            out = self.run.tel / f"heatmap_{key}.json"
            subprocess.check_call(self.gym_cmd + ["--heatmap", str(path), str(out), "--episodes", str(a.heatmap_episodes)],
                                  cwd=str(self.repo), stdout=subprocess.DEVNULL)
            manifest.append({"key": key, "label": label, "file": out.name})
        write_json(self.run.tel / "heatmaps_manifest.json", manifest)

        champ_model = load_model(self.run, champ, self.device)
        warm_model = load_model(self.run, "warmup", self.device)  # imitation actor with a trained critic
        secs = "8" if a.smoke else "40"
        # (file, policy, model for critic values, mode, map, hunter, title, seed)
        specs = [
            ("replay_ffa_imitation.json", self.run.ckpt / "imitation.json", warm_model, MODE_FFA, 1, 0, "FFA: imitation policy vs Veteran (Killhouse)", 4201),
            ("replay_ffa_champion.json", champ_json, champ_model, MODE_FFA, 1, 0, "FFA: champion vs Veteran (Killhouse)", 4201),
            ("replay_flashlight_champion.json", champ_json, champ_model, MODE_FLASHLIGHT, 2, 0, "Flashlight: champion vs Veteran (Yard)", 4202),
            ("replay_manhunt_hunter.json", champ_json, champ_model, MODE_MANHUNT, 0, 1, "Manhunt (hunter): champion vs Veteran (Pitch)", 4203),
            ("replay_manhunt_hunted.json", champ_json, champ_model, MODE_MANHUNT, 1, 0, "Manhunt (hunted): champion vs Veteran (Killhouse)", 4204),
        ]
        manifest = []
        for fname, ppath, mdl, mode, map_idx, hunter, title, seed in specs:
            out = self.run.tel / fname
            subprocess.check_call(self.gym_cmd + ["--replay", str(ppath), str(out), "--mode", str(mode), "--map", str(map_idx),
                                                  "--hunter", str(hunter), "--seconds", secs, "--seed", str(seed), "--title", title],
                                  cwd=str(self.repo), stdout=subprocess.DEVNULL)
            add_critic_values(out, mdl, self.device)
            manifest.append({"file": fname, "title": title})
        write_json(self.run.tel / "replays_manifest.json", manifest)

    def stage_report(self) -> None:
        import visualize
        write_json(self.run.dir / "summary.json", self.build_summary())
        out = visualize.build_report(self.run.dir, self.run.dir / "report.html")
        self.run.say(f"Report: {out}")
        if self.args.install:
            dst = self.repo / "content" / "data" / "arena_neural_policy.json"
            shutil.copyfile(self.run.dir / "champion.json", dst)
            self.run.say(f"Installed champion -> {dst}")

    # ---------------------------------------------------------------------------------------------
    # Summary (the numbers the paper reports)
    # ---------------------------------------------------------------------------------------------

    def build_summary(self) -> dict:
        a = self.args
        ev = {k: read_json(self.run.eval / f"{k}.json") for k in ("champion", "imitation", "baseline", "veteran", "expert")}
        league = read_json(self.run.eval / "league.json")
        metrics = [json.loads(l) for l in self.run.metrics_path.read_text(encoding="utf-8").splitlines() if l.strip()]
        ppo = [m for m in metrics if m.get("kind") == "ppo" and not m.get("value_only")]
        sps = [m["sps"] for m in ppo if m.get("sps")]
        n_rounds = len([b for b in a.dagger_betas.split(",") if b.strip()])

        def suites(e):
            keys = ("winPct", "winLo", "winHi", "relWin", "kd", "kdLo", "kdHi", "dmgRatio", "avgKills", "avgDeaths",
                    "survivalPct", "survivalLo", "survivalHi", "chance", "matches")
            return None if e is None else {s["name"]: {k: s[k] for k in keys} for s in e["suites"]}

        return {
            "run": self.run.dir.name,
            "config": read_json(self.run.dir / "config.json"),
            "wallClockHours": round((time.time() - self.run.t_start) / 3600, 3),
            "stageSeconds": self.timings,
            "envSteps": {
                "imitation": a.bc_steps + a.dagger_steps * n_rounds,
                "criticWarmup": a.warmup_steps,
                "mainPPO": self.main.steps if self.main else None,
                "exploiterPPO": self.expl_sp_steps * a.selfplay_gens,
            },
            "meanStepsPerSecond": round(float(np.mean(sps)), 1) if sps else None,
            "imitation": self.imitation_summary,
            "checkpointScores": [{k: s[k] for k in ("name", "kind", "step", "score", "winPct", "kd", "suites")} for s in self.scores],
            "selection": self.champion(),
            "parity": {"init": read_json(self.run.eval / "parity_init.json"),
                       "champion": read_json(self.run.eval / "parity_champion.json")},
            "evaluation": {k: None if v is None else {"overall": v["overall"], "suites": suites(v)} for k, v in ev.items()},
            "league": None if league is None else {k: league[k] for k in ("contenders", "winMatrix", "kdMatrix", "gamesMatrix", "modes", "anchor")},
            "pool": self.pool.state(),
            "exploiterResets": self.expl_resets,
            "taskSampler": self.sampler.state(),
        }

    # ---------------------------------------------------------------------------------------------

    def run_all(self) -> None:
        a = self.args
        self.block("parity_init", self.stage_parity_init)
        self.block("imitation", self.stage_imitation)
        self.block("warmup", self.stage_warmup)
        for k in range(len(CURRICULUM)):
            self.block(f"cur{k + 1}", lambda k=k: self.stage_curriculum(k))
        for g in range(1, a.selfplay_gens + 1):
            self.block(f"sp{g:02d}", lambda g=g: self.stage_selfplay(g))
        self.close_env()
        self.block("select", self.stage_select)
        self.block("final_eval", self.stage_final_eval)
        self.block("league", self.stage_league)
        if not a.skip_telemetry:
            self.block("telemetry", self.stage_telemetry)
        self.stage_report()
        self.run.status("done", str(self.run.dir / "report.html"))


def main() -> int:
    args = build_parser().parse_args()
    repo = find_repo_root()

    if args.resume:
        run_dir = Path(args.resume).resolve()
        cfg = read_json(run_dir / "config.json")
        if cfg is None:
            raise SystemExit(f"No config.json in {run_dir}")
        args = argparse.Namespace(**{**vars(args), **cfg["args"], "resume": str(run_dir)})
    else:
        if args.smoke:
            for k, v in SMOKE.items():
                setattr(args, k, v)
        name = args.run_name or f"{datetime.now().strftime('%Y%m%d-%H%M%S')}_seed{args.seed}{'_smoke' if args.smoke else ''}"
        run_dir = RUNS_DIR / name
        if run_dir.exists():
            raise SystemExit(f"{run_dir} already exists (use --resume to continue it)")

    if args.human_recordings:
        args.human_recordings = str(Path(args.human_recordings).expanduser().resolve())
        if not Path(args.human_recordings).is_dir():
            raise SystemExit(f"--human-recordings {args.human_recordings} is not a folder")
    if args.baseline:
        args.baseline = str(Path(args.baseline).expanduser().resolve())
        if not Path(args.baseline).is_file():
            raise SystemExit(f"--baseline {args.baseline} does not exist")
    run = Run(run_dir)
    if not args.smoke:
        (RUNS_DIR / "LATEST").write_text(run_dir.name + "\n", encoding="utf-8")

    threads = args.torch_threads or max(1, (os.cpu_count() or 2) // 2)
    torch.set_num_threads(threads)
    random.seed(args.seed)
    np.random.seed(args.seed)
    torch.manual_seed(args.seed)

    if not args.resume:
        write_json(run_dir / "config.json", {
            "args": {k: v for k, v in vars(args).items() if k != "resume"},
            "gitCommit": git_commit(repo),
            "started": datetime.now().isoformat(timespec="seconds"),
            "machine": {"platform": platform.platform(), "processor": platform.processor() or platform.machine(),
                        "cpuCount": os.cpu_count(), "python": sys.version.split()[0], "torch": torch.__version__,
                        "numpy": np.__version__, "torchThreads": threads},
        })

    trainer = Trainer(args, run, repo)
    if args.resume and trainer.state_path.exists():
        trainer.load_state()
        run.say(f"Resuming {run_dir.name} after block '{trainer.completed[-1] if trainer.completed else '-'}'")
    run.say(f"Run directory: {run_dir}")
    n_rounds = len([b for b in args.dagger_betas.split(",") if b.strip()])
    run.say(f"Budget: imitation {args.bc_steps + args.dagger_steps * n_rounds:,} | warm-up {args.warmup_steps:,} | "
            f"curriculum {args.curriculum_steps:,} | league {args.selfplay_steps:,} "
            f"({args.selfplay_gens} generations, exploiter share {args.exploiter_share})")
    try:
        trainer.run_all()
    except KeyboardInterrupt:
        run.say(f"Interrupted. Resume with: python3 tools/arena_rl/train.py --resume {run_dir}")
        run.status("interrupted")
        return 130
    except Exception as e:
        run.status("failed", repr(e))
        raise
    finally:
        trainer.close_env()
    run.say(f"Done in {(time.time() - run.t_start) / 3600:.2f} h. Champion: {trainer.champion()['champion']}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
