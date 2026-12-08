---
name: add-dialogue
description: >-
  Adds or edits Free Town dialogue JSON graphs for NPCs. Use when creating
  characters, conversation nodes, choices, conditions, or effects, or when the
  user mentions dialogue, babushka, or content/dialogue.
---

# Add dialogue

## Rules

- One file per character under `content/dialogue/`.
- Player-facing text is **English only** (`en`). Do not show Russian in-game.
- Legacy `ru` fields are optional (may be omitted or left for archival). Do not require them.
- IDs: lowercase `snake_case`.
- Wire the character in `content/data/npcs.json` when adding someone new.

## Node shape

```json
{
  "id": "nina_intro",
  "character": "babushka_nina",
  "start": "greet",
  "nodes": {
    "greet": {
      "portrait": "neutral",
      "en": "You came without bread again?",
      "choices": [
        {
          "en": "Here you go.",
          "requires": { "item": "bread" },
          "effects": [{ "takeItem": "bread" }, { "setFlag": "fed_nina" }],
          "next": "thanks"
        },
        {
          "en": "Goodbye.",
          "next": null
        }
      ]
    }
  }
}
```

## Steps

1. Confirm character tier and purpose (key / regular / bark only).
2. Add or edit the JSON graph; keep graphs small and readable; write English `en` lines.
3. Ensure conditions/effects match existing loader keys.
4. Commit when asked, e.g. `m2: add babushka_nina intro dialogue`.

## Reference

- Full formats: [docs/concept.md](../../../docs/concept.md) §14
