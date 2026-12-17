"""
Training task distribution with adaptive (difficulty-weighted) sampling.

A task is a kind of match: a mode, a lobby size, a weapon constraint and, in Manhunt, a role. Every
task has a base weight (its share of training when all tasks are equally hard) and a running estimate
of how well the learner does in it. Tasks the learner is losing are sampled more often.

Win rates are not comparable across tasks (an average player wins a 4-bot free-for-all 25% of the time
but a team match 50% of the time), so each finished episode is scored relative to chance:

    s = min(1, won / (2 * chance))

s averages 0.5 at parity with the lobby and 1.0 when the learner wins at least twice as often as an
average player. The sampler keeps an exponential moving average m_k of s per task and samples task k with
probability proportional to

    base_k * (floor + 1 - m_k)

so a task the learner never wins gets (floor + 1) / floor times the weight of a mastered one.

Manhunt tasks are not adapted: with bots, the round outcome is decided by the role rather than by one
bot's play (the four hunted almost always kill the single melee hunter: a scripted Veteran wins about 2%
of matches as the hunter and 100% as one of the hunted). Their win rate would read as "never solved" and
"always solved" and pull the sampling weights to the extremes, so they keep the weight of an average task.
"""

from __future__ import annotations

import random
from dataclasses import dataclass
from typing import Callable, Dict, List, Tuple

from env import (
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
)

ALL_RULES = [RULE_STANDARD, RULE_PISTOLS, RULE_SNIPERS, RULE_SHOTGUNS, RULE_KNIVES_CROSSBOW, RULE_RPG]


@dataclass(frozen=True)
class Task:
    name: str
    base_weight: float
    # (rng, num_weapons) -> (mode, bot_count, weapon_rule, forced_weapon_idx, learner_is_hunter)
    build: Callable[[random.Random, int], Tuple[int, int, int, int, bool]]
    adaptive: bool = True


def _ffa_or_tdm(rng: random.Random) -> Tuple[int, int]:
    return (MODE_FFA, 4) if rng.random() < 0.65 else (MODE_TDM, 6)


def _rule_task(rule: int):
    def build(rng: random.Random, nw: int):
        mode, bots = _ffa_or_tdm(rng)
        return mode, bots, rule, -1, False
    return build


def _flashlight(rng: random.Random, nw: int):
    if rng.random() < 0.35:
        return MODE_FLASHLIGHT, 4, rng.choice(ALL_RULES), -1, False
    return MODE_FLASHLIGHT, 4, RULE_STANDARD, rng.randrange(nw), False


TASKS: List[Task] = [
    Task("ffa_weapon", 0.14, lambda rng, nw: (MODE_FFA, 4, RULE_STANDARD, rng.randrange(nw), False)),
    Task("tdm_weapon", 0.12, lambda rng, nw: (MODE_TDM, 6, RULE_STANDARD, rng.randrange(nw), False)),
    Task("gungame", 0.12, lambda rng, nw: (MODE_GUNGAME, 4, RULE_STANDARD, -1, False)),
    Task("flashlight", 0.16, _flashlight),
    Task("manhunt_hunter", 0.10, lambda rng, nw: (MODE_MANHUNT, 5, RULE_STANDARD, -1, True), adaptive=False),
    Task("manhunt_hunted", 0.10, lambda rng, nw: (MODE_MANHUNT, 5, RULE_STANDARD, -1, False), adaptive=False),
    Task("rule_pistols", 0.052, _rule_task(RULE_PISTOLS)),
    Task("rule_snipers", 0.052, _rule_task(RULE_SNIPERS)),
    Task("rule_shotguns", 0.052, _rule_task(RULE_SHOTGUNS)),
    Task("rule_knives_crossbow", 0.052, _rule_task(RULE_KNIVES_CROSSBOW)),
    Task("rule_rpg", 0.052, _rule_task(RULE_RPG)),
]
TASK_NAMES = [t.name for t in TASKS]


def chance_win(mode: int, bot_count: int) -> float:
    """Probability that an average player wins this match: 1/players in free-for-all modes, 1/2 in team modes."""
    if mode in (MODE_TDM, MODE_MANHUNT):
        return 0.5
    return 1.0 / max(2, bot_count)


def relative_score(won: bool, chance: float) -> float:
    return min(1.0, (1.0 if won else 0.0) / (2.0 * chance))


class TaskSampler:
    def __init__(
        self,
        num_weapons: int,
        seed: int,
        match_seconds: int,
        adaptive: bool = True,
        floor: float = 0.5,
        ema_alpha: float = 0.03,
        num_maps: int = 3,
    ) -> None:
        self.num_weapons = num_weapons
        self.rng = random.Random(seed)
        self.match_seconds = match_seconds
        self.adaptive = adaptive
        self.floor = floor
        self.ema_alpha = ema_alpha
        self.num_maps = num_maps
        self.ema: Dict[str, float] = {t.name: 0.5 for t in TASKS}
        self.episodes: Dict[str, int] = {t.name: 0 for t in TASKS}

    def weights(self) -> Dict[str, float]:
        raw = {}
        for t in TASKS:
            difficulty = 1.0 - self.ema[t.name] if self.adaptive and t.adaptive else 0.5
            raw[t.name] = t.base_weight * (self.floor + difficulty)
        z = sum(raw.values())
        return {k: v / z for k, v in raw.items()}

    def sample(
        self,
        opp_diff: int,
        opp_policy_slot: int = -1,
        opp_key: str = "scripted",
        expert_labels: bool = False,
        neural_temp: float = 0.40,
    ) -> EpisodeSpec:
        w = self.weights()
        task = self.rng.choices(TASKS, weights=[w[t.name] for t in TASKS], k=1)[0]
        mode, bots, rule, forced, hunter = task.build(self.rng, self.num_weapons)
        return EpisodeSpec(
            seed=self.rng.randint(1, 2_000_000_000),
            mode=mode,
            map_idx=self.rng.randrange(self.num_maps),
            weapon_rule=rule,
            learner_is_hunter=hunter,
            bot_count=bots,
            opp_diff=opp_diff,
            opp_policy_slot=opp_policy_slot,
            match_seconds=self.match_seconds,
            forced_weapon_idx=forced,
            expert_labels=expert_labels,
            neural_temp=neural_temp,
            task=task.name,
            opp_key=opp_key,
            chance=chance_win(mode, bots),
        )

    def record(self, spec: EpisodeSpec, won: bool) -> None:
        if spec.task not in self.ema:
            return
        s = relative_score(won, spec.chance)
        self.ema[spec.task] += self.ema_alpha * (s - self.ema[spec.task])
        self.episodes[spec.task] += 1

    def state(self) -> dict:
        return {
            "weights": {k: round(v, 4) for k, v in self.weights().items()},
            "relative_score_ema": {k: round(v, 4) for k, v in self.ema.items()},
            "episodes": dict(self.episodes),
        }
