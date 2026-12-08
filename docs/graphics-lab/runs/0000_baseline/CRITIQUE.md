# Critique — run 0000_baseline

## Images

- Candidate / baseline: `plaza.png`, `street.png`, `trees.png`, `water.png`, `interior.png` (this folder)
- Refs: repo-root `image.png` (pastoral craft), `image2.png` (urban street craft)

## Scores

Scored primarily on `plaza` + `street`. Supporting: `water`, `trees`.

| Axis | Baseline | Candidate | Note |
| --- | --- | --- | --- |
| Readability | — | 3 | Layers parse (grass/path/plaza/building/actor), but monument is a grey slab and actors are stick-figure |
| Material | — | 2 | Grass has speck noise; cobble still reads as flat grid; water is striped fill; dirt is a tan slab |
| Seams | — | 2.5 | Some border tiles around plaza; grass↔path still hard; little true overlay blending vs refs |
| Depth | — | 2.5 | Building facade/roof break helps; directional blue shadows on structures; actors only get blob feet |
| Density | — | 2 | Two lamps + fence stub + sparse trees; refs pack signs, furniture, vegetation, vehicles |
| Silhouette | — | 2 | Buildings similar boxes; actors lack outline punch and facing variety in still shots |
| Novelty of method | — | 3 | N/A for baseline seed — scored mid so it does not distort deltas |
| **Craft total** | — | **17** | max 35 |
| Theme fit | — | 2.5 | Monument + panel-ish blocks hint civic/post-Soviet; missing signs, weathering, courtyard clutter |

## What the refs do better (craft only)

- **Edge craft:** dirt/grass/cobble meets with soft, intentional transition tiles — not a one-tile stone ring.
- **Material identity:** cobble looks like stones; water has depth/shore rocks; brick reads as masonry units.
- **Density with hierarchy:** props and signs create focal points without filling every cell.
- **Building variety:** different masses, roof colors, window treatments in one frame.
- **Actor presence:** clear outlines and clothing masses that sit on the ground plane.

## Theme translation (do / don’t)

- **Do next:** benches, pipe rail, crates, Cyrillic/block signs, cracked concrete, weed clusters, stronger monument sculpture — courtyard clutter, not flower boxes.
- **Don’t:** lush pastoral grass, cherry petals, picket fences, neon cola branding, cottage gables.

## Biggest gaps (ordered)

1. **Density / composition (A or C)** — plaza is readable but empty; refs win on lived-in props.
2. **Material / seams (B)** — cobble + path still slabby; overlays underused vs ref edge quality.
3. **Actors (D)** — stick bodies undercut every wide shot once terrain improves.
4. **Depth unify (E)** — structure shadows vs actor blobs feel like two systems.

## Verdict

`critique-only` — promote as starting baseline.

## Next hypothesis (recommended run 0001)

**Layer C (props)** — plaza feels empty versus urban-ref density; add 4–8 theme-fit props (bench, railing, crates, kiosk/sign, weed bush clusters) around monument and path edges **without** redrawing ground fills. Exit: `plaza` density axis ≥ 3.5 and craft total ≥ 19 without lowering readability.
