# Critique — run 0007_sprite_realism

## Images

- Candidate: `docs/graphics-lab/runs/0007_sprite_realism/{plaza,street,trees,water,interior}.png`
- Baseline: `docs/graphics-lab/runs/0006_facade_windows/` (promoted)
- Refs: repo-root `image.png`, `image2.png`

## Scores

| Axis | Baseline | Candidate | Note |
| --- | --- | --- | --- |
| Readability | 4 | 4 | Classic 16×24 sheets; no soft blobs |
| Material | 4 | 4 | Unchanged tiles |
| Seams | 3 | 3 | Unchanged |
| Depth | 4.5 | 4.5 | Unchanged buildings |
| Density | 3.5 | 3.5 | Props off structures; windows off doors |
| Silhouette | 4.5 | 4.5 | Old sheets minus ink rings; eyes via charcoal |
| Novelty of method | 5 | 3 | Layer **D** then human revert of new art |
| **Craft total** | **28.5** | **28.5** | Δ 0 vs baseline (sprite path reverted) |
| Theme fit | 5 | 5 | Unchanged |

## Cleanup (secondary — kept)

- Trees/bushes relocated off building footprints
- `facadeDecor` rebuilt: no windows on door tiles or door-lintel rows

## Human feedback

24×32 no-ink rewrite looked awful. Restored committed 16×24 art; strip black outline only.

## Verdict

`keep-candidate` — map cleanup from 0007 stays; actor art is classic sheets without ink outlines. Eye-check actors on `street`/`plaza`.

## Next hypothesis

**Layer C** — facade props (AC boxes, signs); avoid another soft-blob actor redraw.
