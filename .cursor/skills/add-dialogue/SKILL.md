---
name: add-dialogue
description: >-
  Adds or edits OpenSandbox2D dialogue JSON graphs for NPCs. Use when creating
  characters, conversation nodes, choices, conditions, or effects, or when the
  user mentions dialogue, babushka, or content/dialogue.
---

# Add dialogue

## Rules

- One file per character under `content/dialogue/`.
- **English only** (`en`). Do not add `"ru"` fields in `content/dialogue/` or `content/cutscenes/`.
- Read [docs/writing-guide.md](../../../docs/writing-guide.md) and [docs/characters.md](../../../docs/characters.md) before writing or revising any dialogue or cutscenes.
- Write every character in their own distinct voice and worldview. Don't overuse quips, puns or punchlines. No antithesis mic-drops, no sanitized/PG corporate tone, and no traits turned into forced parody.
- Keep lines readable for the 480x270 dialogue box (typically 80–240 characters, under ~250).
- Use only existing portraits (`neutral`, `happy`, `worried`).
- IDs: lowercase `snake_case`. Preserve existing node IDs, `requires`, `effects`, and test-referenced strings when revising existing graphs.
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
      "en": "Oh, it's you. Did you bring bread?",
      "choices": [
        {
          "en": "Here. Bread.",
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

1. Confirm character tier, voice, and purpose (see `docs/characters.md`).
2. Add or edit the JSON graph with English `en` lines only.
3. Ensure conditions/effects match existing loader keys and all `next` targets resolve.
4. Run `~/.dotnet/dotnet build` and `~/.dotnet/dotnet test` to verify `DialogueRunnerTests` and `StoryTests`.
5. Commit when asked, e.g. `m2: add babushka_nina intro dialogue`.

## Reference

- Writing & character design guide: [docs/writing-guide.md](../../../docs/writing-guide.md)
- Character voice bible: [docs/characters.md](../../../docs/characters.md)
- Dialogue reading dump: [docs/dialogue.md](../../../docs/dialogue.md)
- Full formats: [docs/concept.md](../../../docs/concept.md) §14
