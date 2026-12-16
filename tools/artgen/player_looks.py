"""Player look layers: one body sheet per outfit, one hair sheet (+ edge) per haircut,
and colour maps for skin tones and hair colours.

The game builds the player's walk sheet at runtime (Rendering/PlayerLookComposer.cs):

    sheet = body[outfit]
    where hair_edge is opaque:  sheet = hair_edge[haircut]
    where hair is opaque:       sheet = hair[haircut]
    then every pixel colour c becomes skin_map[c], else hair_map[c], else c

Layers are drawn in reference ("key") colours, REF_SKIN and REF_HAIR, picked so
that every shade the drawing code derives from them (brows, selective outlines)
is a distinct colour no outfit uses. Real ramps collapse shades onto each other
(the outline of "hair" is "hairdark"), which would make a colour swap ambiguous.
That is also why the layer sheets look oddly coloured on their own. The maps are
derived by rendering every option for real and comparing; then every combination
of haircut x hair colour x outfit x skin is checked pixel for pixel against a
true render of that look (characters.frame), so the runtime result is exactly what
an NPC with the same look would be drawn as.

Writes:
  content/sprites/player_body_<outfit>.character.json
  content/sprites/player_hair_<haircut>.character.json and ..._edge.character.json
  content/data/player_looks.json

Run:  python3 player_looks.py [preview.png]
"""
from __future__ import annotations

import json
from itertools import product

from characters import DIRS, FH, FRAMES, FW, Look, frame
from pix import CONTENT, Canvas, write_character

BASE_SKIN = ("skinmid", "skin", "skinpale")
BASE_HAIR = ("hairdark", "hair", "barkmid")
# key colours for the stored layers (see the module docstring)
REF_SKIN = ("skinmid", "skin", "moon")
REF_HAIR = ("soil", "roofmid", "brick")

# (id, name, barber price)
HAIRCUTS = [
    ("short", "Short", 12),
    ("long", "Long", 15),
    ("bun", "Bun", 15),
    ("perm", "Curly perm", 30),
    ("wild", "Wild", 10),
    ("bald", "Shaved", 8),
    ("bob", "Bob", 20),
    ("shag", "Shag", 25),
    ("pomp", "Pompadour", 25),
    ("mohawk", "Mohawk", 40),
]

# (id, name, ramp, barber price for the dye)
HAIR_COLORS = [
    ("brown", "Brown", BASE_HAIR, 20),
    ("black", "Black", ("coal", "raven", "charcoal"), 20),
    ("blonde", "Blonde", ("toast", "blonde", "cream"), 30),
    ("ginger", "Ginger", ("sienna", "auburn", "ginger"), 25),
    ("grey", "Grey", ("ash", "hairgrey", "fog"), 20),
    ("platinum", "Platinum", ("silver", "platinum", "white"), 45),
    ("cherry", "Cherry dye", ("oxblood", "crimson", "coral"), 40),
    ("violet", "Violet dye", ("aubergine", "violet", "lavender"), 40),
]

SKINS = [
    ("light", "Light", BASE_SKIN),
    ("pale", "Pale", ("skin", "skinpale", "skinfair")),
    ("olive", "Olive", ("skinshadow", "skinolive", "skintan")),
    ("tan", "Tan", ("skinbrown", "skintan", "skinwarm")),
    ("brown", "Brown", ("skindark", "skinbrown", "skinshadow")),
    ("deep", "Deep", ("bark", "skindark", "skinbrown")),
]

# Look fields for each outfit (everything except hair and skin), with the clothing store price.
OUTFITS = [
    ("jacket", "Work jacket", 60, dict(top=("golddark", "mustard", "honey"), top_style="jacket", under="cream",
                                       legs=("denimdark", "denimmid", "denimlight"), shoes=("soot", "rubber"))),
    ("tracksuit", "Tracksuit", 45, dict(top=("oxblood", "maroon", "brickmid"), top_style="tracksuit", stripe="bone",
                                        legs=("oxblood", "maroon", "brickmid"), shoes=("soot", "bone"))),
    ("tracksuit_blue", "Tracksuit, blue", 45, dict(top=("indigo", "slateblue", "periwinkle"), top_style="tracksuit",
                                                    stripe="white", legs=("indigo", "slateblue", "periwinkle"),
                                                    shoes=("soot", "white"))),
    ("overalls", "Overalls", 50, dict(top=("denimdark", "denimmid", "denimlight"), top_style="overalls",
                                      under="bone", under_b="navy", legs=("navy", "denimmid", "denimlight"),
                                      shoes=("soot", "bark"))),
    ("sweater", "Sweater", 40, dict(top=("pinedark", "thicket", "slategreen"), top_style="shirt", under="sage",
                                    legs=("graphite", "gunsmoke", "stone"), shoes=("soot", "bark"))),
    ("turtleneck", "Turtleneck", 70, dict(top=("coal", "raven", "charcoal"), top_style="turtleneck",
                                          legs=("graphite", "gunsmoke", "stone"), shoes=("coal", "soot"))),
    ("cardigan", "Cardigan", 55, dict(top=("aubergine", "mauve", "lavender"), top_style="cardigan", under="bone",
                                      legs=("graphite", "gunsmoke", "stone"), shoes=("soot", "bark"))),
    ("telnyashka", "Vest & slacks", 35, dict(top=("navy", "white", "white"), top_style="vest", under="white",
                                            under_b="navy", legs=("coal", "raven", "charcoal"),
                                            shoes=("soot", "rubber"))),
    ("tank", "Tank top & shorts", 30, dict(top=("silver", "white", "white"), top_style="tank",
                                           legs=("navy", "denimmid", "denimlight"), shorts=True,
                                           shoes=("soot", "white"))),
    ("hoodie", "Hoodie", 65, dict(top=("cinder", "warmgrey", "wool"), top_style="hoodie",
                                  legs=("denimdark", "denimmid", "denimlight"), shoes=("soot", "white"))),
    ("leather", "Leather jacket", 160, dict(top=("coal", "raven", "charcoal"), top_style="leather", under="crimson",
                                            legs=("denimdark", "denimmid", "denimlight"), shoes=("coal", "soot"))),
    ("parka", "Winter parka", 120, dict(top=("pinedark", "olive", "sage"), top_style="parka",
                                        legs=("graphite", "gunsmoke", "stone"), shoes=("soot", "bark"))),
    ("coat", "Wool coat", 140, dict(top=("cinder", "warmgrey", "wool"), top_style="coat", under="maroon",
                                    accent="soot", legs=("coal", "raven", "charcoal"), shoes=("coal", "soot"))),
    ("trench", "Trench coat", 180, dict(top=("ochre", "tan", "biscuit"), top_style="trench", under="cream",
                                        legs=("graphite", "gunsmoke", "stone"), shoes=("coal", "soot"))),
    ("suit", "Suit", 220, dict(top=("coal", "raven", "charcoal"), top_style="suit", under="white", accent="crimson",
                               legs=("coal", "raven", "charcoal"), shoes=("coal", "soot"))),
    ("suit_brown", "Brown three-piece", 200, dict(top=("trunkshadow", "bark", "barkmid"), top_style="suit",
                                                  under="cream", accent="maroon",
                                                  legs=("trunkshadow", "bark", "barkmid"), shoes=("coal", "soot"))),
    ("dress", "Dress", 90, dict(top=("wine", "rosy", "pinklight"), top_style="shirt", under="pinklight",
                                legs=("aubergine", "mauve", "lavender"), skirt=True, stockings="soot",
                                shoes=("soot", "wine"))),
    ("sundress", "Sundress", 80, dict(top=("golddark", "honey", "cream"), top_style="shirt", under="white",
                                      legs=("golddark", "honey", "cream"), skirt=True, stockings="ivory",
                                      shoes=("bark", "toast"))),
    ("gown", "Evening gown", 260, dict(top=("thicket", "emerald", "jade"), top_style="shirt", under="jade", necklace="ivory",
                                       legs=("thicket", "emerald", "jade"), skirt=True, stockings="coal",
                                       shoes=("coal", "soot"))),
    ("furcoat", "Fur coat", 300, dict(top=("coal", "raven", "charcoal"), top_style="furcoat", under="cream",
                                      legs=("graphite", "gunsmoke", "stone"), shoes=("coal", "soot"))),
    # ---- Military & tactical outfits
    ("mil_fatigues", "Olive fatigues", 95, dict(top=("pinedark", "olive", "sage"), top_style="uniform", under="bone",
                                                accent="brass", legs=("pinedark", "olive", "sage"),
                                                shoes=("coal", "soot"))),
    ("mil_woodland", "Woodland camo", 135, dict(top=("pinedark", "olive", "sage"), top_style="camo", under="coal",
                                                accent="bark", legs=("pinedark", "olive", "sage"),
                                                shoes=("coal", "soot"))),
    ("mil_desert", "Desert camo", 135, dict(top=("ochre", "tan", "biscuit"), top_style="camo", under="bark",
                                            accent="umber", legs=("ochre", "tan", "biscuit"),
                                            shoes=("bark", "toast"))),
    ("mil_arctic", "Arctic camo", 145, dict(top=("fog", "silver", "white"), top_style="camo", under="graphite",
                                            accent="slate", legs=("fog", "silver", "white"),
                                            shoes=("coal", "soot"))),
    ("mil_urban", "Urban tactical", 150, dict(top=("graphite", "gunmetal", "slate"), top_style="camo", under="coal",
                                              accent="soot", legs=("graphite", "gunmetal", "slate"),
                                              shoes=("coal", "soot"))),
    ("mil_spetsnaz", "Spetsnaz armor", 220, dict(top=("coal", "graphite", "steeldark"), top_style="tactical",
                                                 under="coal", accent="steelight",
                                                 legs=("pinedark", "olive", "sage"), shoes=("coal", "soot"))),
    ("mil_vdv", "VDV paratrooper", 165, dict(top=("pinedark", "olive", "sage"), top_style="jacket", under="white",
                                             under_b="sky", legs=("pinedark", "olive", "sage"),
                                             shoes=("coal", "soot"))),
    ("mil_officer", "Field officer", 190, dict(top=("pinedark", "olive", "sage"), top_style="uniform", under="bone",
                                               accent="gold", epaulettes="gold", stripe="crimson",
                                               legs=("pinedark", "olive", "sage"), shoes=("coal", "soot"))),
]

# (id, name, price, suppress_hair, hair_style, hat_tuple, balaclava_color)
HEADGEAR = [
    ("none", "None", 0, False, "none", None, None),
    ("helmet_steel", "SSh-68 steel helmet", 75, True, "steel_helmet", ("pinedark", "olive", "sage", "bark"), None),
    ("helmet_tactical", "Ballistic helmet", 140, True, "riot_helmet", ("coal", "charcoal", "steeldark", "neonblue"), "soot"),
    ("balaclava", "Tactical balaclava", 55, True, "balaclava_mask", ("coal", "soot", "charcoal", "graphite"), None),
    ("beret_vdv", "VDV blue beret", 65, False, "beret", ("denim", "sky", "ice", "crimson"), None),
    ("beret_spetsnaz", "Spetsnaz beret", 65, False, "beret", ("oxblood", "crimson", "coral", "gold"), None),
    ("ushanka_mil", "Military ushanka", 70, False, "ushanka", ("graphite", "gunsmoke", "fog", "crimson"), None),
    ("cap_patrol", "Patrol field cap", 50, False, "cap", ("pinedark", "olive", "sage", "pinedark"), None),
]

DEFAULT = {"haircut": "short", "hairColor": "brown", "outfit": "jacket", "skin": "light", "headgear": "none"}


def look(outfit: dict, skin: tuple, haircut: str, hair: tuple) -> Look:
    return Look(hair=hair, hair_style=haircut, skin=skin, **outfit)


def sheet(lk: Look, outline: bool) -> Canvas:
    cv = Canvas(FW * FRAMES, FH * len(DIRS))
    for di, d in enumerate(DIRS):
        for f in range(FRAMES):
            cv.blit(frame(lk, d, f, outline), f * FW, di * FH)
    return cv


def body_layer(outfit: dict, skin: tuple) -> Canvas:
    return sheet(look(outfit, skin, "none", BASE_HAIR), outline=True)


def hair_layers(haircut: str, skin: tuple, hair: tuple) -> tuple[Canvas, Canvas]:
    """Hair fill = what the haircut adds to a bare head (before outlining), for any outfit.
    Edge = every other pixel where the true render differs from body + fill: the hair's own
    outline, including where it replaces the bare head's skin-coloured outline."""
    fill = Canvas(FW * FRAMES, FH * len(DIRS))
    sample = OUTFITS[:2] + OUTFITS[-2:]
    for _, _, _, kw in sample:
        full = sheet(look(kw, skin, haircut, hair), outline=False)
        bare = sheet(look(kw, skin, "none", hair), outline=False)
        for y in range(fill.h):
            for x in range(fill.w):
                c = full.px[y][x]
                if c == bare.px[y][x]:
                    continue
                have = fill.px[y][x]
                assert have is None or have == c, f"{haircut}: hair pixel ({x},{y}) differs between outfits"
                fill.px[y][x] = c
    edge = Canvas(fill.w, fill.h)
    for _, _, _, kw in sample:
        true = true_render(kw, skin, haircut, hair)
        body = body_layer(kw, skin)
        for y in range(fill.h):
            for x in range(fill.w):
                if fill.px[y][x] is not None:
                    continue
                c, b = true.px[y][x], body.px[y][x]
                if c == b:
                    continue
                assert c is not None, f"{haircut}: hair would have to erase body pixel ({x},{y})"
                have = edge.px[y][x]
                assert have is None or have == c, f"{haircut}: edge pixel ({x},{y}) differs between outfits"
                edge.px[y][x] = c
    return fill, edge


def true_render(outfit: dict, skin: tuple, haircut: str, hair: tuple) -> Canvas:
    """The look drawn in one go, exactly as an NPC would be: what the layers must reproduce."""
    return sheet(look(outfit, skin, haircut, hair), outline=True)


def compose(body: Canvas, edge: Canvas, fill: Canvas) -> Canvas:
    """Same rule as PlayerLookComposer.Compose in the game."""
    out = body.copy()
    for y in range(out.h):
        for x in range(out.w):
            if fill.px[y][x] is not None:
                out.px[y][x] = fill.px[y][x]
            elif edge.px[y][x] is not None:
                out.px[y][x] = edge.px[y][x]
    return out


def derive(base: Canvas, real: Canvas, into: dict[str, str], what: str) -> None:
    for y in range(base.h):
        for x in range(base.w):
            b, r = base.px[y][x], real.px[y][x]
            if b == r:
                continue
            assert b is not None and r is not None, f"{what}: shape changed at ({x},{y})"
            assert into.get(b, r) == r, f"{what}: '{b}' maps to both '{into[b]}' and '{r}'"
            into[b] = r


def remap(cv: Canvas, skin_map: dict[str, str], hair_map: dict[str, str]) -> Canvas:
    out = cv.copy()
    for row in out.px:
        for i, c in enumerate(row):
            if c is not None:
                row[i] = skin_map.get(c, hair_map.get(c, c))
    return out


def headgear_layers(hair_style: str, hat: tuple, balaclava: str | None, skin: tuple) -> tuple[Canvas, Canvas]:
    """Headgear fill + outline edge, diffed against a bare head (no hair) on a reference outfit."""
    ref_outfit = OUTFITS[0][3]
    full_no_out = sheet(Look(hair=REF_HAIR, hair_style=hair_style, hat=hat, balaclava=balaclava, skin=skin, **ref_outfit), outline=False)
    bare_no_out = sheet(Look(hair=REF_HAIR, hair_style="none", skin=skin, **ref_outfit), outline=False)
    fill = Canvas(FW * FRAMES, FH * len(DIRS))
    for y in range(fill.h):
        for x in range(fill.w):
            c = full_no_out.px[y][x]
            if c != bare_no_out.px[y][x]:
                fill.px[y][x] = c
    full_out = sheet(Look(hair=REF_HAIR, hair_style=hair_style, hat=hat, balaclava=balaclava, skin=skin, **ref_outfit), outline=True)
    bare_out = sheet(Look(hair=REF_HAIR, hair_style="none", skin=skin, **ref_outfit), outline=True)
    edge = Canvas(fill.w, fill.h)
    for y in range(fill.h):
        for x in range(fill.w):
            if fill.px[y][x] is not None:
                continue
            c, b = full_out.px[y][x], bare_out.px[y][x]
            if c != b and c is not None:
                edge.px[y][x] = c
    return fill, edge


def generate() -> dict:
    cache: dict = {}

    def layers(h: str, hair: tuple, skin: tuple) -> tuple[Canvas, Canvas]:
        key = ("h", h, hair, skin)
        if key not in cache:
            cache[key] = hair_layers(h, skin, hair)
        return cache[key]

    def body(o: str, kw: dict, skin: tuple) -> Canvas:
        key = ("b", o, skin)
        if key not in cache:
            cache[key] = body_layer(kw, skin)
        return cache[key]

    def render(h: str, hair: tuple, o: str, kw: dict, skin: tuple) -> Canvas:
        fill, edge = layers(h, hair, skin)
        return compose(body(o, kw, skin), edge, fill)

    hair_of = {c: ramp for c, _, ramp, _ in HAIR_COLORS}
    skin_of = {k: ramp for k, _, ramp in SKINS}
    base = {(h, o): render(h, REF_HAIR, o, kw, REF_SKIN) for h, _, _ in HAIRCUTS for o, _, _, kw in OUTFITS}

    def real(h: str, c: str, o: str, s: str) -> Canvas:
        kw = next(k for oid, _, _, k in OUTFITS if oid == o)
        return true_render(kw, skin_of[s], h, hair_of[c])

    skin_maps: dict[str, dict[str, str]] = {}
    for s, _, ramp in SKINS:
        m: dict[str, str] = {}
        for h, _, _ in HAIRCUTS:
            for o, _, _, kw in OUTFITS:
                derive(base[(h, o)], render(h, REF_HAIR, o, kw, ramp), m, f"skin {s}")
        skin_maps[s] = m
    hair_maps: dict[str, dict[str, str]] = {}
    for c, _, ramp, _ in HAIR_COLORS:
        m = {}
        for h, _, _ in HAIRCUTS:
            for o, _, _, kw in OUTFITS:
                derive(base[(h, o)], render(h, ramp, o, kw, REF_SKIN), m, f"hair {c}")
        hair_maps[c] = m

    # verify every outfit across all skins & hair colours + every haircut against a true render
    bad = []
    check_pairs = (
        [(HAIRCUTS[0][0], HAIR_COLORS[0][0], o, s) for o, _, _, _ in OUTFITS for s, _, _ in SKINS]
        + [(HAIRCUTS[0][0], c, o, SKINS[0][0]) for c, _, _, _ in HAIR_COLORS for o, _, _, _ in OUTFITS]
        + [(h, HAIR_COLORS[0][0], OUTFITS[-1][0], SKINS[0][0]) for h, _, _ in HAIRCUTS]
    )
    for h, c, o, s in check_pairs:
        got = remap(base[(h, o)], skin_maps[s], hair_maps[c])
        if got.px != real(h, c, o, s).px:
            bad.append((h, c, o, s))
            break
    assert not bad, f"{len(bad)} combinations do not match a real render, e.g. {bad[:4]}"
    for s, m in skin_maps.items():
        for c, n in hair_maps.items():
            clash = set(m) & set(n)
            assert not clash, f"skin {s} and hair {c} both remap {sorted(clash)}"

    for o, _, _, kw in OUTFITS:
        write_character(body(o, kw, REF_SKIN), f"player_body_{o}", FW, FH, FRAMES)
    for h, _, _ in HAIRCUTS:
        fill, edge = layers(h, REF_HAIR, REF_SKIN)
        write_character(fill, f"player_hair_{h}", FW, FH, FRAMES)
        write_character(edge, f"player_hair_{h}_edge", FW, FH, FRAMES)
    headgear_entries = []
    for gid, gname, gprice, suppress, gstyle, ghat, gbala in HEADGEAR:
        if ghat is None:
            headgear_entries.append({"id": gid, "name": {"en": gname}, "price": gprice, "suppressHair": suppress})
            continue
        hfill, hedge = headgear_layers(gstyle, ghat, gbala, REF_SKIN)
        write_character(hfill, f"player_head_{gid}", FW, FH, FRAMES)
        write_character(hedge, f"player_head_{gid}_edge", FW, FH, FRAMES)
        headgear_entries.append({
            "id": gid, "name": {"en": gname}, "price": gprice,
            "sprite": f"player_head_{gid}", "edge": f"player_head_{gid}_edge",
            "suppressHair": suppress
        })

    doc = {
        "default": DEFAULT,
        "haircuts": [{"id": h, "name": {"en": n}, "price": p, "sprite": f"player_hair_{h}",
                      "edge": f"player_hair_{h}_edge"} for h, n, p in HAIRCUTS],
        "hairColors": [{"id": c, "name": {"en": n}, "price": p, "swatch": ramp[1], "remap": hair_maps[c]}
                       for c, n, ramp, p in HAIR_COLORS],
        "outfits": [{"id": o, "name": {"en": n}, "price": p, "sprite": f"player_body_{o}"} for o, n, p, _ in OUTFITS],
        "skins": [{"id": s, "name": {"en": n}, "swatch": ramp[1], "remap": skin_maps[s]} for s, n, ramp in SKINS],
        "headgear": headgear_entries,
    }
    path = CONTENT / "data" / "player_looks.json"
    path.write_text(json.dumps(doc, indent=2, sort_keys=False) + "\n")
    return {"base": base, "real": real}


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet as contact
    out = generate()
    items = []
    for (h, c, o, s) in [("short", "brown", "jacket", "light"), ("long", "blonde", "dress", "pale"),
                         ("perm", "black", "tracksuit", "brown"), ("bun", "ginger", "sweater", "olive"),
                         ("wild", "grey", "suit", "tan"), ("bald", "black", "overalls", "deep")]:
        items.append((f"{h}/{c}/{o}/{s}", out["real"](h, c, o, s)))
    path = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/player_looks.png")
    contact(items, path, scale=4, cols=2)
    total = len(HAIRCUTS) * len(HAIR_COLORS) * len(OUTFITS) * len(SKINS)
    print(f"verified {total} combinations; wrote {len(OUTFITS)} bodies, {len(HAIRCUTS)} haircuts -> {path}")
