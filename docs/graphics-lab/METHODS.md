# Method layers

Every graphics-lab experiment must declare **one primary layer**. This stops the loop from endlessly redrawing the same tiles.

## Layers

| Id | Name | Touches | Examples | Avoid using this for |
| --- | --- | --- | --- | --- |
| **A** | Composition / map | `content/maps/*.json` | Courtyard props, sightlines, monument framing, door alcoves | Pixel redraw of fills |
| **B** | Material / tiles | `content/tiles/**`, `tile_edges.json`, autotile | Overlays, cobble irregularity, water edge, concrete stain fills | FX toggles only |
| **C** | Prop / silhouette | `content/props/**`, map `objects` | Lamp, crate, sign, bush clusters, bench, railing | Painting detail into ground tiles |
| **D** | Actor / scale | `content/sprites/**`, portraits | Outline, hat/coat mass, walk pose readability | Terrain work |
| **E** | Render / FX | `render_fx.json`, lighting, thin `Rendering/` | Shadows, grade, variants, daylight, decals | Authoring new story content |
| **F** | Pipeline break | Atlas, overlays rules, building perspective, new draw pass | Multi-height walls, better Y-sort anchors, non-grid props, contact shadows | “Same pipeline, nicer pixels” |

Secondary files are allowed only if required to make the primary layer visible (e.g. place a new prop → map object).

## Anti-stuck rules

1. Max **2 consecutive** experiments with primary layer **B** (tiles).
2. Every **3rd** experiment must be **A**, **E**, or **F**.
3. If the last experiment’s craft delta &lt; 0.5 → **ban that layer** for the next **2** runs.
4. If the same failure note appears 3 times in the ledger (“paths are slabs”, “no mid props”) and you keep picking B → force **A** or **C** next.
5. Layer **F** needs a one-paragraph risk note in `NOTES.md` (what could break; how to disable).

## Choosing a layer

After critique, pick the layer that addresses the **largest craft gap**, not the easiest edit:

- Empty scene / bad framing → **A**
- Flat materials / harsh seams → **B** (if not banned)
- Readable ground but lifeless → **C**
- People look like sticks → **D**
- Art OK but postage-stamp flat → **E**
- System cannot express the needed look → **F**

## Out of scope

Dialogue graphs, combat, wallet, LAN, new NuGet, milestone feature work. If a look change needs a gameplay system, stop and hand off to `milestone-slice`.
