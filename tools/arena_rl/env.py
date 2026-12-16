"""
Vectorized multi-process wrapper over the headless C# OpenSandbox2D.ArenaGym binary stdio server.
Supports zero-overhead native C# self-play opponent policies via LOAD_POLICY slots.
"""

from __future__ import annotations

import os
import struct
import subprocess
from dataclasses import dataclass
from pathlib import Path
from typing import Dict, List, Optional, Sequence, Tuple

import numpy as np

from model import OBS_DIM

OP_QUIT = 0
OP_RESET = 1
OP_STEP = 2
OP_LOAD_POLICY = 3

# Mode ids matching ArenaModeKind
MODE_TDM = 0
MODE_FFA = 1
MODE_GUNGAME = 2
MODE_FLASHLIGHT = 3
MODE_MANHUNT = 4

# WeaponRule ids matching ArenaWeaponRule
RULE_STANDARD = 0
RULE_PISTOLS = 1
RULE_SNIPERS = 2
RULE_SHOTGUNS = 3
RULE_KNIVES_CROSSBOW = 4
RULE_RPG = 5

# BotDifficulty ids
DIFF_RECRUIT = 0
DIFF_REGULAR = 1
DIFF_HARDENED = 2
DIFF_VETERAN = 3

RESET_FMT = "<Biiiiiiiiii"
STEP_REQ_FMT = "<Biii"
OBS_BYTES = OBS_DIM * 4
STEP_TAIL_FMT = "<fBBiiffB"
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
    opp_policy_slot: int = -1  # -1 = scripted opponent
    episode_seconds: int = 50
    forced_weapon_idx: int = -1
    opp_key: str = "scripted"


def _read_exact(stream, n: int) -> bytes:
    buf = bytearray(n)
    mv = memoryview(buf)
    got = 0
    while got < n:
        chunk = stream.read(n - got)
        if not chunk:
            raise EOFError(f"ArenaGym worker closed unexpectedly (read {got}/{n} bytes)")
        mv[got : got + len(chunk)] = chunk
        got += len(chunk)
    return bytes(buf)


class ArenaGymWorker:
    def __init__(self, gym_cmd: Sequence[str], cwd: Path) -> None:
        self.proc = subprocess.Popen(
            list(gym_cmd) + ["--gym"],
            cwd=str(cwd),
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            bufsize=0,
        )
        assert self.proc.stdin is not None and self.proc.stdout is not None
        self._stdin = self.proc.stdin
        self._stdout = self.proc.stdout
        self.loaded_slots: Dict[int, str] = {}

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
                spec.episode_seconds,
                spec.forced_weapon_idx,
            )
        )
        self._stdin.flush()

    def recv_reset(self) -> np.ndarray:
        raw = _read_exact(self._stdout, OBS_BYTES)
        return np.frombuffer(raw, dtype="<f4").copy()

    def send_step(self, move: int, aim: int, combat: int) -> None:
        self._stdin.write(struct.pack(STEP_REQ_FMT, OP_STEP, move, aim, combat))
        self._stdin.flush()

    def recv_step(self) -> Tuple[np.ndarray, float, bool, bool, int, int, float, float, bool]:
        raw = _read_exact(self._stdout, OBS_BYTES + STEP_TAIL_BYTES)
        obs = np.frombuffer(raw[:OBS_BYTES], dtype="<f4").copy()
        reward, done_b, resp_b, kills, deaths, dealt, taken, won_b = struct.unpack(
            STEP_TAIL_FMT, raw[OBS_BYTES:]
        )
        return obs, float(reward), bool(done_b), bool(resp_b), int(kills), int(deaths), float(dealt), float(taken), bool(won_b)

    def close(self) -> None:
        try:
            if self.proc.poll() is None:
                self._stdin.write(struct.pack("<B", OP_QUIT))
                self._stdin.flush()
                self.proc.wait(timeout=3)
        except Exception:
            self.proc.kill()


class VecArenaEnv:
    """Runs N parallel headless OpenSandbox2D.ArenaGym processes in lockstep."""

    def __init__(self, gym_cmd: Sequence[str], cwd: Path, num_envs: int) -> None:
        self.num_envs = num_envs
        self.workers = [ArenaGymWorker(gym_cmd, cwd) for _ in range(num_envs)]
        self.specs: List[Optional[EpisodeSpec]] = [None] * num_envs

    def broadcast_policy(self, slot: int, path: str) -> None:
        abs_path = str(Path(path).resolve())
        for w in self.workers:
            if not w.load_policy(slot, abs_path):
                raise RuntimeError(f"Worker failed to load policy slot {slot}: {abs_path}")

    def reset_all(self, specs: Sequence[EpisodeSpec]) -> np.ndarray:
        assert len(specs) == self.num_envs
        for i, (w, spec) in enumerate(zip(self.workers, specs)):
            self.specs[i] = spec
            w.send_reset(spec)
        obs = np.empty((self.num_envs, OBS_DIM), dtype=np.float32)
        for i, w in enumerate(self.workers):
            obs[i] = w.recv_reset()
        return obs

    def reset_one(self, idx: int, spec: EpisodeSpec) -> np.ndarray:
        self.specs[idx] = spec
        self.workers[idx].send_reset(spec)
        return self.workers[idx].recv_reset()

    def step(
        self, moves: np.ndarray, aims: np.ndarray, combats: np.ndarray
    ) -> Tuple[np.ndarray, np.ndarray, np.ndarray, np.ndarray, List[dict]]:
        # Pipelined scatter/gather across all C# processes in parallel
        for i, w in enumerate(self.workers):
            w.send_step(int(moves[i]), int(aims[i]), int(combats[i]))

        obs = np.empty((self.num_envs, OBS_DIM), dtype=np.float32)
        rewards = np.empty((self.num_envs,), dtype=np.float32)
        dones = np.empty((self.num_envs,), dtype=np.bool_)
        respawned = np.empty((self.num_envs,), dtype=np.bool_)
        infos: List[dict] = []

        for i, w in enumerate(self.workers):
            o, r, d, resp, k, dt, dealt, taken, won = w.recv_step()
            obs[i] = o
            rewards[i] = r
            dones[i] = d
            respawned[i] = resp
            infos.append(
                {
                    "kills": k,
                    "deaths": dt,
                    "dmg_dealt": dealt,
                    "dmg_taken": taken,
                    "won": won,
                    "spec": self.specs[i],
                }
            )
        return obs, rewards, dones, respawned, infos

    def close(self) -> None:
        for w in self.workers:
            w.close()


def resolve_gym_cmd(repo_root: Path) -> List[str]:
    """Returns command to launch compiled Release OpenSandbox2D.ArenaGym."""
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
