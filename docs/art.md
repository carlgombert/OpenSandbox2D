# Free Town art — agent pixel system

All game art is **palette-index JSON**, not PNGs. Agents author and diff it as text. Ignore `tools/FreeTown.Art*` for now (to be rebuilt against this format).

**Perspective:** top-down **3/4**. Characters: south face, north back, east/west profile. Buildings: ground facade + upper wall + roof. Freestanding props are **not** forced into 16×16 cells.

## Palette (128 colors)

[`content/data/palette.json`](../content/data/palette.json) — shared by everything. Never put raw RGB in art files.

## Layers

| Layer | Grid? | Content |
| --- | --- | --- |
| Base fill | Yes | One fill per terrain (`grass_fill`, …) |
| Edge overlays | Yes, on top of fill | Side/corner blends when neighbors differ |
| Buildings | Yes | Facade/upper/roof via `BuildingPerspective` |
| Props | No — world XY | Trees, bushes, furniture (`content/props/`) |
| Actors | No | Player / NPCs |

## Layout

```
content/data/palette.json
content/data/tile_kinds.json
content/data/tile_edges.json
content/tiles/*.tile.json
content/tiles/sets/*.autotile.json
content/tiles/overlays/*.overlay.json
content/tiles/singles.json
content/props/*.prop.json
content/sprites/*.character.json
content/portraits/*.portrait.json
```

## Edge overlays

Rules in `tile_edges.json`:

```json
{ "self": "path", "neighbor": "grass", "overlay": "grass_over_path" }
```

Drawn **on the self cell**. Runtime appends `_n/_e/_s/_w` and corners `_ne/_nw/_se/_sw` when both sides match. Missing files are skipped.

## Props

```json
{
  "id": "tree_oak",
  "width": 32,
  "height": 48,
  "anchorX": 16,
  "anchorY": 48,
  "chars": { ".": "", "a": "bark" },
  "pixels": ["…"]
}
```

Map placement:

```json
"objects": [{ "prop": "tree_oak", "x": 56, "y": 80, "solid": true }]
```

`x,y` = world pixels at the **anchor** (feet). `solid` stamps collision on tiles overlapping the sprite’s ground band (feet row × width).

## Character sheets

4 dirs × 4 frames (south, east, west, north). See `.character.json`.

## Skills

- `create-tile` — fills, overlays, buildings
- `create-sprite` — characters, portraits, props
- `graphics-lab` — recursive look improvement vs craft refs ([docs/graphics-lab/](graphics-lab/README.md))
