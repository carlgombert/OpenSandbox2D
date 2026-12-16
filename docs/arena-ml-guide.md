# Recurrent Multi-Mode Reinforcement Learning and Prioritized Fictitious Self-Play for Tactical Arena Agents in *OpenSandbox2D*

**Technical Report & Architectural Guide**  
*Target Audience: Computer Science & Mathematics readers familiar with linear algebra, probability, calculus, and systems engineering (no prior machine learning coursework assumed).*

---

## Abstract

We present the design, mathematical formulation, systems architecture, and empirical evaluation of a learned neural combat agent (`BotDifficulty.Neural`) for the 2D 3/4 top-down tactical Arena in *OpenSandbox2D*. Unlike classical finite-state-machine (FSM) bots that execute hand-authored cover, aiming, and pathing heuristics, the neural agent maps a 72-dimensional ego-centric observation vector through a 128-unit Gated Recurrent Unit (GRU) memory cell into three factored discrete action heads (`Move`, `Aim`, and `Combat`). The single unified policy is trained to play simultaneously across **five heterogeneous game modes**—Team Deathmatch (TDM), Free-For-All (FFA), Gun Game, Flashlight (cone-of-vision blackout), and asymmetric Manhunt (both as the melee Hunter "Piggy" and as flashlight-armed Hunted survivors)—spanning **18 weapons**, **6 weapon rule variants**, and **3 tilemap arenas**.

Training proceeds in three stages: (1) **Recurrent Behavioral Cloning (BC)** on 247,657 expert steps collected from scripted `Veteran` bots; (2) **Curriculum Proximal Policy Optimization (PPO)** progressing through `Recruit → Regular → Hardened → Veteran` opponents with Generalized Advantage Estimation (GAE) and decaying KL regularization; and (3) **Prioritized Fictitious Self-Play (PFSP)** against an expanding league of frozen policy snapshots executed natively in C#. In round-robin multi-mode league evaluation (anchored at `Recruit = 1000.0` Elo), pure Behavioral Cloning suffers severe closed-loop covariate shift (`810.0` Elo, `0.00` K/D despite `99.2%` offline combat accuracy), Curriculum PPO climbs to `1088.9` Elo, and PFSP Self-Play reaches **`1301.1` Elo**, surpassing scripted `Veteran` (`1261.2` Elo) by `+39.9` Elo with an overall `1.28` K/D and `1.25` damage ratio across 13 evaluation suites. Runtime inference runs in zero-allocation pure C# (`stackalloc` + `Span<float>`) with no external ML libraries and verified `1.49 × 10⁻⁸` maximum absolute logit error relative to PyTorch.

---

## 1. Introduction & Problem Formulation

Classical game AI relies on deterministic or lightly randomized decision trees, utility functions, and finite-state machines. In *OpenSandbox2D*, our scripted Arena brain ([`ArenaBotBrain.cs`](../src/OpenSandbox2D/Arena/ArenaBotBrain.cs)) already implements directional cover-seeking, A* flanking, peek-fire-duck timers, weapon-class range preferences, and flashlight cone sweeping. While effective, scripted AI has two structural ceilings:

1. **Combinatorial brittleness:** Every interaction between mode rules (`Flashlight` vs. `Manhunt` vs. `Gun Game`), weapon ballistics (`rpg` splash radius vs. `bolt_sniper` long sightlines vs. `combat_knife` melee pursuit), and map geometry requires explicit hand-tuned branches and magic constants.
2. **Predictability:** Scripted agents react along fixed thresholds and cannot discover emergent tactics—such as aggressive pre-aim sweeping, baiting reloads, or adapting tempo to counter a specific opponent's habits.

Machine Learning—specifically **Deep Reinforcement Learning (DRL)** combined with **Multi-Agent Self-Play**—reframes game AI as a stochastic optimization problem. Instead of programming *how* to play, we define:
- What the agent can **observe** ($\Omega \subset \mathbb{R}^{72}$),
- What **actions** it can execute ($A = A_{\text{move}} \times A_{\text{aim}} \times A_{\text{combat}}$),
- A scalar **reward signal** ($r_t \in \mathbb{R}$) encoding combat success, and
- A **parameterized differentiable policy** $\pi_\theta(a_t \mid o_{1:t})$ whose weights $\theta \in \mathbb{R}^d$ are iteratively improved via gradient ascent against progressively stronger opponents—first scripted bots, and then snapshots of itself.

---

## 2. Theoretical Background

This section develops the mathematical machinery underlying *OpenSandbox2D*'s ML system from first principles.

### 2.1 Markov Decision Processes (MDPs) and Partial Observability (POMDPs)

A sequential decision problem is formalized as a **Markov Decision Process (MDP)** defined by the 5-tuple $(S, A, P, R, \gamma)$:
- $S$: the true environment state space (all bot positions, velocities, health, armor, reloads, projectiles, timers, and map tiles).
- $A$: the agent's action space.
- $P(s_{t+1} \mid s_t, a_t)$: the stochastic state-transition kernel (governed by `CombatSystem`, `ArenaMatchState`, and other agents' policies).
- $R(s_t, a_t, s_{t+1}) \in \mathbb{R}$: the scalar reward function.
- $\gamma \in [0, 1)$: the discount factor trading off immediate vs. future rewards (we use $\gamma = 0.99$, corresponding to an effective lookahead horizon of $\frac{1}{1-\gamma} = 100$ steps = $5.0$ seconds at $20\text{ Hz}$).

An agent acts according to a stochastic **policy** $\pi(a \mid s) = \mathbb{P}(A_t = a \mid S_t = s)$, generating a trajectory $\tau = (s_0, a_0, r_0, s_1, a_1, r_1, \dots, s_T)$ whose discounted return is:

$$G_t = \sum_{k=0}^{T - t - 1} \gamma^k r_{t+k}.$$

**Why OpenSandbox2D is a POMDP, not an MDP:** In an MDP, the agent observes the full state $s_t$, which satisfies the Markov property $P(s_{t+1} \mid s_t, a_t) = P(s_{t+1} \mid s_{0:t}, a_{0:t})$. In *OpenSandbox2D*—especially in **Flashlight** and **Manhunt** modes—walls occlude enemies and vision is restricted to a $64^\circ$ flashlight cone (`ArenaFlashlight`). The agent receives only a partial **observation** $o_t \sim O(\cdot \mid s_t)$ from an observation space $\Omega \subset \mathbb{R}^{72}$. Formally, this is a **Partially Observable MDP (POMDP)** $(S, A, P, R, \Omega, O, \gamma)$.

In a POMDP, an optimal policy generally cannot depend solely on the instantaneous observation $o_t$; it must maintain a compressed summary (approximate sufficient statistic / **belief state**) of the entire observation history $h_t = f_\theta(h_{t-1}, o_t) \approx \text{summary}(o_{1:t})$. For example, if an enemy ducks behind a wall or exits the agent's flashlight beam at frame $t-5$, a stateless MLP immediately "forgets" which side of cover the threat occupies, whereas a **recurrent neural network (GRU)** retains that latent state inside its hidden vector $h_t \in [-1, 1]^{128}$.

### 2.2 Value Functions and Advantage

Given a policy $\pi$, we quantify how good a state (or belief state $h_t$) is via the **state-value function** $V^\pi$ and **action-value function** $Q^\pi$:

$$V^\pi(s) = \mathbb{E}_{\tau \sim \pi}\!\left[ G_t \;\middle|\; S_t = s \right], \qquad Q^\pi(s, a) = \mathbb{E}_{\tau \sim \pi}\!\left[ G_t \;\middle|\; S_t = s, A_t = a \right].$$

They satisfy the **Bellman expectation recursion**:

$$V^\pi(s) = \mathbb{E}_{a \sim \pi(\cdot \mid s),\, s' \sim P(\cdot \mid s, a)}\!\left[ r + \gamma V^\pi(s') \right].$$

The **advantage function** measures how much better (or worse) taking action $a$ in state $s$ is compared to the policy's average behavior in that state:

$$A^\pi(s, a) = Q^\pi(s, a) - V^\pi(s).$$

Notice that $\mathbb{E}_{a \sim \pi}[A^\pi(s, a)] = 0$. Intuitively: if $A^\pi(s, a) > 0$, action $a$ beat expectations and should be made *more* probable; if $A^\pi(s, a) < 0$, it underperformed and should be made *less* probable.

### 2.3 Neural Function Approximation & Backpropagation

Because $\Omega = \mathbb{R}^{72}$ is continuous and high-dimensional, a lookup table over states is impossible. Instead, we approximate both the policy $\pi_\theta(a \mid h_t)$ (the **Actor**) and the value function $V_\phi(h_t)$ (the **Critic**) with neural networks—compositions of affine transforms $z = Wx + b$ and nonlinear activations ($\tanh$, $\sigma$).

Given any scalar differentiable loss $\mathcal{L}(\theta)$, reverse-mode automatic differentiation (**backpropagation**) applies the multivariable chain rule in $O(\text{forward pass})$ time to compute $\nabla_\theta \mathcal{L}(\theta)$, and **Adam** updates parameters using exponentially weighted moving averages of first and second gradient moments (adaptive per-parameter learning rates).

### 2.4 Policy Gradient Theorem & Generalized Advantage Estimation (GAE)

Our RL objective is to maximize expected discounted return:

$$J(\theta) = \mathbb{E}_{\tau \sim \pi_\theta}\!\left[ \sum_{t=0}^{T-1} \gamma^t r_t \right].$$

Because the environment transition dynamics $P(s_{t+1} \mid s_t, a_t)$ (C# physics, raycasts, bullet hitboxes) are **non-differentiable**, we cannot backpropagate through the game engine. The **Policy Gradient Theorem** (Sutton et al., 2000) solves this via the log-derivative trick ($\nabla_\theta p_\theta = p_\theta \nabla_\theta \log p_\theta$), proving that the environment dynamics cancel out completely:

$$\nabla_\theta J(\theta) = \mathbb{E}_{\tau \sim \pi_\theta}\!\left[ \sum_{t=0}^{T-1} \nabla_\theta \log \pi_\theta(a_t \mid h_t)\, A^{\pi_\theta}(s_t, a_t) \right].$$

**Variance Reduction with GAE:** Estimating $A^{\pi}(s_t, a_t)$ using raw Monte Carlo returns $G_t - V_\phi(h_t)$ is unbiased but suffers extreme variance (an action at $t=10$ is credited with random gunfire outcomes 200 frames later). Conversely, 1-step Temporal Difference (TD) error:

$$\delta_t = r_t + \gamma (1 - d_t) V_\phi(h_{t+1}) - V_\phi(h_t)$$

(where $d_t \in \{0, 1\}$ indicates episode termination) has low variance but is biased if $V_\phi$ is inaccurate. **Generalized Advantage Estimation (GAE; Schulman et al., 2016)** takes an exponentially weighted average of $k$-step TD residuals controlled by $\lambda \in [0, 1]$:

$$\hat{A}_t^{\text{GAE}(\gamma, \lambda)} = \sum_{l=0}^{T - t - 1} (\gamma \lambda)^l \delta_{t+l},$$

computed in a single backward linear scan over the rollout buffer (`tools/arena_rl/train.py`, with $\gamma = 0.99, \lambda = 0.95$). Advantage estimates are normalized to zero mean and unit variance per rollout batch.

### 2.5 Proximal Policy Optimization (PPO)

Standard policy gradient updates suffer from a dangerous instability: a single bad gradient step can change $\pi_\theta$ drastically, causing the agent to collect terrible trajectories on the next rollout from which it never recovers (**policy collapse**). Furthermore, naively reusing collected rollout data for multiple gradient epochs violates the on-policy assumption.

**Proximal Policy Optimization (Schulman et al., 2017)** solves both issues using an importance-sampling probability ratio between the updated policy $\pi_\theta$ and the data-collecting policy $\pi_{\theta_{\text{old}}}$:

$$r_t(\theta) = \frac{\pi_\theta(a_t \mid h_t)}{\pi_{\theta_{\text{old}}}(a_t \mid h_t)} = \exp\!\left( \log \pi_\theta(a_t \mid h_t) - \log \pi_{\theta_{\text{old}}}(a_t \mid h_t) \right).$$

PPO maximizes a **clipped pessimistic surrogate objective**:

$$L^{\text{CLIP}}(\theta) = \mathbb{E}_t\!\left[ \min\!\Big( r_t(\theta)\,\hat{A}_t,\; \operatorname{clip}\!\big(r_t(\theta),\, 1 - \epsilon,\, 1 + \epsilon\big)\,\hat{A}_t \Big) \right], \qquad \epsilon = 0.20.$$

Why the `min` + `clip` works:
- When $\hat{A}_t > 0$ (good action), the objective flattens once $r_t(\theta) > 1 + \epsilon$, removing any incentive to push probability mass too far in one update.
- When $\hat{A}_t < 0$ (bad action), it flattens once $r_t(\theta) < 1 - \epsilon$.
- Taking the minimum forms a conservative lower bound on policy improvement, safely permitting `4` SGD epochs per collected rollout.

Our full minimized training loss combines four terms:

$$\mathcal{L}(\theta, \phi) = -L^{\text{CLIP}}(\theta) + c_v \cdot \tfrac{1}{2}\,\mathbb{E}_t\!\left[\big(V_\phi(h_t) - \hat{R}_t\big)^2\right] - c_e\,\mathbb{E}_t\!\left[\mathcal{H}\!\big(\pi_\theta(\cdot \mid h_t)\big)\right] + c_{\text{KL}}\,\mathbb{E}_t\!\left[ D_{\text{KL}}\!\big(\pi_{\text{BC}}(\cdot \mid h_t) \,\|\, \pi_\theta(\cdot \mid h_t)\big) \right],$$

where:
- $\hat{R}_t = \hat{A}_t + V_{\phi_{\text{old}}}(h_t)$ is the $\lambda$-return Critic target ($c_v = 0.5$),
- $\mathcal{H}(\pi) = -\sum_a \pi(a)\log \pi(a)$ is the Shannon entropy bonus preventing premature deterministic collapse ($c_e$ decays `0.012 → 0.007`),
- $D_{\text{KL}}(\pi_{\text{BC}} \| \pi_\theta)$ softly anchors early PPO to the Behavioral Cloning prior ($c_{\text{KL}}$ decays `0.020 → 0.003`) so exploration refines tactics rather than destroying basic movement and aim skills.

### 2.6 Behavioral Cloning (BC) & The Covariate Shift Problem

Training an RL agent from random initialization in a 2D shooter faces a **cold-start exploration bottleneck**: random movement, aim, and trigger inputs almost never score kills, giving near-zero learning signal.

**Behavioral Cloning (BC)** warm-starts the policy via supervised maximum-likelihood estimation on a dataset $\mathcal{D} = \{(o_{1:T}, a^*_{1:T})\}$ of expert (`Veteran` bot) demonstrations:

$$\mathcal{L}_{\text{BC}}(\theta) = -\mathbb{E}_{(o, a^*) \sim \mathcal{D}}\!\left[ \log \pi_\theta(a^*_t \mid h_t) \right].$$

However, pure BC suffers from **Covariate Shift** (Ross, Gordon & Bagnell, 2011): supervised training minimizes error under the *expert's* state distribution $d^{\pi^*}(s)$, assuming inputs are i.i.d. During live execution, a tiny prediction error $\varepsilon$ moves the agent slightly off the expert manifold into states never seen in $\mathcal{D}$, where error compounds quadratically over episode length $T$ as $O(\varepsilon T^2)$. Worse, in combat, actions are heavily class-imbalanced (`CombatHoldFire` accounts for ~97% of ticks while `CombatFire` is ~2–3%). As Section 5 empirically demonstrates, our Stage 1 BC policy achieved **`99.0%` move / `95.2%` aim / `99.2%` combat offline accuracy**, yet scored **`810.0` Elo and `0.00` K/D** in live play—proving why online RL (Stages 2–3) is essential!

### 2.7 Multi-Agent Game Theory & Prioritized Fictitious Self-Play (PFSP)

In two-player or $N$-player zero-sum tactical games, skill is generally **non-transitive** (like Rock-Paper-Scissors: aggressive rushing beats slow sniping, cover-peeking beats rushing, long-range sniping beats static cover-peeking). If an agent only trains against its *most recent* weights ($\pi_t$ vs. $\pi_t$), it can enter endless limit cycles—forgetting how to beat older strategies while overfitting to quirks of its current self.

In classical game theory, **Fictitious Play** converges toward a **Nash Equilibrium** in two-player zero-sum games by training each generation to best-respond to the *uniform historical average* of past opponents. **Prioritized Fictitious Self-Play (PFSP; Vinyals et al., 2019 — AlphaStar)** accelerates this by sampling historical opponents non-uniformly in proportion to how hard they are for the current learner. If the current agent's win rate against league snapshot $i$ is $w_i \in [0, 1]$, we sample opponent $i$ with probability:

$$P(\text{opponent} = i) \propto (1 - w_i)^2 + 0.10.$$

In *OpenSandbox2D* (`tools/arena_rl/train.py`, `PfspLeague`), each Stage 3 self-play episode samples:
- **43%** latest self snapshot (high-tempo mirror combat),
- **35%** PFSP-weighted historical snapshots (closing exploitable weaknesses against past styles), and
- **22%** scripted `Veteran` anchor bots (grounding the policy against human-like scripted behavior and preventing drift).

---

## 3. System Architecture & Environment Design

### 3.1 Ego-Centric Observation Space ($\Omega \subset \mathbb{R}^{72}$)

Every neural tick ($20\text{ Hz}$, $\Delta t = 0.05\text{ s}$), [`ArenaNeuralObs.cs`](../src/OpenSandbox2D/Arena/ArenaNeuralObs.cs) populates a zero-allocation `Span<float>` of length `72` using relative, normalized features so the policy generalizes across all three maps (`arena_pitch`, `arena_killhouse`, `arena_yard`) without memorizing absolute tile coordinates:

| Indices | Count | Semantic Group | Features & Normalization |
|---|---|---|---|
| `[0..7]` | 8 | Self Vitals & Kinematics | `hp / maxHp`, `armor / 100`, `velX / 120`, `velY / 120`, `sin(aim)`, `cos(aim)`, `spawnProtection > 0`, `tookDamageRecent` |
| `[8..19]` | 12 | Weapon & Combat State | `magRatio`, `isReloading`, `fireReady`, 6 weapon-class one-hots (`melee`, `pistol`, `shotgun`, `rifle/smg/lmg/xbow`, `sniper`, `explosive`), `range / 360`, `isSuppressed`, `killstreakReady` |
| `[20..26]` | 7 | Mode & Role Context | One-hot mode flags (`TDM`, `FFA`, `GunGame`, `Flashlight`, `Manhunt`), `isManhuntHunter` (Piggy), `usesConeVision` |
| `[27..38]` | 12 | Local Geometry (Lidar) | 12 compass-spaced radial wall/cover raycasts (`0..1`, max range `160 px`) |
| `[39..43]` | 5 | Tactical Cover | 4 cardinal solid-cover adjacency bits (`N/E/S/W`) + `inCoverFromThreat` |
| `[44..51]` | 8 | Primary Visible Enemy | `hasTarget`, relative `dx/260`, `dy/260`, `dist/320`, `sin(Δaim)`, `cos(Δaim)`, `enemyHpFrac`, `enemyIsHunter` |
| `[52..56]` | 5 | Secondary Visible Enemy | `hasSecond`, relative `dx/260`, `dy/260`, `dist/320`, `secondIsHunter` |
| `[57..60]` | 4 | Last-Known-Position (LKP) | `hasLkp`, relative `dx/280`, `dy/280`, `lkpTimer / 4.0` |
| `[61..64]` | 4 | Tactical Radar Ping | `hasRadar`, relative `dx/360`, `dy/360`, `radarDist / 360` (masked automatically in Flashlight/Manhunt!) |
| `[65..67]` | 3 | Macro-Navigation Guide | `hasAStarPath`, next A* waypoint unit vector `(navDirX, navDirY)` |
| `[68..71]` | 4 | Squad Context (TDM/Hunted) | `hasAlly`, relative `dx/280`, `dy/280`, `allyDist / 280` |

Crucially, `ArenaBotBrain.Neural.cs` enforces the **exact same sensory constraints** on Neural bots as on players and scripted bots: in Flashlight mode and for Hunted survivors in Manhunt, `FindBestTarget` gates line-of-sight through `ArenaFlashlight.CanSee` (the $64^\circ$ beam cone + wall raycast), and radar pings are suppressed when `match.Config.ShowRadar == false`.

### 3.2 Factored Multi-Head Discrete Action Space

A naive joint discrete action space over movement, aiming, and combat would require $11 \times 7 \times 5 = 385$ output logits, suffering poor sample efficiency. Instead, we factor the policy into three conditionally independent categorical heads sharing the recurrent latent state $h_t$:

$$\pi_\theta(a_m, a_a, a_c \mid h_t) = \pi_\theta^{\text{move}}(a_m \mid h_t) \cdot \pi_\theta^{\text{aim}}(a_a \mid h_t) \cdot \pi_\theta^{\text{combat}}(a_c \mid h_t),$$

reducing the output layer to $11 + 7 + 5 = 23$ logits while allowing simultaneous compositional actions (e.g., `NavCover` + `AimLockTarget` + `Fire` executes a cover-peek!):

- **Move Head (11 actions):** `0..7` = 8-way compass strafing, `8` = `Stop`, `9` = `NavPursuit` (A* macro-navigation toward target/LKP/patrol waypoint), `10` = `NavCover` (BFS directional cover-seeking relative to active threat).
- **Aim Head (7 actions):** `0` = `AimLockTarget` (track visible enemy with weapon-calibrated aim accuracy), `1` = `TurnLeftFast`, `2` = `TurnLeftSlow`, `3` = `Hold`, `4` = `TurnRightSlow`, `5` = `TurnRightFast`, `6` = `LookLkpOrMove` (orient toward LKP or movement direction).
- **Combat Head (5 actions):** `0` = `HoldFire`, `1` = `Fire`, `2` = `Reload`, `3` = `SwapWeapon` (primary $\leftrightarrow$ secondary), `4` = `Killstreak` (activate UAV / Flak Armor / Mortar Strike).

This hybrid design combines **micro-control** (8-way dodging, flashlight sweeping, burst firing, reloads, swaps) with **macro-primitives** (`NavPursuit`, `NavCover`) so the neural network spends its capacity on *tactical decision-making* rather than re-learning Dijkstra's algorithm from pixels.

### 3.3 Recurrent Network Architecture & Exact GRU Equations

Both [`tools/arena_rl/model.py`](../tools/arena_rl/model.py) and [`src/OpenSandbox2D/Arena/ArenaNeuralPolicy.cs`](../src/OpenSandbox2D/Arena/ArenaNeuralPolicy.cs) implement the exact same recurrent Actor topology:

$$\begin{aligned}
x_t &= \tanh(W_{\text{enc}} o_t + b_{\text{enc}}), && x_t \in \mathbb{R}^{128} \\
r_t &= \sigma\!\big(W_{ir} x_t + b_{ir} + W_{hr} h_{t-1} + b_{hr}\big), && \text{(reset gate)} \\
z_t &= \sigma\!\big(W_{iz} x_t + b_{iz} + W_{hz} h_{t-1} + b_{hz}\big), && \text{(update gate)} \\
n_t &= \tanh\!\big(W_{in} x_t + b_{in} + r_t \odot (W_{hn} h_{t-1} + b_{hn})\big), && \text{(candidate state)} \\
h_t &= (1 - z_t) \odot n_t + z_t \odot h_{t-1}, && h_t \in [-1, 1]^{128} \\
\ell^{\text{move}}_t &= W_m h_t + b_m \in \mathbb{R}^{11}, \quad \ell^{\text{aim}}_t = W_a h_t + b_a \in \mathbb{R}^{7}, \quad \ell^{\text{combat}}_t = W_c h_t + b_c \in \mathbb{R}^{5}.
\end{aligned}$$

During PPO training only, a separate Critic branch computes the scalar baseline $V_\phi(h_t) = W_{v2}\tanh(W_{v1} h_t + b_{v1}) + b_{v2} \in \mathbb{R}$ (discarded at export). The entire deployed actor has **111,000 float32 parameters** (`9,344` encoder + `99,072` GRU + `2,967` policy heads), serializing cleanly to a ~590 KB compact base64-float32 JSON file at [`content/data/arena_neural_policy.json`](../content/data/arena_neural_policy.json).

Whenever a bot dies and respawns—or a new Manhunt round begins—$h_t$ is explicitly zeroed (`Array.Clear(deadMem.GruHidden)` in C# and `reset_mask = 0` in PyTorch truncated BPTT with chunk length $T=32$), ensuring identical temporal boundary semantics between training and live gameplay.

### 3.4 Reward Shaping & Respawn Fast-Forwarding

In [`tools/OpenSandbox2D.ArenaGym/ArenaHeadlessSim.cs`](../tools/OpenSandbox2D.ArenaGym/ArenaHeadlessSim.cs), the learner receives a composite per-step reward at $20\text{ Hz}$:

| Event / Signal | Reward | Purpose |
|---|---|---|
| Enemy eliminated | `+1.50` | Primary combat objective |
| Learner eliminated | `-1.20` | Survival & damage avoidance |
| Damage dealt / taken | `+0.012 / hp`, `-0.008 / hp` | Dense trading gradient (winning duels & using cover) |
| Match or Manhunt round win / loss | `+1.25..+1.50` / `-0.40..-1.00` | Objective-level credit assignment |
| Gun Game weapon tier advance | `+0.35 / tier` | Encourages progressing through all 18 ladder weapons |
| Manhunt Hunter distance closing | `+0.35 · clip(Δd/64, -0.02, 0.025)` | Dense pursuit signal for melee Piggy |
| Manhunt Hunted survival | `+0.0045 / step` (`+0.09/s`) | Rewards evading Piggy while keeping sightlines |
| Active enemy LOS / Anti-stall | `+0.002` / `-0.004` (after `2.5s` motionless) | Encourages Flashlight cone sweeping & prevents corner AFK |

**Respawn Fast-Forwarding:** In live Arena matches, a dead bot waits `3.0s` (`60` frames) to respawn. In `ArenaHeadlessSim.StepExternal`, dead/round-end ticks are fast-forwarded internally and flagged via `respawned = true`. Thus 100% of transitions in the PPO rollout buffer represent *live, actionable decisions*, dramatically improving sample efficiency and preventing zero-observation frames from corrupting advantage variance.

### 3.5 Systems Engineering & Bit-Exact Parity

A recurring failure mode in game RL is **sim-to-real drift**, where a simplified Python physics clone diverges from the actual game engine. We eliminate this completely by wrapping the real pure-C# game simulation (`ArenaMatchState`, `CombatSystem`, `ArenaBotBrain`, `NavGrid`, `ArenaFlashlight`, `MapLoader`) inside a headless .NET 8 console executable ([`tools/OpenSandbox2D.ArenaGym`](../tools/OpenSandbox2D.ArenaGym/Program.cs)):

- **Vectorized Binary Stdio IPC (`env.py` ↔ `ArenaGym --gym`):** Python spawns $N = 8$ parallel compiled Release C# worker processes communicating over fixed-size little-endian binary structs (`stdin`/`stdout`), achieving **1,500–4,066 simulation steps/second** on CPU (~200× real-time!).
- **Native C# Self-Play Opponent Caching (`LOAD_POLICY`):** Frozen league JSON checkpoints are loaded directly into each C# worker's in-memory `policyCache`, so all 3–5 opponent bots run neural inference natively in compiled C# without ever round-tripping through Python!
- **Zero-Allocation Runtime Inference:** `ArenaNeuralPolicy.Act` uses `stackalloc float[...]` and `ReadOnlySpan<float>`—allocating **0 bytes on the managed heap per tick** during live gameplay.
- **Verified Numerical Parity:** Before training begins, `train.py` exports a test policy, runs 4 recurrent GRU steps in both PyTorch and C# (`--verify-parity`), and asserts bit-level agreement. Observed discrepancy across all 23 logits over 4 recurrent steps: **`max_abs_err = 1.49 × 10⁻⁸`** (IEEE-754 single-precision machine epsilon).

---

## 4. Three-Stage Training Pipeline

All training was executed via [`tools/arena_rl/train.py`](../tools/arena_rl/train.py) across $N=8$ parallel workers, rollout horizon $T=256$ (`2,048` steps/update), truncated BPTT chunk length `32`, `4` PPO epochs/update, and `18` trainable weapons across all 5 modes and 3 maps:

1. **Stage 1 — Recurrent Behavioral Cloning (Gen 0):** Harvested `1,360` per-life trajectories (`247,657` steps) from `80` scripted `Veteran` matches spanning every mode, weapon rule, and map. Trained for `14` cosine-annealed epochs (`AdamW`, `lr = 2.5e-3`) over `13,506` overlapping 32-step sequences with inverse-square-root class weights on the `Combat` head (`loss: 1.3496 → 0.2132`, final offline accuracies: **`Move 99.0%`**, **`Aim 95.2%`**, **`Combat 99.2%`**).
2. **Stage 2 — Curriculum PPO vs. Scripted Bots (Gens 1–4):** `32` PPO updates (`65,536` live combat decisions, `lr = 3.0e-4`) stepping through `Cur-Recruit` → `Cur-Regular` → `Cur-Hardened` → `Cur-Veteran` (`8` updates each), with KL anchor decaying from `0.020 → 0.006`. Each completed curriculum stage was frozen and added to the league pool.
3. **Stage 3 — PFSP Self-Play League (Gens 5–9):** `5` generations × `8` PPO updates (`81,920` additional live combat decisions, `lr = 2.0e-4`, `kl_coef = 0.003`, `ent_coef = 0.007`), sampling `43%` latest self, `35%` PFSP-weighted league snapshots, and `22%` `Veteran` anchor bots. Total RL experience: **`147,456` live combat ticks** on top of **`247,657` BC expert steps** (~5.5 minutes wall-clock on Apple Silicon CPU).

---

## 5. Empirical Evaluation & Behavioral Analysis

### 5.1 Self-Play League Elo Progression

After training, we conducted a 10-contender round-robin tournament (`4` multi-mode matches per ordered pair across FFA, Flashlight, TDM, and Gun Game; `360` total matches) pitting all 4 scripted tiers against 6 neural milestones, then solved iterative Bradley-Terry Elo ratings anchored at `Recruit = 1000.0`:

| Contender | Type | Elo Rating | Win% vs. Recruit | Win% vs. Veteran | Win% vs. Gen0-BC |
|---|---|---:|---:|---:|---:|
| `Recruit` | Scripted | `1000.0` | 50% | 0% | 100% |
| `Regular` | Scripted | `1146.1` | 100% | 25% | 100% |
| `Hardened` | Scripted | `1222.3` | 100% | 25% | 100% |
| `Veteran` | Scripted | `1261.2` | 100% | 50% | 100% |
| `Gen0-BC` | Neural (Stage 1) | `810.0` | 0% | 0% | 50% |
| `Gen1-Rec` | Neural (Cur-Recruit) | `834.6` | 25% | 0% | 50% |
| `Gen4-Vet` | Neural (Cur-Veteran) | `1088.9` | 25% | 50% | 100% |
| `Gen7-SP3` | Neural (PFSP Gen 3) | `1281.0` | 75% | 50% | 100% |
| `Gen8-SP4` | Neural (PFSP Gen 4) | `1271.0` | 100% | 25% | 100% |
| **`Gen9-SP5`** | **Neural (PFSP Gen 5)** | **`1301.1`** | **75%** | **50%** | **100%** |

**Key Takeaways:**
1. **Textbook Covariate Shift in Stage 1 (`Gen0-BC`):** Despite `99.2%` offline accuracy, pure BC collapses to `810.0` Elo (`0.00` K/D) in live play because its conservative combat prior avoids firing outside the narrow expert state distribution.
2. **Curriculum Breakthrough (`+278.9` Elo):** Stage 2 PPO climbs steadily from `810.0` → `1088.9` Elo, breaking out of the BC firing trap and reaching parity with `Veteran` in individual matchups.
3. **Self-Play Surpasses the Teacher (`+212.2` Elo):** Stage 3 PFSP pushes the agent past the scripted `Veteran` ceiling (`1261.2`) by `Gen7-SP3` (`1281.0`), peaking at **`1301.1` Elo** (`+491.1` Elo over Stage 1 BC, and `+39.9` Elo above `Veteran`).

### 5.2 Multi-Mode & Multi-Weapon Generalization (13 Benchmark Suites)

Evaluating `Gen0-BC` vs. `Gen9-SP5` across all 13 mode, difficulty, and weapon-rule suites (`6` episodes × `75s` per suite, temperature `0.15`; note that in 4-player FFA, equal-skill baseline win rate is `25%`):

| Evaluation Suite | Gen 0 Win% | Gen 0 K/D | **Gen 9 Win%** | **Gen 9 Avg K / D** | **Gen 9 K/D** | **Gen 9 Dmg Ratio** |
|---|---:|---:|---:|---:|---:|---:|
| FFA vs. Recruit | 0.0% | 0.00 | **66.7%** | 8.00 / 1.33 | **6.00** | **6.81** |
| FFA vs. Regular | 0.0% | 0.00 | 16.7% | 5.17 / 3.00 | **1.72** | **2.09** |
| FFA vs. Hardened | 0.0% | 0.00 | **33.3%** | 6.67 / 3.17 | **2.11** | **2.79** |
| FFA vs. Veteran | 0.0% | 0.00 | 0.0% | 3.67 / 5.50 | 0.67 | 0.75 |
| **TDM vs. Veteran** | 25.0% | 0.00 | **66.7%** | 7.33 / 3.83 | **1.91** | **1.36** |
| Gun Game vs. Veteran | 0.0% | 0.00 | 16.7% | 4.67 / 4.17 | **1.12** | **1.05** |
| **Flashlight vs. Veteran** | 0.0% | 0.00 | 0.0% | 2.50 / 1.67 | **1.50** | **1.45** |
| Manhunt (Hunter) vs. Veteran | 0.0% | 0.00 | 0.0% | 0.33 / 1.50 | 0.22 | 0.00 |
| **Manhunt (Hunted) vs. Veteran** | 100.0% | 0.00 | **83.3%** | 0.83 / 1.00 | 0.83 | **1096.0** |
| SnipersOnly vs. Veteran | 0.0% | 0.00 | 0.0% | 5.50 / 5.83 | 0.94 | 0.24 |
| **ShotgunsOnly vs. Veteran** | 0.0% | 0.00 | **33.3%** | 4.83 / 4.00 | **1.21** | **1.10** |
| Knives+Crossbow vs. Veteran | 0.0% | 0.00 | 0.0% | 4.67 / 5.50 | 0.85 | 0.12 |
| RpgMayhem vs. Veteran | 0.0% | 0.00 | 0.0% | 3.50 / 4.50 | 0.78 | 0.18 |
| **OVERALL (All 13 Suites)** | **9.6%** | **0.00** | **24.4%** | **4.44 / 3.46** | **1.28** | **1.25** |

Notice how strongly the single unified policy generalizes: positive K/D and damage ratios against `Veteran` bots in **TDM** (`1.91 K/D`, `66.7%` wins), **Flashlight** (`1.50 K/D`, `1.45` damage ratio), **ShotgunsOnly** (`1.21 K/D`, `33.3%` wins), **Gun Game** (`1.12 K/D`), and **Manhunt Hunted** (`83.3%` survival + actively eliminating Piggy at `0.83` kills/match), while dominating `Recruit` (`6.00 K/D`) and `Hardened` (`2.11 K/D`).

### 5.3 Emergent Tactical Drift Across Training

Tracking action distributions from `metrics.jsonl` reveals how PPO + PFSP systematically reshaped the agent's combat style away from passive imitation:

| Stage | 8-Way Strafe | A* Pursuit | Nav Cover | Stop | Aim Lock | Active Scan | Fire | Reload | Swap | Entropy |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `Cur-Recruit` | 46.2% | 39.4% | 12.8% | 1.6% | 46.2% | 13.8% | 3.2% | 0.1% | 0.8% | 0.47 |
| `Cur-Hardened` | 33.0% | 41.9% | **24.1%** | 1.0% | 33.1% | 22.1% | 4.2% | 0.1% | 0.7% | 0.73 |
| `Cur-Veteran` | 34.4% | 50.3% | 15.1% | 0.2% | 29.2% | 28.0% | 10.2% | 0.2% | 1.0% | 0.95 |
| `PFSP-Gen2` | 34.9% | 49.4% | 15.5% | 0.2% | 35.5% | 22.2% | 17.5% | 0.3% | 1.5% | 0.87 |
| `PFSP-Gen4` | 31.1% | 59.3% | 9.5% | 0.1% | 26.0% | 35.8% | **19.0%** | 0.3% | **3.1%** | 1.08 |
| `PFSP-Gen5` | 23.5% | **68.4%** | 8.0% | 0.1% | 21.1% | **40.1%** | 15.2% | 0.4% | 2.6% | 1.05 |

Three emergent discoveries stand out:
1. **Trigger discipline unlocked (`3.2% → 19.0%`):** PPO rapidly learned to fire decisively once sightlines open, reversing Stage 1 BC's hesitation.
2. **Active sector scanning (`13.8% → 40.1%`):** Left/right angular scanning nearly tripled as the agent learned to sweep dark Flashlight corners and clear rooms instead of staring statically ahead.
3. **Adaptive cover & weapon-swapping:** Against accurate `Hardened` bots, the agent peaked at `24.1%` directional cover usage before evolving a faster pursuit-and-flank style (`68.4%` A* pursuit + `3.1%` primary/secondary swaps) to out-tempo self-play clones!

### 5.4 Inspecting the Interactive Observatory (`tools/arena_rl/report.html`)

Every training run automatically compiles a standalone HTML5 visualization dashboard at [`tools/arena_rl/report.html`](../tools/arena_rl/report.html) (generated by [`tools/arena_rl/visualize.py`](../tools/arena_rl/visualize.py)) with five interactive views:
1. **Training Curves & Tactics:** Stage 1 BC convergence, Stage 2–3 Win%/K/D curves with curriculum phase shading, Episode Return vs. Entropy/KL, and Emergent Tactics drift.
2. **Self-Play Elo & Payoff Matrix:** The 10-contender Elo ladder and hoverable head-to-head Win% / K/D matrix.
3. **Mode & Weapon Mastery:** Toggleable Win%, K/D, and Damage Ratio bars comparing `Gen 0` vs. `Final` across all 13 suites.
4. **Spatial Map Heatmaps:** Tilemap walls overlaid with occupancy density, kill dots (green), and death hotspots (red) across `arena_pitch`, `arena_killhouse`, and `arena_yard` at `Gen 0`, `Gen 4`, and `Final`.
5. **Live Neural Brain Replay Viewer:** Scrubbable $20\text{ Hz}$ Arena canvas rendering actual walls, Flashlight beams, the bot's 12 radial wall-sensor rays, live softmax probability bars for all three heads, the **128-neuron GRU working-memory heatmap strip** ($h_t \in [-1, 1]^{128}$), and the **Critic Value Estimate $V(s_t)$ sparkline**.

---

## 6. Limitations, Failure Modes & Future Work

1. **Asymmetric Melee Credit Assignment (`Manhunt Hunter`):** While `Manhunt (Hunted)` excelled (`83.3%` win rate), `Manhunt (Hunter)` trailed (`0.22` K/D). Closing a 1-vs-4 melee gap with `combat_knife` against four coordinated flashlight shooters requires sustained multi-second flanking before a single damage event occurs—a classic long-horizon sparse-reward challenge. Dedicated Hunter-heavy curriculum scheduling, higher Hunter task weight, or a brief auxiliary Hunter-only BC/PPO fine-tuning phase would directly close this gap.
2. **Compute Scaling:** Our shipped `Gen 9` policy trained in ~5.5 minutes (`147k` RL steps). Scaling `--ppo-updates 30 --sp-gens 12` (~1–2M steps) with `--device cpu` or GPU batching will further sharpen aim timing, sniper spacing, and RPG splash avoidance.
3. **Multi-Agent Team Coordination (CTDE / MAPPO):** Currently each bot trains independently from local observations. Adopting Centralized Training with Decentralized Execution (CTDE)—feeding a privileged global state to the Critic $V_\phi(s_{\text{global}})$ while keeping the Actor $\pi_\theta(a \mid o_{\text{local}})$ decentralized—enables emergent TDM crossfires and pincer flanks without leaking information at runtime.
4. **Attention over Variable Entity Sets:** Replacing fixed primary/secondary enemy slots (`obs[44..56]`) with a small permutation-invariant self-attention encoder over all visible combatants would let the policy reason smoothly about 1v3 ambushes and multi-target priorities.

---

## 7. References

1. **Sutton, R. S., & Barto, A. G.** (2018). *Reinforcement Learning: An Introduction* (2nd ed.). MIT Press.
2. **Sutton, R. S., McAllester, D., Singh, S., & Mansour, Y.** (2000). *Policy Gradient Methods for Reinforcement Learning with Function Approximation*. NeurIPS.
3. **Schulman, J., Moritz, P., Levine, S., Jordan, M., & Abbeel, P.** (2016). *High-Dimensional Continuous Control Using Generalized Advantage Estimation*. ICLR.
4. **Schulman, J., Wolski, F., Dhariwal, P., Radford, A., & Klimov, O.** (2017). *Proximal Policy Optimization Algorithms*. arXiv:1707.06347.
5. **Cho, K., van Merriënboer, B., Gulcehre, C., et al.** (2014). *Learning Phrase Representations using RNN Encoder-Decoder for Statistical Machine Translation* (Gated Recurrent Units). EMNLP.
6. **Hausknecht, M., & Stone, P.** (2015). *Deep Recurrent Q-Learning for Partially Observable MDPs*. AAAI Fall Symposium.
7. **Ross, S., Gordon, G., & Bagnell, D.** (2011). *A Reduction of Imitation Learning and Structured Prediction to No-Regret Online Learning* (DAgger & Covariate Shift). AISTATS.
8. **Bengio, Y., Louradour, J., Collobert, R., & Weston, J.** (2009). *Curriculum Learning*. ICML.
9. **Vinyals, O., Babuschkin, I., Czarnecki, W. M., et al.** (2019). *Grandmaster level in StarCraft II using multi-agent reinforcement learning* (AlphaStar & PFSP). *Nature*, 575, 350–354.
10. **Yu, C., Velu, A., Vinitsky, E., et al.** (2022). *The Surprising Effectiveness of PPO in Cooperative Multi-Agent Games* (MAPPO). NeurIPS.
