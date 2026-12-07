---
name: add-dialogue
description: >-
  Adds or edits bilingual Free Town dialogue JSON graphs for NPCs. Use when
  creating characters, conversation nodes, choices, conditions, or effects, or
  when the user mentions dialogue, babushka, ru/en lines, or content/dialogue.
---

# Add dialogue

## Rules

- One file per character under `content/dialogue/`.
- Every line and choice has `ru` and `en`. Never leave one blank.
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
      "ru": "Ты опять без хлеба пришёл?",
      "en": "You came without bread again?",
      "choices": [
        {
          "ru": "Вот, держи.",
          "en": "Here you go.",
          "requires": { "item": "bread" },
          "effects": [{ "takeItem": "bread" }, { "setFlag": "fed_nina" }],
          "next": "thanks"
        },
        {
          "ru": "До свидания.",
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
2. Add or edit the JSON graph; keep graphs small and readable.
3. Ensure conditions/effects match existing loader keys.
4. Note that all Russian should be native-speaker reviewed before release.
5. Commit when asked, e.g. `m2: add babushka_nina intro dialogue`.

## Reference

- Full formats: [docs/concept.md](../../../docs/concept.md) §14
