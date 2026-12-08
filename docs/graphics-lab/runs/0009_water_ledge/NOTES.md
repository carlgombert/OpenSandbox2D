# Run 0009 — water ledge + shallows

## Plan

- **Run id:** `0009_water_ledge`
- **Primary failure:** Sand/grass/dirt meet water as flat tile cuts. No shaded bank face; no submerged shallows (human + `image.png` craft callout).
- **Primary method layer:** **B** — Material / tiles (shore overlays)
- **Hypothesis:** Thicker land→water overlays with a lit rim + dark cliff face + foam line + sand/soil speckles under tinted water will raise Depth and Seams on the `water` camera without map/FX changes.
- **Exit criteria:** `water` camera shows a readable 3D bank ledge and visible bottom through near-shore water; Seams ≥ 4 and Depth ≥ 4 on water; craft Δ ≥ +1.0 vs promoted 28.5; no axis drop > 1.
- **Anti-stuck:** Last primary was **C** (`0008`); **B** allowed (1st of max 2). Not forced A/E/F this run.

## Files

- `content/tiles/overlays/sand_over_water_*.overlay.json` — ledge + shallows redesign
- `content/tiles/overlays/dirt_over_water_*.overlay.json` — matching bank treatment
- `content/tiles/overlays/grass_over_water_*.overlay.json` — **new** (grass had no water rule)
- `content/data/tile_edges.json` — add `water`↔`grass` → `grass_over_water`

## Avoid

- Pastoral foam flowers / ducks; lush Stardew greens; map shoreline redraw; FX pipeline; building/prop edits
