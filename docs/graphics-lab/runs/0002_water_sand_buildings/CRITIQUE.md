# Critique — run 0002_water_sand_buildings

## Images

- Candidate: `docs/graphics-lab/runs/0002_water_sand_buildings/{plaza,street,trees,water,interior}.png`
- Baseline: `docs/graphics-lab/runs/0001_plaza_props/` (promoted)
- Refs: repo-root `image.png`, `image2.png`

Scored on `water` + `plaza`/`street` buildings.

## Scores

| Axis | Baseline | Candidate | Note |
| --- | --- | --- | --- |
| Readability | 3.5 | 3.5 | Layers still parse; shore and buildings still readable |
| Material | 2 | 3 | Water quieter (less white foam grid); sand grit; buildings read as concrete panels not cottage brick |
| Seams | 2.5 | 3 | grass↔sand overlays soften the old hard cut; sand↔water foam/pebbles help; still a bit noisy/blocky |
| Depth | 3 | 3 | Tin cornice / eaves hint; buildings still mostly postage-stamp massing |
| Density | 3.5 | 3.5 | Unchanged (props from 0001) |
| Silhouette | 3 | 3.5 | Clearer roof↔wall break + panel bands; still long identical boxes |
| Novelty of method | 4 | 4 | Primary **B** after **C** |
| **Craft total** | **21.5** | **23.5** | Δ +2.0 |
| Theme fit | 3.5 | 4 | Panel/concrete + tin drip closer to khrushchyovka than warm brick cottages |

## What the refs do better (craft only)

- Water has shore rocks, depth banding, and organic bank silhouette (`image.png` pond).
- Building masses vary (gable vs flat, different facade widths) — we still stamp one long block.
- Edge blends feel intentional tufts, not sparse dither crumbs.

## Theme translation (do / don’t)

- **Did:** dull river (not sparkly pond), dry weed/olive on sand edges, concrete panels + tin cornice.
- **Don’t next:** lush beach flowers; Western brick storefronts; hyper-lush grass to hide seams.

## Verdict

`keep-candidate` — clears promote bar (+2) with no axis drop. Water still mottled/swirly and buildings still boxy; human eye check especially on `water.png`.

## Next hypothesis

**Layer A** (map) — reshape water body + wider irregular shore; break identical building footprints.  
Alternate **F** if facade/roof depth needs a pipeline pass beyond tile redraw.  
(Anti-stuck: next run should prefer **A/E/F** soon — this was 1st **B**.)
