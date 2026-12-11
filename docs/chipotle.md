# Chipotle (Item Six)

Carl's third side quest. Chipotle is its own stop on the local line (`stations.json` id `chipotle`, line order 6, east of the farm). You ride there; there is no street door. The map is `interior_chipotle` (40×25, `tools/artgen/maps_chipotle.py`).

## Layout

| Rows | What |
| --- | --- |
| 0–6 | Tin back wall, CHIPOTLE sign, two tracks (solid) |
| 7–8 | Platform: kiosk (31,7), arrival spot (20,8), benches, urn, signal light |
| 9–11 | Kitchen on quarry tile, behind a steel partition: grill, rice, prep. Crew: `bg_chipotle_grill` (8,11), `bg_chipotle_line` (16,11), Zoya at the register (27,11). Sealed by end panels at x 5 and x 30 |
| 12 | The line (15 pans, glass) and the register (x 26–29) |
| 13–15 | The queue: in at the west end past the line sign, along the line, stanchion rope on row 15 |
| 9–14, x 31–38 | Drinks, fridge, water cooler, pickup shelf, bins. The way between the platform and the dining room |
| 16–23 | Dining: ten tables under bulbs, restroom box ("CODE ON RECEIPT"), plants |

You talk to Zoya across the register from (27,13). Tests: `ChipotleTests`.

## Flow

1. **Start.** Carl's "Let's go to Chipotle." (after Item Four) or "There's a Chipotle stop on the local line." (free play) sets `chipotle_started`. The station opens on `carl_chipotle_next`, `chipotle_started` or in free play.
2. **Arrive.** Beat `chipotle_arrive` (or `_alone` if Carl is dead) on entering the map. Zoya: they're out of chicken; the supplier didn't come. Sets `chipotle_no_chicken`. The line shows an OUT card and a SORRY NO CHKN board stands on the platform (story props). The party queues along the line (schedule priority 11).
3. **The farm.** The `farm_chickens` flock (`content/data/critters.json`) runs in Sergei's yard while `chipotle_no_chicken` is set and `chicken_delivered` is not. Beat `farm_hens` plays once (Sergei: sprint to scatter them, corner them on the fence, no guns). If he's dead, a toast says the same. Walk up and press E to catch one. Shots scare them, and a hen that's hit is gone. You need three `chicken`. The farm has no police during the mission (`noPolice`).
4. **Back.** Bring three hens within three tiles of the register: `chipotle_bowls` (or `_alone`) takes them, sets `chicken_delivered`, plays Carl's card declining twice, and Hailey (Sadie as fallback) pays. You get a `burrito_bowl` and `chipotle_done`. The party moves to the tables.
5. **After.** Leaving the map sets `chipotle_left`, and the party goes back to their normal schedules. Zoya sells bowls for 16 lei whenever there's chicken.

## Flags

`chipotle_started`, `chipotle_no_chicken`, `farm_hens_seen`, `chicken_delivered`, `chipotle_done`, `chipotle_left`. Items: `chicken` (three needed), `burrito_bowl` (heals 50).

## Critters

`content/data/critters.json` lists flocks: `map`, `area` [x, y, w, h] in tiles, `item`, `count`, `goal`, `when`, `freePlay`. Code: `World/Critters/` (pure, tested in `CritterTests`), drawn and caught in `Scenes/WorldScene.Critters.cs`. Hens wander, flee from a sprinting player, and are soft targets for combat (`SoftTargetHit`). Note that the screenshot harness doesn't run the world update, so hens never appear in `--shot` frames.

## Fallbacks

Every killable speaker has one. Zoya falls back to an unnamed line cook. Carl dead → the `_alone` cutscenes (Sadie orders one more for him). Sadie → Brooke, Kenzie → Bea, Hailey → Sadie. Walkthrough tests: `EndgameWalkthroughTests.ItemSix_*`.
