# Critique — run 0001_plaza_props

## Images

- Candidate: `docs/graphics-lab/runs/0001_plaza_props/{plaza,street,trees,water,interior}.png`
- Baseline: `docs/graphics-lab/runs/0000_baseline/` (same cameras)
- Refs: repo-root `image.png`, `image2.png`

Scored primarily on `plaza` + `street`.

## Scores

| Axis | Baseline | Candidate | Note |
| --- | --- | --- | --- |
| Readability | 3 | 3.5 | Plaza now reads as furnished civic square; ground layers still clear |
| Material | 2 | 2 | Unchanged fills — cobble still grid slab; grass speck noise same |
| Seams | 2.5 | 2.5 | No edge-overlay work this run |
| Depth | 2.5 | 3 | Taller figure monument + bench/crate overlap give mid-height cues |
| Density | 2 | 3.5 | Benches, rails, planters, weeds, crates, municipal sign — lived-in without mush |
| Silhouette | 2 | 3 | Monument is a statue not a grey block; furniture shapes readable |
| Novelty of method | 3 | 4 | First primary **C** after baseline seed |
| **Craft total** | **17** | **21.5** | Δ +4.5 |
| Theme fit | 2.5 | 3.5 | Concrete benches, pipe rail, navy figure, municipal board, dry weeds (not flowers) |

## What the refs do better (craft only)

- Soft terrain transitions and distinct cobble/path materials (`image.png` pond edge; `image2.png` sidewalk↔facade).
- Prop hierarchy with vehicles / large signs as focal anchors (`image2.png`), not only small furniture.
- Building facade variety; actor outlines that punch through busy ground.

## Theme translation (do / don’t)

- **Did:** utilitarian plaza furniture, municipal sign post, weed clumps, concrete planters, navy-coat monument figure.
- **Don’t next:** chase pastoral flower boxes or Joja-neon; keep courtyard clutter / concrete language.

## Verdict

`keep-candidate` — craft clears promote bar (+4.5) with no axis drop; **do not** rewrite `baselines/current.json` until human confirms promote.

## Next hypothesis

**Layer B (tiles)** — cobble/path still read as flat slabs; soft edge overlays and cobble irregularity are now the largest remaining craft gap (density addressed). Alternate: **D** if actor stick-figures dominate the eye check.
