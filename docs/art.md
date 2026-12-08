# Free Town art — agent pixel system

All game art is **palette-index JSON**, not PNGs. Agents author and diff it as text. Humans can use **Art Studio** (`dotnet run --project tools/FreeTown.ArtStudio`) for the same files — New asset wizard, tile kinds, pixel/autotile/map/prop editors.

**Perspective:** **not** flat top-down. Use a **3/4 top-down orthographic projection** (three-quarters view). Characters: south face, north back, east/west profile. Buildings: ground facade + upper wall + roof. Freestanding props are **not** forced into 16×16 cells.

## Palette (256 colors)

[`content/data/palette.json`](../content/data/palette.json) — shared by everything. Never put raw RGB in art files.

Terrain kinds in [`content/data/tile_kinds.json`](../content/data/tile_kinds.json) may set `"solid": true`. Art Studio Paint then stamps map collision for that terrain (authoring default; maps still store the collision grid).

## Layers

| Layer | Grid? | Content |
| --- | --- | --- |
| Base fill | Yes | One fill per terrain (`grass_fill`, …) |
| Edge overlays | Yes, on top of fill | Side/corner blends when neighbors differ |
| Buildings | Yes | Facade/upper + **two** roof rows via `BuildingPerspective` (back slab + eave) |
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

## Autotile neighbor rules

Optional `rules` in `sets/*.autotile.json` (custom rules always take priority over fill-only drawing and classic 0–15 same-terrain masks; first matching rule wins):

```json
{
  "n": "same",
  "e": "water",
  "s": "any",
  "w": "same",
  "tile": "dock_water_e"
}
```

Per side: `same`, `other`, `any`, `nothing` (out of map / no cell), or a terrain **key** from `tile_kinds.json`. Edit in Art Studio → Autotile.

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
  "hitbox": { "x": 12, "y": 40, "w": 8, "h": 8 },
  "chars": { ".": "", "a": "bark" },
  "pixels": ["…"]
}
```

`hitbox` is a solid AABB in **sprite pixels** (top-left origin). Edit the red box in Art Studio → **Prop editor** tab. Missing hitbox → small default at the feet.

Map placement:

```json
"objects": [{ "prop": "tree_oak", "x": 56, "y": 80, "solid": true }]
```

`x,y` = world pixels at the **anchor** (feet). `solid: true` enables the prop’s pixel hitbox (not a full tile stamp).

## Character sheets

4 dirs × 4 frames (south, east, west, north). See `.character.json`.

## Skills

- `create-tile` — fills, overlays, buildings
- `create-sprite` — characters, portraits, props
- `graphics-lab` — recursive look improvement vs craft refs ([docs/graphics-lab/](graphics-lab/README.md))
