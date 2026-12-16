# NPC AI

Host-authoritative, pure-C# layered AI under `src/OpenSandbox2D/Npc/` (namespace `OpenSandbox2D.NpcAi`), keyed by `PlayerId` so solo play and LAN co-op share one simulation path. Dead NPCs stop AI.

## Architecture Pipeline

1. **Spatial & Navigation (`Npc/Navigation/`)**
   - `NavGrid` (cached per `TileMap` in `NavGridCache`, rebuilt on map load or `RestampDecorCollision`): bakes both `TileMap.Collision` and prop `SolidBoxes`, terrain traversal costs (sidewalks/plazas preferred over mud/grass/rail), 4-bit cover adjacency masks, and unified DDA + AABB line-of-sight (`HasClearSight`) matching `CombatSystem.FirstWall`.
   - `AStarPathfinder` + `NavScratch`: zero-allocation generation-stamped weighted A* with safe body-width waypoint smoothing.
   - `TacticalField`: single-pass bounded BFS flood for fleeing, cover, flanking, and wandering.
   - `NpcLocomotion`: variable paces (`Stroll`, `Walk`, `Hurry`, `Sprint`), smooth vector steering, soft crowd separation, corner-slide assist, and delta-time stuck recovery.
2. **Cross-Map Commuting (`Npc/Travel/`)**
   - `WorldNavGraph` (door + `StationCatalog` graph) & `CommutePlanner`: NPCs walk through doors and across town in real time on active maps, and progress smoothly via lightweight Abstract LOD off-map.
   - `Sleep`, `fx hour`, `npc_goto`, and save load still call `SnapToSchedules` for instant placement and facing.
3. **Sensory Perception & Fast-Decay Memory (`Npc/Perception/`)**
   - `WorldPerceptionFrame`: multi-player `PlayerObservation[]` + discrete `WorldStimulus[]` (`Gunshot`, `BulletNearMiss`, `NpcDamaged`, `NpcKilled`, `PanicShout`, `DoorUsed`).
   - Vision cones (with night modulation and close peripheral awareness), gunshot/near-miss hearing, bounded panic contagion (depth ≤ 2), one-time corpse discovery, and **aimed-weapon reactivity** (only when `GunDrawn` is pointed directly at the NPC for ≥ 0.28 s).
   - Per-`PlayerId` `ThreatRecord` memory decays quickly (`Unaware ↔ Suspicious ↔ Alerted ↔ Searching ↔ Cautious`); panic and pursuit naturally die out within seconds and reset on sleep/reload.
4. **Tactical Combat & Door-Seeking Panic (`Npc/Combat/`)**
   - `FleeTactics`: panicked civilians actively flee toward and **through nearby safe doors** into interiors, shelter briefly until panic dies out, or `Cower` when cornered.
   - `CombatTactics` + `TacticalReservations`: defensive & aggressive archetypes claim non-overlapping cover/vantage tiles, **telegraph shots** before firing, pace magazines/reloads, sidestep allies in the line of fire, support per-NPC weapons (`ShotRequest.WeaponId`), and briefly sweep `LastSeenPos` when LOS breaks before letting pursuit die out.
   - `Ignore` (`Stoic`) NPCs stay calm, glance toward gunfire/aim, and drop character barks.
5. **Goal Arbitration, POIs & Social Town Life (`Npc/Decision/`, `Npc/Social/`)**
   - `GoalSelector`: priority-banded utility arbiter with inertia (`Dead / DialogueLock` > `Combat / Flee / Cower / Search / Stoic` > `WarnAim / Corpse / Investigate` > `Commute / Schedule / SocialChat / UsePoi / Wander / Idle`).
   - Dialogue pauses the speaking NPC, faces the player, and tracks `BusyWithPlayerId` for LAN.
   - `PoiRegistry`: auto-discovers map benches, kiosks, slot machines, notice boards, and graves with exclusive reservations.
   - `SocialCatalog` + `SocialDirector` (`content/data/npc_social.json`): English-only character barks and cast cross-link interactions (`chat`, `avoid`, `watch`, `rival`) rendered via `WorldBarkOverlay` (capped at 3 concurrent barks).

## Data (`content/data/npcs.json` & `content/data/npc_social.json`)

All new fields in `npcs.json` are optional and backward-compatible:

- `places.<name>`: `{ "map", "x", "y", "facing"? }`
- `schedule[]`: `{ "from", "to", "place", "do", "when"? (StoryCondition), "facing"?, "priority"?, "patrolPlaces"? }`
- `do`: `sleep` | `work` | `idle` | `wander` | `patrol` | `observe` | `socialize`
- `panic`: `flee` | `fight` | `ignore`
- `combat` (optional): `{ "style": "coward|defensive|aggressive|stoic", "weapon", "preferredRangeMin", "preferredRangeMax", "telegraphSeconds", "fireInterval", "burstMagSize", "reloadSeconds", "fleeHealthRatio", "fleeThroughDoors" }`
- `perception` (optional): `{ "sightRange", "sightFovDeg", "peripheralRange", "hearingScale", "aimReactRange", "aimConeDeg" }`

## Debug Tooling

- **F1 overlay**: shows nearest or inspected NPC's `Goal(Alert)`, map/place, reason, path length, and active threat count.
- **Console (`~`)**:
  - `npc debug [on|off]` — toggle world-space path polylines, vision cones, LOS rays, claimed cover tiles, and POI markers.
  - `npc inspect <id|off>` — pin an NPC in F1 and print its brain summary.
  - `npc walk <id> <place>` — trigger real A* / cross-map commute to a named place.
  - `npc_goto <id> <place>` — instant teleport to a named place.
  - `npc alert <id>` / `npc calm` — trigger or clear alert states for testing.
