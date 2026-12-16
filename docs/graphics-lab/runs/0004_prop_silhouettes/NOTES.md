# Run 0004 — prop shape silhouettes

## Plan

- **Run id:** `0004_prop_silhouettes`
- **Primary failure:** Plaza props (benches, rails, crates, sign, weeds, monument) used blob ellipses; only trees cast shape shadows. Also revert confusing 0003 building L-massing.
- **Primary method layer:** **E** — Render / FX
- **Hypothesis:** Default + author outdoor props to `silhouette` so `SilhouetteShadow` bakes from opaque pixels (same path as trees).
- **Exit criteria:** Plaza props cast recognizable shape shadows; corner buildings restored; craft not worse than promoted 0002 (23.5) on readability.
- **Disable / revert:** Set prop `"shadow": { "mode": "blob" }` or `fx shadows=off`; restore `PropShadowSettings.DefaultFor` tall-only heuristic.

## Files

- `content/maps/town_center.json` (restore four corner buildings; keep irregular shore)
- `src/OpenSandbox2D/Rendering/PropShadowSettings.cs`
- `content/props/*.prop.json` (plaza/outdoor → silhouette)
- `tests/OpenSandbox2D.Tests/ShadowTests.cs`
