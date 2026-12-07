# Free Town: agent rules

## Project

2D top-down pixel game in C# on MonoGame (DesktopGL), Stardew-style perspective.
Sandbox: no story, no reputation system.

- Design: [docs/concept.md](docs/concept.md)
- Milestones and git policy: [docs/milestones.md](docs/milestones.md)

## Commands

- Build: `dotnet build`
- Run: `dotnet run --project src/FreeTown`
- Test: `dotnet test`

(These apply once the MonoGame project exists. Until then, only change docs/rules/skills unless the user asks for milestone 0.)

## Architecture rules

- `Game1.cs` stays thin. Behavior lives in `Scenes/` and the system folders.
- Game rules (casino, dialogue conditions, wallet) are pure C# with no MonoGame types, and have unit tests.
- Scenes communicate through `SceneManager` and `EventBus`, never by direct reference.
- Content lives in `content/` as JSON, PNG, TMX. Do not hardcode dialogue or item data.
- Every player-facing string has `ru` and `en`. Never leave one blank.
- Sprites are requested by name via `SpriteFactory`. Do not load textures directly.

## Rendering

- Draw to a fixed-size render target, scale with `SamplerState.PointClamp`.
- Use only colors from `Rendering/Palette.cs`.
- Text uses FontStashSharp with a Cyrillic-capable TTF.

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
6. Commit only when the user asks, after the slice or milestone is green. See commit rules in [docs/milestones.md](docs/milestones.md).
7. If the agent goes sideways, revert to the last green commit instead of patching forward.

## Skills

Prefer these project skills when relevant:

- `milestone-slice` — one feature toward the current milestone
- `bug-report` — fix from playtest evidence
- `add-dialogue` — bilingual JSON conversations
