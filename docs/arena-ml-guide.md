# Imitation, Curriculum Reinforcement Learning and League Self-Play for Arena Bots in *OpenSandbox2D*

**Technical report: method**
*Intended reader: someone with an undergraduate computer science degree (linear algebra, probability, basic calculus, algorithms). No machine learning coursework is assumed; each concept is introduced with a short plain-language explanation before its formal statement.*

This document describes how the neural Arena bot is built, trained and evaluated. The measured results of the training runs are reported in the accompanying paper ([`docs/arena-ml-paper/paper.tex`](arena-ml-paper/paper.tex)); Section 8 explains where every number in it comes from.

---

## Abstract

*OpenSandbox2D* is a 2D game with a 3/4 top-down view. Its Arena mode has hand-written scripted bots in four difficulty tiers (`Recruit`, `Regular`, `Hardened`, `Veteran`). We train a fifth kind of bot, `BotDifficulty.Neural`, whose decisions come from a small recurrent neural network: an 84-number observation of the bot's surroundings passes through a 128-unit Gated Recurrent Unit (GRU) to three discrete action heads (`Move`, `Aim`, `Combat`). One network plays all five game modes (Team Deathmatch, Free-For-All, Gun Game, Flashlight and Manhunt, the last from both sides), all weapon rules and all three maps.

Training runs the real C# game code in headless worker processes and has four stages. (1) **Imitation.** The network first learns to copy the `Veteran` bot: behavioural cloning on the bot's own games, followed by three rounds of DAgger, in which the network plays and the scripted bot labels every situation the network reaches. (2) **Critic warm-up.** A value network that sees privileged match state learns to predict returns while the policy stays frozen. (3) **Curriculum reinforcement learning.** Proximal policy optimisation (PPO) against scripted lobbies of increasing difficulty, with a decaying penalty that keeps the movement and aiming behaviour close to the imitation policy early on. (4) **League self-play.** The main agent trains against a pool of its own past versions, chosen by prioritised fictitious self-play, while a second "exploiter" agent searches for weaknesses in the latest version and adds what it finds to the pool. About ten million decisions are spent in total.

Every checkpoint is scored during training; the best few are re-scored on fresh matches and the winner becomes the champion. The champion is then evaluated on a third, disjoint set of matches: 200 matches in each of 13 test suites with 95% confidence intervals, and a Bradley–Terry rating league against the scripted bots and earlier checkpoints. The whole procedure is repeated with three training seeds.

---

## 1. Introduction

Game AI has traditionally been built from decision trees, utility functions and finite-state machines. The scripted Arena brain ([`ArenaBotBrain.cs`](../src/OpenSandbox2D/Arena/ArenaBotBrain.cs)) follows this pattern: directional cover-seeking, A* flanking, peek-fire-duck timers, weapon-specific range preferences and flashlight sweeping, each tuned by hand. This works, but it has two structural limits:

1. **Combinatorial growth.** Each interaction between mode rules (Flashlight, Manhunt, Gun Game), weapon behaviour (the splash radius of `rpg`, the long sightlines of `bolt_sniper`, the melee pursuit of `combat_knife`) and map geometry has to be handled by an explicit branch with hand-tuned constants.
2. **Fixed behaviour.** Scripted agents react along fixed thresholds. They cannot find tactics their author did not write down.

Reinforcement learning (RL) approaches the problem differently. Instead of writing down *how* to play, we specify

- what the agent can **observe** ($\Omega \subset \mathbb{R}^{84}$),
- which **actions** it can take ($A = A_{\text{move}} \times A_{\text{aim}} \times A_{\text{combat}}$),
- a scalar **reward** $r_t$ that scores how well things are going, and
- a **parameterised policy** $\pi_\theta(a_t \mid o_{1:t})$: a function with adjustable weights $\theta$ that maps everything the agent has seen to a probability distribution over actions.

Training adjusts $\theta$ so that the policy collects more reward. Starting from random weights is hopeless in this game (a random bot almost never gets a kill, so it almost never sees a positive reward), which is why the pipeline starts by imitating the scripted bot and only then switches to reinforcement learning.

The design goals were:

- **One policy for everything.** The same network plays every mode, weapon, rule and map, and is told which by its observation.
- **No train–game gap.** Training runs the shipped game logic, and the observation the network sees during training is bit-for-bit the one it sees in the game (Section 3.5).
- **Honest evaluation.** Separate match sets for model selection and for the final test, confidence intervals on every number, and several training seeds (Section 7).

---

## 2. Background

This section introduces the concepts the rest of the report relies on. Each subsection opens with an informal summary, followed by the formal definitions.

### 2.1 Markov decision processes and partial observability

*In plain terms:* we model the game as a loop. The agent sees the situation, picks an action, the game advances one tick, and the agent receives a score for that tick. The goal is to make the total score over the match as high as possible. The complication is that the agent does not see everything: walls and the flashlight cone hide enemies, so it has to remember what it saw recently.

A sequential decision problem is formalised as a **Markov decision process (MDP)** $(S, A, P, R, \gamma)$:

- $S$: the true game states (every combatant's position, velocity, health, armour, weapon and reload state, every projectile, all timers and the map).
- $A$: the agent's actions.
- $P(s_{t+1} \mid s_t, a_t)$: how the game advances. Here this is the game code itself (`CombatSystem`, `ArenaMatchState`) together with the behaviour of the other bots.
- $R(s_t, a_t, s_{t+1})$: the reward.
- $\gamma \in [0, 1)$: the **discount factor**. A reward $k$ steps in the future is weighted by $\gamma^k$. We use $\gamma = 0.995$, so the agent effectively looks about $1/(1-\gamma) = 200$ decisions ahead, which is 10 seconds at 20 decisions per second: long enough to connect a flanking route to the kill it leads to.

A **policy** $\pi(a \mid s)$ is a probability distribution over actions given the state. Running it produces a trajectory $(s_0, a_0, r_0, s_1, a_1, r_1, \dots, s_T)$; the **return** from time $t$ is the discounted sum of the rewards that follow,

$$G_t = \sum_{k=0}^{T - t - 1} \gamma^k r_{t+k}.$$

**Episodes.** An episode is one complete match. When the match ends under the game's own rules (time runs out, the score limit is reached, or Manhunt is decided) the episode **terminates**: nothing follows, so the return stops. Separately, the trainer has a safety time budget; if it ever cuts an episode off, the episode is **truncated**. A truncated episode did not really end, and its return is completed with the value estimate of the state where it was cut (Section 2.4). Keeping these two cases apart matters: treating a cut-off as a real ending teaches the agent that the world ends at an arbitrary moment.

**Partial observability.** "Markov" means the current state contains everything needed to predict what happens next. That holds for the true game state, but the agent never sees it. Walls block line of sight, and in Flashlight and Manhunt vision is limited to a 56° cone. The agent receives an **observation** $o_t$ that depends on the state but omits much of it. This is a **partially observable MDP (POMDP)**. In a POMDP the current observation is generally not enough; the agent needs a running summary of its history, $h_t = f_\theta(h_{t-1}, o_t)$. If an enemy stepped behind a wall five ticks ago, only a network with memory still knows the enemy exists. Our network carries a 128-number memory vector $h_t$ from one tick to the next (Section 3.3).

### 2.2 Value functions and advantage

*In plain terms:* to improve a policy we need to know which decisions were good. A **value function** estimates how much reward the agent can expect from a situation if it keeps following its current policy. The **advantage** of an action is how much better it turned out than what the agent would typically get from the same situation. Positive advantage means "do this more often"; negative means "less often".

$$V^\pi(s) = \mathbb{E}_\pi\!\left[ G_t \mid S_t = s \right], \qquad Q^\pi(s, a) = \mathbb{E}_\pi\!\left[ G_t \mid S_t = s, A_t = a \right], \qquad A^\pi(s, a) = Q^\pi(s, a) - V^\pi(s).$$

$V^\pi$ satisfies the recursive **Bellman equation**: the value of a state is the expected immediate reward plus the discounted value of the next state, $V^\pi(s) = \mathbb{E}\left[ r + \gamma V^\pi(s') \right]$. By construction the advantage averages to zero over the policy's own choices.

### 2.3 Neural networks, backpropagation and Adam

*In plain terms:* the observation is a vector of real numbers, so we cannot keep a table with one entry per situation. A neural network is a function built from matrix multiplications and simple nonlinear functions whose weights can be adjusted. Training repeatedly nudges the weights in the direction that reduces an error measure (the **loss**). **Backpropagation** computes that direction, and **Adam** decides how large each nudge is.

The network is a composition of affine maps $z = Wx + b$ and elementwise nonlinearities such as $\tanh$ and the logistic sigmoid $\sigma(x) = 1/(1+e^{-x})$. For a scalar loss $\mathcal{L}(\theta)$, backpropagation applies the chain rule backwards through the network and computes $\nabla_\theta \mathcal{L}$ at roughly the cost of one forward evaluation. Adam (Kingma & Ba, 2015) keeps running averages of each weight's gradient and squared gradient and gives every weight its own effective step size, which makes training much less sensitive to the choice of learning rate.

A classifier with $K$ classes outputs $K$ real numbers called **logits** $\ell_1, \dots, \ell_K$, turned into probabilities by the **softmax** $p_k = e^{\ell_k} / \sum_j e^{\ell_j}$. A **temperature** $\tau$ rescales the logits before the softmax ($e^{\ell_k / \tau}$): $\tau < 1$ sharpens the distribution towards the most likely action, $\tau = 1$ leaves it unchanged. The game samples neural bots at $\tau = 0.40$; every evaluation in this report uses the same value.

### 2.4 Policy gradients and generalised advantage estimation

*In plain terms:* we want to make good actions more likely. We cannot differentiate through the game (collisions and raycasts are not smooth), but we do not need to: it is enough to raise the log-probability of each action in proportion to its advantage. The hard part is estimating the advantage. Using the actual outcomes far into the future is right on average but very noisy; using the value network's one-step prediction is less noisy but inherits its mistakes. GAE blends the two.

The RL objective is the expected return, $J(\theta) = \mathbb{E}_{\pi_\theta}\left[\sum_t \gamma^t r_t\right]$. The **policy gradient theorem** (Sutton et al., 2000) rewrites its gradient so that the game dynamics never need to be differentiated:

$$\nabla_\theta J(\theta) = \mathbb{E}_{\pi_\theta}\!\left[ \sum_t \nabla_\theta \log \pi_\theta(a_t \mid h_t)\, A^{\pi_\theta}(s_t, a_t) \right].$$

This expectation is estimated from sampled games. The one-step **temporal-difference error**

$$\delta_t = r_t + \gamma\,(1 - d_t)\,V(s_{t+1}) - V(s_t)$$

looks one step ahead and trusts the value network for the rest ($d_t = 1$ if the episode terminated at $t$). **Generalised advantage estimation** (GAE; Schulman et al., 2016) takes an exponentially weighted sum of these errors,

$$\hat{A}_t = \sum_{l \ge 0} (\gamma \lambda)^l \delta_{t+l}, \qquad \lambda = 0.95,$$

which slides between the one-step estimate ($\lambda = 0$) and the full Monte Carlo return ($\lambda = 1$). The sum stops at the end of an episode. At a **truncation**, it stops too, but the reward of the last step is increased by $\gamma V(s_{\text{final}})$, the value of the state where the episode was cut, so the missing future is filled in by the value network rather than treated as zero. The advantages of each batch are normalised to zero mean and unit variance.

### 2.5 Proximal policy optimisation (PPO)

*In plain terms:* a gradient step that is too large can change the agent's behaviour so much that it starts playing badly, collects poor data and never recovers. PPO limits how far each action's probability can move in one update, which also makes it safe to train several times on the same batch of games.

After a gradient step, the collected data come from a slightly older policy. PPO (Schulman et al., 2017) corrects for this with the **probability ratio** between the new policy and the one that collected the data,

$$\rho_t(\theta) = \frac{\pi_\theta(a_t \mid h_t)}{\pi_{\theta_{\text{old}}}(a_t \mid h_t)},$$

and maximises the **clipped surrogate objective**

$$L^{\text{CLIP}}(\theta) = \mathbb{E}_t\!\left[ \min\!\Big( \rho_t(\theta)\,\hat{A}_t,\; \operatorname{clip}\!\big(\rho_t(\theta),\, 1 - \epsilon,\, 1 + \epsilon\big)\,\hat{A}_t \Big) \right], \qquad \epsilon = 0.2.$$

If an action was better than expected ($\hat{A}_t > 0$), the objective stops growing once its probability has risen by 20%; if it was worse, once it has fallen by 20%. The minimum makes the objective a pessimistic estimate of the improvement, which is what allows several passes over the same data.

The loss minimised in our implementation ([`tools/arena_rl/ppo.py`](../tools/arena_rl/ppo.py)) has four terms:

$$\mathcal{L} = -L^{\text{CLIP}} + c_v\,\tfrac{1}{2}\,\mathbb{E}_t\!\left[\big(V(h_t, p_t) - \hat{R}_t\big)^2\right] - c_e\,\mathbb{E}_t\!\left[\mathcal{H}\big(\pi_\theta(\cdot \mid h_t)\big)\right] + c_{\text{KL}}\,\mathbb{E}_t\!\left[ D_{\text{KL}}\big(\pi_{\text{IL}} \,\|\, \pi_\theta\big)_{\text{move, aim}} \right].$$

- **Value loss.** Squared error between the critic's estimate and the target $\hat{R}_t = \hat{A}_t + V_{\text{old}}(h_t, p_t)$, with $c_v = 0.5$. The critic's inputs, the actor's memory $h_t$ and a privileged state vector $p_t$, are explained in Section 2.8.
- **Entropy bonus.** The entropy $\mathcal{H}(\pi) = -\sum_a \pi(a)\log \pi(a)$ measures how spread out the action distribution is (summed over the three heads). Rewarding it keeps the policy from becoming deterministic before it has tried the alternatives. $c_e$ decays linearly from 0.01 to 0.003.
- **Imitation anchor.** The Kullback–Leibler divergence $D_{\text{KL}}(p \,\|\, q) = \sum_a p(a) \log \frac{p(a)}{q(a)}$ measures how different two distributions are. It compares the current policy with the imitation policy $\pi_{\text{IL}}$ from Stage 1, on the move and aim heads only, at every decision step. The details and the reasons for this choice are in Section 5.3.

**Optimisation details.** Each update collects 256 decisions in each of 8 parallel matches (2,048 decisions), then runs 4 epochs over them in 4 minibatches. Gradients are clipped to a global norm of 0.5. If the approximate KL divergence between the new and old policy exceeds $1.5 \times 0.03$ during an epoch, the remaining epochs are skipped. Adam uses $\epsilon = 10^{-5}$.

### 2.6 Imitation learning: behavioural cloning and DAgger

*In plain terms:* to get a sensible starting policy we first teach the network to copy the scripted `Veteran` bot, treating each (situation, expert action) pair as a classification example. This is **behavioural cloning (BC)**. Its weakness is that it only ever sees situations the expert gets into. When the copy makes a small mistake it ends up somewhere the expert never was, has no idea what to do there, and errors pile up. **DAgger** fixes this by letting the copy play and asking the expert what it would have done in every situation the copy reaches.

BC fits the policy by maximum likelihood on a dataset $\mathcal{D}$ of expert decisions:

$$\mathcal{L}_{\text{BC}}(\theta) = -\mathbb{E}_{(o_{1:t}, a^*_t) \sim \mathcal{D}}\!\left[ \log \pi_\theta(a^*_t \mid h_t) \right].$$

**Covariate shift** (Ross, Gordon & Bagnell, 2011). If the cloned policy errs with probability $\varepsilon$ per step on the expert's own states, its errors move it into states outside the data, where it errs more. The expected number of mistakes over a horizon of $T$ steps can then grow as $O(\varepsilon T^2)$ instead of $O(\varepsilon T)$.

**DAgger** (dataset aggregation; Ross et al., 2011) breaks this loop. In round $i$ the environment is driven by a mixture: at each step the expert's action is executed with probability $\beta_i$ and the current network's action otherwise, and *every* visited state is labelled with the expert's action. The new data are added to all earlier data and the network is retrained on the union. With $\beta_i \to 0$ the data increasingly come from the network's own state distribution, and the error bound returns to $O(\varepsilon T)$. DAgger needs an expert that can be queried in any state, which the scripted bot can be (Section 4).

**Class imbalance and how we measure imitation.** Most decisions in a firefight are "do not fire right now"; in our data the `Fire` label makes up about 10% of combat decisions and the killstreak and swap labels well under 1%. A classifier that never fires would still score about 90% plain accuracy. We therefore report **balanced accuracy**, the mean of the per-class recalls,

$$\text{BA} = \frac{1}{|K'|} \sum_{k \in K'} \frac{\#\{\text{predicted } k \text{ and label } k\}}{\#\{\text{label } k\}},$$

over the classes $K'$ that occur, together with every per-class recall. A predictor that always outputs one class scores $1/|K'|$. The combat loss also weights each class by the square root of its inverse frequency (clipped to $[1, 4]$), so rare combat actions are not drowned out.

### 2.7 Self-play, fictitious play and exploiters

*In plain terms:* once the agent is about as good as the best scripted bot, it needs harder opponents, and the obvious source is itself. Training only against its latest version is risky: as in rock-paper-scissors, a strategy that beats the current self may lose to an older one, and the agent can cycle instead of improving. The fix is to keep a league of past versions and keep playing them, with extra weight on the ones it currently struggles against. A second agent whose only job is to beat the main agent finds weaknesses that the main agent's own past versions would never expose.

Skill in competitive games is often **non-transitive** (A beats B, B beats C, C beats A). **Fictitious play** (Brown, 1951; Robinson, 1951) has each player best-respond to the *average* of the strategies its opponent has used; in two-player zero-sum games the averages converge to a Nash equilibrium. **Prioritised fictitious self-play** (PFSP; Vinyals et al., 2019) keeps a pool of past snapshots and samples them non-uniformly, favouring those the agent does badly against: if $\tilde w_i$ is the agent's normalised score against snapshot $i$ (0.5 = parity, Section 6.4),

$$P(\text{opponent} = i) \propto (1 - \tilde w_i)^2 + 0.05.$$

The constant keeps beaten opponents in the mix so they are not forgotten. AlphaStar (Vinyals et al., 2019) added **exploiters**: agents trained only against the current main agent, whose snapshots enter the pool. An exploiter that finds a counter-strategy forces the main agent to learn a defence. Our setting is not strictly two-player zero-sum (FFA has four players, TDM and Manhunt are team games), so these results motivate the design rather than guarantee convergence.

### 2.8 Asymmetric actor–critic

*In plain terms:* the bot in the game only sees what its observation shows. The value network is only used during training, so it can be given more: the positions, health and weapons of every combatant, the score and the clock. A better-informed value network gives better advantage estimates, and the policy itself stays honest because it never sees that information.

The **actor** (the policy) and the **critic** (the value network) need not see the same inputs (Pinto et al., 2018; the multi-agent version is "centralised training, decentralised execution", Lowe et al., 2017; Yu et al., 2022). Our critic receives the actor's memory $h_t$ and a 72-number **privileged state** $p_t$ (Section 3.4) and outputs $V(h_t, p_t)$. Only the actor is exported to the game. The privileged state never enters the actor's computation, so no hidden information leaks into the deployed bot.

### 2.9 Confidence intervals and ratings

*In plain terms:* a win rate measured over 20 matches is a rough guess; over 200 it is much tighter. A confidence interval states how rough. Ratings turn many head-to-head results into one number per player.

- **Wilson score interval** (Wilson, 1927). For $k$ wins in $n$ matches, $\hat p = k/n$ and $z = 1.96$, the 95% interval is $\left(\hat p + \frac{z^2}{2n} \pm z\sqrt{\frac{\hat p(1-\hat p)}{n} + \frac{z^2}{4n^2}}\right) / \left(1 + \frac{z^2}{n}\right)$. Unlike the textbook $\hat p \pm z\sqrt{\hat p(1-\hat p)/n}$, it stays inside $[0, 1]$ and behaves well near 0% and 100%.
- **Bootstrap interval** (Efron, 1979). For quantities without a simple formula (K/D ratios, ratings), we resample the matches with replacement many times, recompute the quantity each time, and take the 2.5th and 97.5th percentiles.
- **Bradley–Terry model** (Bradley & Terry, 1952). Each player $i$ has a strength $\beta_i$ and $P(i \text{ beats } j) = 1 / \left(1 + e^{\beta_j - \beta_i}\right)$. The strengths are fitted by maximum likelihood with Hunter's (2004) minorise–maximise iteration, counting a draw as half a win to each side. One virtual draw per pair is added as a weak prior so that a perfect record does not give an infinite strength. Strengths are reported on the Elo scale, $R_i = 1000 + \frac{400}{\ln 10}(\beta_i - \beta_{\text{Recruit}})$, so `Recruit` sits at 1000 and a 400-point gap means 10-to-1 odds.

---

## 3. Environment and Agent

### 3.1 The Arena

The Arena has five modes, played by up to ten combatants on one of three maps (`arena_pitch`, `arena_killhouse`, `arena_yard`):

| Mode | Players in training | Objective | Win rate of an average player |
|---|---|---|---|
| Free-For-All (FFA) | 4 | Most kills | 1/4 |
| Team Deathmatch (TDM) | 6 (3 v 3) | Team with most kills | 1/2 |
| Gun Game | 4 | Climb the weapon ladder with kills | 1/4 |
| Flashlight | 4 | FFA in darkness; vision limited to a 56° cone | 1/4 |
| Manhunt | 5 (1 v 4) | A melee "Piggy" hunter against four armed hunted survivors, best of three rounds | 1/2 by construction; see Section 7.6 |

Six weapon rules (Standard, PistolsOnly, SnipersOnly, ShotgunsOnly, KnivesAndCrossbows, RpgMayhem) restrict the loadout, and 18 weapons exist in total. Training matches last 60 seconds (the game allows 60 to 900); a Manhunt match can last up to three rounds of 60 seconds.

### 3.2 Observation space ($\Omega \subset \mathbb{R}^{84}$)

At every decision (20 Hz, every 0.05 s), [`ArenaNeuralObs.cs`](../src/OpenSandbox2D/Arena/ArenaNeuralObs.cs) fills an 84-element vector. Everything is expressed relative to the bot and scaled to roughly $[-1.5, 1.5]$, so the same network works on every map.

| Indices | Group | Features (scaling) |
|---|---|---|
| 0–7 | Self | health fraction, armour/100, movement-speed multiplier (leg injuries), velocity x/100 and y/100, cos and sin of the aim angle, recent-damage signal (1 when hit, decays at 1.5/s) |
| 8–19 | Own weapon | magazine fraction, reloading, ready to fire, weapon-class one-hot ×6 (melee, pistol, shotgun, rifle/SMG/LMG/crossbow, sniper, explosive), range/360, suppressed, killstreak ready |
| 20–26 | Mode and role | mode one-hot ×5 (TDM, FFA, Gun Game, Flashlight, Manhunt), is the Manhunt hunter, uses cone vision |
| 27–38 | Local geometry | 12 evenly spaced rays: distance to the nearest wall as a fraction of 128 px |
| 39–43 | Cover | solid cover adjacent to the north, east, south, west; in cover from the last known threat |
| 44–51 | Primary visible enemy | present, dx/260, dy/260, distance/320, sin and cos of the angle between aim and enemy, enemy health fraction, enemy is the hunter |
| 52–56 | Second visible enemy | present, dx/260, dy/260, distance/320, health fraction |
| 57–60 | Last known enemy position | present, dx/320, dy/320, time since seen/4 s |
| 61–64 | Radar ping | present, dx/320, dy/320, freshness (zero in modes without radar) |
| 65–67 | Navigation | unit vector to the next A* waypoint, path exists |
| 68–71 | Nearest ally | present, dx/260, dy/260, distance/320 |
| 72–77 | Primary enemy's weapon | weapon-class one-hot ×6 (all zero when no enemy is visible) |
| 78–83 | Second enemy's weapon | weapon-class one-hot ×6 |

The enemy weapon classes tell the bot whether it is facing a shotgun at close range or a sniper down a corridor, which changes the right distance to fight at; a human player sees this at a glance.

Neural bots obey the same sensing limits as players and scripted bots. In Flashlight, and for the hunted in Manhunt, an enemy is reported only if it passes `ArenaFlashlight.CanSee` (inside the cone and not behind a wall); radar features are zero when the mode has no radar.

### 3.3 Action space and network

**Factored actions.** Each decision chooses a movement, an aim adjustment and a combat action. Treating every combination as one choice would need $11 \times 7 \times 5 = 385$ outputs, most of them rarely sampled. Instead there are three heads that share the memory $h_t$ and are sampled independently given it, $\pi(a_m, a_a, a_c \mid h_t) = \pi^{\text{move}}(a_m \mid h_t)\,\pi^{\text{aim}}(a_a \mid h_t)\,\pi^{\text{combat}}(a_c \mid h_t)$, needing only $11 + 7 + 5 = 23$ outputs.

- **Move (11):** eight compass directions; `Stop`; `NavPursuit` (follow the A* path towards the target, its last known position or a patrol point); `NavCover` (move to cover against the current threat, found by breadth-first search).
- **Aim (7):** `LockTarget` (track the visible enemy, with weapon-dependent aim error), turn left fast/slow, `Hold`, turn right slow/fast, `LookLkpOrMove` (face the last known enemy position or the direction of travel).
- **Combat (5):** `HoldFire`, `Fire`, `Reload`, `SwapWeapon`, `Killstreak` (UAV, Flak Armour or Mortar Strike, whichever is ready).

The two navigation actions call existing pathfinding code, so the network decides *when* to pursue or take cover rather than learning to solve mazes from raycasts.

**Network.** [`model.py`](../tools/arena_rl/model.py) (PyTorch, training) and [`ArenaNeuralPolicy.cs`](../src/OpenSandbox2D/Arena/ArenaNeuralPolicy.cs) (C#, game) implement the same actor. With $\odot$ the elementwise product:

$$\begin{aligned}
x_t &= \tanh(W_{\text{enc}} o_t + b_{\text{enc}}) \in \mathbb{R}^{128} && \text{(encoder)}\\
r_t &= \sigma(W_{ir} x_t + b_{ir} + W_{hr} h_{t-1} + b_{hr}) && \text{(reset gate)}\\
z_t &= \sigma(W_{iz} x_t + b_{iz} + W_{hz} h_{t-1} + b_{hz}) && \text{(update gate)}\\
n_t &= \tanh\!\big(W_{in} x_t + b_{in} + r_t \odot (W_{hn} h_{t-1} + b_{hn})\big) && \text{(candidate)}\\
h_t &= (1 - z_t) \odot n_t + z_t \odot h_{t-1} \in [-1, 1]^{128} \\
\ell^{\text{move}}_t &= W_m h_t + b_m,\quad \ell^{\text{aim}}_t = W_a h_t + b_a,\quad \ell^{\text{combat}}_t = W_c h_t + b_c.
\end{aligned}$$

*In plain terms:* each tick the encoder compresses the 84 inputs into 128 features; the GRU (Cho et al., 2014) merges them with its memory from the previous tick. The **update gate** decides, per memory unit, whether to keep the old value or overwrite it; the **reset gate** decides how much of the old memory to use when forming the new candidate. This is how the network holds on to "an enemy went behind that wall two seconds ago".

The actor has 112,919 parameters (10,880 encoder, 99,072 GRU, 2,967 heads). The memory is reset to zero whenever the bot respawns or a new Manhunt round starts, identically in training and in the game.

**Critic.** $V(h_t, p_t) = w_3^\top \tanh(W_2 \tanh(W_1 [h_t; p_t] + b_1) + b_2) + b_3$ with two hidden layers of 256 units (117,505 parameters). It reads the actor's memory, so its gradient also shapes the shared encoder and GRU, but it is never exported.

**Initialisation.** Orthogonal weights (gain $\sqrt 2$ for the encoder and critic hidden layers, 1 for the GRU and the critic output, 0.05 for the action heads, so the initial policy is close to uniform), zero biases.

### 3.4 Privileged critic state ($p_t \in \mathbb{R}^{72}$)

Built by `ArenaHeadlessSim.BuildPrivileged` for the training critic only:

| Indices | Contents |
|---|---|
| 0 | fraction of the match (or Manhunt round) time remaining |
| 1–3 | own score, best rival score and their difference, divided by the score limit (team score in team modes, kills or Gun Game tier otherwise) |
| 4–11 | learner: alive, health fraction, armour/100, kills/15, deaths/15, fraction of killstreaks ready, primary weapon active, spawn protection |
| 12–67 | the other combatants (up to 7, living ones first, nearest first) × 8: present, is an enemy, alive, dx/400, dy/400, health fraction, clear line of sight to the learner, (weapon class + 1)/6 |
| 68–71 | learner is the hunter, team mode, Gun Game, blackout lighting |

The time and score features matter most: whether a 60-second free-for-all is still winnable depends on the clock and the score gap, neither of which is in the actor's observation.

### 3.5 Training infrastructure and train–game parity

A common failure in game RL is training in a simplified re-implementation of the game and then behaving differently in the real one. We avoid it by running the shipped C# game logic (`ArenaMatchState`, `CombatSystem`, `ArenaBotBrain`, `NavGrid`, `ArenaFlashlight`, `MapLoader`) in a headless .NET 8 console program, [`tools/OpenSandbox2D.ArenaGym`](../tools/OpenSandbox2D.ArenaGym/Program.cs).

- **Processes and protocol.** The Python trainer ([`env.py`](../tools/arena_rl/env.py)) starts 8 worker processes and exchanges fixed-size binary messages with them over standard input and output. A handshake checks the protocol version and the observation, privileged-state and memory sizes, so a stale build fails immediately instead of training on garbage. Every reply carries the observation, the privileged state, the expert's label for the current state (Section 4), the reward and separate *terminated* and *truncated* flags.
- **Timing.** Decisions are made at 20 Hz; physics and combat run at 40 Hz in between. While the learner is dead (3 s) or between Manhunt rounds it cannot act, so the worker advances through that time internally and flags the next decision as a respawn. Every step in a training batch is a real decision.
- **Opponents in C#.** Frozen opponent networks are loaded into each worker by slot and run inside the C# process.
- **Observation parity.** In the game, a neural bot first updates its perception bookkeeping (target memory, last-seen timers, damage signal) and then builds its observation. The trainer computes the observation on a scratch copy of that memory with the same code, so it predicts exactly the observation the live bot will build. A unit test plays matches in three modes and checks that the two agree bit for bit at every decision.
- **Forward-pass parity.** At the start of every run and again on the champion, `train.py` exports the network, runs four recurrent steps of fixed inputs through both PyTorch and the C# implementation, and stops if any of the 23 logits differs by more than $10^{-4}$. Observed differences are around $10^{-8}$ to $10^{-6}$, the size of float32 rounding.
- **Speed.** The C# forward pass is a SIMD dot product over contiguous weight rows and allocates nothing on the heap. On an 8-core Apple-silicon laptop, training runs at roughly 1,100–1,600 decisions per second against scripted bots and 900–1,300 in self-play, 50 to 80 times real time.

### 3.6 Reward

*In plain terms:* the outcomes that matter (kills, deaths, wins) are rare, so the agent gets little feedback from them alone. Smaller, more frequent rewards that point in the same direction (damage, closing in as the hunter, surviving as the hunted) fill the gaps. This is **reward shaping**. Its risk is that the agent optimises the shaping instead of the goal, so the shaping terms are kept small.

| Event or signal | Reward |
|---|---|
| Enemy eliminated | +1.50 |
| Learner eliminated | −1.20 |
| Damage dealt / taken | +0.012 / −0.008 per hit point (including the hit that kills) |
| Match won / drawn / lost (all modes but Manhunt; only when the match really ends) | +1.25 / 0 / −0.40 |
| Manhunt round won / lost | +1.50 / −1.00 |
| Gun Game weapon tier advanced | +0.35 per tier |
| Manhunt hunter closing distance to the nearest prey | +0.35 · clip(Δd/64 px, −0.02, 0.025) per decision |
| Manhunt hunted, alive | +0.0045 per decision |
| Enemy in view | +0.002 per decision (Manhunt: +0.004 hunter, +0.003 hunted) |
| Idling (not Manhunt) | −0.004 per decision after 2.5 s below 12 px/s with no enemy in view |

A match is won by the side that ranks first when it ends: in team modes the team with the higher score, otherwise the combatant with the best (Gun Game tier, kills, fewest deaths). Ties are draws.

**Per-task reward scaling.** Different kinds of match produce returns of very different size (a Manhunt round is a few large rewards; a free-for-all is many small ones). Rewards are divided by a running standard deviation of the discounted return, kept separately for each training task (Section 6.2), and clipped to $\pm 10$, so every task contributes advantages of similar magnitude.

---

## 4. The Expert: Querying the Scripted Bot Anywhere

DAgger needs an expert that can say what it would do in a state it did not choose. The scripted brain was written to *act*, not to *advise*: it fires weapons, triggers killstreaks, swaps weapons and moves its body. [`ArenaBotBrain.Expert.cs`](../src/OpenSandbox2D/Arena/ArenaBotBrain.Expert.cs) turns it into an advisor.

**Probe mode.** For each labelled decision, a separate scripted brain runs its normal decision procedure (`StepOne`, the same code the `Veteran` bot runs) on a **shadow body**: an invisible copy of the learner's character whose position, velocity and facing, and whose aim, magazine, reload timer, fire cooldown and previous weapon, are synchronised from the learner first. Health, armour, loadout and the rest of the match are read from the learner itself. In probe mode every side effect is recorded instead of executed: a shot becomes "wants to fire", a killstreak or weapon swap becomes an intention, and the movement command is read off as a velocity without moving anything. The expert keeps its own scripted memory (reaction timers, sweep phase, current path, cover target) from decision to decision and resets it at each new life, just as a scripted bot would. A unit test lets the expert's labels drive a learner for 30 seconds of a match and checks after every decision that the probe changed nothing: every combatant's position, health, armour, weapon, killstreaks and aim, every character's position, velocity and path, and the radar are exactly as they were before the probe ran.

**Projection onto the neural action space.** The scripted bot moves in continuous directions and aims at continuous angles, while the network chooses from 23 discrete actions. Each expert decision is mapped to the closest neural action:

- **Move.** If the expert is in its cover phase, `NavCover`; if it is following an A* path, `NavPursuit`; otherwise its velocity is quantised to the nearest of the eight compass directions, or `Stop` if it is standing still.
- **Aim.** Each of the seven aim actions is simulated for one decision from the learner's current aim, and the one whose resulting angle is nearest the expert's resulting angle is chosen (ties go to the earlier of `LockTarget`, `LookLkpOrMove`, `Hold`, slow turns, fast turns).
- **Combat.** `Killstreak` if the expert triggered one, otherwise `SwapWeapon` if it swapped, otherwise `Fire` if it wanted to shoot (ignoring whether the weapon happened to be off cooldown, since firing is an intention), otherwise `HoldFire`. Both the scripted and the neural bot reload automatically when the magazine runs dry. The scripted bot never reloads a partly full magazine, which is what the neural `Reload` action does, so `Reload` never appears as a label; reinforcement learning can still discover when it pays off.

**Checking the projection.** A projection can lose information. To measure how much, the evaluation includes a "projected expert": the learner's body driven entirely by the projected labels, against the same opponents and on the same matches as every other evaluated policy. If it plays about as well as the `Veteran` bot in the same seat, the labels describe the expert's play faithfully and the imitation target is sound. (In a 780-match check during development, 60 matches per suite, the projected expert's mean relative win rate was 1.37 against the `Veteran`'s 1.34, and no per-suite difference exceeded the roughly ±12-point noise of 60 matches; the largest were Gun Game, where the projected expert did better, and RpgMayhem, where it did worse.) Its results are reported next to the `Veteran` baseline in every run.

---

## 5. Training Pipeline

All stages are run by [`tools/arena_rl/train.py`](../tools/arena_rl/train.py) with 8 parallel workers. Table 1 summarises the budget.

| Stage | Decisions | What learns | Opponents |
|---|---:|---|---|
| 1. Imitation: BC round | 300,000 | actor | scripted, random tier |
| 1. Imitation: 3 DAgger rounds | 3 × 150,000 | actor | scripted, random tier |
| 2. Critic warm-up | 200,000 | critic | scripted `Recruit`/`Regular` |
| 3. Curriculum (4 tiers) | 4 × 1,000,000 | actor + critic | scripted `Recruit` → `Veteran` |
| 4. League, main agent | 12 × 375,000 | actor + critic | pool, latest snapshot, `Veteran` |
| 4. League, exploiter | 12 × 125,000 | separate actor + critic | latest main snapshot |
| **Total** | **≈ 10.4 million** | | |

### 5.1 Stage 1: imitation (BC + DAgger)

Training data are organised by **life**: a contiguous run of decisions from a spawn to a death or the end of the match, so that the network's memory always starts from zero at the start of a sequence, as in the game.

- **Round 0 (behavioural cloning).** 300,000 decisions in which the learner's body executes the expert's labels, so the data are the expert's own state distribution. Matches are drawn from the full task mix (Section 6.2) against scripted opponents of a random tier.
- **Rounds 1–3 (DAgger).** 150,000 decisions each, with expert-execution probabilities $\beta = 0.5, 0.25, 0$. Otherwise the network acts, sampling at the in-game temperature 0.40, so the data cover the states the deployed bot actually reaches. Every state is labelled by the expert.
- **Training.** After each round the network is trained on the union of all data so far: 10 epochs after round 0, 4 after each DAgger round. Each example is a window of 48 consecutive decisions from one life; the first 16 decisions only warm up the memory and are not scored, except for windows that start at the beginning of a life. AdamW, learning rate $2 \times 10^{-3}$ with cosine decay, weight decay $10^{-4}$, batches of 64 windows, gradient norm clipped to 1. Cross-entropy is summed over the three heads, with the combat head class-weighted (Section 2.6). Only the actor is trained.
- **Validation.** 10% of lives are held out. After every epoch, whole held-out lives are run through the network from an empty memory, and the per-class recall, balanced accuracy and plain accuracy of each head are logged.

Some disagreement with the expert is unavoidable. The scripted bot's turning while it scans depends on an internal sweep timer and a random phase that are not in the observation, so the turning classes of the aim head cannot be predicted reliably from the observation alone; their recall stays low even on the training data. This is a property of the expert, not a failure of training, and is why balanced accuracy is reported per head.

### 5.2 Stage 2: critic warm-up

The critic starts with random weights. If PPO began immediately, its first advantages would be noise, and the first policy updates would push the imitation policy in random directions. For 200,000 decisions the policy is therefore frozen and only the critic is trained (its input, the actor's memory, is detached so no gradient reaches the actor). The per-task reward statistics are warmed up at the same time. The resulting critic also starts every exploiter (Section 5.4).

### 5.3 Stage 3: curriculum PPO with a decaying imitation anchor

PPO runs for 1,000,000 decisions against each scripted tier in turn: `Recruit`, `Regular`, `Hardened`, `Veteran`. Starting with weak opponents is **curriculum learning** (Bengio et al., 2009): the agent wins often enough early on to get a useful learning signal.

**Imitation anchor.** The loss includes $c_{\text{KL}} \cdot \mathbb{E}_t[D_{\text{KL}}(\pi_{\text{IL}} \| \pi_\theta)]$ on the move and aim heads:

- **Per decision.** The divergence is computed at every decision step and averaged over steps.
- **The imitation policy keeps its own memory.** $\pi_{\text{IL}}$ is a frozen copy of the Stage 1 network that runs its own GRU over the same observations, so its action distribution at each step comes from its own memory, as it would if it were playing.
- **Move and aim only.** Movement and aiming are where imitation is strongest and where early RL updates do the most damage (a bot that forgets how to path to cover rarely gets reward to relearn it). The combat head is left free: when to shoot, swap or call a killstreak is exactly what reinforcement learning should improve on.
- **Decaying to zero.** $c_{\text{KL}}$ falls linearly from 0.05 at the start of the curriculum to 0 at its end, and stays 0 afterwards. Early on the anchor stabilises learning; by the time the agent faces the `Veteran` tier, it is free to play differently from the bot it imitated.

**Recurrent training details.** Rollouts are cut into chunks of 32 decisions; gradients flow back through at most 32 steps of memory (truncated backpropagation through time). The memory at the start of each chunk is recomputed with the current network before every epoch, so chunks never start from a memory produced by an older network ("stale" hidden states).

**Schedules.** Over all main-agent PPO decisions (curriculum and league), the learning rate falls linearly from $3 \times 10^{-4}$ to $3 \times 10^{-5}$ and the entropy coefficient from 0.01 to 0.003.

A snapshot is saved, scored (Section 7.2) and added to the opponent pool after each tier.

### 5.4 Stage 4: league self-play

The league has twelve generations. In each generation:

1. **Main agent, 375,000 decisions.** Each match picks its opponents as follows: 15% scripted `Veteran` (a fixed reference that stops the policy drifting into strategies that only work against itself); 35% the latest main snapshot; 50% a pool member drawn by PFSP (Section 2.7). All other bots in the match, teammates included, use the chosen opponent policy at temperature 0.40. After each match the main agent's normalised score against that pool member is updated (exponential moving average, $\alpha = 0.05$).
2. **Exploiter, 125,000 decisions.** The exploiter plays only against the latest main snapshot. It starts from the imitation actor with the warmed-up critic, has no imitation anchor, a constant learning rate of $2 \times 10^{-4}$ and entropy coefficient 0.005. After every generation its snapshot joins the pool. When its normalised score against the main agent reaches 0.7 (it wins 40% more often than an evenly matched player would), or after three generations, it is reset to its starting point so that it searches for a new weakness instead of polishing an old one.
3. **Main snapshot.** The main agent's snapshot is saved, scored and added to the pool.

The pool therefore holds the four curriculum snapshots, every main snapshot and every exploiter snapshot.

---

## 6. Training Data Distribution

### 6.1 Tasks

A **task** is a kind of match. Table 2 lists the eleven tasks and their base weights; each match draws a task, then a map uniformly at random.

| Task | Base weight | Match |
|---|---:|---|
| `ffa_weapon` | 0.14 | FFA, 4 bots, every bot forced to one random weapon |
| `tdm_weapon` | 0.12 | TDM, 6 bots, one random weapon |
| `gungame` | 0.12 | Gun Game, 4 bots |
| `flashlight` | 0.16 | Flashlight, 4 bots; 35% with a random weapon rule, otherwise one random weapon |
| `manhunt_hunter` | 0.10 | Manhunt, 5 bots, learner is the hunter |
| `manhunt_hunted` | 0.10 | Manhunt, 5 bots, learner is hunted |
| `rule_pistols`, `rule_snipers`, `rule_shotguns`, `rule_knives_crossbow`, `rule_rpg` | 0.052 each | the weapon rule in FFA (65%) or TDM (35%) |

### 6.2 Adaptive task sampling

*In plain terms:* the agent should practise what it is bad at. Each task keeps a running estimate of how well the agent does in it, and tasks it is losing are sampled more often.

Win rates are not comparable across tasks (an average player wins a four-player free-for-all 25% of the time but a team match 50%), so each finished match is scored relative to chance: with chance win rate $c$,

$$s = \min\!\left(1, \frac{\mathbb{1}[\text{won}]}{2c}\right),$$

which averages 0.5 for a player at the lobby's level and 1 for one that wins at least twice as often. Each task $k$ keeps an exponential moving average $m_k$ of $s$ ($\alpha = 0.03$, starting at 0.5) and is sampled with probability proportional to $w_k (0.5 + 1 - m_k)$, so a task the agent never wins is drawn three times as often as one it has mastered.

**Manhunt is not adapted.** With bots, Manhunt rounds are decided by the role: the four hunted almost always kill the single melee hunter within about half a minute. In a 48-match check, a scripted `Veteran` won 2% of matches as the hunter and 100% as hunted, and a `Recruit` 0% and 96%. These win rates say nothing about the agent's skill, and adapting on them would triple the hunter task's share of training chasing an outcome that does not depend on play. The two Manhunt tasks keep the weight of an average task ($m_k = 0.5$), and their results are also left out of the PFSP and exploiter scores.

---

## 7. Evaluation

### 7.1 Principles

- **Three disjoint match sets.** Checkpoint scores, champion selection and the final test use different random seeds, so the champion is not selected on the matches that measure it, and the final numbers are not inflated by the selection.
- **Common matches across runs.** The evaluation seeds do not depend on the training seed: every run, and every evaluated policy within a run, plays the same matches. Differences between policies are therefore not partly differences in luck.
- **Deployment conditions.** The evaluated policy plays one seat (`arena_bot_1`) in a lobby of scripted bots, through the same code path the game uses, sampling at temperature 0.40.

### 7.2 Test suites

Thirteen suites cover every mode, both Manhunt roles, the four scripted tiers and the weapon rules:

FFA vs `Recruit` / `Regular` / `Hardened` / `Veteran`; TDM, Gun Game, Flashlight, Manhunt (hunter), Manhunt (hunted), SnipersOnly, ShotgunsOnly, Knives+Crossbow and RpgMayhem, all vs `Veteran`. Matches within a suite rotate over the three maps.

For each suite we report the win rate with its Wilson interval, the **relative win rate** (win rate divided by the chance win rate; 1.0 = as good as an average player in that lobby), average kills and deaths, K/D with a bootstrap interval over matches, the damage ratio, the survival rate (matches without a death, with a Wilson interval) and the action frequencies.

### 7.3 Checkpoint score and champion selection

The **checkpoint score** is the mean relative win rate over the eight non-Manhunt suites against `Veteran`. Manhunt is excluded for the reason in Section 6.2.

- **Quick score.** Every checkpoint (imitation, four curriculum tiers, twelve league generations) is scored with 24 matches per suite, 192 matches, on the first seed set.
- **Selection.** The four best checkpoints by quick score, plus the final one if it is not among them, are re-scored with 100 matches per suite (800 matches) on the second seed set. The best becomes the **champion**. The last checkpoint of a training run is not automatically the best one: self-play can oscillate, and selection guards against shipping a policy from the downswing.

### 7.4 Final evaluation

On the third seed set, four policies play 200 matches in each of the 13 suites (2,600 matches each):

1. the **champion**;
2. the **imitation policy** (end of Stage 1), which measures what reinforcement learning added;
3. the scripted **`Veteran`** bot in the same seat, the baseline;
4. the **projected expert** (Section 4), which measures how much the imitation target loses relative to the bot it describes.

With 200 matches, a 25% win rate has a 95% interval of about ±6 percentage points and a 50% win rate about ±7.

### 7.5 Rating league

A round-robin league rates the four scripted tiers, the imitation policy, the end of the curriculum, a middle and the last league generation, the last exploiter and the champion. Every pair plays 200 matches. The matches rotate through four formats in which both sides are symmetric:

- FFA, Flashlight and Gun Game with four bots, two controlled by each side (2v2 free-for-all; the side owning the top-ranked bot wins);
- TDM, 3 v 3.

Sides swap seats every fourth match. Ratings come from the Bradley–Terry fit of Section 2.9, anchored at `Recruit` = 1000, with 95% intervals from 300 bootstrap resamples of each pair's matches. The league also produces a win-rate and K/D matrix for every pair.

### 7.6 Manhunt

Because the round outcome is decided by the role (Section 6.2), Manhunt win rates are reported but not interpreted as skill. Manhunt play is judged by survival rate as the hunted and by catches (kills) per match as the hunter, compared against the `Veteran` baseline in the same seat.

### 7.7 Multiple seeds

Reinforcement-learning results vary noticeably from one training run to another. The full pipeline is run with three training seeds ([`run_seeds.sh`](../tools/arena_rl/run_seeds.sh)). [`aggregate.py`](../tools/arena_rl/aggregate.py) reports the mean, standard deviation and range across seeds of every headline number, and plays a second league of the three champions against the scripted tiers. The champion shipped in the game is the one with the best **selection** score, chosen without looking at the final-evaluation matches, so the reported test numbers of the shipped bot remain unbiased.

---

## 8. Outputs of a Run

Each run writes everything to `tools/arena_rl/runs/<run>/` (`runs/LATEST` names the newest):

| File | Contents |
|---|---|
| `config.json` | every hyperparameter, git commit, machine, library versions |
| `metrics.jsonl` | one record per BC epoch (`bc`), DAgger round (`dagger_collect`), PPO update (`ppo`: win rate, K/D, return, entropy, imitation KL, PPO KL, clip fraction, explained variance, learning rate, action histograms, per-task statistics, reward scales), checkpoint score (`score`), exploiter generation (`exploiter`), pool state (`pool`) and task-sampler state (`tasks`) |
| `checkpoints/` | every snapshot as game-loadable JSON (actor) and `.pt` (actor and critic) |
| `scores.json` | quick scores of all checkpoints |
| `eval/selection.json` | selection scores and the champion |
| `eval/{champion,imitation,veteran,expert}.json` | final evaluation, all 13 suites |
| `eval/league.json` | ratings, intervals, win and K/D matrices |
| `eval/parity_*.json` | C#/PyTorch forward-pass agreement |
| `telemetry/` | position heatmaps per map and replays with action probabilities, memory and critic values |
| `champion.json` | the champion, ready for `content/data/arena_neural_policy.json` |
| `summary.json` | the headline numbers of everything above, collected for the paper |
| `report.html` | interactive report of the run |
| `train.log`, `status.json` | console log and current stage |

A run saves its state after every block (imitation, warm-up, each tier, each league generation, selection, evaluation, league), so an interrupted run resumes from its last completed block with `train.py --resume <run directory>`.

---

## 9. Limitations

1. **Shorter matches than the game's defaults.** Training and evaluation matches last 60 seconds, while the game's lobby defaults to 300 seconds with a score limit (120-second rounds in Manhunt). Moment-to-moment play is the same, but the bot never practises managing a long match or a score race.
2. **Manhunt balance.** With bots the hunted side wins almost every round. The agent can still learn to survive longer as the hunted and to catch more prey as the hunter, but the round outcome cannot measure it.
3. **Expert projection.** The imitation target is the scripted bot projected onto 23 discrete actions. The projected expert measures what this loses in aggregate, but not where; some fine aiming and movement is necessarily coarsened.
4. **Shared opponent policy.** In training against a neural opponent, every other bot in the match, teammates included, runs that opponent's policy. The agent therefore rarely practises with teammates of a different style than its opponents.
5. **Not a two-player zero-sum game.** The game-theoretic motivation for fictitious play and exploiters assumes one; free-for-all and team modes are not.
6. **Single machine, modest budget.** Ten million decisions on a laptop is small by the standards of game RL. Three seeds give a first estimate of run-to-run variance, not a precise one.

---

## Appendix: Policy layout 2

Sections 3 to 7 describe layout 1, the policy whose results this report gives. Layout 2 changes the agent
and the training setup as follows. Layout-1 policies still load and play in the game.

**Observation.** [`ArenaNeuralObsV2.cs`](../src/OpenSandbox2D/Arena/ArenaNeuralObsV2.cs) builds 222 floats: a 102-float
global block and four 30-float enemy slots.

- **Global block:** vitals, the active weapon and the other carried weapon with its own magazine, own injuries
  (one-armed, disarmed, bleeding), killstreak readiness, mode and role, the clock and score line, 12 wall rays,
  cover, radar, nearest ally, and a 26-float legal-action mask.
- **Enemy slots:** each holds what the bot knows about one enemy, kept by
  [`ArenaEnemyTracker`](../src/OpenSandbox2D/Arena/ArenaEnemyTracker.cs). That is the last seen or heard
  position, velocity, time since contact, health, armour, weapon class, whether it is reloading, its injuries
  (leg speed scale, one arm, disarmed, bleeding), its Manhunt role, and the kills between the two
  (head-to-head history over the match).
- Slot 0 is the current target when it is visible. The other slots are sorted by visibility, then recency, then
  distance. A sighting is forgotten after 12 s.

**Network.** A shared Linear(30→64) + tanh encodes every present slot. The results are max-pooled, which makes
the network independent of slot order. The global block, the raw slot 0 and the pooled vector (196 floats) pass
through Linear(192) + tanh and a GRU(192). Three heads follow: move (14), aim (7) and combat (5).

**Strategic movement.** Three new move actions:

- Flank Left and Flank Right path to a point about 70° around the most recent threat, at 80 to 200 px.
- Retreat paths 176 px away from the threat.

All three use A* paths and re-plan every 0.6 s.

**Action masking** (Huang & Ontañón, 2020). Logits of illegal actions are set to −10⁹ in C# and in PyTorch.
Illegal actions are:

- firing without a target in sight and range, or an RPG at under 62 px;
- reloading a full magazine;
- swapping while reloading;
- a killstreak that is not ready;
- cover, flank or retreat with no known threat.

The expert's illegal labels are dropped from the imitation loss.

**Memory.** Decisions run at 10 Hz. The GRU state is kept for the whole match, across deaths and Manhunt
rounds. Truncated BPTT uses 128 steps (12.8 s), and imitation sequences cover whole matches.

**Fixes.**

- Swapping weapons used to refill the magazine. The champion exploited this and pressed Swap about 30% of the
  time. Each weapon now keeps its own magazine.
- Reward: the death penalty is −0.6, down from −1.2. Dying already costs the respawn time, and the large penalty
  taught the bot to protect its K/D instead of winning: K/D rose from 1.3 to 1.7 while the win rate stayed flat.
  Dense terms are now given per second, so they do not depend on the decision rate.
- Learning rate 3·10⁻⁴ → 10⁻⁴ and entropy 0.006 → 0.002 over the curriculum, then held constant through the
  league. Before, the learning rate decayed to 3·10⁻⁵ and PPO stopped moving the policy (clip fraction 0.001).

**Manhunt 1 v 1.** Manhunt is trained, scored and rated one hunter against one hunted. With 4 hunted against
1 hunter the role decided the round. In 60 matches each against a scripted Veteran:

| Hunter | Hunter wins |
|---|---|
| Veteran | 42% |
| Recruit | 40% |
| layout-1 champion | 47% |

The layout-1 champion as the hunted won 83%. The outcome now depends on play, so both Manhunt tasks are
adaptive and both Manhunt suites count in the checkpoint score. The league plays each pair in Manhunt from both
roles.

## 10. References

1. Bengio, Y., Louradour, J., Collobert, R., & Weston, J. (2009). Curriculum learning. *ICML*.
2. Bradley, R. A., & Terry, M. E. (1952). Rank analysis of incomplete block designs: I. The method of paired comparisons. *Biometrika*, 39(3/4), 324–345.
3. Brown, G. W. (1951). Iterative solution of games by fictitious play. In *Activity Analysis of Production and Allocation*. Wiley.
4. Cho, K., van Merriënboer, B., Gulcehre, C., et al. (2014). Learning phrase representations using RNN encoder-decoder for statistical machine translation. *EMNLP*.
5. Efron, B. (1979). Bootstrap methods: another look at the jackknife. *Annals of Statistics*, 7(1), 1–26.
6. Hunter, D. R. (2004). MM algorithms for generalized Bradley–Terry models. *Annals of Statistics*, 32(1), 384–406.
7. Kingma, D. P., & Ba, J. (2015). Adam: A method for stochastic optimization. *ICLR*.
8. Lowe, R., Wu, Y., Tamar, A., Harb, J., Abbeel, P., & Mordatch, I. (2017). Multi-agent actor-critic for mixed cooperative-competitive environments. *NeurIPS*.
9. Pinto, L., Andrychowicz, M., Welinder, P., Zaremba, W., & Abbeel, P. (2018). Asymmetric actor critic for image-based robot learning. *RSS*.
10. Robinson, J. (1951). An iterative method of solving a game. *Annals of Mathematics*, 54(2), 296–301.
11. Ross, S., Gordon, G., & Bagnell, D. (2011). A reduction of imitation learning and structured prediction to no-regret online learning. *AISTATS*.
12. Schulman, J., Moritz, P., Levine, S., Jordan, M., & Abbeel, P. (2016). High-dimensional continuous control using generalized advantage estimation. *ICLR*.
13. Schulman, J., Wolski, F., Dhariwal, P., Radford, A., & Klimov, O. (2017). Proximal policy optimization algorithms. arXiv:1707.06347.
14. Sutton, R. S., McAllester, D., Singh, S., & Mansour, Y. (2000). Policy gradient methods for reinforcement learning with function approximation. *NeurIPS*.
15. Vinyals, O., Babuschkin, I., Czarnecki, W. M., et al. (2019). Grandmaster level in StarCraft II using multi-agent reinforcement learning. *Nature*, 575, 350–354.
16. Wilson, E. B. (1927). Probable inference, the law of succession, and statistical inference. *Journal of the American Statistical Association*, 22(158), 209–212.
17. Yu, C., Velu, A., Vinitsky, E., et al. (2022). The surprising effectiveness of PPO in cooperative multi-agent games. *NeurIPS*.
