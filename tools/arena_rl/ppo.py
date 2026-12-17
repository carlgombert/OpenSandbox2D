"""
Recurrent PPO with an asymmetric (privileged) critic.

One call to `train_phase` runs rollouts of T steps in N parallel matches and, after each rollout,
K epochs of minibatch updates on chunks of `chunk_len` consecutive steps. Details that matter:

* Terminated vs truncated. When a match ends under the game's rules the episode is terminal and its
  return stops there. When the safety time budget cuts an episode (truncation) the state was not
  terminal, so the reward of that last step is bootstrapped with gamma * V(final state).
* Per-task reward scaling. Rewards are divided by a running standard deviation of the discounted
  return, kept separately for every task, so sparse tasks (Manhunt) and dense tasks (free-for-all)
  produce advantages of similar size.
* Hidden-state refresh. The GRU state stored at the start of each training chunk was produced by the
  network that collected the data. Before every epoch the whole rollout is re-read with the current
  network and the chunk start states are replaced, so they are never stale.
* Critic warm-up. With value_only=True the policy is frozen and only the critic learns (its input, the
  GRU state, is detached), so PPO does not start from advantages computed by a random value function.
* Match-long memory. The GRU state is reset when a match ends, not when the bot respawns, so the policy
  can carry what it learned about its opponents from one life (or Manhunt round) to the next.
* Action masks. Illegal actions are masked inside the model (their logit is -1e9), so they get no
  probability, no entropy bonus and no gradient.
* BC anchor. Optionally a KL(pi_BC || pi) penalty on the move and aim heads keeps early RL close to the
  imitation policy. The combat head is free because the imitation policy is weakest there. The BC prior
  runs its own GRU over the rollout, so its action distribution is computed from its own memory.
"""

from __future__ import annotations

import time
from collections import defaultdict
from dataclasses import dataclass, field
from typing import Callable, Dict, List, Optional

import numpy as np
import torch
import torch.nn as nn
import torch.nn.functional as F
from torch.distributions import Categorical

from env import VecArenaEnv
from model import COMBAT_ACTIONS, HIDDEN_DIM, MOVE_ACTIONS, OBS_DIM, PRIV_DIM, AIM_ACTIONS, ArenaActorCritic


@dataclass
class PPOConfig:
    rollout_steps: int = 512
    chunk_len: int = 128
    epochs: int = 4
    minibatches: int = 4
    gamma: float = 0.99  # 10 decisions per second: a horizon of about 10 s
    gae_lambda: float = 0.95
    clip_eps: float = 0.2
    vf_coef: float = 0.5
    max_grad_norm: float = 0.5
    target_kl: float = 0.03
    reward_clip: float = 10.0


class RunningMeanStd:
    """Running mean/variance (Chan et al. parallel update)."""

    def __init__(self) -> None:
        self.mean = 0.0
        self.var = 1.0
        self.count = 1e-4

    def update(self, x: np.ndarray) -> None:
        if x.size == 0:
            return
        b_mean, b_var, b_count = float(x.mean()), float(x.var()), x.size
        delta = b_mean - self.mean
        tot = self.count + b_count
        self.mean += delta * b_count / tot
        m2 = self.var * self.count + b_var * b_count + delta * delta * self.count * b_count / tot
        self.var = m2 / tot
        self.count = tot


class TaskRewardScaler:
    """Divides rewards by the running std of the discounted return, one statistic per task."""

    def __init__(self, num_envs: int, gamma: float, clip: float) -> None:
        self.gamma = gamma
        self.clip = clip
        self.ret = np.zeros(num_envs, dtype=np.float64)
        self.stats: Dict[str, RunningMeanStd] = defaultdict(RunningMeanStd)

    def reset_env(self, i: int) -> None:
        self.ret[i] = 0.0

    def scale(self, rew: np.ndarray, tasks: List[str]) -> np.ndarray:
        self.ret = self.ret * self.gamma + rew
        by_task: Dict[str, List[int]] = defaultdict(list)
        for i, t in enumerate(tasks):
            by_task[t].append(i)
        out = np.empty_like(rew, dtype=np.float32)
        for t, idx in by_task.items():
            st = self.stats[t]
            st.update(self.ret[idx])
            out[idx] = np.clip(rew[idx] / np.sqrt(st.var + 1e-8), -self.clip, self.clip)
        return out

    def state(self) -> dict:
        return {k: round(float(np.sqrt(v.var)), 4) for k, v in self.stats.items()}


@dataclass
class Agent:
    """A trainable policy with its optimiser, reward scaler and per-environment recurrent state."""

    name: str
    model: ArenaActorCritic
    optimizer: torch.optim.Optimizer
    scaler: TaskRewardScaler
    bc_prior: Optional[ArenaActorCritic] = None
    steps: int = 0
    updates: int = 0
    episodes: int = 0
    totals: Dict[str, float] = field(default_factory=lambda: defaultdict(float))


@dataclass
class Schedule:
    lr: float
    ent_coef: float
    kl_coef: float


def _hist(x: np.ndarray, n: int) -> List[int]:
    return np.bincount(x.reshape(-1), minlength=n).tolist()


def train_phase(
    agent: Agent,
    env: VecArenaEnv,
    spec_fn: Callable,
    total_steps: int,
    cfg: PPOConfig,
    schedule_fn: Callable[[Agent], Schedule],
    device: torch.device,
    log: Callable[[dict], None],
    phase: str,
    generation: int,
    on_episode_end: Optional[Callable] = None,
    stop_flag: Optional[Callable[[], bool]] = None,
    value_only: bool = False,
    progress: Optional[Callable[[str], None]] = None,
) -> dict:
    """Runs PPO updates for `total_steps` environment steps and returns phase statistics."""
    model = agent.model
    N, T, L = env.num_envs, cfg.rollout_steps, cfg.chunk_len
    assert T % L == 0
    n_chunks_t = T // L

    obs_np, priv_np, _, _ = env.reset_all(spec_fn)
    for i in range(N):
        agent.scaler.reset_env(i)
    h = torch.zeros((N, HIDDEN_DIM), device=device)
    h_prior = torch.zeros((N, HIDDEN_DIM), device=device)
    keep = np.ones(N, dtype=np.float32)
    raw_ret = np.zeros(N, dtype=np.float64)

    phase_eps = phase_wins = phase_kills = phase_deaths = 0
    phase_dealt = phase_taken = 0.0
    t0 = time.time()
    steps_done = 0

    while steps_done < total_steps:
        if stop_flag is not None and stop_flag():
            break
        sched = schedule_fn(agent)
        for g in agent.optimizer.param_groups:
            g["lr"] = sched.lr

        b_obs = np.empty((T, N, OBS_DIM), dtype=np.float32)
        b_priv = np.empty((T, N, PRIV_DIM), dtype=np.float32)
        b_keep = np.empty((T, N), dtype=np.float32)
        b_m = np.empty((T, N), dtype=np.int64)
        b_a = np.empty((T, N), dtype=np.int64)
        b_c = np.empty((T, N), dtype=np.int64)
        b_logp = np.empty((T, N), dtype=np.float32)
        b_val = np.empty((T, N), dtype=np.float32)
        b_rew = np.empty((T, N), dtype=np.float32)
        b_done = np.empty((T, N), dtype=np.float32)

        u_eps = u_wins = u_kills = u_deaths = 0
        u_dealt = u_taken = 0.0
        u_rets: List[float] = []
        task_stats: Dict[str, List[int]] = defaultdict(lambda: [0, 0, 0, 0])  # wins, eps, kills, deaths
        truncations = 0

        model.eval()
        h_start = h * torch.from_numpy(keep).to(device).unsqueeze(-1)
        h_prior_start = h_prior.clone()

        with torch.no_grad():
            for t in range(T):
                b_obs[t] = obs_np
                b_priv[t] = priv_np
                b_keep[t] = keep
                h = h * torch.from_numpy(keep).to(device).unsqueeze(-1)

                obs_t = torch.from_numpy(obs_np).to(device)
                ml, al, cl, h_next = model.actor_step(obs_t, h)
                dists = [Categorical(logits=x) for x in (ml, al, cl)]
                acts = [d.sample() for d in dists]
                logp = sum(d.log_prob(a) for d, a in zip(dists, acts))
                val = model.value(h_next, torch.from_numpy(priv_np).to(device))

                m_np, a_np, c_np = (x.cpu().numpy() for x in acts)
                b_m[t], b_a[t], b_c[t] = m_np, a_np, c_np
                b_logp[t] = logp.cpu().numpy()
                b_val[t] = val.cpu().numpy()

                vs = env.step(m_np, a_np, c_np)
                tasks = [inf["spec"].task if inf["spec"] is not None else "" for inf in vs.infos]
                rew = agent.scaler.scale(vs.reward, tasks)
                raw_ret += vs.reward

                done = vs.terminated | vs.truncated
                for i in np.nonzero(vs.truncated)[0]:
                    # Bootstrap the cut-off episode from the value of its final state.
                    fo = torch.from_numpy(vs.final_obs[i]).to(device).unsqueeze(0)
                    fp = torch.from_numpy(vs.final_priv[i]).to(device).unsqueeze(0)
                    _, _, _, hf = model.actor_step(fo, h_next[i : i + 1])
                    rew[i] += cfg.gamma * float(model.value(hf, fp).item())
                    truncations += 1
                b_rew[t] = rew
                b_done[t] = done.astype(np.float32)

                keep = (~done).astype(np.float32)
                for i in np.nonzero(done)[0]:
                    info = vs.infos[i]
                    spec = info["spec"]
                    won = bool(info["won"]) and bool(vs.terminated[i])
                    u_eps += 1
                    u_wins += int(won)
                    u_kills += info["kills"]
                    u_deaths += info["deaths"]
                    u_dealt += info["dmg_dealt"]
                    u_taken += info["dmg_taken"]
                    u_rets.append(float(raw_ret[i]))
                    raw_ret[i] = 0.0
                    agent.scaler.reset_env(i)
                    if spec is not None:
                        ts = task_stats[spec.task]
                        ts[0] += int(won)
                        ts[1] += 1
                        ts[2] += info["kills"]
                        ts[3] += info["deaths"]
                        if on_episode_end is not None and vs.terminated[i]:
                            on_episode_end(spec, won)

                h = h_next
                obs_np, priv_np = vs.obs, vs.priv

            # Value of the state after the rollout, for the GAE bootstrap
            h_boot = h * torch.from_numpy(keep).to(device).unsqueeze(-1)
            _, _, _, hb = model.actor_step(torch.from_numpy(obs_np).to(device), h_boot)
            next_val = model.value(hb, torch.from_numpy(priv_np).to(device)).cpu().numpy()

        # Generalised advantage estimation
        adv = np.zeros((T, N), dtype=np.float32)
        last = np.zeros(N, dtype=np.float32)
        for t in reversed(range(T)):
            nonterminal = 1.0 - b_done[t]
            nv = next_val if t == T - 1 else b_val[t + 1]
            delta = b_rew[t] + cfg.gamma * nv * nonterminal - b_val[t]
            last = delta + cfg.gamma * cfg.gae_lambda * nonterminal * last
            adv[t] = last
        ret = adv + b_val
        adv = (adv - adv.mean()) / (adv.std() + 1e-8)

        # Tensors [T, N, ...]
        t_obs = torch.from_numpy(b_obs).to(device)
        t_priv = torch.from_numpy(b_priv).to(device)
        t_keep = torch.from_numpy(b_keep).to(device)
        t_m = torch.from_numpy(b_m).to(device)
        t_a = torch.from_numpy(b_a).to(device)
        t_c = torch.from_numpy(b_c).to(device)
        t_logp = torch.from_numpy(b_logp).to(device)
        t_adv = torch.from_numpy(adv).to(device)
        t_ret = torch.from_numpy(ret).to(device)

        # BC prior action distributions, from the prior's own recurrent state over the rollout
        use_kl = agent.bc_prior is not None and sched.kl_coef > 0.0 and not value_only
        with torch.no_grad():
            hp_all = agent.bc_prior.unroll(t_obs, h_prior_start, t_keep) if agent.bc_prior is not None and not value_only else None
            if hp_all is not None:
                h_prior = hp_all[-1].clone()
                if use_kl:
                    p_ml, p_al, _ = agent.bc_prior.heads(hp_all, t_obs)
                    p_logp_m = F.log_softmax(p_ml, -1)
                    p_logp_a = F.log_softmax(p_al, -1)
            del hp_all

        def chunked(x: torch.Tensor) -> torch.Tensor:
            # [T, N, ...] -> [L, n_chunks_t * N, ...] with chunk index = (time chunk, env)
            rest = x.shape[2:]
            y = x.reshape(n_chunks_t, L, N, *rest).transpose(0, 1)
            return y.reshape(L, n_chunks_t * N, *rest)

        c_obs, c_priv, c_keep = chunked(t_obs), chunked(t_priv), chunked(t_keep)
        c_m, c_a, c_c = chunked(t_m), chunked(t_a), chunked(t_c)
        c_logp, c_adv, c_ret = chunked(t_logp), chunked(t_adv), chunked(t_ret)
        if use_kl:
            c_plm, c_pla = chunked(p_logp_m), chunked(p_logp_a)

        total_chunks = n_chunks_t * N
        mb_size = max(1, total_chunks // cfg.minibatches)
        stats = defaultdict(list)
        model.train()
        stop_early = False

        for epoch in range(cfg.epochs):
            # Refresh chunk start states with the current network (no stale hidden states)
            with torch.no_grad():
                h_all = model.unroll(t_obs, h_start, t_keep)
                starts = [h_start] + [h_all[k * L - 1] for k in range(1, n_chunks_t)]
                c_h0 = torch.stack(starts, 0).reshape(total_chunks, HIDDEN_DIM)
                del h_all

            perm = torch.randperm(total_chunks, device=device)
            for s in range(0, total_chunks, mb_size):
                idx = perm[s : s + mb_size]
                if value_only:
                    with torch.no_grad():
                        hs = model.unroll(c_obs[:, idx], c_h0[idx], c_keep[:, idx])
                        ml, al, cl = model.heads(hs, c_obs[:, idx])
                else:
                    hs = model.unroll(c_obs[:, idx], c_h0[idx], c_keep[:, idx])
                    ml, al, cl = model.heads(hs, c_obs[:, idx])
                values = model.value(hs, c_priv[:, idx])

                dm, da, dc = Categorical(logits=ml), Categorical(logits=al), Categorical(logits=cl)
                new_logp = dm.log_prob(c_m[:, idx]) + da.log_prob(c_a[:, idx]) + dc.log_prob(c_c[:, idx])
                ent_m, ent_a, ent_c = dm.entropy().mean(), da.entropy().mean(), dc.entropy().mean()
                entropy = ent_m + ent_a + ent_c

                log_ratio = new_logp - c_logp[:, idx]
                ratio = torch.exp(log_ratio)
                mb_adv = c_adv[:, idx]
                pg_loss = -torch.min(ratio * mb_adv, torch.clamp(ratio, 1 - cfg.clip_eps, 1 + cfg.clip_eps) * mb_adv).mean()
                vf_loss = 0.5 * (values - c_ret[:, idx]).pow(2).mean()

                kl_bc = torch.zeros((), device=device)
                if use_kl:
                    # KL(pi_BC || pi) per decision step, averaged over steps, move + aim heads only
                    lm, la = F.log_softmax(ml, -1), F.log_softmax(al, -1)
                    pm, pa = c_plm[:, idx], c_pla[:, idx]
                    kl_bc = ((pm.exp() * (pm - lm)).sum(-1) + (pa.exp() * (pa - la)).sum(-1)).mean()

                if value_only:
                    loss = cfg.vf_coef * vf_loss
                else:
                    loss = pg_loss + cfg.vf_coef * vf_loss - sched.ent_coef * entropy + sched.kl_coef * kl_bc
                agent.optimizer.zero_grad(set_to_none=True)
                loss.backward()
                grad_norm = nn.utils.clip_grad_norm_(model.parameters(), cfg.max_grad_norm)
                agent.optimizer.step()

                with torch.no_grad():
                    approx_kl = ((ratio - 1) - log_ratio).mean().item()
                    clipfrac = ((ratio - 1).abs() > cfg.clip_eps).float().mean().item()
                stats["pg"].append(pg_loss.item())
                stats["vf"].append(vf_loss.item())
                stats["ent"].append(entropy.item())
                stats["ent_move"].append(ent_m.item())
                stats["ent_aim"].append(ent_a.item())
                stats["ent_combat"].append(ent_c.item())
                stats["kl_bc"].append(kl_bc.item())
                stats["approx_kl"].append(approx_kl)
                stats["clipfrac"].append(clipfrac)
                stats["grad_norm"].append(float(grad_norm))
                if approx_kl > 1.5 * cfg.target_kl:
                    stop_early = True
                    break
            stats["epochs_run"].append(epoch + 1)
            if stop_early:
                break

        with torch.no_grad():
            var_ret = float(np.var(ret))
            explained_var = float(1.0 - np.var(ret - b_val) / var_ret) if var_ret > 1e-8 else 0.0

        steps = T * N
        steps_done += steps
        if not value_only:
            agent.steps += steps
            agent.updates += 1
        agent.episodes += u_eps
        phase_eps += u_eps
        phase_wins += u_wins
        phase_kills += u_kills
        phase_deaths += u_deaths
        phase_dealt += u_dealt
        phase_taken += u_taken

        elapsed = time.time() - t0
        sps = steps_done / max(1e-6, elapsed)
        rec = {
            "kind": "ppo",
            "agent": agent.name,
            "phase": phase,
            "value_only": value_only,
            "gen": generation,
            "step": agent.steps,
            "upd": agent.updates,
            "episodes": u_eps,
            "win_rate": round(100.0 * u_wins / u_eps, 2) if u_eps else None,
            "cum_win_rate": round(100.0 * phase_wins / max(1, phase_eps), 2),
            "kd": round(u_kills / max(1, u_deaths), 3) if u_eps else None,
            "cum_kd": round(phase_kills / max(1, phase_deaths), 3),
            "dmg_ratio": round(u_dealt / max(1.0, u_taken), 3) if u_eps else None,
            "mean_ret": round(float(np.mean(u_rets)), 3) if u_rets else None,
            "truncations": truncations,
            "pg_loss": round(float(np.mean(stats["pg"])), 5),
            "vf_loss": round(float(np.mean(stats["vf"])), 5),
            "entropy": round(float(np.mean(stats["ent"])), 4),
            "entropy_heads": [round(float(np.mean(stats[k])), 4) for k in ("ent_move", "ent_aim", "ent_combat")],
            "kl": round(float(np.mean(stats["kl_bc"])), 5),
            "approx_kl": round(float(np.mean(stats["approx_kl"])), 5),
            "clipfrac": round(float(np.mean(stats["clipfrac"])), 4),
            "grad_norm": round(float(np.mean(stats["grad_norm"])), 4),
            "epochs_run": int(stats["epochs_run"][-1]),
            "explained_var": round(explained_var, 4),
            "lr": sched.lr,
            "ent_coef": round(sched.ent_coef, 5),
            "kl_coef": round(sched.kl_coef, 5),
            "sps": round(sps, 1),
            "move_hist": _hist(b_m, MOVE_ACTIONS),
            "aim_hist": _hist(b_a, AIM_ACTIONS),
            "combat_hist": _hist(b_c, COMBAT_ACTIONS),
            "mode_stats": {k: v for k, v in task_stats.items()},
            "reward_scale": agent.scaler.state(),
        }
        log(rec)
        if progress is not None and (agent.updates % 10 == 0 or value_only or steps_done >= total_steps):
            progress(
                f"    [{agent.name} {phase}] {steps_done:,}/{total_steps:,} steps | win {rec['cum_win_rate']}% "
                f"K/D {rec['cum_kd']} | ent {rec['entropy']:.3f} kl {rec['kl']:.4f} ev {rec['explained_var']:.2f} | {sps:.0f} steps/s"
            )

    return {
        "episodes": phase_eps,
        "win_rate": phase_wins / max(1, phase_eps),
        "kd": phase_kills / max(1, phase_deaths),
        "dmg_ratio": phase_dealt / max(1.0, phase_taken),
        "steps": steps_done,
        "seconds": time.time() - t0,
    }
