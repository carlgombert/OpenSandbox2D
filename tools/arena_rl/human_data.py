"""
Human gameplay for imitation: the game records every arena match (recordings/arena/*.jsonl); the C# gym replays
each one on the real battleground geometry and writes, per decision, the observation a neural bot would have had
in the player's place and the policy action closest to what the player did (ArenaGym --convert-recordings).
This module runs that conversion and loads the result as imitation sequences, one per match.
"""

from __future__ import annotations

import json
import random
import subprocess
from pathlib import Path
from typing import List, Sequence as Seq, Tuple

import numpy as np

from imitation import Sequence
from model import OBS_DIM

HUMAN_ROUND = -1   # Sequence.round marker for human data


def convert(gym_cmd: Seq[str], repo: Path, recordings: Path, out_dir: Path) -> dict:
    """Runs the gym converter and returns its meta.json."""
    out_dir.mkdir(parents=True, exist_ok=True)
    subprocess.check_call(list(gym_cmd) + ["--convert-recordings", str(recordings), str(out_dir)], cwd=str(repo),
                          stdout=subprocess.DEVNULL)
    return json.loads((out_dir / "meta.json").read_text(encoding="utf-8"))


def load(out_dir: Path) -> Tuple[List[Sequence], dict]:
    """One Sequence per recorded match (the policy's memory spans lives within a match)."""
    meta = json.loads((out_dir / "meta.json").read_text(encoding="utf-8"))
    if meta["obsDim"] != OBS_DIM:
        raise ValueError(f"human data has obs dim {meta['obsDim']}, the model expects {OBS_DIM}")
    n = meta["decisions"]
    obs = np.fromfile(out_dir / "obs.f32", dtype=np.float32).reshape(n, OBS_DIM)
    act = np.fromfile(out_dir / "act.i32", dtype=np.int32).reshape(n, 3).astype(np.int64)
    seqs, at = [], 0
    for m in meta["matches"]:
        k = int(m.get("decisions", 0))
        if k >= 8:
            seqs.append(Sequence(obs=obs[at:at + k], labels=act[at:at + k], valid=np.ones(k, dtype=np.bool_), round=HUMAN_ROUND))
        at += k
    return seqs, meta


def split(seqs: List[Sequence], val_fraction: float, seed: int) -> Tuple[List[Sequence], List[Sequence]]:
    """Whole matches go to validation, so the score measures play the network has never seen."""
    idx = list(range(len(seqs)))
    random.Random(seed).shuffle(idx)
    n_val = max(1, int(round(len(seqs) * val_fraction))) if len(seqs) > 1 else 0
    val = [seqs[i] for i in idx[:n_val]]
    train = [seqs[i] for i in idx[n_val:]]
    return train, val
