# Graphics lab

Recursive **look-improvement** loop for Free Town. Separate from milestone game-dev work.

References (`image.png`, `image2.png` at repo root) are **craft targets**, not style to copy. Theme stays post-Soviet / Transnistria-flavored — see [THEME.md](THEME.md).

## Start here

1. Say: **“run a graphics-lab iteration”** (or open the `graphics-lab` skill).
2. Check [NEXT.md](NEXT.md) for the queued experiment (or invent one that respects [METHODS.md](METHODS.md)).
3. Agent reads [RUBRIC.md](RUBRIC.md), [METHODS.md](METHODS.md), [CAMERAS.md](CAMERAS.md), and the latest [ledger.jsonl](ledger.jsonl).
4. One experiment only → capture → score → keep or revert → stop for your eye check.

Baseline is already seeded: [runs/0000_baseline/](runs/0000_baseline/) (craft **17** / 35).

## Layout

```
docs/graphics-lab/
  README.md           ← this file
  RUBRIC.md           ← scored craft axes
  THEME.md            ← Soviet translation rules
  METHODS.md          ← method layers (anti-stuck)
  CAMERAS.md          ← fixed viewpoints + harness cmds
  ledger.jsonl        ← append-only experiment log
  baselines/
    current.json      ← promoted “best so far”
  runs/
    NNNN_slug/        ← one folder per experiment
      NOTES.md
      CRITIQUE.md     ← scores + comparison to refs
      plaza.png …     ← camera captures
```

Screenshots for lab runs also live under `docs/art-shots/lab/<run-id>/` when the harness writes there; prefer mirroring into `runs/` so critique and images stay together.

## Rules of the road

- **One layer per experiment** (see METHODS.md).
- **Do not** optimize toward Stardew greens, cherry blossoms, or Western storefronts.
- **Human gate** before promoting `baselines/current.json`.
- Milestone features, dialogue, combat, LAN: out of scope. Use `milestone-slice` for those.
- Prefer **revert** over stacking weak deltas.

## Quick capture

```bash
./scripts/graphics-lab-capture.sh runs/0001_example
```

Uses cameras from [CAMERAS.md](CAMERAS.md). Requires a buildable game.
