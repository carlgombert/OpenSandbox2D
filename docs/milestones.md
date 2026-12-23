# Kafkaesque Adventures in Transnistria and the Greater Eastern Europe — milestones

**Current: 6 — Ride** (station building + rails + beach/farm maps)

LAN (milestone 7) is postponed until the single-player loop is basically finished (after Fill / into Polish). Skip it when advancing Current.

Do not begin the next milestone until the current one’s exit criteria pass and the work is committed.

## Exit criteria

| # | Milestone | Scope | Exit criteria |
| --- | --- | --- | --- |
| 0 | Setup | Repo, MonoGame DesktopGL, AGENTS.md, render target, scene manager, debug overlay, screenshot hotkey, console | Scaled window opens; F1 overlay and a console command work |
| 1 | Walk | Tiled town map, movement, collision, camera, doors | Walk the town; enter and leave 3 buildings without clipping |
| 2 | Talk | Dialogue box, English lines, choices, conditions, JSON loader | 3 NPCs with branching dialogue; one item-gated choice; English on screen |
| 3 | Shoot | Pistol, projectiles, health, death/drops, panic, shotgun, rifle | Kill any NPC; shop/dialogue gone; stable with 30 NPCs |
| — | Art | Palette-index tiles, autotile, TileAtlas, first town/interior pack | Walk town + interiors; tiles read as patterned art, not flat color blocks |
| 4 | Decorate | Catalog, shop, grid placement, rotate, remove, save/load | Furnish apartment, quit, reload, same layout |
| 5 | Gamble | Blackjack, roulette, slots, wallet/chips | Payout tests pass; each game playable with real money |
| 6 | Ride | Train line, stations, tickets, ride scene | Ticket between 3+ stations |
| 7 | LAN | Discovery, host/join, input sync, remote players, host authority | Two LAN machines: walk and shoot in the same town |
| 8 | Fill the town | Districts, cast tiers, schedules, shops, jobs | 5 districts; 10 key + 20 regular characters; NPC AI in [npc-ai.md](npc-ai.md) |
| 9 | Polish | Sound, art, title, settings, saving, LAN lobby polish | Friend-playable build, including LAN |

Each milestone should be playable and fun on its own before moving on. Full design: [concept.md](concept.md).

## Git commits

Work in small, verifiable commits. Never stack a new feature on a broken or uncommitted build.

### When to commit

1. **Slice commit** — After a single feature slice builds, the human playtests it, and it works. One commit per slice.
2. **Milestone gate commit** — When exit criteria fully pass: update this file’s `Current:` line to the next milestone, and commit (either as the final slice commit or a dedicated `complete milestone N` commit).
3. **Fix commit** — After a verified bug fix from a playtest report. Keep fixes separate from new features when practical.

Agents commit **only when the user asks** (for example “commit this slice” or “milestone 1 is done, commit”).

### Message style

- Short, imperative, focus on why.
- **No milestone prefixes** (`m0:`, `m7:`, etc.) and **no AI `Co-Authored-By:` trailers** (Claude, Cursor, Copilot, etc.).
- Enforced automatically by `.githooks/commit-msg` (enable in a fresh clone with `git config core.hooksPath .githooks`).
- Examples:
  - `add SceneManager and fixed render target`
  - `load dialogue graphs from JSON`
  - `complete combat milestone — panic and death drops`
  - `fix furniture rotation snapping off-grid`
  - `add LAN host discovery and join lobby`

### Recovery

- Prefer reverting to the last green commit over patching forward when the agent goes sideways.
- Do not amend pushed history. Do not force-push `main`.
