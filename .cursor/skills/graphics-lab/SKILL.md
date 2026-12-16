---
name: graphics-lab
description: >-
  Recursive OpenSandbox2D graphics self-improvement loop. Compares game shots to
  craft references (image.png, image2.png), scores a rubric, picks a method
  layer (map, tiles, props, actors, FX, pipeline), experiments once, then
  keep/revert. Use when improving look, art direction, visual polish, reference
  comparison, or when the user says graphics-lab / look lab / improve graphics.
---

# Graphics lab

Separate from `milestone-slice`. Do **not** ship gameplay features here.

## Read first

1. [docs/graphics-lab/README.md](../../../docs/graphics-lab/README.md)
2. [docs/graphics-lab/RUBRIC.md](../../../docs/graphics-lab/RUBRIC.md)
3. [docs/graphics-lab/THEME.md](../../../docs/graphics-lab/THEME.md)
4. [docs/graphics-lab/METHODS.md](../../../docs/graphics-lab/METHODS.md)
5. [docs/graphics-lab/CAMERAS.md](../../../docs/graphics-lab/CAMERAS.md)
6. Tail of [docs/graphics-lab/ledger.jsonl](../../../docs/graphics-lab/ledger.jsonl) (last 5–10 lines)
7. [docs/graphics-lab/baselines/current.json](../../../docs/graphics-lab/baselines/current.json)

References: repo-root `image.png`, `image2.png`. Art format: [docs/art.md](../../../docs/art.md).

## One iteration

### 0. Plan (write before coding)

- Run id: `NNNN_slug` (zero-padded; next after latest `runs/`)
- Primary failure from last critique / your fresh read
- **Primary method layer** A–F (respect anti-stuck bans)
- Exit criteria: one sentence (“plaza cobble reads as stones, not a grey grid”)
- File list

Create `docs/graphics-lab/runs/NNNN_slug/NOTES.md` with that plan.

### 1. Critique current baseline (if starting cold)

Capture or open baseline cameras. Read baseline PNGs **and** both reference images with the Read tool. Fill `CRITIQUE.md` using the rubric template. If this is a pure critique pass, append ledger with `"verdict": "critique-only"` and stop.

### 2. Implement one layer

- Touch only what that layer needs.
- Palette names only; no raw RGB in art JSON.
- No new NuGet. No unrelated refactors.
- Layer F: include disable/revert path in NOTES.

### 3. Build + capture

```bash
dotnet build
./scripts/graphics-lab-capture.sh docs/graphics-lab/runs/NNNN_slug
```

If the script fails, use harness cmds in CAMERAS.md. Fix build errors you introduced.

### 4. Score

Read candidate shots + baseline shots + `image.png` + `image2.png`. Write `CRITIQUE.md`. Decide **keep**, **revert**, or **human-decide**.

Promote only when craft total clears the promote bar **and** the human confirms. Until then, `verdict` may be `keep-candidate` (files remain; baseline unchanged).

### 5. Ledger + stop

Append one JSON line to `ledger.jsonl`. Stop for human eye check. Do not start the next iteration unless asked.

## Ledger line schema

```json
{
  "run": "0001_plaza_props",
  "layer": "C",
  "hypothesis": "plaza feels empty — add benches/rails/crates",
  "craft_before": 12,
  "craft_after": 15.5,
  "theme_before": 2,
  "theme_after": 3,
  "verdict": "human-decide",
  "banned_next": [],
  "notes": "density up; seams unchanged"
}
```

## Anti-stuck (enforce)

- Max 2 consecutive primary **B** runs.
- Every 3rd run primary must be **A**, **E**, or **F**.
- Weak delta (&lt; 0.5 craft) → revert if you changed files; ban that layer for 2 runs.
- Never chase reference palette/mood; translate via THEME.md.
- Do not only redraw tiles when density/composition/depth are the named failures.

## Keep / revert

- **revert**: `git checkout --` on touched files (only if clean enough / user ok); or manually restore. Do not leave half-broken art.
- **keep-candidate**: leave files; do not rewrite `baselines/current.json` until human says promote.
- **promote** (human asked): update `baselines/current.json` to this run’s paths and craft totals.

## Do not

- Mix milestone feature work into a lab run
- Commit unless the user asks
- Claim victory because it “looks more like image.png”
- Skip reading the reference images when scoring
