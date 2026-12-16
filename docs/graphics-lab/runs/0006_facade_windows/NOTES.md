# Run 0006 — taller facades, ridge roofs, window overlays

## Plan

- **Run id:** `0006_facade_windows`
- **Primary failure:** Depth rule makes most building rows into roof; windows baked into facade stamps; roofs still not image2 ridge language.
- **Primary method layer:** **F** — Pipeline break (wall-vs-roof depth + facadeDecor)
- **Hypothesis:** Only northernmost row is roof; plain brick/concrete walls + map window overlays + flat roof with concrete front ridge; taller/wider buildings on a larger map.
- **Exit criteria:** Buildings show ≥3 wall rows; windows are overlays; roof reads as one color + front ridge; craft ≥ 27.
- **Disable / revert:** Restore old `PickBuildingDef` depth cutoffs (0 facade / 1 upper / 2+ roof); ignore `facadeDecor`; revert map to 40×30.

## Files

- `src/OpenSandbox2D/Rendering/Autotile.cs`
- `src/OpenSandbox2D/World/{TileMap,MapLoader}.cs`
- `src/OpenSandbox2D/Scenes/WorldScene.cs`
- `src/OpenSandbox2D/Rendering/OverlayAtlas.cs` (load windows/)
- `content/tiles/building_*.tile.json`
- `content/tiles/windows/*.overlay.json`
- `content/maps/town_center.json`
- tests + capture cameras (may shift with map grow)
