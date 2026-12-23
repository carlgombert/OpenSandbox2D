# Regional Economy & Stock Market Design

## Overview

The **Dniester Regional Exchange** models the early-2000s economy of **Rîbniţa** and the wider Dniester / Transnistria industrial corridor. Computers in the player's flat and around town connect to the exchange terminal, allowing players to follow regional business news, inspect charts, and trade shares through their existing wallet.

The exchange lists 34 companies across 9 sectors. Every in-game business in Rîbniţa and Moscow is listed (RecWell, Bar & Casino, Casino Troika, Como Tap, Chipotle Grill, Town Aquarium, Malaya Sportivnaya Arena, Family Clinic, Ivan's Furniture, Gun & Surplus, Barber & Apparel, Moscow Central Hotel, Pressworks, Collective Mills, Rail Freight, Terminus Customs, and State Bank), paired with major regional enterprises and direct competitors. Every stock defines one or more named competitors (`competitors` in `stocks.json`): when trouble hits a business — such as a shootout, clearing out a venue, or a disruptive mission — customers shift and its rivals gain automatically (`competitorShift` in `exchange.json`).

All economic configuration lives in `content/data/market/*.json`.

## Sectors & Dependencies

| Sector | Role in the Region | Primary Macro Exposures |
| --- | --- | --- |
| `steel` | Electric-arc metallurgy, cement, metal stamping | Hurt by high energy & customs friction; helped by weaker ruble |
| `energy` | Thermal power generation, gas and grid delivery | Helped by energy tariff increases and winter demand; rate-sensitive |
| `spirits` | Brandy and wine distilling for regional export | Helped by weaker ruble and strong harvests; hurt by customs delays |
| `agriculture` | Grain elevators, dairy, flour milling | Strong seasonal cycle (summer/autumn harvest) |
| `textiles` | Cotton spinning, weaving, garment exports | Hurt by high energy and customs friction; helped by weaker ruble |
| `logistics` | Rail freight, passenger rail, border forwarding | Tracks industrial output, grain harvest, and customs friction |
| `banking` | Commercial credit, currency settlement, deposits | Sensitive to base rate, inflation, and industrial health |
| `telecom` | Fixed-line telephony, dial-up internet, early mobile | Defensive cash flows; moderately rate-sensitive |
| `commerce` | Local hospitality, gaming, retail, property | Domestic demand; directly exposed to local unrest and crackdowns |

### Supply-Chain & Contagion Links (`links.json`)

Shocks to one sector propagate to downstream and related sectors using directed weights:

- **Energy -> Steel (-0.32), Textiles (-0.18), Commerce (-0.12):** Higher electricity and gas costs compress industrial and retail margins.
- **Steel -> Logistics (+0.35), Energy (+0.22), Banking (+0.20):** Mill runs drive rail freight volume, power demand, and commercial loan performance.
- **Agriculture -> Spirits (+0.30), Logistics (+0.20):** Harvest quality feeds distilleries and fills grain cars.
- **Logistics -> Steel (+0.18), Textiles (+0.16), Spirits (+0.15):** Rail and border bottlenecks slow exports and raw-material deliveries.
- **Banking -> Commerce (+0.25), Steel (+0.15) and Commerce -> Banking (+0.15):** Credit conditions and local delinquencies reinforce each other.

## Price Model

The exchange steps on `WorldClock` game time every `tickHours` (default 15 game minutes). Macro factors, news, rumours, and scheduled events advance continuously even when the exchange is closed; trading is open Monday–Friday 09:00–17:00, so overnight and weekend developments show up as opening gaps.

Each stock tracks a **fair value** $V_t$ and a **traded price** $P_t$, plus a **GARCH(1,1) variance multiplier** $h_t$:

1. **Macro & Seasonal Drift:** Five macro factors (`gas_energy`, `fx_rate`, `inflation`, `base_rate`, `customs`) evolve via mean-reverting random walks with seasonal drift and occasional jumps. Each stock's fair value moves according to its sector's factor exposures and seasonal drift.
2. **Noise & Volatility Clustering:** Every tick combines a market-wide shock, a sector shock, and an idiosyncratic shock scaled by $\sqrt{h_t}$. A share (`permanentNoise`) moves fair value permanently while the remainder is short-term noise that mean-reverts toward fair value (`reversion`). Large returns push $h_t$ upward (`volReaction`) and decay gradually (`volPersistence`), producing calm stretches and turbulent stretches.
3. **Fat-Tailed Jumps:** Rare large jumps arrive as a Poisson process (more frequent for smaller, less liquid stocks) with Student-$t$ ($\nu = 3$) magnitudes.
4. **Momentum & Overreaction:** A decaying market mood feeds a small momentum term. News shocks land with a random immediate reaction ratio between `reactionMin` (0.45, initial underreaction followed by drift) and `reactionMax` (1.35, initial overshoot that settles back).
5. **Liquidity & Player Price Impact:** Thinly traded small-caps have wider bid-ask spreads (`baseSpread + spreadPerThinness * thinness`) and move when a player executes a large order via a square-root impact law:
   $$\Delta \ln P = \pm k \cdot \sigma_{\text{daily}} \cdot \sqrt{\frac{\text{order value}}{\text{daily turnover}}}$$
   Trade impact decays exponentially with `impactHalfLife`.

## Calendar Events & Subtle Effects

- **Seasons (14 game days each):** Spring, Summer, Autumn, Winter shift energy demand, agricultural drift, and retail activity.
- **Harvest Report:** Mid-autumn yields a good, average, or poor harvest shock across agriculture, spirits, and rail freight.
- **Central Bank Rate Meetings (every 14 days):** Adjusts `base_rate` in 0.25–0.50 point steps when inflation or currency pressure drifts away from target.
- **Quarterly Earnings & Dividends (every 21 days):** Companies report earnings beats, misses, or in-line results on staggered days and pay quarterly dividends (`dividendYield / 4`) directly to shareholders' wallets.
- **Rumours:** Periodically surface on a company with a partial initial move; 1–3 days later the rumour is confirmed (remaining move lands) or denied (initial move reverses plus a small hangover).

## Big In-Game Events

In-game events (shootouts in town or at specific businesses, police wanted-level crackdowns, arrests, deaths of key townspeople, casino big payouts, train departures, factory shifts, arena matches, and story milestones) are routed through `EventBus` to `content/data/market/events.json`.

All game-event shock magnitudes are multiplied by a single tuning knob, `gameEventImpactScale` (default `2.2` in `exchange.json`), so player actions produce visible, consequential market swings without rewriting individual rules.

## Determinism, Saves & LAN

- The engine uses a deterministic 64-bit PRNG (`SplitMix64`) seeded on new games, so unit tests are repeatable while gameplay sessions vary.
- Full market state (prices, fair values, volatility, candle history, macro factors, active shocks, active rumours, news ticker, and per-player portfolios) persists in `SaveData`.
- In LAN co-op, the host runs the sole authoritative `MarketEngine`, keeps one `Portfolio` per player id (`0..3`), broadcasts compact snapshots to guests, and validates/executes guest trade requests over `NetProtocol`.

## Rebounds after in-game events

An in-game event's move is split into lasting damage and a temporary part, as real markets split news about a company's value from fear, forced selling and disruption.

- **The whole hit lands at once.** The price reacts to the full move (with the usual random over- or underreaction).
- **Only `permanentShare` stays.** The rest drifts back, in both fair value and price, with half-life `recoveryHalfLifeHours`. Recovery that happens while the exchange is shut lands as a gap at the next open.
- **The share is uncertain.** It is drawn within ± `permanentShareSpread` of its mean, so some crashes stick and some bounce back fully.
- **Repeated trouble sticks.** Each earlier bad-news incident at the same company within `repeatWindowHours` adds `repeatPermanentStep` to the share (up to `maxPermanentShare`).
- **Routine events stop being news.** A rule with `repeatFade` moves the market less each time it repeats within `repeatWindowHours` (the move is scaled by `repeatFade` to the power of earlier firings). Arena matches use 0.55: the second match in four game days moves ARNA about half as much, the third under a third, so the Arena can't be farmed for share price.
- **Sometimes it gets worse.** With odds `followUpChance`, a smaller second hit (`followUpScale` of the first) arrives 18–48 game hours later with a follow-up headline. This gives the occasional bounce that then falls lower, so buying after a crash is a risk, not a sure thing.
- **Macro factors are left alone.** Events that move energy prices or the currency already recover as the factor drifts back to normal. Background news, earnings, rumours and harvests stay fully lasting.

Defaults per event type are in `exchange.json` (`eventPersistence`); any rule in `events.json` can override `permanentShare`, `recoveryHalfLifeHours` or `followUpChance`.

| Event | Lasting share | Recovery half-life |
|---|---|---|
| Casino swings | 5% | 1 day |
| Police wanted / detained | 10–15% | 1.5 days |
| Shootout at a business | 20% | 2.5 days |
| Staff killed (unnamed) | 30% | 4 days |
| Named key person killed | 55% | 7 days |
| Business cleared out | 65% | 6 days |
| Story outcomes | 80% (temporary setbacks 25–40%) | 7 days |
| Weather | storm 15%, rain 25%, drought 80%, frost 70% | 1.5–7 days |

## Owning a business (>50% of the shares)

Every stock has `sharesOutstanding` in `stocks.json`. Control is strictly more than half (`TotalShares / 2 + 1`), so only one player can hold it, even in LAN. Players together cannot hold more than the total, so rivals race for the float.

- **The office door only exists while you own the business.** `BusinessEngine.GetActiveOfficeDoors` returns nothing below control; `WorldScene` adds the door (`TileMap.SetDynamicDoors`) and the `office_exec_door` prop only then, and removes both when you sell down. Regional (off-map) companies share one Regional Holdings Suite, entered from Administration or the Moscow Registry.
- **Offices** are generated by `tools/artgen/maps_offices.py` (`office_<ticker>`) and are decorable (furniture defaults in `furniture.json`). Their decor value is the office prestige (0 to 100), which raises daily profit a little and unlocks some message replies. The desk terminal opens the owner's office software for that company.

### The owner's office software

A full-screen desktop app (`Ui/Business/OwnerApp*.cs`, an `IFullScreenDesktopApp`) in each company's own colours (`brand` in `companies.json`). It is meant to be fun to visit and never a chore: ignoring a business costs nothing.

- **The safe.** Every day the company puts its profit in the safe, up to 10 days' worth. **Collect** pays the owner their share (their % of the shares); the rest goes to the other shareholders. Daily profit = market cap × 0.3% × star multiplier × (1 + 10% per project + prestige + 5% per partnership + manager bonus).
- **Stars and buzz.** Jobs, projects, message replies and camera moments earn buzz. Buzz gives 1–5 stars (`BusinessStars`), and each star raises daily profit. Stars never drop.
- **Shop camera.** A live view of the floor: shoppers come in at a rate that follows the stars and the hour. Small moments pop up while you watch (a regular leaves a tip, a child waves). Clicking one gives a little buzz, up to 6 a day (`moments.json`).
- **Jobs** (`jobs.json`). Up to 3 a day, picked the same way for everyone. Taking one logs off the computer and starts a mission in the `business` journal group, with a marker on the map:
  - Every in-town company has a **counter shift**: the `counter` minigame (`CounterShift` rules, `CounterShiftScreen`) at the venue's real counter, using the company's products. A shift pays half to full wages depending on how it went. Nobody fails.
  - **Errands** reuse world mechanics: catching the farm's hens, deliveries by train, the squat rack.
  - One job at a time. Dropping one costs nothing. Jobs run in solo games only, because LAN co-op runs no missions.
- **Projects** (`upgrades.json`). Each opens at a star level and adds real props to the shop floor (and a fixture on the camera). Paid from the safe first, then your pocket.
- **Messages from the manager** (`memos.json`). One at a time, a question with no wrong answer. Every reply earns buzz; some cost money. An unanswered message goes away after 7 days.
- **Partners.** Owning both ends of a `links.json` pair, or a company and its rival, adds 5% a day to each. The page lists which companies would pair with the one you're viewing.
- **Quarterly results** replace the random surprise only after 5 days of control. A quarter with 120+ buzz beats the forecast (+3–8%). A quiet quarter comes in on forecast, slightly up. It is never a miss.
- **Content generator.** `tools/gen_business_jobs.py` writes `jobs.json`, `business/minigames.json`, `content/story/spots_business.json` and the `content/story/missions/90_biz_*.json` missions from one table. Edit the table and re-run it rather than editing the output.
- Code: `src/OpenSandbox2D/Business/`, `Game1.Business.cs`, `Game1.BusinessJobs.cs`, `Ui/Business/`, LAN in `Net/*Business*`. Tests: `BusinessEngineTests`, `CounterShiftTests`, `BusinessNetTests`. Screenshot harness: `--ui business[:projects|:partners|:message|:empty|:job]`, `--ui minigame:biz_chpt_lunch_rush@20`.
