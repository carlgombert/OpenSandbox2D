# Fixed cameras

Always capture the **same** set so runs compare fairly. World units are pixels (`tileSize` 16). Virtual render size is 480×270.

## Standard set

| Id | Map | Center X,Y | Why |
| --- | --- | --- | --- |
| `plaza` | `town_center` | `384,260` | Civic core, monument, cobble/path/grass (map 48×36) |
| `street` | `town_center` | `240,200` | Building facade + path + props |
| `trees` | `town_center` | `96,96` | Vegetation silhouette / corner density |
| `water` | `town_center` | `1040,680` | Pond / shore ledge (sand·grass·dirt; map 96×64) |
| `interior` | `interior_home` | `96,80` | Indoor material + furniture read |

Default capture hour: **12** (day). Optional night pair: same cameras with `--hour 21` when testing lights (layer E).

## Harness

From repo root (prefer `~/.dotnet/dotnet` if needed):

```bash
dotnet build -c Release
dotnet run --project src/OpenSandbox2D -c Release --no-build -- \
  --shot town_center 384,260 docs/graphics-lab/runs/NNNN_slug/plaza.png \
  --hour 12 --scale 2
```

Or use the helper (writes all standard cameras):

```bash
./scripts/graphics-lab-capture.sh docs/graphics-lab/runs/NNNN_slug
```

Optional FX overrides (match render-fx stages):

```bash
./scripts/graphics-lab-capture.sh docs/graphics-lab/runs/NNNN_slug -- --fx shadows=off,grade=on
```

## Compare protocol

1. Capture candidate into the run folder.
2. Open candidate + baseline shot for the **same camera id** + `image.png` / `image2.png`.
3. Score with [RUBRIC.md](RUBRIC.md). Prefer `plaza` + `street` for promotion decisions; others are supporting evidence.
