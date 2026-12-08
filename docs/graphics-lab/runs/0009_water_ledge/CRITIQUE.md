# Critique — run 0009

## Images

- Candidate: `docs/graphics-lab/runs/0009_water_ledge/{plaza,street,trees,water,water_shore,interior}.png` (+ `water_crop_x2.png`, `overlay_preview/`)
- Baseline: `docs/graphics-lab/runs/0006_facade_windows/` (promoted craft 28.5). Note: old `water` camera `656,272` no longer frames the pond on the 96×64 map — candidate water uses `1040,680`.
- Refs: repo-root `image.png`, `image2.png`

## Scores

| Axis | Baseline | Candidate | Note |
| --- | --- | --- | --- |
| Readability | 4 | 4 | Pond bank parses as rim → face → water |
| Material | 4 | 4.5 | Shore cliff + foam + sand grit under water; grass rule added |
| Seams | 3 | 4 | Flat sand/grass/dirt cuts replaced by ledge overlays |
| Depth | 4.5 | 5 | Recessed bank; S/E faces darker; shallows past waterline |
| Density | 3.5 | 3.5 | Unchanged (0008 apron props still in tree as keep-candidate) |
| Silhouette | 4.5 | 4.5 | Unchanged |
| Novelty of method | 4 | 3.5 | Layer **B** after **C**; shoreline redraw, not new pipeline |
| **Craft total** | **28.5** | **29.5** | Δ +1.0 |
| Theme fit | 5 | 5 | Dull river bank / mud cliff — not pastoral foam flowers |

## What the refs do better (craft only)

- `image.png` pond rim is thicker and more continuous; underwater rocks/plants add mid-detail we still lack
- Soft irregular sand↔grass pillowing still stronger in the ref than our dither overlays

## Theme translation (do / don’t)

- Do: soil/charcoal bank face, sand grit under river tint, foam waterline only
- Don’t: cherry petals, duck props, hyper-lush grass lips

## Verdict

`keep-candidate` — clears weak-delta floor; promote bar (+1.5) not quite met on craft total alone. Eye-check `water.png` / `water_shore.png` (and `overlay_preview/mock_sand_west.png`) for ledge thickness + sand-through-water.

## Next hypothesis

If human wants stronger rim: Layer **B** pass 2 — hand-tune corner stamps / slightly thicker S·E faces only. Else Layer **A** — widen sand collar one tile so ledges read at camera distance. Avoid soft-blob actors.
