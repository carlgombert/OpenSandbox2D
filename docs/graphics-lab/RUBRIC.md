# Graphics lab rubric

Score the **candidate** Free Town shot, not how much it looks like the reference PNGs.

Compare against:

1. Current baseline (`baselines/current.json` → shot paths)
2. Craft references: repo-root `image.png` (pastoral town density) and `image2.png` (urban street density)

Write scores in each run’s `CRITIQUE.md`. Use integers **1–5**. Half-points allowed only as `x.5`.

## Axes (craft)

| Axis | 1 | 3 | 5 |
| --- | --- | --- | --- |
| **Readability** | Ground / path / building / actor mush together | Layers mostly clear at a glance | Instant parse of terrain, structures, people |
| **Material** | One flat fill per terrain | Some texture; materials still similar | Grass, path, cobble, water, concrete each feel distinct |
| **Seams** | Hard grid cuts, missing overlays | Some soft edges; corners weak | Intentional blends; corners and T-junctions hold up |
| **Depth** | Flat postage stamp | Some shadow or height cue | Clear ground→wall→roof / prop overlap / light falloff |
| **Density** | Empty lawns or noise soup | Sparse lived-in hints | Focal clutter: signs, street furniture, vegetation without mush |
| **Silhouette** | Boxes on boxes | Buildings/actors readable when still | Distinct building types + actor outlines on busy ground |
| **Novelty of method** | Same lever as last 2 runs | Adjacent tweak | Different method layer or pipeline change |

## Axis (theme — separate)

| Axis | 1 | 3 | 5 |
| --- | --- | --- | --- |
| **Theme fit** | Generic fantasy / US main street | Mild post-Soviet hints | Courtyards, concrete, municipal signs, utilitarian props, monument culture |

Theme score must **not** drag craft scores down when the shot is intentionally mid-polish. Track both.

## Totals

- **Craft total** = sum of the 7 craft axes (max 35).
- **Promote bar**: craft total ≥ baseline + **1.5**, and no craft axis drops by more than 1 vs baseline, unless the human overrides.
- **Weak delta**: craft total improvement &lt; **0.5** → revert and change layer next time.

## Reference use (what to borrow)

When reading `image.png` / `image2.png`, note only:

- How edges meet (dirt↔grass, sidewalk↔building)
- Prop / sign / vegetation **density** and **scale**
- Building facade variety and roof/wall break
- How actors sit in the scene (size, outline, contrast)
- Focal hierarchy (what the eye hits first)

Do **not** score “more like Stardew.” Score “same craft quality, Free Town theme.”

## Critique template

```markdown
# Critique — run NNNN

## Images
- Candidate: …
- Baseline: …
- Refs: image.png, image2.png

## Scores
| Axis | Baseline | Candidate | Note |
| --- | --- | --- | --- |
| Readability | | | |
| Material | | | |
| Seams | | | |
| Depth | | | |
| Density | | | |
| Silhouette | | | |
| Novelty of method | | | |
| **Craft total** | | | |
| Theme fit | | | |

## What the refs do better (craft only)
- …

## Theme translation (do / don’t)
- …

## Verdict
keep | revert | human-decide

## Next hypothesis
Layer X — …
```
