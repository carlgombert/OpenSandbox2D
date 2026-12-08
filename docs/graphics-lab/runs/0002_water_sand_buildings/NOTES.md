# Run 0002 — water / sand / buildings

## Plan

- **Run id:** `0002_water_sand_buildings`
- **Primary failure:** Water reads as striped foam grid; sand↔grass is a hard slab cut; buildings are repetitive brick boxes with weak facade/roof break (human callout after 0001 promote).
- **Primary method layer:** **B** — Material / tiles
- **Hypothesis:** Quieter river fill + stronger shore overlays (incl. new grass↔sand) + panel/concrete building tiles will raise Material, Seams, and Silhouette without more plaza props.
- **Exit criteria:** `water` camera Material ≥ 3 and Seams ≥ 3; buildings on `street`/`plaza` Silhouette ≥ 3.5; craft ≥ 23; no craft axis drop > 1 vs promoted 21.5.
- **Anti-stuck:** Last primary was **C**; **B** allowed (1st of max 2).

## Files

- `content/tiles/water_fill.tile.json`
- `content/tiles/sand_fill.tile.json` (light grit pass)
- `content/tiles/overlays/sand_over_water_*.overlay.json` (stronger shore)
- `content/tiles/overlays/grass_over_sand_*.overlay.json` (new)
- `content/data/tile_edges.json` (grass↔sand rule)
- `content/tiles/building_{facade,upper,roof}*.tile.json` (panel-block read)
- `content/maps/town_center.json` (widen sand strip 1→2 so shore overlays can read — secondary)

## Avoid

- New plaza props; cobble redraw; FX toggles; pastoral lush shore flowers
