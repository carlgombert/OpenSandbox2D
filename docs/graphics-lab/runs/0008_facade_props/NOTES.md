# Run 0008 — facade props

## Plan

- **Run id:** `0008_facade_props`
- **Primary failure:** Facades are tall brick stamps with windows but no mid-scale clutter (AC, signs, vents); street density still thin vs urban ref.
- **Primary method layer:** **C** — Prop / silhouette
- **Hypothesis:** Wall-mounted AC units, metal shop signs, and facade vents placed on building faces will raise Density and Theme fit without soft-blob actors or map massing.
- **Exit criteria:** Street/plaza show ≥1 AC + ≥1 sign on civic facades; Density ≥ 4; craft ≥ 30; no prop feet on roof tiles.
- **Anti-stuck:** After **D**; **C** allowed. Ban soft-blob actor redraw. Avoid map massing.

## Files

- `content/props/ac_window.prop.json` (new)
- `content/props/sign_metal.prop.json` (new)
- `content/props/vent_pipe.prop.json` (new)
- `content/maps/town_center.json` (object placements only)

## Avoid

- Soft-blob actor redraws
- Building footprint / depth pipeline changes
- Cobble/grass tile redraw
