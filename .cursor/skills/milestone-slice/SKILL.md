---
name: milestone-slice
description: >-
  Implements one verifiable OpenSandbox2D feature slice for the current milestone.
  Use when starting or continuing milestone work, scaffolding systems, or when
  the user asks for the next slice of Setup, Walk, Talk, Shoot, Decorate,
  Gamble, Ride, LAN, Fill, or Polish.
---

# Milestone slice

## Steps

1. Read [docs/milestones.md](../../../docs/milestones.md). Confirm **Current** milestone. Do not skip ahead.
2. Write a one-paragraph slice spec with concrete exit criteria for this change only.
3. List the files you will create or edit.
4. Implement only that slice. No unrelated refactors. No new NuGet without asking.
5. Run `dotnet build` (and `dotnet test` if you touched pure logic). Fix errors and warnings you introduced.
6. Stop for human playtest. Do not start the next slice on a broken build.
7. When the user confirms it works and asks to commit:
   - Stage only relevant files
   - Commit with a milestone-prefixed message, e.g. `m0: add SceneManager and fixed render target`
   - If this slice finishes the milestone exit criteria, update `Current:` in `docs/milestones.md` in the same commit or a follow-up `mN: complete milestone N` commit

## Commit reminders

- One slice → one commit after green playtest (when asked).
- Never commit secrets. Never amend pushed `main`.
- If the run went sideways, revert to the last green commit instead of stacking fixes blindly.

## References

- Design: [docs/concept.md](../../../docs/concept.md)
- Agent rules: [AGENTS.md](../../../AGENTS.md)
