<img src="docs/media/icon-128.png" width="64" align="right" alt="">

# OpenSandbox2D

A 2D pixel-art sandbox in C# on MonoGame. The game built from it is called
*Kafkaesque Adventures in Transnistria and the Greater Eastern Europe*. It is set in Rîbniţa, a
town on the Dniester, with a train line out to Moscow. The camera is a 3/4 orthographic view, so
you see building fronts and faces from the south and roofs from the north.

It is a work in progress. Expect rough edges and saves that break between versions.

| | |
|---|---|
| ![Town centre at noon](docs/media/town.png) | ![North meadow at dusk, with the painted sky backdrop](docs/media/meadow.png) |
| ![Moscow at night](docs/media/moscow.png) | ![Arena firefight](docs/media/arena.png) |

All four shots come from the game's headless capture mode (`--shot`, see [Debugging](#debugging)).

## What's in the game

- 59 maps: the town, its outskirts (beach, farm, dacha, cemetery, factory), Moscow, 43 interiors
  and 3 arena maps. Trains connect the stations, and you need a ticket to ride.
- 133 NPCs on daily schedules. They walk between maps, sleep, work, talk to each other, panic
  when shot at. Witnesses call the police.
- Combat: hit locations, armour, bleeding, severed limbs. 19 player weapons, from a Makarov to an
  RPG, plus militia variants. A wanted level brings police, and you can surrender to them or
  shoot back.
- Jobs and games: blackjack, roulette and slots in the bar and the Moscow casino, a sorting-line
  shift at the Pressworks factory, darts, safe cracking, fishing, an aquarium you stock and
  defend, squats at the gym.
- Furniture: buy it, place it, rotate it in your flat. Layouts save per room.
- Story mode, with 25 missions driven by flags and conditions, plus cutscenes and a journal.
  Free Play turns the story off and unlocks everything.
- An Arena with Team Deathmatch, Free-for-All, Gun Game, Flashlight (lights out, cone vision only)
  and Manhunt (one melee hunter against flashlight-carrying survivors), against bots or friends.
- LAN co-op for 2–4 players.

## Building

You need the .NET 8 SDK. `global.json` pins 8.0.428 and rolls forward to newer majors.

```bash
dotnet build
dotnet test
./scripts/run.sh          # same as: dotnet run --project src/OpenSandbox2D
```

The MonoGame content pipeline (MGCB) is not used. Everything in `content/` is read as plain
files at startup, so you can edit content without a separate build step.

## Repository layout

```
src/OpenSandbox2D/     the game (one executable)
  Core/                input routing, scenes, event bus, clock, paths
  Rendering/           palette, sprite factory, ground bake, shadows, lighting, water, backdrops
  World/  Scenes/      tile maps, collision, doors, warps; the world scene and its partials
  Npc/                 schedules, perception, A*, nav grids, tactical queries
  Combat/ Police/      ballistics, damage model, wanted state, police spawns
  Arena/               match rules, bot brains, loadouts, streaks
  Net/                 LAN host/client, framing, codec, discovery
  Audio/               synthesized sound effects and ambience, WAV music player
  Story/ Dialogue/ Cutscene/
  Casino/ Factory/ Aquarium/ Fishing/ Minigames/ Economy/ Decor/ Looks/ Travel/
  Ui/                  HUD, menus and the per-activity screens
  Debug/               console, overlay, screenshot harness
tests/                 xUnit tests for the pure-C# systems
content/               maps, art, dialogue, story, data tables, audio (all JSON except fonts and WAVs)
tools/artgen/          Python scripts that generate most of the art and maps
tools/*.ArtStudio      Avalonia pixel editor for the JSON art format
tools/*.ArenaGym       headless arena simulator for bot training
tools/arena_rl/        PyTorch training code for the neural arena bot
scripts/               run, package, capture
packaging/             app icon, macOS Info.plist
```

The C# projects and namespaces were called `FreeTown` until recently. You may still see that
name in older branches and commits.

## How it works

### Frame and rendering

The world renders into a 480×270 render target. That target is scaled to the window with point
sampling and letterboxed, so pixels stay square at any window size. A frame goes through several
targets:

1. **Scene.** Each map's ground is baked once into a single texture when it loads
   (`GroundRenderer`). The bake includes tile variants, scattered decals, low-frequency tint noise
   and building shadows. Shadows are rasterized from the sun direction (`BuildingShadowRaster`).
   Props, characters and facades are then drawn Y-sorted on top.
2. **Water.** Water is its own layer over the baked ground. It repaints a window slightly larger
   than the screen, and only when the animation steps, at a deliberately low frame rate.
3. **Light.** Time of day interpolates keyframes from `content/data/lighting.json`. Lamps and
   windows draw into a light target, which is multiplied over the scene. Emissive pixels go into
   a third target so they stay bright at night. Flashlight cones in the arena have their own
   renderer.
4. **Backdrop.** Outdoor maps with a horizon leave their sky rows transparent. The sky, moon,
   clouds and far ridges are painted into a separate target and laid underneath with a
   destination-alpha blend. The sky keeps its own dusk colours while the foreground keeps its
   lighting.

### Art is data

There are no sprite sheet PNGs. Every tile, character, portrait, prop and icon is a JSON grid of
characters, and each character maps to a named colour in a 256-entry palette
(`content/data/palette.json`):

```json
{
  "id": "asphalt_alone",
  "size": 16,
  "chars": { "a": "charcoal", "b": "ink", "c": "slate", ".": "" },
  "pixels": ["ebeeeeeeeeeeeebe", "ebbbbbbbbbbbbbbe", "..."]
}
```

`SpriteFactory` builds textures from these at startup, and code asks for sprites by name. The
palette is the only source of colour, so a palette edit recolours the whole game. Characters are
16×24 frames in four directions. Player outfits and haircuts are separate layers, composed into a
walk sheet whenever your look changes (`PlayerLookComposer`).

Most of the art is generated by the Python scripts in `tools/artgen`. Maps are generated there
too: each `maps_*.py` writes JSON tile layers, collision, doors, props and lights. The ArtStudio
editor handles hand edits on the same files.

### Sound

The 134 sound effects are not recordings. `SfxSynth` and `FoleySynth` render them at startup from
short recipes in `content/data/sfx.json`: oscillators, noise, envelopes, filters and repeats,
output as 22.05 kHz mono 16-bit PCM. Ambient loops are synthesized the same way: the town by day and
by night, water, rooms, the bar and the factory floor. Music is the only recorded audio. WAV files
listed in `music.json` are loaded off the main thread and assigned to maps.

### Simulation and input

No gameplay system reads the keyboard or mouse. Each frame, input becomes a `PlayerIntent` for a
player id, and the simulation consumes intents. A solo game is player 0. In a LAN game the host
simulates everyone, keyed by player id. Solo and co-op therefore run the same code path.

Scenes don't reference each other. They post requests on an `EventBus` (`MapChangeRequest`,
`StartDialogueRequest`, `StartRideRequest`, and so on), and `Game1` routes them. Game rules are
plain C# with no MonoGame types: casino tables, wallet, inventory, dialogue conditions, damage
model, wanted state, story director, network codec. That keeps them unit-testable. Movement and
timers all use delta time.

### NPCs

`NpcWorld` owns all NPC state. It handles schedules (where to be at what hour), a per-NPC
blackboard, perception, and a cross-map route graph, so NPCs walk out of doors and onto other
maps. Pathfinding is A* over a per-map `NavGrid`, cached and rebuilt when furniture moves.
Combat decisions (flee, find cover, flank, vantage points, escape through a door) come from one
bounded BFS flood per query (`TacticalField`) instead of repeated full-map searches. NPCs come in
tiers (key characters, regulars and background people), and the tier sets how much each one
perceives.

### Story, dialogue, cutscenes

Missions are JSON. Each one lists conditions on world state, which latch into flags when met.
"Beats" decide which cutscene plays next. `StoryDirector` only advances while the player is free,
meaning no cutscene, dialogue or menu is open, so one story event never interrupts another.
Dialogue trees and cutscene scripts are also JSON. Cutscene steps can load a map, move the
camera, walk actors, say lines, shoot, play music or fade. NPC
paths in cutscenes use the same pathfinder as everything else.

### LAN

`Net/` is plain `System.Net.Sockets`, with no networking library and no internet service.

- The host listens on TCP **47611**. Frames are a 4-byte little-endian length plus payload,
  capped at 256 KiB.
- The host broadcasts a UDP beacon on **47612** once a second, and the join menu lists games it
  hears. A second window on the same machine also hears it over loopback, which is handy for
  testing.
- The host is net id 0, and guests get 1–3. Each client simulates itself as local id 0 and
  everyone else as `100 + netId`, so bullet owners never collide.
- Send rates: player state 20 Hz, NPC snapshots 10 Hz, wanted state 5 Hz, clock 1 Hz. Arena
  lobbies, matches, hits and killfeed have their own messages.
- `NetProtocol.Version` (currently 6) must match. The join list marks other versions and won't
  let you join them.

### Saves

Saves are JSON in numbered slots. Each slot holds a `save.json` plus one file per decorated room.
While you play, furniture autosaves into a session folder, and saving copies the session into the
slot. Saves also store a thumbnail of the moment you saved.

From a checkout, saves, logs and screenshots go into `saves/`, `logs/` and `screenshots/` in the
repo. A packaged build writes to a per-user folder instead (see [Packaging](#packaging-for-itchio)).

## Arena bots, and the neural one in progress

The arena has scripted bots at four difficulties (Recruit, Regular, Hardened, Veteran). They take
cover, flank, peek and fire, pick range by weapon class, and sweep flashlight cones in the dark
modes.

Work in progress, not on `main` yet: a fifth difficulty, **Neural**, driven by a learned policy.

- **Network.** 72 floats in. The inputs are own health, armour, velocity and aim; weapon class and
  magazine state; mode and role; 12 radial wall raycasts; a directional cover mask; up to two
  visible enemies; last known enemy position; and radar pings. A Linear(128)+tanh feeds a
  GRU cell with 128 units. Three categorical heads come out: move (11 options, including "path to
  target" and "path to cover"), aim (7) and combat (fire, reload, swap, killstreak, hold). It
  decides 20 times a second.
- **Inference** is hand-written C# with no ML runtime and no allocations per tick. Weights ship
  as base64 float32 in a ~600 KB JSON file. `ArenaGym --verify-parity` checks the C# forward pass
  against PyTorch, with a maximum logit difference around 1e-8.
- **Training** happens outside the game. `ArenaGym` runs real arena matches headless, using the
  same `ArenaMatchState`, combat and nav code, and talks to Python workers over a small binary
  stdio protocol (`RESET`, `STEP`, `LOAD_POLICY`). `tools/arena_rl/train.py` then runs three
  stages:
  1. Behavioural cloning from Veteran bots.
  2. Recurrent PPO against a Recruit → Veteran curriculum.
  3. Self-play against a league of frozen snapshots, weighted toward the ones that still beat it.

  The snapshots run natively inside the C# workers. One policy covers all five modes, every
  weapon rule and all three arena maps.
- **Current numbers**, from round-robin Elo with Recruit pinned at 1000:
  - Pure cloning: 810. It copies the expert offline but falls apart in closed loop.
  - After PPO: 1089.
  - After self-play: 1301.
  - Scripted Veteran: 1261.

## Packaging for itch.io

`scripts/package.sh` builds self-contained releases for all three platforms from a Mac. Players
don't need .NET installed.

```bash
scripts/package.sh                        # dist/itch/{mac,windows,linux}
scripts/package.sh windows                # one platform (mac | mac-intel | windows | linux)
scripts/package.sh --push you/your-game   # build, then butler push each channel
```

| channel | runtime | what's inside |
|---|---|---|
| `mac` | osx-arm64 | `Kafkaesque Adventures.app` (content and icon in `Contents/Resources`, ad-hoc signed) |
| `mac-intel` | osx-x64 | same, for Intel Macs; not built by default |
| `windows` | win-x64 | `KafkaesqueAdventures.exe` + runtime + `content/` |
| `linux` | linux-x64 | `KafkaesqueAdventures` + runtime + `content/` |

Each build is roughly 140 MB uncompressed: the .NET runtime plus about 58 MB of content, 40 MB of
which is music. Each folder has an `.itch.toml`, so the itch app shows a Play button. Pushing
needs [butler](https://itch.io/docs/butler/) and `butler login` once.

The game knows it is packaged when it finds `content/` next to the executable (or in the bundle's
`Resources`) and no repo above it (`Core/GamePaths.cs`). In that case it writes saves, logs and
screenshots to:

- macOS: `~/Library/Application Support/KafkaesqueAdventures`
- Windows: `%LOCALAPPDATA%\KafkaesqueAdventures`
- Linux: `~/.local/share/KafkaesqueAdventures`

Things your friends will run into:

- **macOS** will refuse to open the app the first time, because it isn't notarized. Downloads
  through the itch app usually avoid this. From a browser download, try to open it once, then
  allow it under System Settings → Privacy & Security → Open Anyway. Or run
  `xattr -dr com.apple.quarantine "Kafkaesque Adventures.app"`.
- **Windows** SmartScreen will warn about an unknown publisher (More info → Run anyway).
  Windows Firewall asks the first time someone hosts a LAN game. Allow it on private networks.
- **LAN**: everyone needs the same build, because the protocol version has to match.

The icon is generated by `tools/artgen/app_icon.py`. It writes the `.ico`/`.bmp` the executable
embeds, the macOS `.icns`, and a 1024 px PNG for the itch page.

## Debugging

| key | |
|---|---|
| `~` | console (time scale, render toggles, give items, jump the story, spawn arena matches) |
| `F1` | debug overlay (scene, NPC inspector, wanted state) |
| `F2` | screenshot |
| `F5` | reload render settings from `content/data/render_fx.json` |

The executable doubles as a headless capture tool. It renders one frame and exits, which is how
the screenshots above were made and how art changes get checked:

```bash
dotnet run --project src/OpenSandbox2D -- --shot town_center 384,260 out.png --hour 19.5 --scale 2
dotnet run --project src/OpenSandbox2D -- --shot arena_yard 700,480 out.png --combat rifle:1.5
dotnet run --project src/OpenSandbox2D -- --contact-sheet sheet.png
```

`--shot` also takes `--fx`, `--ui`, `--casino`, `--flags`, `--poses` and `--death`. Run with
`--help` for the full list.

## Credits and licence

Text is set in Noto Sans (SIL Open Font License). Built on [MonoGame](https://monogame.net) and
[FontStashSharp](https://github.com/FontStashSharp/FontStashSharp).

The repository has no licence file yet.
