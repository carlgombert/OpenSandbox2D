# Stage 2 — shadows finalize

## Change

- `shadowColor`: `navy` → `black` (was reading as blue blobs / building casts)
- `shadowAlpha`: `0.40` → `0.35`
- Shadow mask textures are now **premultiplied** white (`RGB == A`) so `BlendState.AlphaBlend` tints correctly
- `ShadowTint()` returns a premultiplied palette color

## Shots

| File | What |
| --- | --- |
| `shadows_off.png` / `shadows_off_compare.png` | shadows disabled |
| `shadows_final.png` | plaza, black shadows |
| `shadows_final_street.png` | street camera |

## Verify

Shadows should darken ground without a blue/cyan cast. Remaining blue in frame is water / window glass, not shadow tint.
