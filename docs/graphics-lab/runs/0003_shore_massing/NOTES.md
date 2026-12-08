# Run 0003 — shore + building massing

## Plan

- **Run id:** `0003_shore_massing`
- **Primary failure:** Water pocket is a rectangle; four buildings are near-identical footprints; roofs look weird as a large repeating tin field (human note) because masses are 5 rows deep → 3 roof rows.
- **Primary method layer:** **A** — Composition / map (required: every 3rd run A/E/F; after C then B)
- **Hypothesis:** Irregular shore silhouette + varied building footprints (and thinner depth so less roof tile spam) will raise Silhouette / Readability / Seams without another tile redraw.
- **Exit criteria:** Water bank not a clean rectangle; ≥2 buildings differ in width/depth; craft ≥ 25; roofs less dominant even if tile art still imperfect.
- **Known (not fixed here):** Roof *tile* weirdness (busy tin pattern / perspective) — queue for **B** or **F** after this massing pass.

## Files

- `content/maps/town_center.json` (tiles + collision; preserve door object anchors)

## Avoid

- Redrawing roof/facade `.tile.json` (layer B)
- New props; FX; moving door targets off existing interiors
