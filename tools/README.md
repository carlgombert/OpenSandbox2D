# Free Town tools

## Art Studio (palette-index JSON)

Edits the **live** art system from [`docs/art.md`](../docs/art.md): char→palette grids, not PNGs / not RGB style sliders.

```bash
# from repo root
dotnet run --project tools/FreeTown.ArtStudio
```

### Pixel editor

- Browse `content/tiles/*.tile.json`, `content/sprites/*.character.json`, `content/portraits/*.portrait.json`
- Pencil / eraser / fill / eyedropper on the character grid
- Right panel: paint with a char mapped to a palette name
- Save writes the JSON the game bakes at startup

### Map builder

- Open `content/maps/*.json`
- Paint terrain ids from `tile_kinds.json`
- Toggle collision, set spawn
- Preview uses the same autotile + building facade/roof resolve as the game (`TilePreviewCatalog`)

Reload catalog after saving tiles so the map preview picks up new art.

| Project | Role |
| --- | --- |
| `FreeTown.Art` | Char grids, tile/character/portrait/map JSON, autotile preview catalog |
| `FreeTown.ArtStudio` | Avalonia UI |
