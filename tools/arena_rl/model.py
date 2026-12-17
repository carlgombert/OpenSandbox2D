"""
Recurrent actor-critic for the Arena bots (policy layout 2).

Actor (exported to the game, matches the C# ArenaNeuralPolicy layout 2):
    obs(222) = global block (102, ending in the legal-action mask) + 4 enemy slots x 30
    every present slot -> Linear(30, 64) + tanh, max-pooled over present slots (zeros when none)
    [global, slot 0, pooled] (196) -> Linear(192) + tanh -> GRUCell(192) -> move(14), aim(7), combat(5) logits
    illegal actions (mask entry <= 0.5) get the logit MASKED_LOGIT, so they are never sampled

The memory lasts the whole match (it is not cleared when the bot respawns), so the policy can learn how each
opponent plays. Slot 0 is the enemy the aim and fire actions act on, when one is in sight.

Critic (training only, never exported):
    [GRU state h_t (128), privileged state (72)] -> 256 -> 256 -> V(s_t)

The privileged vector is global match state the deployed bot cannot see (every combatant's position,
health, weapon and line of sight, the score, the clock). Feeding it to the critic only is the
"asymmetric actor-critic" arrangement: the value estimate gets better, the policy stays honest.

Export format (content/data/arena_neural_policy.json): compact JSON with little-endian float32
base64 tensors in PyTorch row-major order and GRUCell [r, z, n] gate order.
"""

from __future__ import annotations

import base64
import json
from pathlib import Path
from typing import Optional, Tuple

import numpy as np
import torch
import torch.nn as nn
from torch.distributions import Categorical

LAYOUT = 2
GLOBAL_DIM = 102
SLOT_COUNT = 4
SLOT_DIM = 30
OBS_DIM = GLOBAL_DIM + SLOT_COUNT * SLOT_DIM
PRIV_DIM = 72
ENTITY_HIDDEN = 64
HIDDEN_DIM = 192
MOVE_ACTIONS = 14
AIM_ACTIONS = 7
COMBAT_ACTIONS = 5
HEAD_SIZES = (MOVE_ACTIONS, AIM_ACTIONS, COMBAT_ACTIONS)
MASK_OFFSET = 76
MASK_SLICES = (
    slice(MASK_OFFSET, MASK_OFFSET + MOVE_ACTIONS),
    slice(MASK_OFFSET + MOVE_ACTIONS, MASK_OFFSET + MOVE_ACTIONS + AIM_ACTIONS),
    slice(MASK_OFFSET + MOVE_ACTIONS + AIM_ACTIONS, MASK_OFFSET + MOVE_ACTIONS + AIM_ACTIONS + COMBAT_ACTIONS),
)
MASKED_LOGIT = -1e9
TRUNK_IN = GLOBAL_DIM + SLOT_DIM + ENTITY_HIDDEN
SLOT0_VISIBLE = GLOBAL_DIM + 1


def legal_masks(obs: torch.Tensor) -> Tuple[torch.Tensor, torch.Tensor, torch.Tensor]:
    """Boolean legal-action masks (move, aim, combat) read from the observation, as the C# policy reads them."""
    return tuple(obs[..., sl] > 0.5 for sl in MASK_SLICES)  # type: ignore[return-value]


def _tensor_to_b64(t: torch.Tensor) -> str:
    arr = t.detach().cpu().contiguous().to(torch.float32).numpy().astype("<f4", copy=False)
    return base64.b64encode(arr.tobytes()).decode("ascii")


def _b64_to_tensor(s: str, shape: Tuple[int, ...]) -> torch.Tensor:
    raw = base64.b64decode(s)
    arr = np.frombuffer(raw, dtype="<f4").copy().reshape(shape)
    return torch.from_numpy(arr)


class ArenaActorCritic(nn.Module):
    def __init__(self) -> None:
        super().__init__()
        self.ent = nn.Linear(SLOT_DIM, ENTITY_HIDDEN)
        self.enc = nn.Linear(TRUNK_IN, HIDDEN_DIM)
        self.gru = nn.GRUCell(HIDDEN_DIM, HIDDEN_DIM)
        self.move_head = nn.Linear(HIDDEN_DIM, MOVE_ACTIONS)
        self.aim_head = nn.Linear(HIDDEN_DIM, AIM_ACTIONS)
        self.combat_head = nn.Linear(HIDDEN_DIM, COMBAT_ACTIONS)
        self.critic = nn.Sequential(
            nn.Linear(HIDDEN_DIM + PRIV_DIM, 256),
            nn.Tanh(),
            nn.Linear(256, 256),
            nn.Tanh(),
            nn.Linear(256, 1),
        )
        self._init_weights()

    def _init_weights(self) -> None:
        for lin in (self.ent, self.enc):
            nn.init.orthogonal_(lin.weight, gain=np.sqrt(2.0))
            nn.init.zeros_(lin.bias)
        for name, param in self.gru.named_parameters():
            if "weight" in name:
                nn.init.orthogonal_(param, gain=1.0)
            elif "bias" in name:
                nn.init.zeros_(param)
        for head in (self.move_head, self.aim_head, self.combat_head):
            nn.init.orthogonal_(head.weight, gain=0.05)
            nn.init.zeros_(head.bias)
        for i, layer in enumerate(m for m in self.critic if isinstance(m, nn.Linear)):
            nn.init.orthogonal_(layer.weight, gain=1.0 if i == 2 else np.sqrt(2.0))
            nn.init.zeros_(layer.bias)

    # ----------------------------------------------------------------------------------------------
    # Actor
    # ----------------------------------------------------------------------------------------------

    def actor_parameters(self):
        for m in (self.ent, self.enc, self.gru, self.move_head, self.aim_head, self.combat_head):
            yield from m.parameters()

    def encode(self, obs: torch.Tensor) -> torch.Tensor:
        """Observation [..., OBS_DIM] -> GRU input [..., HIDDEN_DIM] (entity encoder, max-pool, trunk)."""
        glob = obs[..., :GLOBAL_DIM]
        slots = obs[..., GLOBAL_DIM:].reshape(*obs.shape[:-1], SLOT_COUNT, SLOT_DIM)
        present = slots[..., 0] > 0.5                                     # [..., K]
        u = torch.tanh(self.ent(slots))                                   # [..., K, 64]
        u = u.masked_fill(~present.unsqueeze(-1), float("-inf"))
        pooled = u.max(dim=-2).values
        pooled = torch.where(present.any(-1, keepdim=True), pooled, torch.zeros_like(pooled))
        return torch.tanh(self.enc(torch.cat([glob, slots[..., 0, :], pooled], dim=-1)))

    def heads(self, h: torch.Tensor, obs: Optional[torch.Tensor] = None) -> Tuple[torch.Tensor, torch.Tensor, torch.Tensor]:
        """Logits of the three heads; with the observation, illegal actions are masked."""
        out = (self.move_head(h), self.aim_head(h), self.combat_head(h))
        if obs is None:
            return out
        return tuple(torch.where(m, lg, torch.full_like(lg, MASKED_LOGIT)) for lg, m in zip(out, legal_masks(obs)))  # type: ignore[return-value]

    def actor_step(self, obs: torch.Tensor, h: torch.Tensor):
        """One recurrent step. obs [B, OBS_DIM], h [B, H] -> (masked move, aim, combat logits, h_next)."""
        h_next = self.gru(self.encode(obs), h)
        ml, al, cl = self.heads(h_next, obs)
        return ml, al, cl, h_next

    def unroll(self, obs_seq: torch.Tensor, h0: torch.Tensor, keep: Optional[torch.Tensor] = None) -> torch.Tensor:
        """
        Runs the GRU over a time chunk and returns every hidden state.
        obs_seq [T, B, OBS_DIM], h0 [B, H], keep [T, B] (1 = keep hidden, 0 = reset to zero before step t).
        Returns h_all [T, B, H], where h_all[t] is the state after reading obs_seq[t].
        """
        x_seq = self.encode(obs_seq)
        h = h0
        hs = []
        for t in range(obs_seq.shape[0]):
            if keep is not None:
                h = h * keep[t].unsqueeze(-1)
            h = self.gru(x_seq[t], h)
            hs.append(h)
        return torch.stack(hs, dim=0)

    @torch.no_grad()
    def sample(self, obs: torch.Tensor, h: torch.Tensor, temperature: float = 1.0):
        """Samples (move, aim, combat) and returns them with the joint log-prob (at temperature 1) and h_next."""
        ml, al, cl, h_next = self.actor_step(obs, h)
        inv_t = 1.0 / max(1e-3, temperature)
        acts = [Categorical(logits=lg * inv_t).sample() for lg in (ml, al, cl)]
        logp = sum(Categorical(logits=lg).log_prob(a) for lg, a in zip((ml, al, cl), acts))
        return acts[0], acts[1], acts[2], logp, h_next

    # ----------------------------------------------------------------------------------------------
    # Critic
    # ----------------------------------------------------------------------------------------------

    def value(self, h: torch.Tensor, priv: torch.Tensor) -> torch.Tensor:
        """V(s_t) from the actor's GRU state after reading obs_t and the privileged state at t."""
        return self.critic(torch.cat([h, priv], dim=-1)).squeeze(-1)

    # ----------------------------------------------------------------------------------------------
    # Export / import (actor only)
    # ----------------------------------------------------------------------------------------------

    def export_to_json(self, path: str | Path, generation: int, notes: str = "") -> None:
        out = Path(path)
        out.parent.mkdir(parents=True, exist_ok=True)
        payload = {
            "version": 2,
            "layout": LAYOUT,
            "generation": int(generation),
            "obsDim": OBS_DIM,
            "hiddenDim": HIDDEN_DIM,
            "notes": notes,
            "entW": _tensor_to_b64(self.ent.weight),
            "entB": _tensor_to_b64(self.ent.bias),
            "encW": _tensor_to_b64(self.enc.weight),
            "encB": _tensor_to_b64(self.enc.bias),
            "gruIhW": _tensor_to_b64(self.gru.weight_ih),
            "gruIhB": _tensor_to_b64(self.gru.bias_ih),
            "gruHhW": _tensor_to_b64(self.gru.weight_hh),
            "gruHhB": _tensor_to_b64(self.gru.bias_hh),
            "moveW": _tensor_to_b64(self.move_head.weight),
            "moveB": _tensor_to_b64(self.move_head.bias),
            "aimW": _tensor_to_b64(self.aim_head.weight),
            "aimB": _tensor_to_b64(self.aim_head.bias),
            "combatW": _tensor_to_b64(self.combat_head.weight),
            "combatB": _tensor_to_b64(self.combat_head.bias),
        }
        tmp = out.with_suffix(out.suffix + ".tmp")
        tmp.write_text(json.dumps(payload, separators=(",", ":")), encoding="utf-8")
        tmp.replace(out)

    def load_actor_from_json(self, path: str | Path) -> int:
        data = json.loads(Path(path).read_text(encoding="utf-8"))
        if (int(data.get("layout", 1)) != LAYOUT or int(data.get("obsDim", -1)) != OBS_DIM
                or int(data.get("hiddenDim", -1)) != HIDDEN_DIM):
            raise ValueError(f"{path}: layout/obsDim/hiddenDim {data.get('layout', 1)}/{data.get('obsDim')}/{data.get('hiddenDim')} "
                             f"!= {LAYOUT}/{OBS_DIM}/{HIDDEN_DIM}")
        H = HIDDEN_DIM
        with torch.no_grad():
            self.ent.weight.copy_(_b64_to_tensor(data["entW"], (ENTITY_HIDDEN, SLOT_DIM)))
            self.ent.bias.copy_(_b64_to_tensor(data["entB"], (ENTITY_HIDDEN,)))
            self.enc.weight.copy_(_b64_to_tensor(data["encW"], (H, TRUNK_IN)))
            self.enc.bias.copy_(_b64_to_tensor(data["encB"], (H,)))
            self.gru.weight_ih.copy_(_b64_to_tensor(data["gruIhW"], (3 * H, H)))
            self.gru.bias_ih.copy_(_b64_to_tensor(data["gruIhB"], (3 * H,)))
            self.gru.weight_hh.copy_(_b64_to_tensor(data["gruHhW"], (3 * H, H)))
            self.gru.bias_hh.copy_(_b64_to_tensor(data["gruHhB"], (3 * H,)))
            self.move_head.weight.copy_(_b64_to_tensor(data["moveW"], (MOVE_ACTIONS, H)))
            self.move_head.bias.copy_(_b64_to_tensor(data["moveB"], (MOVE_ACTIONS,)))
            self.aim_head.weight.copy_(_b64_to_tensor(data["aimW"], (AIM_ACTIONS, H)))
            self.aim_head.bias.copy_(_b64_to_tensor(data["aimB"], (AIM_ACTIONS,)))
            self.combat_head.weight.copy_(_b64_to_tensor(data["combatW"], (COMBAT_ACTIONS, H)))
            self.combat_head.bias.copy_(_b64_to_tensor(data["combatB"], (COMBAT_ACTIONS,)))
        return int(data.get("generation", 0))
