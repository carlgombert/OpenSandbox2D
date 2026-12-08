# NPC AI

Host-authoritative brain: **schedules are the default layer; combat panic is a temporary interrupt.** Dead NPCs stop AI. Player-triggered panic only — no NPC-vs-NPC combat.

## Modes

| Mode | Meaning |
| --- | --- |
| `Schedule` | Follow the current hour’s place + activity |
| `Panic` | Flee or fight (from `panic` in data); overrides schedule |
| `Dead` | No AI |

Transitions: gunfire/hit → `Panic` (except `ignore`); calm → `Schedule`; health 0 → `Dead`.

## Data (`content/data/npcs.json`)

- `map` / `x` / `y` — boot spawn (fallback if schedule missing).
- `tier` — `key` | `regular` | `background`.
- `places` — named anchors `{ "map", "x", "y" }`.
- `schedule` — list of `{ "from", "to", "place", "do" }` with wrap-aware half-open hours `[from,to)` in `[0,24)`.
- `do` — `sleep` | `work` | `idle` | `wander`.
- `panic` — `flee` | `fight` | `ignore`.

Background NPCs: one place, usually `wander`, no dialogue.

## Movement

1. Resolve schedule block for `WorldClock.Hour`.
2. Target place on **another map** → teleport to that tile (`Collision.ResolveWalkableSpawn`), clear path.
3. Same map, not at tile → 4-dir BFS path; walk waypoints.
4. On arrival: sleep/work/idle stand; wander picks a nearby walkable tile, pauses, repeats.
5. `fx hour` / clock jump → re-resolve immediately (teleport if map differs).

NPCs do not block each other (soft occupancy).

## Panic

- Alert radius from gunfire/hits.
- Flee: path / axis push away from threat; unstick if jammed.
- Fight: shoot only within range and clear tile LOS (Bresenham).
- Calm: after enough time with the threat outside calm radius → resume schedule and repath.

## Shop hours

`shops.json` may include `owner` and `hours: { "open", "close" }`. Shop is open iff:

1. Hour is in `[open, close)` (if hours set), and
2. Owner is alive, on the shop map, with `Activity == Work` (if owner set).

## Runtime

- `NpcWorld` ticks **all** NPCs every frame (off-map included).
- `WorldScene` draws / talks / hits only NPCs whose current `MapId` matches the open map.
- Code lives in `src/FreeTown/Npc/` (namespace `FreeTown.NpcAi`, pure C#). Combat helpers stay in `Combat/NpcPanic.cs`.

## Debug

- F1 overlay: nearby NPC mode / activity / place when available.
- Console: `npc_goto <id> <place>` teleports an NPC to a named place.
- `fx hour <0..24>` jumps the clock (existing).
