---
name: bug-report
description: >-
  Fixes OpenSandbox2D bugs from playtest evidence using debug overlay coordinates,
  screenshots, and logs. Use when the user reports a visual bug, crash,
  collision issue, dialogue glitch, or pastes an F2 screenshot / exception.
---

# Bug report workflow

## Required evidence

Before changing code, collect (ask if missing):

1. Scene name
2. Player tile coordinates (F1 overlay)
3. Expected vs actual (one sentence each)
4. Screenshot path (`screenshots/` from F2) when visual
5. Exception text or log lines if any

## Fix loop

1. Reproduce from the evidence; prefer log file and coordinates over guessing.
2. Make the smallest fix that addresses the report.
3. `dotnet build` (and tests if logic changed).
4. Ask the human to retest the same scene/coords.
5. Commit only when asked, e.g. `m1: fix door transition clipping at station`.

## Do not

- Start a new feature in the same change as a bugfix
- Refactor unrelated systems while chasing a crash
