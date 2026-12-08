# Run 0001 — plaza props

## Plan

- **Run id:** `0001_plaza_props`
- **Primary failure:** Plaza density reads empty vs urban-ref street furniture hierarchy (baseline density 2).
- **Primary method layer:** **C** — Prop / silhouette
- **Hypothesis:** Theme-fit plaza furniture (benches, pipe rails, crates, municipal sign, weed clumps, concrete planters) plus a stronger monument silhouette will raise lived-in density without touching ground fills.
- **Exit criteria:** Plaza density axis ≥ 3.5; craft total ≥ 19; readability not worse than 3.
- **Anti-stuck:** First experiment after baseline; layer C allowed. No B redraw.

## Files

- `content/props/bench_concrete.prop.json` (new)
- `content/props/rail_pipe.prop.json` (new)
- `content/props/crate_stack.prop.json` (new)
- `content/props/sign_municipal.prop.json` (new)
- `content/props/weed_clump.prop.json` (new)
- `content/props/planter_concrete.prop.json` (new)
- `content/props/monument.prop.json` (silhouette strengthen)
- `content/maps/town_center.json` (`objects` placements)

## Avoid

- Redrawing grass/cobble fills or edge overlays
- Pastoral flower boxes / picket vibe
- Palette RGB / new NuGet / milestone features
