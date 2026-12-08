# Critique — run 0003_shore_massing

## Images

- Candidate: `docs/graphics-lab/runs/0003_shore_massing/{plaza,street,trees,water,interior}.png`
- Baseline: `docs/graphics-lab/runs/0002_water_sand_buildings/` (promoted)
- Refs: repo-root `image.png`, `image2.png`

## Scores

| Axis | Baseline | Candidate | Note |
| --- | --- | --- | --- |
| Readability | 3.5 | 4 | Distinct building masses + irregular shore parse faster than four identical boxes + rectangle pond |
| Material | 3 | 3 | No tile redraw this run |
| Seams | 3 | 3.5 | Irregular bank helps; overlay crumbs still noisy |
| Depth | 3 | 3 | Less roof *area* (thinner footprints) but roof *tiles* still read as flat tin walls |
| Density | 3.5 | 3.5 | Unchanged |
| Silhouette | 3.5 | 4 | NW compact / NE L-wing / SW L-home / SE short shed |
| Novelty of method | 4 | 4 | Primary **A** (anti-stuck 3rd-run rule) |
| **Craft total** | **23.5** | **25** | Δ +1.5 |
| Theme fit | 4 | 4 | Courtyard bites + reed lip; still not monument-grade civic variety |

## What the refs do better (craft only)

- Building roofs have clear eaves / slope language (`image2.png` awnings, varied masses).
- Shore banks use intentional rock/reed clusters, not only dither.
- Facade rhythm changes per building, not one panel stamp.

## Theme translation (do / don’t)

- **Did:** L-courtyard bites, shorter SE shed, reed/tallgrass on bank, dirt lip under water.
- **Don’t:** Copy Joja neon or pastoral pond ducks.

## Human note — roofs

Still weird: tin/vent pattern reads like a vertical wall texture laid flat, especially on the remaining multi-row roofs (NE). Massing reduced the problem; it did **not** fix roof tile language. **Next should be B (roof tiles) or F (perspective/eaves).**

## Verdict

`keep-candidate` — hits promote bar (+1.5) with no axis drop. Eye-check building variety + shore; expect roofs still imperfect.

## Next hypothesis

**Layer B** — redraw `building_roof*` toward flat concrete/slab with clear eaves band (fix weird roofs).  
Alternate **F** if tile redraw cannot sell roof plane vs facade.
