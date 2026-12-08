# Свободный Город (Free Town)

*Working title. Game concept document, v0.1*

## 1. One-line pitch

A 3/4 top-down (three-quarters view) pixel-art sandbox set in a fictionalized Pridnestrovian Moldavian Republic, where you can decorate a home, gamble in a casino, ride the town train, talk to dozens of Russian-speaking locals, and shoot anyone you like — alone or with friends on the same LAN. The game has no fixed tone: it is absurd in whatever way you choose to play it.

## 2. Design pillars

1. **Do whatever you want.** The game never tells you what the story is. Every system is a toy, and the player decides whether the day is cozy, criminal, or ridiculous.
2. **Sandbox first.** There is no required story and no persistent world state to track. Systems work in the moment: shoot, gamble, decorate, ride.
3. **Everything is a place you can walk into.** Every building is enterable and every character is talkable.
4. **Small, dense, readable.** One compact town with lots of detail beats a huge empty map.
5. **Bilingual by design.** Russian first, English below, everywhere.
6. **LAN multiplayer.** Drop-in co-op on the local network. Same toys, shared town, no online account or matchmaking.

## 3. Tone: deliberately undefined

There is no authored mood. Instead, the game supplies **tone-neutral ingredients** and lets the player's actions set the mood:

- NPC dialogue is written to be sincere and matter-of-fact. It stays flat in the face of absurd events, which is where the humor comes from.
- Systems are consistent but unserious about consequences. You can be a polite homebody, a high-roller, a gunman, or all three in one afternoon.
- No morality meter, no reputation system, no "good ending" or "bad ending". The world does not keep score.
- Music and visuals stay stylistically consistent regardless of what happens on screen.

## 4. Setting

A **fictionalized** version of Transnistria (Pridnestrovie): Soviet-era apartment blocks, monuments, a river, markets, a railway line, and a thick layer of post-Soviet atmosphere.

- The town and its people are invented. No real politicians or public figures appear.
- The setting is texture, not a political statement. Place names, currency, and signage can be playfully altered.
- Research real architecture, street furniture, shop signs, and everyday objects to give the town authentic visual detail.

## 5. Perspective and visuals

- **View:** **not** flat / bird’s-eye top-down. The camera is a **3/4 top-down orthographic projection** (also called **three-quarters view**), similar to Stardew Valley: ground plane from above, southern facades and faces readable, roofs and northern backs visible. Tile-based maps.
- **Art:** pixel art on a fixed small palette (16 to 32 colors) for visual consistency.
- **Tile size:** 16x16 for terrain and furniture, with characters around 16x32.
- **Portraits:** larger, more detailed face portraits (around 64x64) shown in dialogue, with a few expression variants per character.
- **Interiors:** each building is its own small scene.

## 6. Core loop

There is no required loop, but the default flow looks like this:

1. Wake up in your apartment.
2. Go out into town. Talk, trade, wander, or cause trouble.
3. Make money through jobs, gambling, favors, theft, or crime.
4. Spend it on furniture, guns, or ammo.
5. Return home, rearrange the room, sleep.
6. Repeat, or do something else entirely.

## 7. Systems

### 7.1 Movement and world

- Free 4 or 8-direction movement with tile-based collision.
- Day/night cycle with shop hours and NPC schedules.
- Doors transition into interior scenes.
- Town split into several districts (see section 8).

### 7.2 Dialogue

- Stardew-style layout: a character portrait beside a text box.
- Each line is shown **in Russian first, with the English translation below.**
- Fallout-style choice menus: several response options, some gated by stats or items (for example Charm, Intimidation, Luck, or a held item).
- Dialogue outcomes can start quests, change prices, open or close doors, or turn a conversation into a fight.
- Data-driven: dialogue lives in JSON or similar files, one entry per line with `ru` and `en` fields. This makes it easy to proofread and extend.

```
{ "speaker": "Бабушка Нина",
  "ru": "Ты опять без хлеба пришёл?",
  "en": "You came without bread again?",
  "choices": [ ... ] }
```

**Note:** all Russian text should be reviewed by a native speaker before release.

### 7.3 Combat and "shoot anyone"

- Real-time three-quarters-view shooting, aim with mouse or stick.
- Small weapon roster to start: pistol, shotgun, rifle.
- **Anyone can be shot**, including named characters and shopkeepers.
- Dead NPCs drop their items and stay dead. Their shop, quests, and dialogue are unavailable from then on.
- Nearby NPCs use a simple panic behavior chosen per character type: flee, fight back, or ignore.
- No police, factions, or grudges. The sandbox stays simple.
- Violence is one option among many, never the only path.

### 7.4 Casino

A large, enterable building with multiple rooms.

- **Roulette:** real odds, standard bets.
- **Blackjack:** standard rules, optional card counting with risk.
- **Slots:** several themed machines with different payout profiles.
- Stretch games: poker, dice, a back-room game with higher stakes.
- A casino owner and staff as recurring characters.
- Gambling can lead to debts, which lead to dialogue, which lead to consequences.

### 7.5 House decorating

- Grid-based furniture placement in your apartment (and later other properties).
- Catalog of items from shops and from the world: furniture, rugs, wall items, trophies, appliances.
- Rotate, move, and remove items freely.
- Items have light gameplay effects so decorating matters: storage, rest bonuses, visitor reactions.
- NPCs can visit and comment on your decor, or react to what's displayed.

### 7.6 Train

A local train line that **moves the player between areas within the town**.

- Several stations across districts.
- Buy a ticket, board, ride a short scene, exit at the next stop.
- Doubles as a place for encounters: passengers, conductors, ticket inspectors, random events.
- Optionally a place to sleep, trade, or cause trouble.

### 7.7 Economy

- One currency, a handful of shops, wages from jobs, prices that respond to your reputation.
- Money is spent on furniture, weapons, ammo, train tickets, gambling, and bribes.

### 7.8 LAN multiplayer

Local-network co-op so friends can share the same absurd afternoon. Internet play and accounts are out of scope.

- **Model:** listen-server. One player hosts; others join from the LAN browser. Solo play is the same code path with zero remote peers.
- **Players:** 2 to 4 on one session.
- **Discovery:** UDP broadcast on the LAN; host advertises a short session name and player count. Join by picking a session (manual IP as fallback).
- **Authority:** the host owns simulation (world time, NPC state, combat hits, shop stock, casino outcomes). Clients send inputs and UI intents; they render from host snapshots and events.
- **Shared world:** one town instance. Players see each other, can shoot each other and NPCs, ride the train together, and visit the same interiors.
- **Per-player state:** inventory, wallet, and apartment decor stay per player unless a later design says otherwise.
- **Dialogue:** one player at a time per NPC conversation; others see a simple "busy" state.
- **Disconnects:** host leaving ends the session; clients can drop without wiping the host world.
- **Transport:** `System.Net.Sockets` first (UDP discovery + reliable game channel). No new networking NuGet unless asked.

Build single-player systems so they stay host-authoritative from early milestones; wire real netcode in the dedicated LAN milestone.

## 8. World layout (draft)

A single connected town of roughly five districts, linked by walking paths and the train line.

| District | Key places | Purpose |
| --- | --- | --- |
| Residential blocks | Your apartment, neighbors, courtyard | Home, decorating, casual NPCs |
| Market quarter | Shops, stalls, furniture store, gun shop | Economy, trading |
| Center | Casino, bar, administrative building, monument square | Gambling, social hub |
| Riverside | Docks, fishing spot, warehouse | Quiet area, crime opportunities |
| Station district | Main train station, depot, workshops | Travel, jobs |

## 9. Characters

The town has **many** characters. To keep that manageable, split them into tiers:

- **Key characters (8 to 12):** full portraits, expressions, schedules, branching dialogue, quests. Examples: casino owner, shopkeeper, neighbor, train conductor, bartender, local official, mechanic.
- **Regulars (20 to 40):** one portrait, a few lines, a daily routine, a role.
- **Background citizens:** reusable sprites with randomized short barks and no portraits.

Every character has a name, a home or workplace, a schedule, and a simple reaction to violence (flee, fight, or ignore).

NPC AI (schedules, pathfinding, panic interrupt): [npc-ai.md](npc-ai.md).

## 10. Audio

- Chiptune or lo-fi ambient music, one theme per district plus casino and train.
- Code-generated sound effects for UI, gunshots, slots, and footsteps.
- Keep audio tone-neutral so it never tells the player how to feel.

## 11. Technical stack

The game is **code-only C# on MonoGame**, built with Cursor so the AI agent can read, edit, build, and fix everything as plain text. Check current package versions before starting the project.

| Layer | Choice | Why |
| --- | --- | --- |
| Language | C# on .NET 8 or later | Matches your background; strong AI coverage |
| Framework | MonoGame 3.8.x, DesktopGL template | Windows, Mac, Linux; largest community and docs |
| Text | FontStashSharp | Loads TTF at runtime; handles Cyrillic cleanly |
| UI | Hand-rolled dialogue box and menus | Fixed layouts; full control; Myra only if needed |
| Maps | Tiled editor with TiledCS or MonoGame.Extended | Paint the town and interiors visually, load TMX files |
| Data | JSON via System.Text.Json | Dialogue, items, NPCs, shops; hot-reloadable |
| Audio | MonoGame SoundEffect and Song, generated WAVs | Code-made effects; music from a library |
| Sprites | Code-drawn first, then replaceable PNGs | Art never blocks gameplay |
| Networking | System.Net.Sockets (LAN discovery + session) | No account service; keep deps thin for the agent |
| Editor and agent | Cursor, optionally Antigravity | AI-driven coding workflow |
| Version control | Git, one commit per working step | Easy rollback when the agent goes wrong |

FNA is a valid alternative but has a fiddlier setup and less AI training coverage, so MonoGame is the default.

## 12. Architecture

Three layers keep the code easy for an agent to change: scenes handle screens, systems hold the rules, and content stays in data files.

&#91;embedded content: architecture · 3 layers around a scene manager\]

Scenes never reference each other. They go through the SceneManager and the EventBus, and they read rules from the systems layer, which has no MonoGame types and can be unit tested.

Gameplay simulation must not assume a single local player forever: input comes from a player id, and world mutations go through host-owned systems so LAN can attach later without a rewrite.

## 13. Project structure

One solution, small single-purpose files, and content kept in data folders. Small files keep the agent focused and make diffs easy to review.

```
FreeTown/
  AGENTS.md                 # rules for the AI agent (see section 17)
  FreeTown.sln
  src/FreeTown/
    Program.cs
    Game1.cs                # thin: owns SceneManager, render target, input
    Core/                   # SceneManager, Input, Camera, Time, Rng, EventBus
    Scenes/                 # TitleScene, WorldScene, InteriorScene, DialogueScene,
                            # CasinoScene, PlacementScene, TrainScene, LobbyScene
    World/                  # TileMap, Collision, Door, Interactable, DayNight
    Entities/               # Entity, Player, Npc, Projectile, Pickup
    Combat/                 # Weapon, Health, Damage, NpcPanic
    Dialogue/               # DialogueRunner, Conditions, DialogueUi
    Casino/                 # Blackjack, Roulette, SlotMachine, Chips
    Housing/                # FurnitureCatalog, PlacementGrid, HomeState
    Transit/                # TrainLine, Station, Ticket
    Economy/                # Wallet, Shop, Prices
    Net/                    # LanDiscovery, Session, NetMessages, Replication, PlayerSlot
    Ui/                     # Panel, Button, Text, Portrait, Hud
    Rendering/              # SpriteFactory, Palette, PixelRenderer
    Debug/                  # Overlay, Console, ScreenshotHotkey
    Save/                   # SaveData, SaveService
  content/
    maps/                   # .tmx files from Tiled
    dialogue/               # one JSON file per character
    data/                   # items.json, npcs.json, shops.json, weapons.json
    sprites/                # PNGs (empty at first; code-drawn sprites used)
    portraits/              # character face PNGs
    audio/                  # sfx and music
    fonts/                  # TTF with Cyrillic support
  tests/FreeTown.Tests/     # casino math, dialogue conditions, save/load, net message round-trip
```

The rules behind the layout:

- `Game1` stays tiny. All behavior lives in scenes and systems.
- Scenes never reference each other directly. They talk through the `SceneManager` and a small `EventBus`.
- Game rules (casino payouts, dialogue conditions, wallet math, net message serialize/deserialize) are plain C# classes with no MonoGame types, so they can be unit tested.
- Net code stays in `Net/`. Simulation systems take a player id; they do not read raw keyboard state.

## 14. Data formats

All content lives in JSON so you can add characters, items, and shops without recompiling. Every player-facing string carries both `ru` and `en`.

### Dialogue

A conversation is a graph of nodes. Each node has a speaker line and optional choices. Choices can have conditions (stat, item, money) and effects (give money, set a flag, start a fight, open the shop).

```json
{
  "id": "nina_intro",
  "character": "babushka_nina",
  "start": "greet",
  "nodes": {
    "greet": {
      "portrait": "neutral",
      "ru": "Ты опять без хлеба пришёл?",
      "en": "You came without bread again?",
      "choices": [
        { "ru": "Вот, держи.", "en": "Here you go.",
          "requires": { "item": "bread" },
          "effects": [{ "takeItem": "bread" }, { "setFlag": "fed_nina" }],
          "next": "thanks" },
        { "ru": "Отстань, бабка.", "en": "Leave me alone, old woman.",
          "requires": { "stat": "intimidation", "min": 3 },
          "next": "scared" },
        { "ru": "До свидания.", "en": "Goodbye.", "next": null }
      ]
    }
  }
}
```

### Other data files

| File | Holds | Key fields |
| --- | --- | --- |
| `items.json` | Furniture, food, ammo, misc | id, name (ru/en), price, sprite, category, size in tiles |
| `weapons.json` | Guns | id, damage, fire rate, magazine, spread, projectile speed |
| `npcs.json` | Characters | id, name (ru/en), tier, sprite, portrait set, home, schedule, panic behavior |
| `shops.json` | Stores | id, owner, stock list, hours (see [npc-ai.md](npc-ai.md)) |
| `stations.json` | Train stops | id, name (ru/en), district, map position |
| `casino.json` | Table limits and payouts | game, min bet, max bet, payout table |

### Rules for data

- IDs are lowercase snake\_case strings and never change once used.
- Missing translations fail loudly in debug builds, so the English line is never silently blank.
- A loader validates every file at startup and reports the file, the ID, and the problem.

## 15. Asset pipeline

Art must never block gameplay. Every sprite is requested by name through one `SpriteFactory`, which returns a code-drawn placeholder until a real PNG exists.

| Asset | Size | First version | Later version |
| --- | --- | --- | --- |
| Terrain and building tiles | 16x16 | Flat-color tiles drawn in code, or a free tileset | Tileset from an itch.io pack or custom art |
| Characters | 16x32, 4 directions, 4-frame walk | Palette-index arrays in code | Aseprite sprites or a purpose-built pixel tool |
| Furniture | 16x16 to 48x48 | Colored rectangles with simple shading | Bought or drawn pack |
| Portraits | 64x64, 3 to 5 expressions | One simple generated face per key character | Hand-polished portraits |
| Weapons and projectiles | 16x16 | Code-drawn | Replaced when final |
| UI | Panels, buttons, cards | 9-slice boxes drawn in code | Custom skin |
| Cards, chips, slot symbols | 16x24 and 16x16 | Code-drawn | Custom art |

### Rendering rules

- Draw the world to a small fixed render target (for example 480x270) and scale it up with `SamplerState.PointClamp`. This keeps pixels crisp at any window size.
- Use one shared palette of 16 to 32 colors. Everything, code-drawn or imported, is mapped to it.
- Use integer scaling when possible so no pixel is a different size from its neighbors.
- Fonts must include Cyrillic. Choose a pixel-style TTF with full Cyrillic coverage and check its license before shipping.

### Where real art can come from

- **Free and paid packs** on itch.io and OpenGameArt. Check each license for commercial use and credit requirements.
- **Aseprite** if you draw yourself.
- **AI pixel tools** (such as Retro Diffusion or PixelLab) for rough assets. General image models fake pixel art, so downscale and re-quantize every output to your palette before using it.
- **Consistency check:** every imported asset passes through the same palette and size rules before it is committed.

## 16. Debug tooling

The agent cannot see the game running, so you are the eyes. Build these in milestone 0 so each bug report is precise.

| Tool | Hotkey | Purpose |
| --- | --- | --- |
| Debug overlay | F1 | Collision boxes, tile grid, entity IDs, FPS, player tile coordinates |
| Screenshot | F2 | Saves a PNG of the current frame to a `screenshots/` folder |
| Debug console | backtick | Typed commands: `teleport`, `give_money`, `give_item`, `spawn_npc`, `set_time`, `kill_all` |
| Content reload | F5 | Reloads JSON data and dialogue without restarting |
| Slow motion | F6 | Scales delta time to 0.25x for checking animation and bullets |
| Casino sandbox | console | `casino blackjack` jumps straight to a table with 1000 chips |

### Writing a good bug report for the agent

1. Name the scene and the player tile coordinates (from the overlay).
2. Attach the F2 screenshot.
3. Say what you expected and what happened, in one sentence each.
4. Paste any exception text from the console or log file.

Also add a log file that records scene changes, dialogue node IDs, and exceptions. It gives the agent evidence it can read even though it cannot watch the game.

## 17. Cursor workflow

Work in small, verifiable steps: one prompt, one feature, one build, one commit.

### Working loop

1. Write a one-paragraph spec for the next feature, with the exit criteria from section 18.
2. Ask the agent to plan before coding and list the files it will touch.
3. Let it implement, then run `dotnet build` and fix errors.
4. Run the game, test by hand, and use the debug tools to reproduce problems.
5. Commit when it works. Never stack a new feature on a broken build.
6. When the agent goes sideways, revert to the last commit instead of patching forward.

### Prompting habits

- Point to the files and the section of this doc involved instead of describing the whole game each time.
- Ask for one system per prompt. Avoid "build the casino" and prefer "implement blackjack rules as a pure C# class with unit tests".
- Ask for pure logic and rendering as separate steps. Logic can be tested without running the game.
- Paste a screenshot and coordinates for visual bugs.

### Draft AGENTS.md

Put this at the repository root and adjust as the project grows.

```markdown
# Free Town: agent rules

## Project
2D pixel game in C# on MonoGame (DesktopGL). Not flat top-down: 3/4 top-down orthographic (three-quarters view), Stardew-style.
Sandbox: no story, no reputation system. LAN co-op (listen-server, 2–4). See docs/concept.md.

## Commands
- Build: dotnet build
- Run: dotnet run --project src/FreeTown
- Test: dotnet test

## Architecture rules
- Game1.cs stays thin. Behavior lives in Scenes/ and the system folders.
- Game rules (casino, dialogue conditions, wallet, net messages) are pure C# with no MonoGame types, and have unit tests.
- Scenes communicate through SceneManager and EventBus, never by direct reference.
- Simulation is host-authoritative and keyed by player id; Net/ owns sockets.
- Content lives in content/ as JSON, PNG, TMX. Do not hardcode dialogue or item data.
- Every player-facing string has ru and en. Never leave one blank.
- Sprites are requested by name via SpriteFactory. Do not load textures directly.

## Rendering
- Draw to a fixed-size render target, scale with SamplerState.PointClamp.
- Use only colors from Rendering/Palette.cs.
- Text uses FontStashSharp with a Cyrillic-capable TTF.

## Style
- Small files, one responsibility each. Prefer composition over deep inheritance.
- Use delta time for all movement and timers.
- No new NuGet packages without asking.

## Workflow
- Plan first, list files to change, then implement.
- Build after every change. Fix all warnings you introduce.
- Do not refactor unrelated code in the same change.
```

Add a Cursor rules file with the same content if you want it applied automatically in every session.

## 18. Milestones and exit criteria

This is a big game. Build it in playable layers:

| # | Milestone | Scope | Exit criteria |
| --- | --- | --- | --- |
| 0 | Setup | Repo, MonoGame DesktopGL project, AGENTS.md, render target, scene manager, debug overlay, screenshot hotkey, console | Scaled window opens; F1 overlay and a console command work |
| 1 | Walk | Tiled town map, player movement, collision, camera, doors to interior scenes | Walk the whole town and enter and leave 3 buildings without clipping |
| 2 | Talk | Cyrillic font, dialogue box with portrait, ru/en lines, choices, conditions, JSON loader | 3 NPCs with branching dialogue; one choice gated by an item; both languages shown |
| 3 | Shoot | Pistol, projectiles, health, NPC death and drops, panic behavior, then shotgun and rifle | Kill any NPC; its shop and dialogue are gone; no crashes with 30 NPCs on screen |
| 4 | Decorate | Furniture catalog, shop purchase, grid placement mode, rotate, remove, save and load | Furnish the apartment, quit, reload, and see the same layout |
| 5 | Gamble | Blackjack, then roulette and slots, wallet and chips | Payout tests pass; each game is playable end to end with real money |
| 6 | Ride | Train line, stations, tickets, ride scene | Buy a ticket and travel between 3 or more stations |
| 7 | LAN | Discovery, host/join lobby, input sync, remote players, host authority | Two machines on one LAN: host and join, walk and shoot in the same town |
| 8 | Fill the town | All districts, cast tiers, NPC schedules, shops, jobs | 5 districts explorable; 10 key characters and 20 regulars |
| 9 | Polish | Sound, real art, title screen, settings, saving, Russian proofreading | A build a friend can play from start to finish, including LAN |

Each milestone should be playable and fun on its own before moving on.

## 19. Risks

- **Scope creep.** Too many systems at once. Mitigation: strict milestone order and exit criteria.
- **Agent cannot see the game.** Visual bugs take longer to fix. Mitigation: debug overlay, screenshots, log file, precise bug reports.
- **Missing engine tooling.** MonoGame has no built-in UI, scene editor, or tilemap system. Mitigation: Tiled, FontStashSharp, and thin hand-rolled systems.
- **Dialogue volume.** Dozens of bilingual characters take a lot of writing. Mitigation: tiered cast and data-driven content.
- **Russian accuracy.** Mitigation: native-speaker proofreading before release.
- **Art consistency.** Mitigation: fixed palette, shared tile sizes, one SpriteFactory.
- **Sensitive content.** Real-world setting plus violence. Mitigation: fictionalized town and invented characters.
- **LAN netcode complexity.** Desync and authority bugs. Mitigation: host-authoritative sim from day one; message round-trip unit tests; dedicated milestone 7 after core toys work.

## 20. Open questions

1. Is there a goal or ending, or is it purely a sandbox?
2. Do NPCs ever fight each other, or only react to the player?
3. Does the player have a job or income source at the start?
4. Can the player own property beyond the starting apartment?
5. Will the final art be bought, commissioned, drawn by you, or AI-assisted?
6. Is the game saved by slot, or one autosave?
7. In LAN, can clients join mid-session, or only from the lobby?
8. Do players share casino table seats and train cars freely, or need soft locks?

## 21. Next steps

1. Cursor build framework is in place (`AGENTS.md`, `.cursor/rules`, `.cursor/skills`, `docs/milestones.md`).
2. Install the .NET SDK and the MonoGame templates, then create the DesktopGL project.
3. Complete milestone 0 and milestone 1 in Cursor (use the `milestone-slice` skill; commit each green slice with an `mN:` message).
4. Draft the first 3 characters and their dialogue JSON.
5. Sketch the town map in Tiled.

Milestone status and git commit policy: [milestones.md](milestones.md).
