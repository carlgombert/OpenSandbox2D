---
name: create-sprite
description: >-
  Creates or edits OpenSandbox2D palette-index character sprites and dialogue
  portraits. Use when adding NPC/player bodies, 3/4 view sprites, walk cycles,
  facing directions, portraits, or content/sprites / content/portraits.
---

# Create sprite / portrait

## Rules

- **View:** **not** flat top-down. Sprites are drawn for a **3/4 top-down orthographic** (three-quarters) camera — readable south faces, north backs, east/west profiles.
- Walk bodies: `content/sprites/*.character.json` — **16×24** frames, **4 dirs × 4 frames**.
- Portraits: `content/portraits/*.portrait.json` — **64×64**, id `{stem}_{expression}`.
- Props: `content/props/*.prop.json` — any size; set `anchorX`/`anchorY` (feet). Place via map `objects`.
- Only palette names from `content/data/palette.json`. Empty char → transparent.
- Outline with `ink`/`black`. South = face, north = back of head, east/west = profile.
- Frame 0 = idle; frames 1–3 = walk. Do not use ArtStudio.

## Character sheet

```json
{
  "id": "npc_ivan",
  "frameWidth": 16,
  "frameHeight": 24,
  "frameCount": 4,
  "dirs": ["south", "east", "west", "north"],
  "chars": { ".": "", "o": "ink", "s": "skin", "c": "coat" },
  "pixels": ["…64 chars per row, 96 rows…"]
}
```

Wire in `npcs.json`: `"sprite": "npc_ivan"`, `"portrait": "ivan"`.

## Portrait shape

```json
{
  "id": "ivan_neutral",
  "size": 64,
  "chars": { ".": "", "o": "ink", "s": "skin" },
  "pixels": ["…"]
}
```

## Steps

1. Read [docs/art.md](../../../docs/art.md).
2. Author or regenerate the sheet; keep `id` = filename stem.
3. `dotnet test` and `dotnet build`.
4. Playtest facing + walk animation.
5. Commit when asked, e.g. `art: add 4-dir walk sheets`.

## Reference

- [docs/art.md](../../../docs/art.md)
- `WalkAnim` / `CharacterDef` in `src/OpenSandbox2D/Rendering/`
