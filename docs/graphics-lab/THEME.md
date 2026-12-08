# Theme translation — Free Town

Craft references are cozy Western / pastoral pixel towns. Free Town is a **fictionalized Pridnestrovie**: post-Soviet atmosphere, not Stardew cosy.

## Keep (craft)

- Soft terrain transitions
- Readable 3/4 building massing (facade + upper + roof)
- Lived-in street density
- Actor silhouettes that pop on ground
- Depth cues (shadow, height, overlap)

## Translate (mood / subject)

| Reference cue | Free Town cue |
| --- | --- |
| Flower boxes, cherry petals | Weeds, dry grass, dust, cracked concrete |
| Picket fences, cafe tables | Pipe rails, concrete planters, benches, crates |
| Brick storefronts + neon | Concrete / panel blocks, painted metal signs, Cyrillic |
| Joja / shop branding | Gastronom, kiosk, state / municipal notices, faded posters |
| Delivery truck, scooters | Marshrutka vibe, old sedan, handcart, trolleybus stop (when added) |
| Log cabin / cottage | Khrushchyovka, courtyard block, flat roof + satellite dish later |
| Pond ducks + sparkle | River edge, reeds, industrial railing, dull water |

## Palette discipline

- Use only `content/data/palette.json` names.
- Do **not** shift the global palette toward reference greens/pinks to “match” shots.
- Prefer dusty olive, concrete greys, faded reds, black/ink shadows (never navy), mustard accents.

## Architecture notes

- Monument / plaza as civic focus (already in town_center).
- Courtyards over manicured parks.
- Buildings should feel **utilitarian first**, decorative second.
- Signs: bilingual content elsewhere; prop art may use blocky glyphs — never leave player-facing UI strings English-only when they are real UI (props can be decorative).

## Failures to avoid

- Copying pastoral “cute” composition wholesale
- Making grass hyper-lush to chase `image.png`
- US main-street awnings and cola branding
- Flat identical roofs with no facade/roof break
- Empty grass with one lonely tree (under-density) **or** stamp noise with no focal point (over-density)
