"""
Vectorised wrapper over headless OpenSandbox2D.ArenaGym worker processes (binary stdio protocol v3).

Each worker is one C# process running one match at a time. VecArenaEnv drives N of them in lockstep:
it writes every worker's command first and then reads every reply, so the C# simulations run in parallel.
Frozen opponent policies are loaded into the workers by slot (LOAD_POLICY) and run natively in C#.
"""

from __future__ import annotations

import os
import struct
import subprocess
from dataclasses import dataclass
from pathlib import Path
from typing import Dict, List, Optional, Sequence, Tuple

import numpy as np

from model import HIDDEN_DIM, MOVE_ACTIONS, OBS_DIM, PRIV_DIM

PROTOCOL_VERSION = 3

OP_QUIT = 0
OP_RESET = 1
OP_STEP = 2
OP_LOAD_POLICY = 3
OP_HELLO = 4

# ArenaModeKind
MODE_TDM = 0
MODE_FFA = 1
MODE_GUNGAME = 2
MODE_FLASHLIGHT = 3
MODE_MANHUNT = 4

# ArenaWeaponRule
RULE_STANDARD = 0
RULE_PISTOLS = 1
RULE_SNIPERS = 2
RULE_SHOTGUNS = 3
RULE_KNIVES_CROSSBOW = 4
RULE_RPG = 5

# BotDifficulty
DIFF_RECRUIT = 0
DIFF_REGULAR = 1
DIFF_HARDENED = 2
DIFF_VETERAN = 3

FLAG_EXPERT_LABELS = 1

RESET_FMT = "<Biiiiiiiiiiif"
STEP_REQ_FMT = "<Biii"
OBS_FMT_BYTES = OBS_DIM * 4 + PRIV_DIM * 4 + 4
STEP_TAIL_FMT = "<fBBBiiffB"
STEP_TAIL_BYTES = struct.calcsize(STEP_TAIL_FMT)


@dataclass
class EpisodeSpec:
    seed: int
    mode: int
    map_idx: int
    weapon_rule: int
    learner_is_hunter: bool
    bot_count: int
    opp_diff: int
    opp_policy_slot: int = -1  # -1 = scripted opponents of opp_diff
    match_seconds: int = 60
    forced_weapon_idx: int = -1
    expert_labels: bool = False
    neural_temp: float = 0.40
    task: str = ""
    opp_key: str = "scripted"
    chance: float = 0.25  # win probability of an average player in this match


@dataclass
class Observation:
    obs: np.ndarray        # [OBS_DIM]
    priv: np.ndarray       # [PRIV_DIM]
    expert: np.ndarray     # [3] move, aim, combat
    expert_valid: bool


def _read_exact(stream, n: int) -> bytes:
    buf = bytearray(n)
    mv = memoryview(buf)
    got = 0
    while got < n:
        chunk = stream.read(n - got)
        if not chunk:
            raise EOFError(f"ArenaGym worker closed unexpectedly (read {got}/{n} bytes)")
        mv[got: got + len(chunk)] = chunk
        got += len(chunk)
    return bytes(buf)


def _parse_observation(raw: bytes) -> Observation:
    obs = np.frombuffer(raw, dtype="<f4", count=OBS_DIM).copy()
    priv = np.frombuffer(raw, dtype="<f4", count=PRIV_DIM, offset=OBS_DIM * 4).copy()
    tail = raw[OBS_DIM * 4 + PRIV_DIM * 4:]
    return Observation(obs, priv, np.array([tail[0], tail[1], tail[2]], dtype=np.int64), tail[3] == 1)


class ArenaGymWorker:
    def __init__(self, gym_cmd: Sequence[str], cwd: Path) -> None:
        self.proc = subprocess.Popen(
            list(gym_cmd) + ["--gym"],
            cwd=str(cwd),
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,
            stderr=None,  # inherit: C# errors show up in the training log
            bufsize=0,
        )
        assert self.proc.stdin is not None and self.proc.stdout is not None
        self._stdin = self.proc.stdin
        self._stdout = self.proc.stdout
        self.loaded_slots: Dict[int, str] = {}
        self._hello()

    def _hello(self) -> None:
        self._stdin.write(struct.pack("<B", OP_HELLO))
        self._stdin.flush()
        version, obs_dim, priv_dim, hidden, moves = struct.unpack("<iiiii", _read_exact(self._stdout, 20))
        if (version, obs_dim, priv_dim, hidden, moves) != (PROTOCOL_VERSION, OBS_DIM, PRIV_DIM, HIDDEN_DIM, MOVE_ACTIONS):
            raise RuntimeError(
                f"ArenaGym protocol mismatch: gym reports v{version} obs={obs_dim} priv={priv_dim} hidden={hidden} moves={moves}, "
                f"trainer expects v{PROTOCOL_VERSION} obs={OBS_DIM} priv={PRIV_DIM} hidden={HIDDEN_DIM} moves={MOVE_ACTIONS}. "
                f"Rebuild the gym (Release)."
            )

    def load_policy(self, slot: int, path: str) -> bool:
        if self.loaded_slots.get(slot) == path:
            return True
        pbytes = path.encode("utf-8")
        self._stdin.write(struct.pack("<Bii", OP_LOAD_POLICY, slot, len(pbytes)))
        self._stdin.write(pbytes)
        self._stdin.flush()
        ok = _read_exact(self._stdout, 1)[0] == 1
        if ok:
            self.loaded_slots[slot] = path
        return ok

    def send_reset(self, spec: EpisodeSpec) -> None:
        self._stdin.write(
            struct.pack(
                RESET_FMT,
                OP_RESET,
                spec.seed,
                spec.mode,
                spec.map_idx,
                spec.weapon_rule,
                1 if spec.learner_is_hunter else 0,
                spec.bot_count,
                spec.opp_diff,
                spec.opp_policy_slot,
                spec.match_seconds,
                spec.forced_weapon_idx,
                FLAG_EXPERT_LABELS if spec.expert_labels else 0,
                float(spec.neural_temp),
            )
        )
        self._stdin.flush()

    def recv_reset(self) -> Observation:
        return _parse_observation(_read_exact(self._stdout, OBS_FMT_BYTES))

    def send_step(self, move: int, aim: int, combat: int) -> None:
        self._stdin.write(struct.pack(STEP_REQ_FMT, OP_STEP, move, aim, combat))
        self._stdin.flush()

    def recv_step(self):
        raw = _read_exact(self._stdout, OBS_FMT_BYTES + STEP_TAIL_BYTES)
        o = _parse_observation(raw[:OBS_FMT_BYTES])
        reward, term, trunc, resp, kills, deaths, dealt, taken, won = struct.unpack(STEP_TAIL_FMT, raw[OBS_FMT_BYTES:])
        return o, float(reward), bool(term), bool(trunc), bool(resp), int(kills), int(deaths), float(dealt), float(taken), bool(won)

    def close(self) -> None:
        try:
            if self.proc.poll() is None:
                self._stdin.write(struct.pack("<B", OP_QUIT))
                self._stdin.flush()
                self.proc.wait(timeout=3)
        except Exception:
            self.proc.kill()


@dataclass
class VecStep:
    obs: np.ndarray          # [N, OBS_DIM]   next observation (reset observation where an episode ended)
    priv: np.ndarray         # [N, PRIV_DIM]
    expert: np.ndarray       # [N, 3]
    expert_valid: np.ndarray  # [N] bool
    reward: np.ndarray       # [N]
    terminated: np.ndarray   # [N] bool
    truncated: np.ndarray    # [N] bool
    respawned: np.ndarray    # [N] bool
    final_obs: Dict[int, np.ndarray]   # env index -> last observation of a finished episode
    final_priv: Dict[int, np.ndarray]
    infos: List[dict]


class VecArenaEnv:
    """N headless ArenaGym processes stepped in lockstep. Finished episodes are reset automatically."""

    def __init__(self, gym_cmd: Sequence[str], cwd: Path, num_envs: int) -> None:
        self.num_envs = num_envs
        self.workers = [ArenaGymWorker(gym_cmd, cwd) for _ in range(num_envs)]
        self.specs: List[Optional[EpisodeSpec]] = [None] * num_envs
        self.spec_fn = None

    def broadcast_policy(self, slot: int, path: str) -> None:
        abs_path = str(Path(path).resolve())
        for w in self.workers:
            if not w.load_policy(slot, abs_path):
                raise RuntimeError(f"Worker failed to load policy slot {slot}: {abs_path}")

    def reset_all(self, spec_fn) -> Tuple[np.ndarray, np.ndarray, np.ndarray, np.ndarray]:
        self.spec_fn = spec_fn
        for i, w in enumerate(self.workers):
            self.specs[i] = spec_fn()
            w.send_reset(self.specs[i])
        obs = np.empty((self.num_envs, OBS_DIM), dtype=np.float32)
        priv = np.empty((self.num_envs, PRIV_DIM), dtype=np.float32)
        expert = np.zeros((self.num_envs, 3), dtype=np.int64)
        valid = np.zeros((self.num_envs,), dtype=np.bool_)
        for i, w in enumerate(self.workers):
            o = w.recv_reset()
            obs[i], priv[i], expert[i], valid[i] = o.obs, o.priv, o.expert, o.expert_valid
        return obs, priv, expert, valid

    def step(self, moves: np.ndarray, aims: np.ndarray, combats: np.ndarray) -> VecStep:
        n = self.num_envs
        for i, w in enumerate(self.workers):
            w.send_step(int(moves[i]), int(aims[i]), int(combats[i]))

        obs = np.empty((n, OBS_DIM), dtype=np.float32)
        priv = np.empty((n, PRIV_DIM), dtype=np.float32)
        expert = np.zeros((n, 3), dtype=np.int64)
        valid = np.zeros((n,), dtype=np.bool_)
        rew = np.empty((n,), dtype=np.float32)
        term = np.zeros((n,), dtype=np.bool_)
        trunc = np.zeros((n,), dtype=np.bool_)
        resp = np.zeros((n,), dtype=np.bool_)
        infos: List[dict] = []
        finished: List[int] = []
        final_obs: Dict[int, np.ndarray] = {}
        final_priv: Dict[int, np.ndarray] = {}

        for i, w in enumerate(self.workers):
            o, r, te, tr, rs, k, d, dealt, taken, won = w.recv_step()
            obs[i], priv[i], expert[i], valid[i] = o.obs, o.priv, o.expert, o.expert_valid
            rew[i], term[i], trunc[i], resp[i] = r, te, tr, rs
            infos.append({"kills": k, "deaths": d, "dmg_dealt": dealt, "dmg_taken": taken, "won": won, "spec": self.specs[i]})
            if te or tr:
                finished.append(i)
                final_obs[i] = o.obs.copy()
                final_priv[i] = o.priv.copy()

        # Auto-reset finished episodes (all resets sent first, then read, so they run in parallel)
        for i in finished:
            self.specs[i] = self.spec_fn()
            self.workers[i].send_reset(self.specs[i])
        for i in finished:
            o = self.workers[i].recv_reset()
            obs[i], priv[i], expert[i], valid[i] = o.obs, o.priv, o.expert, o.expert_valid

        return VecStep(obs, priv, expert, valid, rew, term, trunc, resp, final_obs, final_priv, infos)

    def close(self) -> None:
        for w in self.workers:
            w.close()


def resolve_gym_cmd(repo_root: Path) -> List[str]:
    """Command that launches the compiled Release OpenSandbox2D.ArenaGym."""
    dll = repo_root / "tools" / "OpenSandbox2D.ArenaGym" / "bin" / "Release" / "net8.0" / "OpenSandbox2D.ArenaGym.dll"
    if not dll.exists():
        raise FileNotFoundError(
            f"Compiled ArenaGym not found at {dll}. Build it with:\n"
            f"  ~/.dotnet/dotnet build tools/OpenSandbox2D.ArenaGym/OpenSandbox2D.ArenaGym.csproj -c Release"
        )
    dotnet = os.path.expanduser("~/.dotnet/dotnet")
    if not os.path.exists(dotnet):
        dotnet = "dotnet"
    return [dotnet, str(dll)]
