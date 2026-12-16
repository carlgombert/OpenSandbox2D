# OpenSandbox2D tools

## Art Studio (palette-index JSON)

Edits the **live** art system from [`docs/art.md`](../docs/art.md): char→palette grids, not PNGs / not RGB style sliders.

```bash
# from repo root
dotnet run --project tools/OpenSandbox2D.ArtStudio
```

### New asset wizard

- **New asset…** creates tiles, terrain kinds, characters, portraits, props, or maps
- **Terrain kind** appends `content/data/tile_kinds.json` (id, key, palette, ru+en, optional `solid`) and wires either `singles.json` or a minimal `sets/{key}.autotile.json` plus `{key}_fill.tile.json`
- **Collision on** for terrain: Paint stamps map collision for that kind (shown with █ in the terrain list)
- **Map** creates `content/maps/{id}.json` filled with a chosen terrain
- **Pixel tile** creates art only (no map brush entry)

### Pixel editor

- Browse `content/tiles/*.tile.json`, `content/sprites/*.character.json`, `content/portraits/*.portrait.json`
- **Search** filters the asset list by name or kind
- Pencil / eraser / line / fill / select / eyedropper on the character grid (toolbars wrap; side panels scroll)
- Brush radius 1–8 for pencil, eraser, and line
- Select → Copy (Ctrl+C) / Paste (Ctrl+V); clipboard survives switching tiles
- **Flip H / Flip V / Rot CW / Rot CCW** — whole tile, or the current selection (rotate needs a square)
- Characters: frame guides, onion-skin previous frame, dir/frame scrub, walk-cycle preview
- Right panel: **All colors** (full palette) + chars currently mapped in the asset
- Save writes the JSON the game bakes at startup

### PNG import

- Open a PNG — **entire image** is selected by default (or click **Use entire image** / double-click)
- **Reduce to** picks the output pixel size (e.g. 16×16); the right preview shows the result
- Optional: drag a square crop if you only want part of the image
- **Copy reduced pixels**, then Paste (Ctrl+V) into any tile / character / portrait

### Map builder

- Open `content/maps/*.json` (or create via **New asset… → Map**)
- Resize width/height from the right panel (new cells use the selected terrain brush)
- Paint terrain ids from `tile_kinds.json` (kinds with `"solid": true` — building, wall, door, station, water — also stamp the separate `collision` layer)
- **Collision** tool edits that layer directly; terrain art alone does not block in-game
- **Select tiles** — drag a rectangle, then drag inside to move the block
- **Select prop** — click a prop and drag to reposition
- Toggle collision, set spawn, place/erase props
- Props **snap to the tile grid** by default (uncheck **Snap props to tile** for free placement)
- Solid props preview their pixel hitboxes as red boxes
- Place / erase facade windows from the Windows list
- **Move NPC** / **Delete NPC** — drag or remove entries from `content/data/npcs.json` for the open map (cyan = talkable, orange = no dialogue)
- Preview matches the game: fills, brick/concrete/station buildings, edge overlays, windows, props, NPC markers

### Autotile

- **Wire tiles as terrain…** picks an existing `.tile.json` as fill/fallback, appends a Map builder brush (`tile_kinds.json` en+ru), and writes `sets/{id}.autotile.json` (no new pixel art)
- Open `content/tiles/sets/*.autotile.json` (or create blank fill via **New asset… → Terrain → AutotileFill**)
- Toggle **N / E / S / W** same-terrain neighbors (mask bits 1/2/4/8) or pick a row from the 16-mask list
- Choose which `.tile.json` art that pattern displays, set **fallback**, Assign / clear override / fill unset
- **Custom neighbor rules** — first match wins; each side is `same`, `other`, `any`, or a terrain key (`water`, …). Example: N=same, E=water, S=any, W=same → `dock_water_e`
- Preview updates live; **Edit art in Pixel editor** jumps to the resolved tile
- Save writes the set JSON (masks + rules) and reloads the map catalog — new kinds appear under Map builder → Terrain

### Prop editor

- Browse `content/props/*.prop.json`
- Drag the red hitbox overlay (move / resize / redraw)
- Save writes `hitbox: { x, y, w, h }` used by solid map objects

Reload catalog after saving tiles so the map preview picks up new art.

| Project | Role |
| --- | --- |
| `OpenSandbox2D.Art` | Char grids, tile/character/portrait/map JSON, autotile preview catalog |
| `OpenSandbox2D.ArtStudio` | Avalonia UI |
