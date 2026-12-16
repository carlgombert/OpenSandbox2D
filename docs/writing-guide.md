# Free Town writing guide: characters, dialogue & cutscenes

Practical guide for agents writing or revising NPC dialogue (`content/dialogue/*.json`), cutscenes (`content/cutscenes/*.json`), and new characters (`content/data/npcs.json`).

---

## 1. Tone & audience

- **Private game for the creator and friends.** Do not sanitize, soften, or write HR-approved/PG dialogue. Characters can swear, hold ugly opinions, be petty, delusional, drunk, creepily obsessive, or selfish if it fits who they are.
- **Real people, not sitcom mouthpieces.** Humor comes from specific human delusion, social friction, and clashing worldviews—a grease-stained tractor mechanic dead-serious about looksmaxxing, an autistic train conductor who thinks that mechanic is the coolest guy alive, a burnt-out ticket clerk stuck next to an angry Soviet babushka.
- **No forced redemption arcs.** Do not soften a flawed character with a cute "deep down they're a sweetheart" twist every two lines. Let flawed characters actually be flawed, and let other NPCs react to them naturally (e.g., Lena calling out Nina's bigotry and Ivan's staring).
- **Connect beats with "but then" or "therefore," seldom "and then."** Story scenes, quests, and cutscene transitions should flow from complications (*but then*) and consequences (*therefore*), never flat chains of unrelated errands (*and then*).
- **Don't overuse puns, quips or punchlines.** That goes for dialogue, cutscenes, item names and descriptions, toasts, and UI. Item and UI text says plainly what the thing is and does.
- **English only.** All player-facing dialogue and cutscene text uses `"en"` only. Never add `"ru"` fields to `content/dialogue/` or `content/cutscenes/`.

---

## 2. The #1 trap: LLM cadence & uniform quips

When models write game dialogue without guardrails, every character collapses into the same witty narrator. Actively hunt down and cut these patterns:

### Patterns to avoid

| Pattern | Bad example (cut this) | Why it fails |
| --- | --- | --- |
| **Antithesis mic-drop** (*"Not X. Y."* / *"A does X. B does Y."*) | *"I took no pleasure in it. I took the flat."* / *"Poor people call contracts absurd. Rich people read them first."* | Reads like a trailer tagline instead of speech. |
| **Whimsical one-liners** (Wes-Anderson-lite) | *"A train without a valid timetable is just a very large room."* / *"That's how lifeguards cry."* | Makes every NPC sound like the exact same quirk-bot. |
| **Sitcom self-summary** | *"You're officially my favorite person in this building. Which isn't hard. My competition is Nina."* | Sounds like a writer's room punchline, not a tired neighbor. |
| **Fake-edgy sanitization** | Drunk white-trash bartender whose harshest word is *"old cow,"* or a sleazy financier cracking neat Bond-villain puns (*"I have lawyers in four countries, and one of them is very bored"*). | Pulls punches and breaks immersion. |

### How to fix it

- Let lines end on an ordinary, grumpy, defensive, trailing, or practical thought—not every dialogue box needs a punchline.
- Vary rhythm sharply between characters: short blunt fragments, anxious run-ons, stiff uncontracted sentences, messy drunk rambling, stammering pauses.
- If a line sounds clever in a "look at this clever line I wrote" way, cut the flourish and ask what that specific person would blurt out in real life.

---

## 3. Use backstory as a compass, not a checklist or parody

Character bios explain **how a person thinks and reacts to ordinary topics** (bread, tools, rent, neighbors, broken trains). They are **not** a list of buzzwords to force into every node.

### The parody trap (real lesson from Foreman Tamara)

When writing subcultures, slang, or generational voices, cramming every trait into every line makes it read like an older writer mocking a stereotype:

- **Too forced / parody:**
  > *"No because literally if you don't have a hard hat on, stay behind the yellow line. I am not filling out an injury report while I'm in the middle of a scroll. Wait—hold on, let me save this pin."*
  > *"Yeah, what else? Talk quick, my Reels feed just refreshed."*
  *(Nobody announces *"while I'm in the middle of a scroll"* or *"my Reels feed just refreshed."*)
- **Natural & grounded:**
  > *"Hey, no hard hat, stay behind the yellow line. Sorry, give me one second... okay, yeah, what do you need?"*
  > *"Wait, a tractor valve? On the actual train? Okay diva, I love that for you. If it cracks, bring it down here and I'll stamp a real one on Press Two—honestly better than letting Sergei touch it."*
  *(She sounds distracted and effortlessly online; the slang lands selectively where it's genuinely funny, like unmatching Peter on Hinge with `"okay diva"`.)*

### Practical rules for restraint

- **Don't narrate your own personality.** Pavel shouldn't explain *"I am literal"*; he just takes things literally. Tamara shouldn't announce *"I am scrolling Pinterest"*; she just pauses a second before answering.
- **Let mundane lines stay mundane.** Even wild characters need normal functional lines (directions, prices, quest hooks) so their weird moments actually hit when they happen.
- **Don't add contrived menu prompts just to dump lore.** Prefer weaving worldview into answers to normal questions (*"Slow day?"*, *"Where do I get a wrench?"*, *"What's at the farm?"*) over robotic prompts like *"Tell me about your political beliefs."*

---

## 4. Designing a new character

Before writing JSON, define five things and check them against [characters.md](characters.md) so the new NPC doesn't overlap an existing voice:

1. **Daily reality:** Where they stand all day, what annoys them at work, what they want right now.
2. **Core flaw or blind spot:** Something they believe sincerely that's funny, pathetic, or unsettling from the outside (Sergei thinking he's a genetic specimen in a tractor shed; Peter genuinely believing he can beat a pro women's bench player; Valera guarding a border that moved twice).
3. **Speech mechanics (make these concrete):**
   - Sentence length & structure (clipped vs. rambling vs. stammering)
   - Contractions & formality (Pavel avoids contractions; Olga drops subjects)
   - Swearing profile (none / mild / casual / frequent)
   - Verbal tics or pet names used sparingly (Dusya's *"sweetheart/hon"*, Peter's *"That is sooo funny."*, Ivan's *"um... like..."*, Valera's *"Here's the thing, man..."*)
4. **Town web (1–2 cross-links):** Give them an opinion, feud, errand, or awkward history with at least one existing NPC (e.g., Olga ↔ Sergei ↔ Dusya; Ivan ↔ Lena; Pavel ↔ Sergei; Tamara ↔ Peter on Hinge; Boris ↔ Olga ↔ Barbu).
5. **The Nameplate Test:** Cover the character's name and portrait and read 5 of their lines aloud. If you could swap them onto another NPC without noticing, their voice isn't distinct enough yet.

---

## 5. Writing dialogue JSON (`content/dialogue/*.json`)

### Graph shape & UX

- **Flow:** `greet` -> immediate task/item/quest choices + `hub` -> topic branches -> `bye` or `null`.
- **Box fit (480×270 virtual resolution):**
  - Target **80–230 characters** per node (keep under ~255 chars so text stays to 3–4 wrapped lines in `DialogueUi.cs`).
  - Keep choice lists to **3–8 visible choices** (especially in `hub`) so the dialogue panel doesn't swallow the screen.
- **Player choices:** Keep choices concise and natural (2–8 words). Let the NPC carry the personality; don't turn the player into a snarky comedian on every button.
- **Portraits:** Use only `"neutral"`, `"happy"`, or `"worried"` (must exist as `content/portraits/<stem>_<mood>.portrait.json`). Use expressions to heighten character comedy—e.g., `happy` when someone says something shameless or delusional, `worried` when defensive or caught out.

### Preserving game state & tests

When revising an existing file:
- **Keep `id`, `character`, `start`, and all existing node IDs** unless code/story explicitly changes.
- **Preserve every `requires` and `effects` entry** (`item`, `flag`, `stat`, `min`, `takeItem`, `giveItem`, `setFlag`).
- **Check unit test string assertions before editing.** In `tests/OpenSandbox2D.Tests/DialogueRunnerTests.cs`, automated tests currently match exact substrings in:
  - `mechanic_sergei.json`: `"brought a wrench"` (choice in `greet`), `"coin"` (body in `wrench_thanks`).
  - `epstein_island.json`: `"What can you help with?"`, `"I'm interested."`, `"About that job."`, `"How much?"`, `"I'll take the coin."`, `"I left it where you said."`, `"I opened it."`, `"kiosk"` (`job_accept`), `"second coin"` (`job_done`).

---

## 6. Writing cutscenes (`content/cutscenes/*.json`)

- **Match dialogue voices from line one.** Cutscenes are the player's first impression of Pavel, Boris, Gruzin, Barbu, Nina, and Lena. Never write generic "exposition voice" in cutscenes.
- **Every killable speaker needs a real fallback.** Because the player can shoot NPCs in the sandbox, every `say` step for a killable character must include `fallbackSpeakerId`, `fallbackSpeakerName`, `fallbackPortrait`, and `fallbackEn` written in the **fallback speaker's** voice—or pair `npcAlive` / `npcDead` beats in `content/story/beats.json` (like `apartment_14` / `apartment_14_lena`).
- **Never put required story state inside a cutscene `dialogue` step.** Skipping a cutscene (`Esc`) skips its embedded `dialogue` step and only applies top-level `set_flag`, `give_item`, `set_time`, and `load_map` steps (see [missions.md](missions.md)).
- **Banners & staging:** Keep banner text grounded/dry rather than cutesy jokes. Keep speakers in the upper half of small interiors so the bottom `say` panel doesn't cover them.

---

## 7. Verification checklist (required before finishing)

Before handing off any dialogue or cutscene change:

1. **Zero `"ru"` fields** in `content/dialogue/` and `content/cutscenes/`.
2. **Graph integrity:** Every `next` points to an existing node or `null`; every node is reachable from `start`; every portrait (`<stem>_<mood>`) and item ID exists; all lines stay under ~255 chars.
3. **Sync docs:** Update [characters.md](characters.md) for any new/changed voice or cross-link, and refresh [dialogue.md](dialogue.md) if dialogue changed broadly.
4. **Build & test:**
   ```bash
   ~/.dotnet/dotnet build
   ~/.dotnet/dotnet test
   ```
   Verify `DialogueRunnerTests`, `StoryTests`, and `CutsceneRunnerTests` all pass with zero new warnings.
5. **Do not commit** until the user playtests and explicitly asks to commit (see [milestones.md](milestones.md)).
