"""
Three-Stage Arena Neural Bot Trainer with full telemetry capture:
  Stage 1: Recurrent Behavioral Cloning (BC) warm-start from scripted Veteran bots
           across ALL Arena modes (TDM, FFA, Gun Game, Flashlight, Manhunt Hunter & Hunted),
           ALL weapon rules & individual weapons, and ALL 3 maps.
  Stage 2: Curriculum Recurrent PPO against scripted bots (Recruit -> Regular -> Hardened -> Veteran)
           with GAE, truncated BPTT, entropy regularization, and decaying KL anchor to BC prior.
  Stage 3: Prioritized Fictitious Self-Play (PFSP) League — saves frozen policy snapshots to disk,
           loads them natively into C# ArenaGym workers, and trains against a PFSP-weighted mix of
           latest self + historical league snapshots + Veteran anchor bots.
  Stage 4 (Telemetry & Visual Report): Captures structured eval (Gen 0 vs Final), round-robin
           Elo + payoff matrix, spatial map heatmaps (occupancy/kills/deaths), and 5 interactive
           neural-brain replays (enriched with Critic V(s) sparklines), then compiles everything
           into a standalone interactive HTML dashboard (tools/arena_rl/report.html).
"""

from __future__ import annotations

import argparse
import copy
import json
import math
import random
import struct
import subprocess
import time
from collections import defaultdict
from pathlib import Path
from typing import Dict, List, Optional, Tuple

import numpy as np
import torch
import torch.nn as nn
import torch.nn.functional as F
from torch.distributions import Categorical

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
    RULE_PISTOLS,
    RULE_RPG,
    RULE_SHOTGUNS,
    RULE_SNIPERS,
    RULE_STANDARD,
    EpisodeSpec,
    VecArenaEnv,
    resolve_gym_cmd,
)
from model import AIM_ACTIONS, COMBAT_ACTIONS, HIDDEN_DIM, MOVE_ACTIONS, OBS_DIM, ArenaActorCritic

ALL_RULES = [
    RULE_STANDARD,
    RULE_PISTOLS,
    RULE_SNIPERS,
    RULE_SHOTGUNS,
    RULE_KNIVES_CROSSBOW,
    RULE_RPG,
]

MODE_LABELS = {
    (MODE_TDM, False): "TDM",
    (MODE_FFA, False): "FFA",
    (MODE_GUNGAME, False): "GunGame",
    (MODE_FLASHLIGHT, False): "Flashlight",
    (MODE_MANHUNT, True): "Manhunt-Hunter",
    (MODE_MANHUNT, False): "Manhunt-Hunted",
}


def find_repo_root() -> Path:
    here = Path(__file__).resolve()
    for p in [here.parent, *here.parents]:
        if (p / "content" / "data" / "weapons.json").exists():
            return p
    raise FileNotFoundError("Could not locate OpenSandbox2D repo root")


def get_trainable_weapon_count(gym_cmd: List[str], repo_root: Path) -> int:
    out = subprocess.check_output(gym_cmd + ["--list-weapons"], cwd=str(repo_root), text=True)
    lines = [ln.strip() for ln in out.splitlines() if ln.strip()]
    return max(1, len(lines))


def verify_csharp_parity(model: ArenaActorCritic, gym_cmd: List[str], repo_root: Path, tmp_json: Path) -> float:
    model.eval()
    model.export_to_json(tmp_json, generation=0, notes="parity-check")
    out = subprocess.check_output(gym_cmd + ["--verify-parity", str(tmp_json)], cwd=str(repo_root), text=True)
    cs_rows = [[float(x) for x in ln.strip().split(",")] for ln in out.splitlines() if ln.strip()]
    assert len(cs_rows) == 4

    device = next(model.parameters()).device
    h = torch.zeros((1, HIDDEN_DIM), dtype=torch.float32, device=device)
    max_err = 0.0
    with torch.no_grad():
        for t in range(4):
            obs_np = np.array([math.sin((t + 1) * 0.37 + i * 0.13) for i in range(OBS_DIM)], dtype=np.float32)
            obs_t = torch.from_numpy(obs_np).unsqueeze(0).to(device)
            ml, al, cl, _, h = model.forward_step(obs_t, h)
            py_row = torch.cat([ml[0], al[0], cl[0]]).cpu().numpy()
            cs_row = np.array(cs_rows[t], dtype=np.float32)
            max_err = max(max_err, float(np.max(np.abs(py_row - cs_row))))
    return max_err


class TelemetryLogger:
    def __init__(self, path: Path) -> None:
        self.path = path
        self.path.parent.mkdir(parents=True, exist_ok=True)
        self.path.write_text("", encoding="utf-8")

    def log(self, record: dict) -> None:
        with self.path.open("a", encoding="utf-8") as f:
            f.write(json.dumps(record, separators=(",", ":")) + "\n")


# =============================================================================
# Stage 1: Recurrent Behavioral Cloning (BC)
# =============================================================================

def load_bc_dataset(path: Path) -> List[Tuple[np.ndarray, np.ndarray, np.ndarray, np.ndarray]]:
    data = path.read_bytes()
    off = 0
    magic, obs_dim, seq_count = struct.unpack_from("<iii", data, off)
    off += 12
    assert magic == 0x46544243, f"Bad BC magic: {hex(magic)}"
    assert obs_dim == OBS_DIM, f"Obs dim mismatch: {obs_dim} vs {OBS_DIM}"

    seqs = []
    for _ in range(seq_count):
        (length,) = struct.unpack_from("<i", data, off)
        off += 4
        obs_bytes = length * OBS_DIM * 4
        obs = np.frombuffer(data, dtype="<f4", count=length * OBS_DIM, offset=off).reshape(length, OBS_DIM).copy()
        off += obs_bytes
        move = np.frombuffer(data, dtype=np.uint8, count=length, offset=off).astype(np.int64)
        off += length
        aim = np.frombuffer(data, dtype=np.uint8, count=length, offset=off).astype(np.int64)
        off += length
        combat = np.frombuffer(data, dtype=np.uint8, count=length, offset=off).astype(np.int64)
        off += length
        seqs.append((obs, move, aim, combat))
    return seqs


def run_stage1_bc(
    model: ArenaActorCritic,
    device: torch.device,
    gym_cmd: List[str],
    repo_root: Path,
    work_dir: Path,
    logger: TelemetryLogger,
    bc_episodes: int,
    bc_epochs: int,
    reuse_bc: bool = False,
    chunk_len: int = 32,
    batch_size: int = 64,
    lr: float = 2.5e-3,
    seed: int = 1000,
) -> None:
    bc_path = work_dir / "bc_demos.bin"
    t0 = time.time()
    if reuse_bc and bc_path.exists():
        print(f"\n=== Stage 1: Reusing existing Behavioral Cloning dataset at {bc_path} ===", flush=True)
    else:
        print(f"\n=== Stage 1: Collecting Behavioral Cloning demos ({bc_episodes} Veteran episodes across all modes/weapons) ===", flush=True)
        subprocess.check_call(
            gym_cmd + ["--collect-bc", str(bc_path), "--episodes", str(bc_episodes), "--seed", str(seed), "--seconds", "45"],
            cwd=str(repo_root),
        )
    seqs = load_bc_dataset(bc_path)
    total_steps = sum(len(s[1]) for s in seqs)
    print(f"Loaded {len(seqs)} trajectories ({total_steps:,} steps) in {time.time() - t0:.1f}s", flush=True)

    chunks_obs, chunks_m, chunks_a, chunks_c = [], [], [], []
    stride = max(8, chunk_len // 2)
    for obs, m, a, c in seqs:
        L = len(m)
        if L < chunk_len:
            pad = chunk_len - L
            chunks_obs.append(np.pad(obs, ((0, pad), (0, 0))))
            chunks_m.append(np.pad(m, (0, pad), constant_values=-100))
            chunks_a.append(np.pad(a, (0, pad), constant_values=-100))
            chunks_c.append(np.pad(c, (0, pad), constant_values=-100))
        else:
            for start in range(0, L - chunk_len + 1, stride):
                end = start + chunk_len
                chunks_obs.append(obs[start:end])
                chunks_m.append(m[start:end])
                chunks_a.append(a[start:end])
                chunks_c.append(c[start:end])

    all_obs = np.stack(chunks_obs, axis=0)
    all_m = np.stack(chunks_m, axis=0)
    all_a = np.stack(chunks_a, axis=0)
    all_c = np.stack(chunks_c, axis=0)
    n_chunks = len(all_obs)

    valid_c = all_c[all_c >= 0]
    counts = np.bincount(valid_c, minlength=COMBAT_ACTIONS).astype(np.float32)
    c_weights = np.where(counts > 0, np.sqrt(counts.max() / np.maximum(counts, 1.0)), 1.0)
    c_weights = np.clip(c_weights, 1.0, 4.0)
    c_weights_t = torch.tensor(c_weights, dtype=torch.float32, device=device)

    print(f"Training recurrent BC on {n_chunks:,} chunks (T={chunk_len}, epochs={bc_epochs})...", flush=True)
    opt = torch.optim.AdamW(model.parameters(), lr=lr, weight_decay=1e-4)
    sched = torch.optim.lr_scheduler.CosineAnnealingLR(opt, T_max=max(1, bc_epochs))
    model.train()

    for epoch in range(1, bc_epochs + 1):
        perm = np.random.permutation(n_chunks)
        tot_loss = 0.0
        m_ok = a_ok = c_ok = valid_tot = 0
        batches = 0

        for start in range(0, n_chunks, batch_size):
            idx = perm[start : start + batch_size]
            B = len(idx)
            obs_t = torch.from_numpy(all_obs[idx]).transpose(0, 1).to(device)
            m_t = torch.from_numpy(all_m[idx]).transpose(0, 1).to(device)
            a_t = torch.from_numpy(all_a[idx]).transpose(0, 1).to(device)
            c_t = torch.from_numpy(all_c[idx]).transpose(0, 1).to(device)

            h0 = torch.zeros((B, HIDDEN_DIM), dtype=torch.float32, device=device)
            ml, al, cl, _, _ = model.forward_sequence(obs_t, h0)

            loss_m = F.cross_entropy(ml.reshape(-1, MOVE_ACTIONS), m_t.reshape(-1), ignore_index=-100)
            loss_a = F.cross_entropy(al.reshape(-1, AIM_ACTIONS), a_t.reshape(-1), ignore_index=-100)
            loss_c = F.cross_entropy(cl.reshape(-1, COMBAT_ACTIONS), c_t.reshape(-1), weight=c_weights_t, ignore_index=-100)
            loss = loss_m + loss_a + 1.25 * loss_c

            opt.zero_grad()
            loss.backward()
            nn.utils.clip_grad_norm_(model.parameters(), 1.0)
            opt.step()

            tot_loss += float(loss.item())
            batches += 1
            with torch.no_grad():
                mask = m_t >= 0
                valid_tot += int(mask.sum().item())
                m_ok += int(((ml.argmax(-1) == m_t) & mask).sum().item())
                a_ok += int(((al.argmax(-1) == a_t) & mask).sum().item())
                c_ok += int(((cl.argmax(-1) == c_t) & mask).sum().item())

        sched.step()
        avg_loss = tot_loss / max(1, batches)
        ma = 100.0 * m_ok / max(1, valid_tot)
        aa = 100.0 * a_ok / max(1, valid_tot)
        ca = 100.0 * c_ok / max(1, valid_tot)
        logger.log({
            "kind": "bc",
            "epoch": epoch,
            "loss": round(avg_loss, 4),
            "move_acc": round(ma, 2),
            "aim_acc": round(aa, 2),
            "combat_acc": round(ca, 2),
            "steps": total_steps,
        })
        if epoch == 1 or epoch == bc_epochs or epoch % max(1, bc_epochs // 4) == 0:
            print(
                f"  BC Epoch {epoch:2d}/{bc_epochs} | loss={avg_loss:.4f} "
                f"| acc move={ma:.1f}% aim={aa:.1f}% combat={ca:.1f}%",
                flush=True,
            )


# =============================================================================
# Stage 2 & 3: Task Sampler + PFSP League + Recurrent PPO
# =============================================================================

class TaskSampler:
    def __init__(self, num_weapons: int, seed: int = 2026) -> None:
        self.num_weapons = num_weapons
        self.rng = random.Random(seed)
        self._counter = 0

    def sample(
        self,
        opp_diff: int,
        opp_policy_slot: int = -1,
        opp_key: str = "scripted",
        episode_seconds: int = 50,
    ) -> EpisodeSpec:
        self._counter += 1
        seed = self.rng.randint(1, 2_000_000_000)
        map_idx = self._counter % 3

        roll = self.rng.random()
        learner_is_hunter = False
        weapon_rule = RULE_STANDARD
        forced_weapon = -1

        if roll < 0.16:
            mode = MODE_FFA
            bot_count = 4
            forced_weapon = self.rng.randrange(self.num_weapons)
        elif roll < 0.30:
            mode = MODE_TDM
            bot_count = 6
            forced_weapon = self.rng.randrange(self.num_weapons)
        elif roll < 0.44:
            mode = MODE_GUNGAME
            bot_count = 4
        elif roll < 0.62:
            mode = MODE_FLASHLIGHT
            bot_count = 4
            if self.rng.random() < 0.35:
                weapon_rule = self.rng.choice(ALL_RULES)
            else:
                forced_weapon = self.rng.randrange(self.num_weapons)
        elif roll < 0.73:
            mode = MODE_MANHUNT
            learner_is_hunter = True
            bot_count = 5
        elif roll < 0.84:
            mode = MODE_MANHUNT
            learner_is_hunter = False
            bot_count = 5
        else:
            mode = MODE_FFA if self.rng.random() < 0.65 else MODE_TDM
            bot_count = 6 if mode == MODE_TDM else 4
            weapon_rule = self.rng.choice(ALL_RULES[1:])

        return EpisodeSpec(
            seed=seed,
            mode=mode,
            map_idx=map_idx,
            weapon_rule=weapon_rule,
            learner_is_hunter=learner_is_hunter,
            bot_count=bot_count,
            opp_diff=opp_diff,
            opp_policy_slot=opp_policy_slot,
            episode_seconds=episode_seconds,
            forced_weapon_idx=forced_weapon,
            opp_key=opp_key,
        )


class PfspLeague:
    def __init__(self, ckpt_dir: Path, seed: int = 999) -> None:
        self.ckpt_dir = ckpt_dir
        self.ckpt_dir.mkdir(parents=True, exist_ok=True)
        self.rng = random.Random(seed)
        self.slots: List[Tuple[int, str, str]] = []  # (slot_id, label, json_path)
        self.wins: Dict[str, int] = defaultdict(int)
        self.games: Dict[str, int] = defaultdict(int)

    def add_snapshot(self, model: ArenaActorCritic, generation: int, label: str, notes: str, env: VecArenaEnv) -> int:
        slot = len(self.slots) + 1
        path = self.ckpt_dir / f"gen_{generation:02d}.json"
        model.export_to_json(path, generation=generation, notes=notes)
        env.broadcast_policy(slot, str(path))
        self.slots.append((slot, label, str(path)))
        return slot

    def record_result(self, opp_key: str, won: bool) -> None:
        self.games[opp_key] += 1
        if won:
            self.wins[opp_key] += 1

    def sample_opponent(self) -> Tuple[int, int, str]:
        if not self.slots:
            return DIFF_VETERAN, -1, "veteran"

        r = self.rng.random()
        if r < 0.22:
            return DIFF_VETERAN, -1, "veteran"
        if r < 0.65 or len(self.slots) == 1:
            slot, _, _ = self.slots[-1]
            return DIFF_VETERAN, slot, f"slot_{slot}"

        weights = []
        for slot, _, _ in self.slots:
            key = f"slot_{slot}"
            g = self.games[key]
            wr = (self.wins[key] / g) if g > 0 else 0.5
            weights.append((1.0 - wr) ** 2 + 0.10)
        chosen_slot, _, _ = self.rng.choices(self.slots, weights=weights, k=1)[0]
        return DIFF_VETERAN, chosen_slot, f"slot_{chosen_slot}"


def run_ppo_phase(
    phase_name: str,
    generation: int,
    global_step_ref: List[int],
    model: ArenaActorCritic,
    bc_prior: ArenaActorCritic,
    optimizer: torch.optim.Optimizer,
    env: VecArenaEnv,
    device: torch.device,
    logger: TelemetryLogger,
    updates: int,
    rollout_steps: int,
    chunk_len: int,
    ppo_epochs: int,
    spec_fn,
    on_episode_end=None,
    kl_coef: float = 0.015,
    ent_coef: float = 0.010,
    clip_eps: float = 0.20,
    gamma: float = 0.99,
    gae_lambda: float = 0.95,
) -> dict:
    N = env.num_envs
    T = rollout_steps
    assert T % chunk_len == 0

    obs_np = env.reset_all([spec_fn() for _ in range(N)])
    h = torch.zeros((N, HIDDEN_DIM), dtype=torch.float32, device=device)

    ep_wins = 0
    ep_count = 0
    ep_kills = 0
    ep_deaths = 0
    ep_dealt = 0.0
    ep_taken = 0.0
    ep_returns: List[float] = []
    cur_ret = np.zeros(N, dtype=np.float32)

    t_start = time.time()

    for upd in range(1, updates + 1):
        buf_obs = np.empty((T, N, OBS_DIM), dtype=np.float32)
        buf_h = np.empty((T, N, HIDDEN_DIM), dtype=np.float32)
        buf_m = np.empty((T, N), dtype=np.int64)
        buf_a = np.empty((T, N), dtype=np.int64)
        buf_c = np.empty((T, N), dtype=np.int64)
        buf_lp = np.empty((T, N), dtype=np.float32)
        buf_val = np.empty((T, N), dtype=np.float32)
        buf_rew = np.empty((T, N), dtype=np.float32)
        buf_done = np.empty((T, N), dtype=np.float32)
        buf_keep_h = np.empty((T, N), dtype=np.float32)

        upd_wins = upd_eps = upd_kills = upd_deaths = 0
        upd_dealt = upd_taken = 0.0
        upd_rets: List[float] = []
        mode_stats: Dict[str, List[int]] = defaultdict(lambda: [0, 0, 0, 0])  # [wins, eps, kills, deaths]

        model.eval()
        keep_next = np.ones(N, dtype=np.float32)

        for t in range(T):
            buf_obs[t] = obs_np
            buf_keep_h[t] = keep_next
            if not np.all(keep_next > 0.5):
                mask_t = torch.from_numpy(keep_next).to(device).unsqueeze(-1)
                h = h * mask_t
            buf_h[t] = h.cpu().numpy()

            obs_t = torch.from_numpy(obs_np).to(device)
            m, a, c, lp, val, h = model.act(obs_t, h, deterministic=False)

            m_np = m.cpu().numpy()
            a_np = a.cpu().numpy()
            c_np = c.cpu().numpy()
            buf_m[t] = m_np
            buf_a[t] = a_np
            buf_c[t] = c_np
            buf_lp[t] = lp.cpu().numpy()
            buf_val[t] = val.cpu().numpy()

            next_obs, rew, done, resp, infos = env.step(m_np, a_np, c_np)
            buf_rew[t] = rew
            buf_done[t] = done.astype(np.float32)
            cur_ret += rew

            keep_next = np.ones(N, dtype=np.float32)
            for i in range(N):
                if done[i]:
                    info = infos[i]
                    ep_count += 1
                    upd_eps += 1
                    if info["won"]:
                        ep_wins += 1
                        upd_wins += 1
                    ep_kills += info["kills"]
                    ep_deaths += info["deaths"]
                    upd_kills += info["kills"]
                    upd_deaths += info["deaths"]
                    ep_dealt += info["dmg_dealt"]
                    ep_taken += info["dmg_taken"]
                    upd_dealt += info["dmg_dealt"]
                    upd_taken += info["dmg_taken"]
                    r_val = float(cur_ret[i])
                    ep_returns.append(r_val)
                    upd_rets.append(r_val)
                    cur_ret[i] = 0.0

                    spec = info["spec"]
                    if spec is not None:
                        mkey = MODE_LABELS.get((spec.mode, spec.learner_is_hunter), str(spec.mode))
                        ms = mode_stats[mkey]
                        ms[0] += 1 if info["won"] else 0
                        ms[1] += 1
                        ms[2] += info["kills"]
                        ms[3] += info["deaths"]
                        if on_episode_end is not None:
                            on_episode_end(spec.opp_key, info["won"])

                    next_obs[i] = env.reset_one(i, spec_fn())
                    keep_next[i] = 0.0
                elif resp[i]:
                    keep_next[i] = 0.0

            obs_np = next_obs

        global_step_ref[0] += T * N

        # Bootstrap last value
        with torch.no_grad():
            h_boot = h * torch.from_numpy(keep_next).to(device).unsqueeze(-1)
            _, _, _, next_val_t, _ = model.forward_step(torch.from_numpy(obs_np).to(device), h_boot)
            next_val = next_val_t.cpu().numpy()

        # GAE
        adv = np.zeros((T, N), dtype=np.float32)
        last_gae = np.zeros(N, dtype=np.float32)
        for t in reversed(range(T)):
            nonterminal = 1.0 - buf_done[t]
            nv = next_val if t == T - 1 else buf_val[t + 1]
            delta = buf_rew[t] + gamma * nv * nonterminal - buf_val[t]
            last_gae = delta + gamma * gae_lambda * nonterminal * last_gae
            adv[t] = last_gae
        ret = adv + buf_val
        adv = (adv - adv.mean()) / (adv.std() + 1e-8)

        num_time_chunks = T // chunk_len
        total_chunks = num_time_chunks * N

        def to_chunks(arr: np.ndarray) -> np.ndarray:
            rest = arr.shape[2:]
            x = arr.reshape(num_time_chunks, chunk_len, N, *rest)
            x = np.swapaxes(x, 0, 1)
            return x.reshape(chunk_len, total_chunks, *rest)

        c_obs = torch.from_numpy(to_chunks(buf_obs)).to(device)
        c_h0 = torch.from_numpy(buf_h[::chunk_len].reshape(total_chunks, HIDDEN_DIM)).to(device)
        c_keep = torch.from_numpy(to_chunks(buf_keep_h)).to(device)
        c_keep[0] = 1.0
        c_m = torch.from_numpy(to_chunks(buf_m)).to(device)
        c_a = torch.from_numpy(to_chunks(buf_a)).to(device)
        c_c = torch.from_numpy(to_chunks(buf_c)).to(device)
        c_lp_old = torch.from_numpy(to_chunks(buf_lp)).to(device)
        c_adv = torch.from_numpy(to_chunks(adv)).to(device)
        c_ret = torch.from_numpy(to_chunks(ret)).to(device)

        if kl_coef > 0.0:
            with torch.no_grad():
                bc_ml, bc_al, bc_cl, _, _ = bc_prior.forward_sequence(c_obs, c_h0, c_keep)

        model.train()
        mb_chunks = max(1, total_chunks // 4)
        last_pg = last_vf = last_ent = last_kl = 0.0

        for _ in range(ppo_epochs):
            perm = torch.randperm(total_chunks, device=device)
            for s in range(0, total_chunks, mb_chunks):
                idx = perm[s : s + mb_chunks]
                ml, al, cl, vals, _ = model.forward_sequence(c_obs[:, idx], c_h0[idx], c_keep[:, idx])

                dm = Categorical(logits=ml)
                da = Categorical(logits=al)
                dc = Categorical(logits=cl)
                new_lp = dm.log_prob(c_m[:, idx]) + da.log_prob(c_a[:, idx]) + dc.log_prob(c_c[:, idx])
                ent = (dm.entropy() + da.entropy() + dc.entropy()).mean()

                ratio = torch.exp(new_lp - c_lp_old[:, idx])
                mb_adv = c_adv[:, idx]
                surr1 = ratio * mb_adv
                surr2 = torch.clamp(ratio, 1.0 - clip_eps, 1.0 + clip_eps) * mb_adv
                pg_loss = -torch.min(surr1, surr2).mean()
                vf_loss = 0.5 * F.mse_loss(vals, c_ret[:, idx])

                kl_loss = torch.tensor(0.0, device=device)
                if kl_coef > 0.0:
                    kl_m = F.kl_div(F.log_softmax(ml, dim=-1), F.softmax(bc_ml[:, idx], dim=-1), reduction="batchmean")
                    kl_a = F.kl_div(F.log_softmax(al, dim=-1), F.softmax(bc_al[:, idx], dim=-1), reduction="batchmean")
                    kl_c = F.kl_div(F.log_softmax(cl, dim=-1), F.softmax(bc_cl[:, idx], dim=-1), reduction="batchmean")
                    kl_loss = (kl_m + kl_a + kl_c) / (chunk_len * len(idx))

                loss = pg_loss + 0.5 * vf_loss - ent_coef * ent + kl_coef * kl_loss

                optimizer.zero_grad()
                loss.backward()
                nn.utils.clip_grad_norm_(model.parameters(), 0.5)
                optimizer.step()

                last_pg = float(pg_loss.item())
                last_vf = float(vf_loss.item())
                last_ent = float(ent.item())
                last_kl = float(kl_loss.item())

        # Action histograms for emergent tactics visualization
        move_hist = np.bincount(buf_m.reshape(-1), minlength=MOVE_ACTIONS).tolist()
        aim_hist = np.bincount(buf_a.reshape(-1), minlength=AIM_ACTIONS).tolist()
        combat_hist = np.bincount(buf_c.reshape(-1), minlength=COMBAT_ACTIONS).tolist()

        elapsed = time.time() - t_start
        sps = (upd * T * N) / max(0.01, elapsed)
        cum_wr = 100.0 * ep_wins / max(1, ep_count)
        cum_kd = ep_kills / max(1, ep_deaths)
        upd_wr = 100.0 * upd_wins / max(1, upd_eps) if upd_eps > 0 else cum_wr
        upd_kd = (upd_kills / max(1, upd_deaths)) if upd_eps > 0 else cum_kd
        upd_dmg = upd_dealt / max(1.0, upd_taken) if upd_eps > 0 else (ep_dealt / max(1.0, ep_taken))
        mean_ret = float(np.mean(upd_rets)) if upd_rets else (float(np.mean(ep_returns[-16:])) if ep_returns else 0.0)

        logger.log({
            "kind": "ppo",
            "phase": phase_name,
            "gen": generation,
            "step": global_step_ref[0],
            "upd": upd,
            "episodes": upd_eps,
            "win_rate": round(upd_wr, 2),
            "cum_win_rate": round(cum_wr, 2),
            "kd": round(upd_kd, 3),
            "cum_kd": round(cum_kd, 3),
            "dmg_ratio": round(upd_dmg, 3),
            "mean_ret": round(mean_ret, 3),
            "pg_loss": round(last_pg, 4),
            "vf_loss": round(last_vf, 4),
            "entropy": round(last_ent, 4),
            "kl": round(last_kl, 4),
            "sps": round(sps, 1),
            "move_hist": move_hist,
            "aim_hist": aim_hist,
            "combat_hist": combat_hist,
            "mode_stats": dict(mode_stats),
        })

        if upd == updates or upd % max(1, updates // 2) == 0:
            print(
                f"  [{phase_name}] upd {upd:2d}/{updates} | eps={ep_count:3d} win={cum_wr:4.1f}% "
                f"K/D={cum_kd:4.2f} ret={mean_ret:+5.2f} | pg={last_pg:+.3f} vf={last_vf:.3f} ent={last_ent:.2f} | {sps:.0f} sps",
                flush=True,
            )

    return {
        "episodes": ep_count,
        "win_rate": ep_wins / max(1, ep_count),
        "kd": ep_kills / max(1, ep_deaths),
        "dmg_ratio": ep_dealt / max(1.0, ep_taken),
    }


def enrich_replay_with_critic_values(replay_path: Path, model: ArenaActorCritic, device: torch.device) -> None:
    """Computes live Critic V(s) sparkline over the recorded replay frames, then strips raw obs to keep HTML compact."""
    data = json.loads(replay_path.read_text(encoding="utf-8"))
    frames = data.get("frames", [])
    model.eval()
    h = torch.zeros((1, HIDDEN_DIM), dtype=torch.float32, device=device)
    with torch.no_grad():
        for fr in frames:
            obs = fr.pop("obs", None)
            if obs is not None:
                obs_t = torch.tensor(obs, dtype=torch.float32, device=device).unsqueeze(0)
                _, _, _, val, h = model.forward_step(obs_t, h)
                fr["v"] = round(float(val.item()), 3)
            else:
                fr["v"] = 0.0
            if fr.get("resp", 0) == 1:
                h.zero_()
    replay_path.write_text(json.dumps(data, separators=(",", ":")), encoding="utf-8")


def collect_post_training_telemetry(
    repo_root: Path,
    gym_cmd: List[str],
    work_dir: Path,
    ckpt_dir: Path,
    final_policy_path: Path,
    final_model: ArenaActorCritic,
    bc_model: ArenaActorCritic,
    league: PfspLeague,
    device: torch.device,
) -> Path:
    tel_dir = work_dir / "telemetry"
    tel_dir.mkdir(parents=True, exist_ok=True)
    gen0_path = ckpt_dir / "gen_00_bc.json"

    print("\n=== Stage 4: Collecting Evaluation, Elo League Matrix, Map Heatmaps & Neural Brain Replays ===", flush=True)

    # 1. Structured eval: Gen 0 (BC) vs Final Gen
    if gen0_path.exists():
        print("  [1/4] Evaluating Gen 0 (BC) baseline across all 13 suites...", flush=True)
        subprocess.check_call(
            gym_cmd + ["--eval", str(gen0_path), "--episodes", "4", "--temp", "0.15", "--json-out", str(tel_dir / "eval_gen0.json")],
            cwd=str(repo_root),
        )
    print("  [1/4] Evaluating Final Champion across all 13 suites...", flush=True)
    subprocess.check_call(
        gym_cmd + ["--eval", str(final_policy_path), "--episodes", "6", "--temp", "0.15", "--json-out", str(tel_dir / "eval_final.json")],
        cwd=str(repo_root),
    )

    # 2. Round-robin Elo League Matrix (Scripted anchors + selected neural milestones)
    contenders = [
        "Recruit=scripted:0",
        "Regular=scripted:1",
        "Hardened=scripted:2",
        "Veteran=scripted:3",
    ]
    if gen0_path.exists():
        contenders.append(f"Gen0-BC={gen0_path}")
    # Pick up to 5 evenly-spaced snapshots from the league + always include final
    if league.slots:
        picks = []
        if len(league.slots) <= 5:
            picks = list(league.slots)
        else:
            idxs = sorted(set([0, len(league.slots) // 3, (2 * len(league.slots)) // 3, len(league.slots) - 2, len(league.slots) - 1]))
            picks = [league.slots[i] for i in idxs]
        for _, label, path in picks:
            contenders.append(f"{label}={path}")

    print(f"  [2/4] Running round-robin Elo league tournament ({len(contenders)} contenders)...", flush=True)
    subprocess.check_call(
        gym_cmd + ["--league", str(tel_dir / "league.json"), "--contenders", ",".join(contenders), "--episodes", "4"],
        cwd=str(repo_root),
    )

    # 3. Spatial Map Heatmaps (Gen 0 BC, Mid Curriculum Veteran, Final Champion)
    print("  [3/4] Capturing spatial map heatmaps (occupancy, kills, deaths) across all 3 maps...", flush=True)
    hm_targets = []
    if gen0_path.exists():
        hm_targets.append(("gen0", "Gen 0 (BC)", gen0_path))
    if len(league.slots) >= 4:
        hm_targets.append(("mid", league.slots[3][1], Path(league.slots[3][2])))
    hm_targets.append(("final", "Final Champion", final_policy_path))
    hm_manifest = []
    for key, label, ppath in hm_targets:
        out_hm = tel_dir / f"heatmap_{key}.json"
        subprocess.check_call(
            gym_cmd + ["--heatmap", str(ppath), str(out_hm), "--episodes", "4"],
            cwd=str(repo_root),
        )
        hm_manifest.append({"key": key, "label": label, "file": out_hm.name})
    (tel_dir / "heatmaps_manifest.json").write_text(json.dumps(hm_manifest), encoding="utf-8")

    # 4. Interactive 2D Replays with Live Neural Brain Telemetry + Critic V(s)
    print("  [4/4] Recording 5 interactive neural-brain replays (FFA Gen0 vs Final, Flashlight, Manhunt Hunter & Hunted)...", flush=True)
    replay_specs = [
        ("replay_ffa_final.json", final_policy_path, final_model, MODE_FFA, 1, 0, "FFA — Final Neural vs Veteran (Killhouse)", 4201),
        ("replay_flashlight_final.json", final_policy_path, final_model, MODE_FLASHLIGHT, 2, 0, "Flashlight — Final Neural vs Veteran (Yard)", 4202),
        ("replay_manhunt_hunter.json", final_policy_path, final_model, MODE_MANHUNT, 0, 1, "Manhunt (Piggy Hunter) — Final Neural (Pitch)", 4203),
        ("replay_manhunt_hunted.json", final_policy_path, final_model, MODE_MANHUNT, 1, 0, "Manhunt (Hunted Survivor) — Final Neural (Killhouse)", 4204),
    ]
    if gen0_path.exists():
        replay_specs.insert(
            0,
            ("replay_ffa_gen0.json", gen0_path, bc_model, MODE_FFA, 1, 0, "FFA — Gen 0 (BC) vs Veteran (Killhouse)", 4201),
        )

    replay_manifest = []
    for fname, ppath, mdl, mode, map_idx, is_hunter, title, seed in replay_specs:
        out_rp = tel_dir / fname
        subprocess.check_call(
            gym_cmd + [
                "--replay", str(ppath), str(out_rp),
                "--mode", str(mode),
                "--map", str(map_idx),
                "--hunter", str(is_hunter),
                "--seconds", "25",
                "--seed", str(seed),
                "--title", title,
            ],
            cwd=str(repo_root),
        )
        enrich_replay_with_critic_values(out_rp, mdl, device)
        replay_manifest.append({"file": fname, "title": title})
    (tel_dir / "replays_manifest.json").write_text(json.dumps(replay_manifest), encoding="utf-8")

    # Compile standalone interactive HTML dashboard
    import visualize
    report_path = repo_root / "tools" / "arena_rl" / "report.html"
    visualize.build_report(tel_dir, report_path)
    return report_path


def main() -> int:
    parser = argparse.ArgumentParser(description="Train OpenSandbox2D Neural Arena Bot (BC -> Curriculum PPO -> PFSP Self-Play + Telemetry)")
    parser.add_argument("--bc-episodes", type=int, default=80, help="Veteran episodes for Stage 1 BC")
    parser.add_argument("--bc-epochs", type=int, default=16, help="BC training epochs")
    parser.add_argument("--reuse-bc", action="store_true", help="Reuse existing tools/arena_rl/work/bc_demos.bin if present")
    parser.add_argument("--ppo-updates", type=int, default=10, help="PPO updates per curriculum stage")
    parser.add_argument("--sp-gens", type=int, default=5, help="Stage 3 PFSP self-play generations")
    parser.add_argument("--sp-updates", type=int, default=10, help="PPO updates per self-play generation")
    parser.add_argument("--num-envs", type=int, default=8, help="Parallel headless ArenaGym C# workers")
    parser.add_argument("--rollout-steps", type=int, default=256, help="Rollout steps per worker per PPO update")
    parser.add_argument("--ep-seconds", type=int, default=45, help="Episode duration in seconds")
    parser.add_argument("--seed", type=int, default=42)
    parser.add_argument("--skip-bc", action="store_true")
    parser.add_argument("--skip-report", action="store_true")
    parser.add_argument("--resume-json", type=str, default="")
    parser.add_argument("--out", type=str, default="")
    parser.add_argument("--device", type=str, default="cpu", choices=["cpu", "mps", "cuda"])
    args = parser.parse_args()

    random.seed(args.seed)
    np.random.seed(args.seed)
    torch.manual_seed(args.seed)

    repo_root = find_repo_root()
    gym_cmd = resolve_gym_cmd(repo_root)
    work_dir = repo_root / "tools" / "arena_rl" / "work"
    ckpt_dir = work_dir / "checkpoints"
    tel_dir = work_dir / "telemetry"
    work_dir.mkdir(parents=True, exist_ok=True)
    ckpt_dir.mkdir(parents=True, exist_ok=True)
    tel_dir.mkdir(parents=True, exist_ok=True)
    out_path = Path(args.out) if args.out else (repo_root / "content" / "data" / "arena_neural_policy.json")

    device = torch.device(args.device if (args.device != "mps" or torch.backends.mps.is_available()) else "cpu")
    num_weapons = get_trainable_weapon_count(gym_cmd, repo_root)
    print(f"OpenSandbox2D Arena RL Trainer | device={device} | envs={args.num_envs} | weapons={num_weapons}", flush=True)

    logger = TelemetryLogger(tel_dir / "metrics.jsonl")
    model = ArenaActorCritic().to(device)

    max_err = verify_csharp_parity(model, gym_cmd, repo_root, work_dir / "parity_check.json")
    print(f"PyTorch <-> C# ArenaNeuralPolicy parity check: max_abs_err = {max_err:.2e}", flush=True)
    assert max_err < 1e-4, f"PyTorch/C# forward parity mismatch: {max_err}"

    generation = 0
    if args.resume_json:
        generation = model.load_actor_from_json(args.resume_json)
        print(f"Resumed actor weights from {args.resume_json} (gen={generation})", flush=True)

    if not args.skip_bc:
        run_stage1_bc(
            model=model,
            device=device,
            gym_cmd=gym_cmd,
            repo_root=repo_root,
            work_dir=work_dir,
            logger=logger,
            bc_episodes=args.bc_episodes,
            bc_epochs=args.bc_epochs,
            reuse_bc=args.reuse_bc,
            seed=args.seed * 100 + 1,
        )
        model.export_to_json(ckpt_dir / "gen_00_bc.json", generation=0, notes="Stage 1 BC warm-start")

    bc_prior = copy.deepcopy(model).to(device)
    bc_prior.eval()
    for p in bc_prior.parameters():
        p.requires_grad_(False)

    env = VecArenaEnv(gym_cmd, repo_root, num_envs=args.num_envs)
    sampler = TaskSampler(num_weapons=num_weapons, seed=args.seed * 31 + 7)
    league = PfspLeague(ckpt_dir=ckpt_dir, seed=args.seed * 73 + 9)
    optimizer = torch.optim.Adam(model.parameters(), lr=3.0e-4, eps=1e-5)
    global_step = [0]

    try:
        print("\n=== Stage 2: Curriculum PPO vs Scripted Bots (All Modes + Flashlight + Manhunt + All Weapons) ===", flush=True)
        curriculum = [
            ("Cur-Recruit", DIFF_RECRUIT, 0.020, 0.012),
            ("Cur-Regular", DIFF_REGULAR, 0.015, 0.010),
            ("Cur-Hardened", DIFF_HARDENED, 0.010, 0.009),
            ("Cur-Veteran", DIFF_VETERAN, 0.006, 0.008),
        ]
        for stage_name, diff, kl_c, ent_c in curriculum:
            run_ppo_phase(
                phase_name=stage_name,
                generation=generation + 1,
                global_step_ref=global_step,
                model=model,
                bc_prior=bc_prior,
                optimizer=optimizer,
                env=env,
                device=device,
                logger=logger,
                updates=args.ppo_updates,
                rollout_steps=args.rollout_steps,
                chunk_len=32,
                ppo_epochs=4,
                spec_fn=lambda d=diff: sampler.sample(opp_diff=d, opp_policy_slot=-1, opp_key=f"diff_{d}", episode_seconds=args.ep_seconds),
                kl_coef=kl_c,
                ent_coef=ent_c,
            )
            generation += 1
            league.add_snapshot(model, generation=generation, label=f"Gen{generation}-{stage_name.split('-')[1][:3]}", notes=f"Stage 2 {stage_name}", env=env)

        print(f"\n=== Stage 3: PFSP Self-Play League ({args.sp_gens} generations) ===", flush=True)
        for pg in optimizer.param_groups:
            pg["lr"] = 2.0e-4

        for sp_gen in range(1, args.sp_gens + 1):
            def sp_spec():
                opp_diff, opp_slot, opp_key = league.sample_opponent()
                return sampler.sample(
                    opp_diff=opp_diff,
                    opp_policy_slot=opp_slot,
                    opp_key=opp_key,
                    episode_seconds=args.ep_seconds,
                )

            run_ppo_phase(
                phase_name=f"PFSP-Gen{sp_gen}",
                generation=generation + 1,
                global_step_ref=global_step,
                model=model,
                bc_prior=bc_prior,
                optimizer=optimizer,
                env=env,
                device=device,
                logger=logger,
                updates=args.sp_updates,
                rollout_steps=args.rollout_steps,
                chunk_len=32,
                ppo_epochs=4,
                spec_fn=sp_spec,
                on_episode_end=league.record_result,
                kl_coef=0.003,
                ent_coef=0.007,
            )
            generation += 1
            league.add_snapshot(model, generation=generation, label=f"Gen{generation}-SP{sp_gen}", notes=f"Stage 3 PFSP Gen {sp_gen}", env=env)

        notes = (
            f"Trained via BC ({args.bc_episodes} eps) -> Curriculum PPO (Recruit..Veteran) "
            f"-> {args.sp_gens} PFSP Self-Play generations across TDM, FFA, GunGame, Flashlight, "
            f"Manhunt (Hunter & Hunted), and all Arena weapons/maps."
        )
        model.export_to_json(out_path, generation=generation, notes=notes)
        torch.save(model.state_dict(), work_dir / "latest_actor_critic.pt")
        print(f"\nExported champion neural policy (gen={generation}) -> {out_path}", flush=True)
    finally:
        env.close()

    if not args.skip_report:
        report_path = collect_post_training_telemetry(
            repo_root=repo_root,
            gym_cmd=gym_cmd,
            work_dir=work_dir,
            ckpt_dir=ckpt_dir,
            final_policy_path=out_path,
            final_model=model,
            bc_model=bc_prior,
            league=league,
            device=device,
        )
        print(f"\nGenerated interactive ML Visualization Dashboard -> {report_path}", flush=True)

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
