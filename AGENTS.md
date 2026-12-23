# Kafkaesque Adventures in Transnistria and the Greater Eastern Europe: agent rules

## Project

2D pixel game in C# on MonoGame (DesktopGL). **Not** flat top-down: camera is a **3/4 top-down orthographic projection** (three-quarters view), Stardew-style — facades and character faces read from the south, roofs and backs from the north.
Sandbox: no story, no reputation system. Supports LAN co-op (listen-server, 2–4 players).

- Design: [docs/concept.md](docs/concept.md)
- Milestones and git policy: [docs/milestones.md](docs/milestones.md)
- Story, missions and cutscenes: [docs/story.md](docs/story.md), [docs/missions.md](docs/missions.md)
- Character & dialogue writing guide: [docs/writing-guide.md](docs/writing-guide.md), [docs/characters.md](docs/characters.md)

## Commands

Prefer the .NET 8 SDK. This repo pins `8.0.428` in `global.json`. If bare `dotnet` only shows 6/7 SDKs, use the user install:

```bash
~/.dotnet/dotnet build
~/.dotnet/dotnet test
./scripts/run.sh
# or: ~/.dotnet/dotnet run --project src/OpenSandbox2D
```

Put `export PATH="$HOME/.dotnet:$PATH"` in your shell rc so plain `dotnet` resolves correctly.

## Architecture rules

- `Game1.cs` stays thin. Behavior lives in `Scenes/` and the system folders.
- Game rules (casino, dialogue conditions, wallet, net messages) are pure C# with no MonoGame types, and have unit tests.
- Scenes communicate through `SceneManager` and `EventBus`, never by direct reference.
- Simulation is host-authoritative and keyed by player id. Systems must not read raw keyboard/mouse; input is routed per player so solo and LAN share one path.
- Networking lives in `Net/` (`System.Net.Sockets` unless a package is approved). No online accounts or internet matchmaking.
- Content lives in `content/` as JSON, PNG, TMX. Do not hardcode dialogue or item data.
- **English only** for all player-facing UI and dialogue on screen. Do not show Russian in HUD, dialogue, ride, or menus. Legacy `ru` fields in JSON may exist but are ignored for display; new content needs `en` only.
- Sprites are requested by name via `SpriteFactory`. Do not load textures directly.

## Rendering

- Draw to a fixed-size render target, scale with `SamplerState.PointClamp`.
- Use only colors from `Rendering/Palette.cs`.
- Text uses FontStashSharp with a licensed TTF (Latin is enough for UI).

## Style

- Small files, one responsibility each. Prefer composition over deep inheritance.
- Use delta time for all movement and timers.
- No new NuGet packages without asking.

## Workflow

1. Read [docs/milestones.md](docs/milestones.md). Stay on the current milestone.
2. Plan first: one-paragraph slice + exit criteria + list of files to change.
3. Implement only that slice. Do not refactor unrelated code.
4. `dotnet build` (and `dotnet test` for pure logic). Fix warnings you introduce.
5. Stop for human playtest (debug overlay, screenshot, log).
6. Commit only when the user asks, after the slice or milestone is green. Do **not** prefix commit messages with milestone markers (`m7:`, etc.) and do **not** add AI `Co-Authored-By:` trailers (Claude, Cursor, Copilot, etc.). See commit rules in [docs/milestones.md](docs/milestones.md).
7. If the agent goes sideways, revert to the last green commit instead of patching forward.

## Skills

Prefer these project skills when relevant:

- `milestone-slice` — one feature toward the current milestone
- `bug-report` — fix from playtest evidence
- `add-dialogue` — English dialogue JSON conversations (see [docs/writing-guide.md](docs/writing-guide.md))
- `create-tile` — palette-index tile JSON and autotile sets (see [docs/art.md](docs/art.md))
- `create-sprite` — 3/4 body sprites and dialogue portraits
- `graphics-lab` — recursive look improvement vs craft references (see [docs/graphics-lab/README.md](docs/graphics-lab/README.md))
