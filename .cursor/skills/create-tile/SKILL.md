---
name: create-tile
description: >-
  Creates or edits OpenSandbox2D palette-index tile JSON and autotile sets. Use when
  adding terrain art, fixing tile seams, authoring .tile.json / .autotile.json,
  or when the user mentions tiles, tilesets, autotile, or content/tiles.
---

# Create tile

## Rules

- **View:** **not** flat / bird’s-eye top-down. Art is for a **3/4 top-down orthographic projection** (three-quarters view).
- Author under `content/tiles/` as `.tile.json` (and `sets/*.autotile.json` when needed).
- Use only names from `content/data/palette.json` (128-color ramps). Empty char → transparent.
- Buildings: southern rows are **facade/upper**; farther north is **roof** (`BuildingPerspective`).
- Ground seams: prefer **overlays** (`content/tiles/overlays/` + `tile_edges.json`) over new edge tile variants.
- Freestanding trees/furniture are **props** (`content/props/`), not terrain tiles.
- Default size **16**. Rows and row length must equal `size`.
- Prefer editing JSON directly; Art Studio (`tools/OpenSandbox2D.ArtStudio`) is also valid for the same format. Do not invent RGB in tile files.
- Keep existing ids in `content/data/tile_kinds.json` stable; append new kinds with the next free id.
- Every kind needs `ru` + `en` names and a palette key. Add art under `content/tiles/` and wire autotile or `singles.json`.
- Feel free to add town/interior variety (dirt, cobble, furniture, flora, rails, etc.).

## Tile shape

```json
{
  "id": "grass_fill",
  "size": 16,
  "chars": { ".": "", "a": "moss", "b": "ink" },
  "pixels": ["aaaaaaaaaaaaaaaa"]
}
```

(`pixels` needs 16 rows.)

## Autotile shape

Mask bits: N=1, E=2, S=4, W=8.

```json
{
  "key": "grass",
  "tileId": 1,
  "fallback": "grass_fill",
  "masks": { "0": "grass_alone", "15": "grass_fill", "14": "grass_edge_n" }
}
```

Wire non-autotiled terrain in `content/tiles/singles.json`.

## Steps

1. Read [docs/art.md](../../../docs/art.md) and existing tiles for the same terrain.
2. Add/edit `.tile.json`; keep `id` matching the filename stem (`grass_fill.tile.json`).
3. Update the terrain’s `.autotile.json` masks (or `singles.json`).
4. `dotnet test` (tile parse tests) and `dotnet build`.
5. Run the game; check seams at terrain borders. Screenshot if useful.
6. Commit when asked, e.g. `art: add water edge variants`.

## Reference

- Formats: [docs/art.md](../../../docs/art.md)
- Palette: `content/data/palette.json`
- Terrain ids: `content/data/tile_kinds.json`
