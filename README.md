<img src="docs/media/icon-128.png" width="64" align="right" alt="">

# OpenSandbox2D

A 2D pixel-art sandbox game written in C# with MonoGame, drawn in a 3/4 top-down view.

| | |
|---|---|
| ![Town centre](docs/media/town.png) | ![North meadow at dusk](docs/media/meadow.png) |
| ![Moscow at night](docs/media/moscow.png) | ![Arena](docs/media/arena.png) |

There are currently 59 maps and 133 NPCs who keep daily schedules. Systems in so far: guns and a
police wanted level, casino games, a factory job, fishing, a flat you can furnish, a 25-mission
story, an arena with five bot modes, and LAN co-op for 2–4 players.

## Build and run

You need the .NET 8 SDK.

```bash
dotnet build
dotnet test
./scripts/run.sh            # or: dotnet run --project src/OpenSandbox2D
```

## Layout

```
src/OpenSandbox2D/     the game
tests/                 xUnit tests for the pure-C# systems
content/               maps, art, dialogue, story, data tables, audio
tools/artgen/          Python generators for most art and maps
tools/*.ArtStudio      pixel editor for the JSON art format
tools/*.ArenaGym       headless arena simulator for training bots
tools/arena_rl/        PyTorch training for the neural arena bot
scripts/               run, package, capture
```

## How it works

Everything is drawn into a 480×270 render target and scaled up with point sampling. When a map
loads, its ground is baked into a single texture, and building shadows are rasterized from the
sun direction at that point. Lighting lives in its own target that gets multiplied over the scene
depending on the time of day, with sky backdrops composited underneath.

Sound effects and ambient loops aren't audio files. They're synthesized at startup from JSON
recipes in `content/data/sfx.json` and `ambient.json`. The music is the only recorded audio.

Game systems never read the keyboard or mouse directly. Input is turned into a `PlayerIntent` per
player, and the host owns the simulation, keyed by player id. That's why solo and LAN share one
code path. Scenes talk to each other through an `EventBus`. The rules code (combat, economy,
casino, dialogue, story, the net codec) doesn't depend on MonoGame, which keeps it testable.

`NpcWorld` handles NPC schedules, perception and moving between maps. Pathfinding is A* on nav
grids cached per map. Cover, flanking and fleeing all go through one bounded BFS in
`TacticalField`.

All content is JSON under `content/` and gets read directly at startup. The MonoGame content
pipeline isn't used.

LAN play is a listen server on raw `System.Net.Sockets`: TCP on port 47611 with length-prefixed
frames, plus UDP beacons on 47612 so the join menu can find games.

## Neural arena bots

Besides the four scripted difficulties, arena bots can run a learned policy
(`BotDifficulty.Neural`). The same policy handles all five modes (Team Deathmatch, Free-for-All,
Gun Game, Flashlight, Manhunt) with every weapon on every arena map.

For each decision it gets an 84-float observation from the bot's point of view. That covers its own state,
12 wall raycasts, cover, up to two visible enemies, the last known enemy position, radar and the
nearest ally. The network is Linear(128) → GRU(128) with three discrete output heads for movement,
aim and combat, and it makes a decision 20 times a second. Inference is hand-written C#, so no ML
runtime is needed. Weights load from `content/data/arena_neural_policy.json`. If that file is
missing or out of date, the bot falls back to the scripted brain. `ArenaGym --verify-parity`
checks that the C# forward pass matches PyTorch.

For training, `ArenaGym` plays real matches headless and streams them to Python over stdio.
`tools/arena_rl/train.py` first imitates the Veteran bot (behavioural cloning, then DAgger). It
then warms up a critic that sees privileged match state, runs recurrent PPO against the scripted
difficulties, and finishes with league self-play.

The current weights came from a 1.4-hour run on an M2 laptop. Played from the same seat on unseen
matches, the policy wins about 51% of the time, against 40% for Veteran. It's still worse than
Veteran as the Manhunt hunter and no better under the sniper and RPG rules. The evaluation setup
and full numbers are in `docs/arena-ml-report/report.pdf`, and the method on its own is in
`docs/arena-ml-guide.md`.

## Packaging

`scripts/package.sh` builds self-contained Mac, Windows and Linux releases into `dist/itch/`,
with one folder per itch.io channel. Add `--push user/game` to upload them with
[butler](https://itch.io/docs/butler/).

A packaged build reads `content/` from next to the executable and writes saves to the user's
app-data folder (see `Core/GamePaths.cs`). The builds aren't signed, so macOS and Windows will
warn on first launch.

## Debugging

`~` opens the console, `F1` toggles the debug overlay and `F2` takes a screenshot. The game can
also render a single frame headless, which is how the screenshots above were made:

```bash
dotnet run --project src/OpenSandbox2D -- --shot town_center 384,260 out.png --hour 19.5 --scale 2
```

`--help` lists the rest of the flags.
