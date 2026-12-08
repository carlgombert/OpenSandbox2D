# Critique — run 0006_facade_windows

## Images

- Candidate: `docs/graphics-lab/runs/0006_facade_windows/{plaza,street,trees,water,interior}.png`
- Baseline: `docs/graphics-lab/runs/0005_roof_tiles/` (promoted)
- Refs: repo-root `image.png`, `image2.png`

Primary evidence: `street` (full NW facade). `plaza` mostly catches north roof strips after map grow.

## Scores

| Axis | Baseline | Candidate | Note |
| --- | --- | --- | --- |
| Readability | 4 | 4 | Taller wall stack reads; plaza cam still roof-heavy at top edge |
| Material | 3.5 | 4 | Plain brick/concrete bases + glass overlays; roof dark slab + concrete south ridge |
| Seams | 3 | 3 | Ground edges unchanged |
| Depth | 4 | 4.5 | Only northernmost row is roof → real multi-row facades |
| Density | 3.5 | 3.5 | Windows add facade detail without ground clutter |
| Silhouette | 4 | 4.5 | Taller masses; west brick vs east concrete |
| Novelty of method | 4 | 5 | Layer **F**: depth rule + `facadeDecor` overlays |
| **Craft total** | **25.5** | **28.5** | Δ +3.0 |
| Theme fit | 4.5 | 5 | Panel/brick blocks with punched windows |

## What the refs do better (craft only)

- Roof plane dominates the footprint (`image2.png`); we still show mostly wall rows in top-down footprint (perspective limit).
- Window frames / awnings with more depth.
- Actor sprites still outlined sticks (deferred to 0007).

## Theme translation (do / don’t)

- **Did:** concrete ridge on roof south edge; map-authored windows; taller footprints on 48×36 map.
- **Don’t:** bake windows back into wall fills; grow roof rows again.

## Verdict

`keep-candidate` — clears promote bar. Eye-check `street.png` for windows/ridge; plaza framing still awkward after map grow.

## Next hypothesis

**Layer D** — larger character sheets, remove ink outlines (queued from human ask).
