# Critique — run 0004_prop_silhouettes

## Images

- Candidate: `docs/graphics-lab/runs/0004_prop_silhouettes/{plaza,street,trees,water,interior}.png`
- Baseline: `docs/graphics-lab/runs/0002_water_sand_buildings/` (promoted)
- Refs: repo-root `image.png`, `image2.png`

Also: buildings restored from 0003 L-massing experiment to four corner blocks; irregular shore from 0003 kept.

## Scores

| Axis | Baseline | Candidate | Note |
| --- | --- | --- | --- |
| Readability | 3.5 | 3.5 | Corner buildings back; plaza props still parse |
| Material | 3 | 3 | Unchanged tiles |
| Seams | 3 | 3 | Shore overlays unchanged |
| Depth | 3 | 3.5 | Prop shape shadows match tree cast language (monument/sign/lamp clearer; short benches still short casts) |
| Density | 3.5 | 3.5 | Same props |
| Silhouette | 3.5 | 3.5 | Buildings restored to boxes; prop shadow outlines help slightly |
| Novelty of method | 4 | 4 | Layer **E** — wire existing silhouette bake as default |
| **Craft total** | **23.5** | **24** | Δ +0.5 |
| Theme fit | 4 | 4 | Unchanged |

## What changed (engineering)

- `PropShadowSettings.DefaultFor` → always `Silhouette`
- Plaza outdoor props + monument/lamp/fence/bushes authored `mode: silhouette`
- `SilhouetteShadow.Bake` (opaque pixels × sunDir × flatten) already used by trees — now shared
- Interior still downgrades silhouette → blob in `WorldScene.DrawPropShadow`

## What the refs do better (craft only)

- Contact shadows + longer soft falloff under short furniture
- Roof plane still unresolved (tin weirdness remains)

## Verdict

`keep-candidate` — weak craft delta (+0.5) but the requested fix is correct (general shape-cast path). Buildings massing reverted as asked. Human eye-check plaza benches/lamps vs trees.

## Next hypothesis

**Layer B** — `building_roof*` redraw (weird roofs still open).  
Or tune `flatten` / short-prop cast bias if short furniture shadows still feel underfoot-only.
