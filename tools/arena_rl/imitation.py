"""
Imitation learning: behavioural cloning followed by DAgger.

The expert is the scripted Veteran bot. Its decisions are turned into actions in the neural action
space by the C# gym (ArenaBotBrain.TryLabelExpertAction), which runs the scripted logic on a shadow copy
of the learner's body without affecting the match, so any state the learner reaches can be labelled.

Round 0 (behavioural cloning): the learner's body executes the expert's labels, so the data are the
expert's own state distribution. Round i >= 1 (DAgger): at each decision the body executes the expert's
label with probability beta_i and the current network's sampled action otherwise; every visited state is
labelled with the expert's action. All rounds are pooled (dataset aggregation) and the network is trained
on the pool after each round. Training on states the learner itself reaches is what removes the
compounding-error problem of plain behavioural cloning.
"""

from __future__ import annotations

import random
import time
from dataclasses import dataclass, field
from typing import Callable, Dict, List, Optional, Tuple

import numpy as np
import torch
import torch.nn as nn
import torch.nn.functional as F

from env import DIFF_HARDENED, DIFF_RECRUIT, DIFF_REGULAR, DIFF_VETERAN, VecArenaEnv
from model import AIM_ACTIONS, COMBAT_ACTIONS, HEAD_SIZES, HIDDEN_DIM, MASK_SLICES, MOVE_ACTIONS, OBS_DIM, ArenaActorCritic

HEAD_NAMES = ("move", "aim", "combat")
OPPONENT_DIFFS = (DIFF_RECRUIT, DIFF_REGULAR, DIFF_HARDENED, DIFF_VETERAN)


@dataclass
class Sequence:
    """One match of the learner: every decision from the first to the end of the episode (memory spans lives)."""

    obs: np.ndarray      # [L, OBS_DIM] float32
    labels: np.ndarray   # [L, 3] int64 expert move/aim/combat
    valid: np.ndarray    # [L] bool (expert label available)
    round: int


@dataclass
class Dataset:
    train: List[Sequence] = field(default_factory=list)
    val: List[Sequence] = field(default_factory=list)
    # Recorded human matches (human_data.py): trained alongside the expert's, scored on held-out matches
    human_train: List[Sequence] = field(default_factory=list)
    human_val: List[Sequence] = field(default_factory=list)
    human_repeat: int = 1

    def steps(self, which: str = "train") -> int:
        return int(sum(len(s.obs) for s in getattr(self, which)))


def collect_round(
    env: VecArenaEnv,
    sampler,
    model: Optional[ArenaActorCritic],
    beta: float,
    steps: int,
    round_idx: int,
    device: torch.device,
    rng: random.Random,
    val_fraction: float,
    dataset: Dataset,
    log: Callable[[dict], None],
    progress: Callable[[str], None],
    temperature: float = 0.40,
) -> dict:
    """Collects `steps` labelled decisions with expert-execution probability `beta` and adds them to `dataset`."""
    N = env.num_envs

    def spec_fn():
        return sampler.sample(opp_diff=rng.choice(OPPONENT_DIFFS), expert_labels=True)

    obs, _, expert, valid = env.reset_all(spec_fn)
    h = torch.zeros((N, HIDDEN_DIM), device=device)
    cur: List[Dict[str, list]] = [{"obs": [], "lab": [], "val": []} for _ in range(N)]
    agree = np.zeros(3, dtype=np.int64)
    learner_steps = 0
    eps = wins = kills = deaths = 0
    collected = 0
    t0 = time.time()
    last_print = t0

    def close(i: int) -> None:
        c = cur[i]
        if len(c["obs"]) >= 8:
            seq = Sequence(np.stack(c["obs"]).astype(np.float32), np.stack(c["lab"]).astype(np.int64),
                           np.array(c["val"], dtype=np.bool_), round_idx)
            (dataset.val if rng.random() < val_fraction else dataset.train).append(seq)
        cur[i] = {"obs": [], "lab": [], "val": []}

    while collected < steps:
        if model is not None:
            # The learner acts at the in-game temperature, so DAgger visits the states the deployed bot reaches.
            m, a, c, _, h = model.sample(torch.from_numpy(obs).to(device), h, temperature)
            learner = np.stack([x.cpu().numpy() for x in (m, a, c)], axis=1)
        else:
            learner = np.tile(np.array([9, 6, 0]), (N, 1))

        act = np.empty((N, 3), dtype=np.int64)
        for i in range(N):
            use_expert = valid[i] and (model is None or rng.random() < beta)
            act[i] = expert[i] if use_expert else learner[i]
            if model is not None and valid[i] and not use_expert:
                agree += (learner[i] == expert[i])
                learner_steps += 1
            cur[i]["obs"].append(obs[i].copy())
            cur[i]["lab"].append(expert[i].copy())
            cur[i]["val"].append(bool(valid[i]))
        collected += N

        vs = env.step(act[:, 0], act[:, 1], act[:, 2])
        done = vs.terminated | vs.truncated
        for i in range(N):
            if done[i]:
                close(i)
            if done[i]:
                info = vs.infos[i]
                eps += 1
                wins += int(info["won"] and vs.terminated[i])
                kills += info["kills"]
                deaths += info["deaths"]
        reset_mask = torch.from_numpy((~done).astype(np.float32)).to(device).unsqueeze(-1)
        h = h * reset_mask
        obs, expert, valid = vs.obs, vs.expert, vs.expert_valid

        if time.time() - last_print > 30:
            last_print = time.time()
            progress(f"    round {round_idx}: {collected:,}/{steps:,} decisions ({collected / (time.time() - t0):.0f}/s)")

    for i in range(N):
        close(i)

    stats = {
        "kind": "dagger_collect",
        "round": round_idx,
        "beta": beta,
        "steps": collected,
        "seconds": round(time.time() - t0, 1),
        "episodes": eps,
        "win_rate": round(100.0 * wins / max(1, eps), 2),
        "kd": round(kills / max(1, deaths), 3),
        "learner_agreement": {h: round(float(agree[k]) / learner_steps, 4) for k, h in enumerate(HEAD_NAMES)} if learner_steps else None,
        "learner_steps": learner_steps,
        "train_steps_total": dataset.steps("train"),
        "val_steps_total": dataset.steps("val"),
        "label_counts": {
            h: np.bincount(np.concatenate([s.labels[s.valid, k] for s in dataset.train if s.round == round_idx] or [np.zeros(0, np.int64)]),
                           minlength=HEAD_SIZES[k]).tolist()
            for k, h in enumerate(HEAD_NAMES)
        },
    }
    log(stats)
    return stats


class _Windows:
    """Fixed-length training windows over variable-length sequences, gathered from one flat array."""

    def __init__(self, seqs: List[Sequence], window: int, burn_in: int) -> None:
        lengths = np.array([len(s.obs) for s in seqs], dtype=np.int64)
        self.offsets = np.concatenate([[0], np.cumsum(lengths)[:-1]])
        self.obs = np.concatenate([s.obs for s in seqs]).astype(np.float32)
        self.labels = np.concatenate([s.labels for s in seqs])
        self.valid = np.concatenate([s.valid for s in seqs])
        self.window = window
        self.burn_in = burn_in
        stride = window - burn_in
        starts = []
        for k, L in enumerate(lengths):
            st = list(range(0, max(1, L - window + 1), stride))
            if L > window and st[-1] + window < L:
                st.append(L - window)
            starts.extend((k, s) for s in st)
        self.items = np.array(starts, dtype=np.int64)
        self.lengths = lengths

    def __len__(self) -> int:
        return len(self.items)

    def batch(self, idx: np.ndarray):
        k, s = self.items[idx, 0], self.items[idx, 1]
        t = np.arange(self.window)
        rel = s[:, None] + t[None, :]                        # [B, W]
        inside = rel < self.lengths[k][:, None]
        flat = self.offsets[k][:, None] + np.minimum(rel, self.lengths[k][:, None] - 1)
        # Loss only after burn-in, except for windows that begin at the start of a match
        trained = inside & ((t[None, :] >= self.burn_in) | (s[:, None] == 0))
        mask = trained & self.valid[flat]
        return self.obs[flat], self.labels[flat], mask      # [B, W, OBS], [B, W, 3], [B, W]


def _label_legal(obs: np.ndarray, labels: np.ndarray) -> np.ndarray:
    """[..., 3] bool: whether each head's expert label is a legal action in that state (illegal labels are not trained)."""
    out = np.empty(labels.shape, dtype=np.bool_)
    for k, sl in enumerate(MASK_SLICES):
        legal = obs[..., sl] > 0.5
        out[..., k] = np.take_along_axis(legal, labels[..., k : k + 1], axis=-1)[..., 0]
    return out


def _ce(logits: torch.Tensor, labels: torch.Tensor, sel: torch.Tensor, weight: Optional[torch.Tensor] = None) -> torch.Tensor:
    """Cross-entropy over the selected steps (zero when none are selected)."""
    if not bool(sel.any()):
        return logits.sum() * 0.0
    return F.cross_entropy(logits[sel], labels[sel], weight=weight)


def _class_weights(seqs: List[Sequence]) -> torch.Tensor:
    c = np.concatenate([s.labels[s.valid, 2] for s in seqs])
    counts = np.bincount(c, minlength=COMBAT_ACTIONS).astype(np.float64)
    w = np.where(counts > 0, np.sqrt(counts.max() / np.maximum(counts, 1.0)), 1.0)
    return torch.tensor(np.clip(w, 1.0, 4.0), dtype=torch.float32)


@torch.no_grad()
def evaluate_sequences(model: ArenaActorCritic, seqs: List[Sequence], device: torch.device) -> dict:
    """Runs whole held-out lives through the recurrent policy and scores argmax predictions per head."""
    model.eval()
    if not seqs:
        return {}
    conf = [np.zeros((n, n), dtype=np.int64) for n in HEAD_SIZES]
    order = sorted(range(len(seqs)), key=lambda i: len(seqs[i].obs))
    for b in range(0, len(order), 64):
        group = [seqs[i] for i in order[b : b + 64]]
        T = max(len(s.obs) for s in group)
        obs = np.zeros((T, len(group), OBS_DIM), dtype=np.float32)
        lab = np.zeros((T, len(group), 3), dtype=np.int64)
        msk = np.zeros((T, len(group)), dtype=np.bool_)
        for j, s in enumerate(group):
            L = len(s.obs)
            obs[:L, j], lab[:L, j], msk[:L, j] = s.obs, s.labels, s.valid
        obs_t = torch.from_numpy(obs).to(device)
        hs = model.unroll(obs_t, torch.zeros((len(group), HIDDEN_DIM), device=device))
        preds = [x.argmax(-1).cpu().numpy() for x in model.heads(hs, obs_t)]
        legal = _label_legal(obs, lab)
        for k in range(3):
            m = msk & legal[..., k]
            np.add.at(conf[k], (lab[..., k][m], preds[k][m]), 1)

    out = {}
    for k, name in enumerate(HEAD_NAMES):
        cm = conf[k]
        support = cm.sum(1)
        recall = np.where(support > 0, np.diag(cm) / np.maximum(support, 1), np.nan)
        present = support > 0
        out[name] = {
            "accuracy": round(float(np.trace(cm) / max(1, cm.sum())), 4),
            "balanced_accuracy": round(float(np.nanmean(recall[present])), 4),
            "recall": [None if np.isnan(r) else round(float(r), 4) for r in recall],
            "support": support.tolist(),
        }
    return out


def train_bc(
    model: ArenaActorCritic,
    data: Dataset,
    epochs: int,
    device: torch.device,
    log: Callable[[dict], None],
    progress: Callable[[str], None],
    round_idx: int,
    lr: float = 2e-3,
    batch_size: int = 64,
    window: int = 128,
    burn_in: int = 32,
) -> dict:
    """Trains the actor on the pooled dataset (cross-entropy per head, combat classes re-weighted)."""
    pool = data.train + data.human_train * max(1, data.human_repeat)
    wins = _Windows(pool, window, burn_in)
    cw = _class_weights(pool).to(device)
    params = list(model.actor_parameters())
    opt = torch.optim.AdamW(params, lr=lr, weight_decay=1e-4)
    sched = torch.optim.lr_scheduler.CosineAnnealingLR(opt, T_max=max(1, epochs))
    last = {}
    for epoch in range(1, epochs + 1):
        model.train()
        perm = np.random.permutation(len(wins))
        tot, nb = 0.0, 0
        t0 = time.time()
        for b in range(0, len(perm), batch_size):
            o, lab, msk = wins.batch(perm[b : b + batch_size])
            o_t = torch.from_numpy(o).to(device).transpose(0, 1)          # [W, B, OBS]
            lab_t = torch.from_numpy(lab).to(device).transpose(0, 1)      # [W, B, 3]
            m_t = torch.from_numpy(msk).to(device).transpose(0, 1)        # [W, B]
            if not bool(m_t.any()):
                continue
            hs = model.unroll(o_t, torch.zeros((o_t.shape[1], HIDDEN_DIM), device=device))
            ml, al, cl = model.heads(hs, o_t)
            legal = torch.from_numpy(_label_legal(o, lab)).to(device).transpose(0, 1)   # [W, B, 3]
            sels = [(m_t & legal[..., k]).reshape(-1) for k in range(3)]
            loss_m = _ce(ml.reshape(-1, MOVE_ACTIONS), lab_t[..., 0].reshape(-1), sels[0])
            loss_a = _ce(al.reshape(-1, AIM_ACTIONS), lab_t[..., 1].reshape(-1), sels[1])
            loss_c = _ce(cl.reshape(-1, COMBAT_ACTIONS), lab_t[..., 2].reshape(-1), sels[2], weight=cw)
            loss = loss_m + loss_a + loss_c
            opt.zero_grad(set_to_none=True)
            loss.backward()
            nn.utils.clip_grad_norm_(params, 1.0)
            opt.step()
            tot += float(loss.item())
            nb += 1
        sched.step()
        val = evaluate_sequences(model, data.val, device)
        hval = evaluate_sequences(model, data.human_val, device)
        rec = {
            "kind": "bc",
            "round": round_idx,
            "epoch": epoch,
            "loss": round(tot / max(1, nb), 4),
            "train_steps": data.steps("train"),
            "val_steps": data.steps("val"),
            "seconds": round(time.time() - t0, 1),
            "val": val,
            # Summary fields used by the dashboard: balanced accuracy (mean per-class recall), in percent
            "move_acc": round(100 * val["move"]["balanced_accuracy"], 2) if val else None,
            "aim_acc": round(100 * val["aim"]["balanced_accuracy"], 2) if val else None,
            "combat_acc": round(100 * val["combat"]["balanced_accuracy"], 2) if val else None,
            "human_train_steps": int(sum(len(x.obs) for x in data.human_train)),
            "human_val": hval,
        }
        log(rec)
        progress(
            f"    BC round {round_idx} epoch {epoch}/{epochs}: loss {rec['loss']:.3f} | balanced acc "
            f"move {rec['move_acc']}% aim {rec['aim_acc']}% combat {rec['combat_acc']}% "
            f"| fire recall {val['combat']['recall'][1] if val else '-'} ({rec['seconds']}s)"
            + (f"\n      held-out human matches: balanced acc move {100 * hval['move']['balanced_accuracy']:.1f}% "
               f"aim {100 * hval['aim']['balanced_accuracy']:.1f}% combat {100 * hval['combat']['balanced_accuracy']:.1f}%"
               if hval else "")
        )
        last = rec
    return last


def run_imitation(
    model: ArenaActorCritic,
    env: VecArenaEnv,
    sampler,
    device: torch.device,
    seed: int,
    bc_steps: int,
    bc_epochs: int,
    dagger_betas: List[float],
    dagger_steps: int,
    dagger_epochs: int,
    val_fraction: float,
    log: Callable[[dict], None],
    progress: Callable[[str], None],
    temperature: float = 0.40,
    human: Optional[Tuple[List[Sequence], List[Sequence]]] = None,
    human_repeat: int = 1,
) -> Tuple[Dataset, List[dict]]:
    rng = random.Random(seed)
    data = Dataset()
    if human is not None:
        data.human_train, data.human_val = human
        data.human_repeat = human_repeat
        progress(f"  Human data: {sum(len(x.obs) for x in data.human_train):,} decisions in {len(data.human_train)} matches "
                 f"for training (x{human_repeat}), {len(data.human_val)} matches held out")
    history = []

    progress(f"  Round 0 (behavioural cloning): collecting {bc_steps:,} expert-executed decisions")
    history.append(collect_round(env, sampler, None, 1.0, bc_steps, 0, device, rng, val_fraction, data, log, progress))
    progress(f"    expert-driven body: win {history[-1]['win_rate']}% K/D {history[-1]['kd']} over {history[-1]['episodes']} matches")
    history.append(train_bc(model, data, bc_epochs, device, log, progress, round_idx=0))

    for r, beta in enumerate(dagger_betas, start=1):
        progress(f"  Round {r} (DAgger, beta={beta}): collecting {dagger_steps:,} decisions")
        history.append(collect_round(env, sampler, model, beta, dagger_steps, r, device, rng, val_fraction, data, log, progress,
                                     temperature))
        ag = history[-1]["learner_agreement"]
        progress(f"    learner/expert agreement on learner-chosen steps: {ag} | win {history[-1]['win_rate']}%")
        history.append(train_bc(model, data, dagger_epochs, device, log, progress, round_idx=r))
    return data, history
