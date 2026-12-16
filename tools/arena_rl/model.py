"""
PyTorch Actor-Critic recurrent policy matching OpenSandbox2D's pure-C# ArenaNeuralPolicy bit-for-bit.

Architecture:
    Obs(72) -> Linear(128) + Tanh -> GRUCell(128) -> Move(11) + Aim(7) + Combat(5) [+ Value(1) for PPO]

Export format (content/data/arena_neural_policy.json):
    Compact JSON with little-endian float32 base64-encoded tensors in exact PyTorch row-major
    and GRUCell [r, z, n] gate order.
"""

from __future__ import annotations

import base64
import json
from pathlib import Path
from typing import Tuple

import numpy as np
import torch
import torch.nn as nn
from torch.distributions import Categorical

OBS_DIM = 72
HIDDEN_DIM = 128
MOVE_ACTIONS = 11
AIM_ACTIONS = 7
COMBAT_ACTIONS = 5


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
        # Critic head (used only during PPO training; not exported to C# runtime JSON)
        self.value_head = nn.Sequential(
            nn.Linear(HIDDEN_DIM, 64),
            nn.Tanh(),
            nn.Linear(64, 1),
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
        nn.init.orthogonal_(self.value_head[0].weight, gain=np.sqrt(2.0))
        nn.init.zeros_(self.value_head[0].bias)
        nn.init.orthogonal_(self.value_head[2].weight, gain=1.0)
        nn.init.zeros_(self.value_head[2].bias)

    def forward_step(
        self, obs: torch.Tensor, h: torch.Tensor
    ) -> Tuple[torch.Tensor, torch.Tensor, torch.Tensor, torch.Tensor, torch.Tensor]:
        """Single recurrent step. obs: [B, 72], h: [B, 128]."""
        x = torch.tanh(self.enc(obs))
        h_next = self.gru(x, h)
        move_logits = self.move_head(h_next)
        aim_logits = self.aim_head(h_next)
        combat_logits = self.combat_head(h_next)
        value = self.value_head(h_next).squeeze(-1)
        return move_logits, aim_logits, combat_logits, value, h_next

    def forward_sequence(
        self,
        obs_seq: torch.Tensor,
        h0: torch.Tensor,
        reset_mask: torch.Tensor | None = None,
    ) -> Tuple[torch.Tensor, torch.Tensor, torch.Tensor, torch.Tensor, torch.Tensor]:
        """
        Unrolls over a time chunk.
        obs_seq: [T, B, 72]
        h0: [B, 128]
        reset_mask: optional [T, B] float tensor (1.0 = keep hidden, 0.0 = reset before step t)
        """
        T, B, _ = obs_seq.shape
        x_seq = torch.tanh(self.enc(obs_seq))  # [T, B, 128]
        h = h0
        hs = []
        for t in range(T):
            if reset_mask is not None:
                h = h * reset_mask[t].unsqueeze(-1)
            h = self.gru(x_seq[t], h)
            hs.append(h)
        h_all = torch.stack(hs, dim=0)  # [T, B, 128]
        move_logits = self.move_head(h_all)
        aim_logits = self.aim_head(h_all)
        combat_logits = self.combat_head(h_all)
        values = self.value_head(h_all).squeeze(-1)
        return move_logits, aim_logits, combat_logits, values, h

    @torch.no_grad()
    def act(
        self, obs: torch.Tensor, h: torch.Tensor, deterministic: bool = False
    ) -> Tuple[torch.Tensor, torch.Tensor, torch.Tensor, torch.Tensor, torch.Tensor, torch.Tensor]:
        """Returns (move, aim, combat, log_prob, value, h_next)."""
        m_logits, a_logits, c_logits, value, h_next = self.forward_step(obs, h)
        dm = Categorical(logits=m_logits)
        da = Categorical(logits=a_logits)
        dc = Categorical(logits=c_logits)
        if deterministic:
            m = m_logits.argmax(dim=-1)
            a = a_logits.argmax(dim=-1)
            c = c_logits.argmax(dim=-1)
        else:
            m = dm.sample()
            a = da.sample()
            c = dc.sample()
        log_prob = dm.log_prob(m) + da.log_prob(a) + dc.log_prob(c)
        return m, a, c, log_prob, value, h_next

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
        out.write_text(json.dumps(payload, separators=(",", ":")), encoding="utf-8")

    def load_actor_from_json(self, path: str | Path) -> int:
        data = json.loads(Path(path).read_text(encoding="utf-8"))
        with torch.no_grad():
            self.enc.weight.copy_(_b64_to_tensor(data["encW"], (HIDDEN_DIM, OBS_DIM)))
            self.enc.bias.copy_(_b64_to_tensor(data["encB"], (HIDDEN_DIM,)))
            self.gru.weight_ih.copy_(_b64_to_tensor(data["gruIhW"], (3 * HIDDEN_DIM, HIDDEN_DIM)))
            self.gru.bias_ih.copy_(_b64_to_tensor(data["gruIhB"], (3 * HIDDEN_DIM,)))
            self.gru.weight_hh.copy_(_b64_to_tensor(data["gruHhW"], (3 * HIDDEN_DIM, HIDDEN_DIM)))
            self.gru.bias_hh.copy_(_b64_to_tensor(data["gruHhB"], (3 * HIDDEN_DIM,)))
            self.move_head.weight.copy_(_b64_to_tensor(data["moveW"], (MOVE_ACTIONS, HIDDEN_DIM)))
            self.move_head.bias.copy_(_b64_to_tensor(data["moveB"], (MOVE_ACTIONS,)))
            self.aim_head.weight.copy_(_b64_to_tensor(data["aimW"], (AIM_ACTIONS, HIDDEN_DIM)))
            self.aim_head.bias.copy_(_b64_to_tensor(data["aimB"], (AIM_ACTIONS,)))
            self.combat_head.weight.copy_(_b64_to_tensor(data["combatW"], (COMBAT_ACTIONS, HIDDEN_DIM)))
            self.combat_head.bias.copy_(_b64_to_tensor(data["combatB"], (COMBAT_ACTIONS,)))
        return int(data.get("generation", 0))
