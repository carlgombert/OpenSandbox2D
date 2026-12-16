# Run 0007 — sprite realism

## Plan

- **Run id:** `0007_sprite_realism`
- **Primary failure:** Stick-figure actors with ink outlines undercut taller buildings; human also flagged prop/building overlaps and windows on doors after 0006 map grow.
- **Primary method layer:** **D** — Actor / scale
- **Hypothesis:** 24×32 frames without black outlines (edge via shading) will raise actor silhouette/readability; secondary map cleanup moves trees/bushes off structures and keeps windows off door columns.
- **Exit criteria:** All walk sheets ≥24×32; no `ink` outline rings; craft ≥ 30; no prop feet on structure tiles; no window decor on door tiles.
- **Anti-stuck:** After **F**; **D** allowed.

## Files

- `content/sprites/*.character.json`
- `src/OpenSandbox2D/Entities/Player.cs`, `Npc.cs` (body AABB if needed)
- `content/maps/town_center.json` (overlap cleanup — secondary)

## Human reject + fix

24×32 soft-blob sheets rejected. Restored pre-0007 **16×24** sheets from git; removed outer `ink` rings (transparent), filled interior connectors from neighbors, mapped face feature ink → `charcoal`. Body AABB restored to 12×12 / 12×16.
