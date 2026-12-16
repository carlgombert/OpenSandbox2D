# Free Town art — agent pixel system

All game art is **palette-index JSON**, not PNGs. Agents author and diff it as text. Humans can use **Art Studio** (`dotnet run --project tools/OpenSandbox2D.ArtStudio`) for the same files — New asset wizard, tile kinds, pixel/autotile/map/prop editors.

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

## Generated art pipeline (`tools/artgen/`)

Most world art is now **generated** by small Python scripts (stdlib + Pillow for previews only) that write the same palette-index JSON. Edit the script, re-run it, never hand-edit its output.

| Script | Writes |
| --- | --- |
| `ground.py` | 32×32 seamless ground materials `content/tiles/mat_*.tile.json`, interior wall faces `content/sprites/wallface_*.sprite.json`, `rail.tile.json` |
| `buildings.py` | Whole-building props `content/props/buildings/bld_*.prop.json` (`building: true`, `castHeight`) |
| `props_outdoor.py` / `props_interior.py` | Street, industrial, beach, farm and room props |
| `props_casino.py` | Bar gaming floor: `casino_blackjack_table`, `casino_roulette_table`, `slot_machine` |
| `characters.py` | All `content/sprites/*.character.json` walk sheets (one `Look` per character) |
| `portraits.py` | 64×64 dialogue busts `content/portraits/<stem>_<expression>.portrait.json` (neutral, happy, worried), built from the same `Look`s |
| `decals.py` | Ground decals `content/decals/*.decal.json` (listed per terrain in `render_fx.json`; each uses its terrain's colours, since decals are drawn opaque) |
| `icons.py` | 16×16 item icons `content/icons/icon_<item>.sprite.json` (default icon for an item id; override with `icon` in `items.json`) and HUD glyphs `ui_*` (hearts, coin, sun, moon, bag) |
| `maps.py` (+ `mapkit.py`) | Every map in `content/maps/` and the NPC/station places they rely on |

Each script takes an optional preview path: `cd tools/artgen && python3 props_outdoor.py /tmp/props.png`. Shared helpers: `pix.py` (canvas, ramps, noise, writers), `shapes.py` (boxes, foliage, 3×5 font, windows, doors).

Rules the generators follow (keep them when adding art):

- Light from the upper left; shadows fall east-south-east. Shade with palette **ramps** (`pix.RAMPS`), not tints.
- Selective outlines (neighbour colour darkened), not black lines, except where a hard silhouette is wanted.
- 3/4 boxes: top face above front face (`shapes.box`). Buildings: roof = footprint depth × 16 px on top, facade below; anchor bottom-left; hitbox = footprint (bottom `d × 16` px).
- Wall-mounted interior props anchor below their sprite so a map object on the floor line sits on the back wall.

### Baked ground

Outdoor and interior floors are painted once per map by `GroundPainter` from [`content/data/ground.json`](../content/data/ground.json): tile id → material, soft terrains (grass, path, sand, water…) meet along smoothed, noise-warped curves; harder ones (plaza, sidewalk, platform) get curbs, south faces and contact shadows; interior wall tiles get a 3-row face (`wallface_*`) plus dark caps. Building props cover their own footprint, so building tiles are never drawn as tiles.

### Sky backdrops

A map can end at the sky, Stardew-style: add `"backdrop": { "id": "ridge", "horizon": 9 }` to the map JSON (in `tools/artgen`, set `mb.backdrop`). Rows above `horizon` are sky: keep them solid. The ground bake cuts them transparent and paints a grassy lip at the crest (`HorizonCut`). After the lighting pass, `BackdropRenderer` fills whatever is still transparent with the backdrop. Trees and props that reach above the horizon stay in front and keep their lighting.

Backdrops live in [`content/data/backdrops.json`](../content/data/backdrops.json). Each one has:

- sky ramps for day, dusk and night, crossfaded by `SkyPhase`
- stars and a moon at night
- drifting clouds
- land layers, far to near: `peaks`, `hills` or `forest`, each with its own `parallax`, height above the horizon, palette roles and `nightDim`
- a tint through the day for clouds and land

Everything is generated from palette colours at load. Layers loop every `period` pixels. F5 reloads them. The first user is `north_meadow`, over the footbridge from town (`tools/artgen/maps_meadow.py`).

Walk-through exits (`"warps"`: a tile rect, a target map and an arrival tile) change map as soon as the player steps in, with no key press. The footbridge uses them. Land the player outside the target map's own warps.

## Character sheets

16×24 frames, 4 dirs × 4 frames (rows: south, east, west, north; frame 0 = idle). Generated by `tools/artgen/characters.py`.

Dialogue portraits use the NPC's `portrait` stem from `npcs.json` plus the node's `portrait` expression (falls back to `_neutral`). Generated by `tools/artgen/portraits.py`.

## UI and HUD

The UI uses the casino's approach: pixel chrome (panels, slots, icons, keycaps) is drawn into the 480×270 render target after lighting, so it stays unlit and pixel-snapped. Text is drawn afterwards at screen resolution with the TTF font (`UiText`, virtual coordinates × scale).

- `UiPainter` holds the shared parts: `Panel` (Window = brass bevel, Plaque = small dark HUD plate, Paper = notes), `Header` (red strip), `SlotBox`, `Button`, `KeyCap`, `Tab`, `Icon` (with drop shadow, falls back to `icon_unknown`). Use it rather than drawing new frames.
- Layout: hearts and money at top left; clock and location at top right; 9-slot hotbar bottom centre (`HudLayout`); prompts above the hotbar; toasts bottom left.
- Every item needs an icon. Add the item to `items.json`, then add a drawing to `icons.py` (or reuse one via `icon`) and regenerate.
- Menus are mouse first. Each panel's `Update(UiInput, HudState)` hit-tests its own rects and returns a `MenuResult` (`MenuAction` for the host, `Consumed` so the click does not also shoot). Every window gets a close × (`UiPainter.CloseButton`), clickable rows and a labelled action button; arrows, Enter/Space and Esc stay as shortcuts. Do not add numbered "press 1–9" choices.
- Screenshot a screen with the harness: `--shot <map> cx,cy out.png --scale 3 --ui <hud|bag|shop|ticket|read|slots|vendor|decorate|decorate:<furniture id>|dialogue[:npc]>`.

## Furniture

- Furniture lives in `content/data/furniture.json` (category, size, price, `description.en`, `placement`: floor/`wall`/`rug`, `rotations`). Furniture is registered as an item automatically; it needs no `items.json` entry.
- Turning a piece swaps sprites, it never rotates them: `rotations` lists one prop per view, and `"<prop>:flip"` mirrors one. Pieces with one view (lamps, plants) do not turn.
- Extra views and new pieces are drawn by `tools/artgen/props_furniture.py`. Shop and bag icons are shrunk from the front view by `tools/artgen/icons_furniture.py`; a hand-drawn icon in `icons.py` wins.

## Skills

- `create-tile` — fills, overlays, buildings
- `create-sprite` — characters, portraits, props
- `graphics-lab` — recursive look improvement vs craft refs ([docs/graphics-lab/](graphics-lab/README.md))
