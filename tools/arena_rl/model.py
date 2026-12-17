"""
Recurrent actor-critic for the Arena bots.

Actor (exported to the game, matches the C# ArenaNeuralPolicy):
    obs(84) -> Linear(128) + tanh -> GRUCell(128) -> move(11), aim(7), combat(5) logits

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

OBS_DIM = 84
PRIV_DIM = 72
HIDDEN_DIM = 128
MOVE_ACTIONS = 11
AIM_ACTIONS = 7
COMBAT_ACTIONS = 5
HEAD_SIZES = (MOVE_ACTIONS, AIM_ACTIONS, COMBAT_ACTIONS)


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
        self.enc = nn.Linear(OBS_DIM, HIDDEN_DIM)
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
        nn.init.orthogonal_(self.enc.weight, gain=np.sqrt(2.0))
        nn.init.zeros_(self.enc.bias)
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
        for m in (self.enc, self.gru, self.move_head, self.aim_head, self.combat_head):
            yield from m.parameters()

    def heads(self, h: torch.Tensor) -> Tuple[torch.Tensor, torch.Tensor, torch.Tensor]:
        return self.move_head(h), self.aim_head(h), self.combat_head(h)

    def actor_step(self, obs: torch.Tensor, h: torch.Tensor):
        """One recurrent step. obs [B, OBS_DIM], h [B, H] -> (move, aim, combat logits, h_next)."""
        h_next = self.gru(torch.tanh(self.enc(obs)), h)
        ml, al, cl = self.heads(h_next)
        return ml, al, cl, h_next

    def unroll(self, obs_seq: torch.Tensor, h0: torch.Tensor, keep: Optional[torch.Tensor] = None) -> torch.Tensor:
        """
        Runs the GRU over a time chunk and returns every hidden state.
        obs_seq [T, B, OBS_DIM], h0 [B, H], keep [T, B] (1 = keep hidden, 0 = reset to zero before step t).
        Returns h_all [T, B, H], where h_all[t] is the state after reading obs_seq[t].
        """
        x_seq = torch.tanh(self.enc(obs_seq))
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
            "version": 1,
            "generation": int(generation),
            "obsDim": OBS_DIM,
            "hiddenDim": HIDDEN_DIM,
            "notes": notes,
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
        if int(data.get("obsDim", -1)) != OBS_DIM or int(data.get("hiddenDim", -1)) != HIDDEN_DIM:
            raise ValueError(f"{path}: obsDim/hiddenDim {data.get('obsDim')}/{data.get('hiddenDim')} != {OBS_DIM}/{HIDDEN_DIM}")
        H = HIDDEN_DIM
        with torch.no_grad():
            self.enc.weight.copy_(_b64_to_tensor(data["encW"], (H, OBS_DIM)))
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
