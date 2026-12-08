# Render FX upgrade: shared context

Goal: make Free Town look less flat by adding depth cues in the renderer: ground variation, shadows, light, color grading, and motion. Do NOT redraw or recolor art files unless a stage says so.

Current pipeline (verify in code; names come from a handoff doc and may be stale):
- 480x270 virtual resolution drawn to a RenderTarget2D, upscaled with SamplerState.PointClamp. HUD and dialogue text are drawn after the upscale and must never be affected by any effect here.
- WorldScene.Draw: (1) ground pass per visible cell: TileAtlas base tile plus OverlayAtlas adjacency overlays; (2) one Y-sorted list (structure tiles, map props, NPCs/player, pickups) sorted by SortY; (3) projectiles; (4) HUD.
- Art is palette-indexed JSON using Palette (128 named colors). Art files never contain raw RGB. Effect tunables live in content/data/render_fx.json.
- Tile size 16. Actors and props use float world pixels. Maps: content/maps/*.json with tiles[], collision[], doors[], objects[].

Rules:
- Logic is plain C# with no MonoGame types and has unit tests. Rendering code stays thin.
- Everything tunable lives in content/data/render_fx.json and reloads with the existing content-reload hotkey.
- Add debug console commands to toggle each effect: fx variants|shadows|lights|grade|motion on|off. Before/after comparison must be one command away.
- No per-frame allocations. Bake static data at map load.
- No new NuGet packages. No custom shaders unless a stage explicitly says so.
- Every stage must leave the game working with its effect disabled by config.
- After each stage: dotnet build, dotnet test, then capture before/after screenshots with the screenshot harness into docs/art-shots/<stage>/ and describe what changed. Do not commit.
- Plan first: list the files you will touch and wait for no approval, then implement in small steps.