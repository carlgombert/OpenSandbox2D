# Run 0005 — roof tiles

## Plan

- **Run id:** `0005_roof_tiles`
- **Primary failure:** Roofs read as weird tin/wall stripe spam, not an overhead slab (human note since 0002).
- **Primary method layer:** **B** — Material / tiles
- **Hypothesis:** Quiet concrete/slate flat roof + dark eave/parapet band will make the roof plane read as overhead, not facade texture.
- **Exit criteria:** Roof plane readable as slab/overhead on `plaza`/`street`; Silhouette ≥ 4; craft ≥ 25.5; no axis drop > 1.
- **Anti-stuck:** Last primary was **E**; **B** allowed. **A** still soft-banned from 0003 revert note.

## Files

- `content/tiles/building_roof.tile.json`
- `content/tiles/building_roof_{e,w,n,ne,nw}.tile.json`
- `content/tiles/building_upper*.tile.json` (top cornice only — match eave lip)

## Avoid

- Map massing; plaza props; pastoral shingles; another tin-vent pattern
