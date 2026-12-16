"""Character walk sheets: 16x24 frames, 4 directions x 4 frames.

Sheet layout (what CharacterDef expects): rows = south, east, west, north;
columns = frames 0..3 (0 idle/contact, 1 step A, 2 passing, 3 step B).
Light comes from the upper left; outlines are selective (darkened neighbour).

Run:  python3 characters.py [preview.png]
"""
from __future__ import annotations

from dataclasses import dataclass
from typing import Optional

from pix import Canvas, darker, lighter, write_character

FW, FH = 16, 24
DIRS = ("south", "east", "west", "north")
# Sheet columns (src/OpenSandbox2D/Rendering/BodyFrames.cs): 0-3 walk, 4-7 run, 8 breathe/crouch, 9 plant, 10 flinch,
# 11 reach, 12 sit, 13 kneel, 14-15 crawl.
FRAMES = 16


class _Pose:
    """Overrides the body-part drawers read while a pose frame is drawn (defaults = the walk cycle)."""
    def __init__(self):
        self.reset()

    def reset(self):
        self.lift = 1          # front/back view: how high a stepping foot comes up
        self.swing = 1         # front/back view: arm swing in px
        self.side_swing = 2    # side view: hand travel in px
        self.wide = False      # side view: long running stride
        self.arm_raise = 0     # arms pulled up (flinch)
        self.no_legs = False
        self.skip_arm = None   # "l" / "r" in front views, "side" in side view: drawn by the pose instead


P = _Pose()

Ramp3 = tuple[str, str, str]  # dark, base, light


@dataclass
class Look:
    hair: Ramp3 = ("hairdark", "hair", "barkmid")
    hair_style: str = "short"        # short, buzzcut, twists, bald, long, bun, perm, wild, bob, shag, ponytail, braids, pomp, mohawk, scarf, cap, peaked, ushanka, beanie, beret, fedora, fez, hardhat, riot_helmet, none
    hat: Optional[tuple[str, str, str, str]] = None  # dark, base, light, band/accent
    skin: tuple[str, str, str] = ("skinmid", "skin", "skinpale")
    top: Ramp3 = ("coatdark", "coat", "coatlight")
    top_style: str = "shirt"         # shirt, jacket, suit, coat, overalls, tracksuit, uniform, cardigan, dress, tank, gown, tactical, turtleneck, vest, trench, hoodie, furcoat, leather, parka, hotdog
    under: Optional[str] = None      # collar / undershirt colour
    under_b: Optional[str] = None    # second stripe colour (telnyashka)
    legs: Ramp3 = ("denimdark", "denim", "denimlight")
    skirt: bool = False
    stockings: Optional[str] = None
    shoes: tuple[str, str] = ("soot", "charcoal")
    apron: Optional[tuple[str, str]] = None   # base, shade
    stripe: Optional[str] = None     # tracksuit side stripes
    accent: Optional[str] = None     # tie / buttons / scarf dots
    moustache: bool = False
    beard: bool = False
    glasses: bool = False
    blush: bool = False
    eye: str = "ink"
    shorts: bool = False             # legs ramp is the shorts; bare skin below the knee
    necklace: Optional[str] = None   # pearls / whistle cord colour (portrait + sprite dot)
    emblem: Optional[str] = None     # chest crest colour (football jersey)
    logo: Optional[str] = None       # small embroidered wordmark on the left chest (sweatshirt)
    earring: Optional[str] = None    # small hoop on the ear lobe (portrait)
    epaulettes: Optional[str] = None # shoulder rank boards (militia / officer uniforms)
    balaclava: Optional[str] = None  # dark tactical face mask under riot helmet
    stripes: Optional[str] = None    # horizontal stripes across the top (striped tee); stripe colour
    nose_ring: Optional[str] = None  # small hoop through the nostril (portrait)
    fish_head: Optional[str] = None  # "carp" or "catfish": scaly fish head with dorsal crest & bulbous eyes
    pig_head: bool = False           # scary severed pig-mask head (Manhunt hunter "Piggy")
    bloody_butcher: bool = False     # blood-splattered butcher apron, bloody forearms/hands & apron ties
    letters: Optional[str] = None    # sorority letters across the chest of a crewneck (AXO): letter colour


def put(cv: Canvas, x: int, y: int, c: Optional[str]) -> None:
    if c is not None and 0 <= x < cv.w and 0 <= y < cv.h:
        cv.px[y][x] = c


def hrow(cv, x0, x1, y, c):
    for x in range(x0, x1 + 1):
        put(cv, x, y, c)


def block(cv, x0, y0, x1, y1, c):
    for y in range(y0, y1 + 1):
        hrow(cv, x0, x1, y, c)


# ---------------------------------------------------------------- body parts
def legs_front(cv: Canvas, lk: Look, f: int, back: bool) -> None:
    """South / north legs. f1 lifts the left foot, f3 the right."""
    d, b, l = lk.legs
    lift_l = P.lift if f == 1 else 0
    lift_r = P.lift if f == 3 else 0
    top = 16
    for side, (x0, x1), lift in (("l", (5, 7), lift_l), ("r", (8, 10), lift_r)):
        bottom = 20 - lift
        if lk.skirt:
            sk = lk.stockings or lk.skin[0]
            xa, xb = (5, 6) if side == "l" else (9, 10)
            block(cv, xa, 19, xb, bottom, sk)
            put(cv, xb if side == "r" else xa, 19, darker(sk))
        else:
            block(cv, x0, top, x1, bottom, b)
            if side == "l":
                for y in range(top, bottom + 1):
                    put(cv, x0, y, l)
            else:
                for y in range(top, bottom + 1):
                    put(cv, x1, y, d)
            if lk.stripe:
                for y in range(top + 1, bottom + 1):
                    put(cv, x0 if side == "l" else x1, y, lk.stripe)
        # shoes
        s0, s1 = lk.shoes
        sy = 21 - lift
        hrow(cv, x0, x1, sy, s1)
        hrow(cv, x0, x1, sy + 1, s0)
        if not back:
            put(cv, x0 + 1, sy, lighter(s1))
    if not lk.skirt:
        # inner seam between the legs (below the crotch)
        for y in range(18, 21):
            if cv.get(7, y) is not None:
                put(cv, 7, y, d)


def legs_side(cv: Canvas, lk: Look, f: int) -> None:
    """East-facing legs (west is mirrored). f1/f3 stride, near leg swaps."""
    d, b, l = lk.legs
    s0, s1 = lk.shoes
    if f in (0, 2):
        if lk.skirt:
            sk = lk.stockings or lk.skin[0]
            block(cv, 7, 19, 9, 20, sk)
            put(cv, 9, 19, darker(sk))
        else:
            block(cv, 6, 16, 9, 20, b)
            for y in range(16, 21):
                put(cv, 6, y, l)
                put(cv, 9, y, d)
            if lk.stripe:
                for y in range(17, 21):
                    put(cv, 8, y, lk.stripe)
        hrow(cv, 6, 10, 21, s1)
        hrow(cv, 6, 10, 22, s0)
        put(cv, 10, 21, lighter(s1))
        return
    near_front = f == 1
    legs = [((5, 7), (4, 6), False), ((8, 10), (9, 11), True)]  # (thigh xs, shoe xs, is_front)
    if P.wide:
        legs = [((4, 6), (2, 4), False), ((9, 11), (10, 12), True)]
    # draw far leg first, near leg last
    order = sorted(legs, key=lambda t: t[2] == near_front)
    for (x0, x1), (s_a, s_b), front in order:
        near = front == near_front
        shade = b if near else d
        if lk.skirt:
            sk = lk.stockings or lk.skin[0]
            xs = (x0 + 1, x0 + 2) if front else (x0, x0 + 1)
            block(cv, xs[0], 19, xs[1], 20, sk if near else darker(sk))
        else:
            block(cv, 6, 16, 9, 17, b)
            block(cv, x0, 18, x1, 20, shade)
            if near:
                for y in range(18, 21):
                    put(cv, x0, y, l)
            if lk.stripe and near:
                for y in range(18, 21):
                    put(cv, x0 + 1, y, lk.stripe)
        up = 1 if P.wide and not front else 0
        if up:
            put(cv, x0, 20, None); put(cv, x1, 20, None)
        hrow(cv, s_a, s_b, 21 - up, s1 if near else s0)
        hrow(cv, s_a, s_b, 22 - up, s0)
        if up:
            hrow(cv, s_a, s_b, 22, None)
        if front:
            put(cv, s_b, 21, lighter(s1) if near else s1)


def torso_front(cv: Canvas, lk: Look, back: bool) -> None:
    d, b, l = lk.top
    long_coat = lk.top_style in ("coat", "trench", "furcoat")
    bottom = 18 if long_coat else (16 if lk.top_style == "parka" else 15)
    if lk.skirt:
        bottom = 15
    block(cv, 4, 10, 11, bottom, b)
    hrow(cv, 5, 10, 10, b)
    put(cv, 4, 10, None); put(cv, 11, 10, None)
    for y in range(11, bottom + 1):
        put(cv, 4, y, d if y < 16 else l)
        put(cv, 11, y, d)
    put(cv, 5, 11, l); put(cv, 5, 12, l)
    hrow(cv, 5, 10, bottom, d)
    if lk.skirt:
        sd, sb, sl = lk.legs
        # flared skirt
        block(cv, 4, 16, 11, 18, sb)
        hrow(cv, 3, 12, 18, sb)
        for y in range(16, 19):
            put(cv, 4 if y < 18 else 3, y, sl)
            put(cv, 11 if y < 18 else 12, y, sd)
        hrow(cv, 4, 11, 16, sd if lk.top_style != "dress" else sb)
        if lk.top_style == "dress":
            hrow(cv, 5, 10, 15, d)
    elif long_coat:
        # coat skirt splits over the legs
        put(cv, 7, 17, d); put(cv, 7, 18, d); put(cv, 8, 17, d); put(cv, 8, 18, d)
    elif lk.top_style == "parka":
        hrow(cv, 4, 11, 16, d)
    else:
        # belt line
        hrow(cv, 5, 10, 15, lk.legs[0])
        if not back:
            put(cv, 7, 15, "brass" if lk.top_style in ("uniform", "overalls", "camo") else lk.legs[0])
    st = lk.top_style
    if back:
        if st == "turtleneck":
            hrow(cv, 5, 10, 10, l); put(cv, 10, 10, d)
            if lk.stripe:
                hrow(cv, 5, 10, 12, lk.stripe)
        elif st == "vest":
            u = lk.under or "bone"
            hrow(cv, 6, 9, 10, u)
            put(cv, 4, 11, u); put(cv, 11, 11, darker(u))
        elif st == "trench":
            hrow(cv, 5, 10, 12, d)
            hrow(cv, 4, 11, 14, d)
        elif st == "hoodie":
            block(cv, 5, 10, 10, 12, l)
            hrow(cv, 5, 10, 12, d)
            put(cv, 10, 10, d); put(cv, 10, 11, d)
        elif st == "furcoat":
            fu = lk.under or "bone"
            fu_d, fu_l = darker(fu), lighter(fu)
            hrow(cv, 4, 11, 10, fu_l); hrow(cv, 5, 10, 11, fu); put(cv, 10, 11, fu_d)
            if not lk.skirt:
                hrow(cv, 4, 11, bottom, fu_d); hrow(cv, 5, 9, bottom, fu)
        elif st == "parka":
            fu = lk.under or "cream"
            hrow(cv, 5, 10, 10, fu); put(cv, 10, 10, darker(fu))
            hrow(cv, 5, 10, 12, d); hrow(cv, 5, 10, 14, d)
        elif st == "camo":
            # mottled BDU back + cross webbing belt
            spot = lk.accent or d
            for (cx, cy) in ((5, 11), (6, 12), (9, 11), (10, 13), (6, 14), (8, 13)):
                put(cv, cx, cy, spot)
            put(cv, 5, 13, l); put(cv, 9, 12, l)
            hrow(cv, 5, 10, 15, lk.under or "coal")
        if lk.bloody_butcher:
            # butcher apron neck loop, waist tie strings & blood smears across back
            hrow(cv, 6, 9, 10, "putty")
            hrow(cv, 5, 10, 15, "linen")
            put(cv, 7, 15, "putty"); put(cv, 8, 15, "putty")
            put(cv, 7, 16, "putty"); put(cv, 8, 16, "blood")
            put(cv, 5, 12, "oxblood"); put(cv, 9, 13, "blood"); put(cv, 6, 14, "oxblood")
        return
    if st in ("shirt", "cardigan", "dress"):
        u = lk.under or lighter(b, 2)
        hrow(cv, 6, 9, 10, u)
        put(cv, 7, 11, u); put(cv, 8, 11, u)
        if lk.emblem or lk.logo:
            put(cv, 9, 12, lk.emblem or lk.logo)
        if lk.letters:
            # three Greek letters across the chest, a stitched shadow under them
            for x in (6, 8, 10):
                put(cv, x - 1 if x == 10 else x, 12, lk.letters)
            hrow(cv, 6, 9, 13, darker(b))
        if lk.necklace and st == "shirt":
            # gold chain with a small pendant
            put(cv, 6, 11, darker(lk.necklace)); put(cv, 7, 12, lk.necklace)
        if st == "cardigan":
            for y in range(12, bottom):
                put(cv, 7, y, d)
            put(cv, 8, 12, lk.accent or "bone"); put(cv, 8, 14, lk.accent or "bone")
    elif st in ("jacket", "suit", "coat"):
        u = lk.under or "bone"
        for y in range(10, bottom):
            cu = lk.under_b if (st == "jacket" and lk.under_b and y % 2 == 1) else u
            put(cv, 7, y, cu); put(cv, 8, y, cu)
        put(cv, 6, 10, l); put(cv, 9, 10, d)
        put(cv, 6, 11, d); put(cv, 9, 11, d)
        if st == "suit" and lk.accent:
            for y in range(11, 15):
                put(cv, 7 + (y % 2 == 0), y, lk.accent)
                put(cv, 7, y, lk.accent)
        if st == "coat":
            for y in range(12, bottom):
                put(cv, 7, y, d); put(cv, 8, y, b)
            put(cv, 6, 13, lk.accent or "brass"); put(cv, 6, 16, lk.accent or "brass")
    elif st == "uniform":
        hrow(cv, 6, 9, 10, lk.under or "bone")
        put(cv, 7, 11, lk.under or "bone")
        for y in range(11, 15):
            put(cv, 8, y, d)
        for y in (12, 14):
            put(cv, 7, y, lk.accent or "gold")
    elif st == "tactical":
        # armored flak vest with Kevlar plate ribs, collar guard, and tactical belt
        hrow(cv, 5, 10, 10, lk.under or "soot")
        hrow(cv, 6, 9, 11, d)
        for y in (12, 14):
            hrow(cv, 5, 10, y, l if y == 12 else b)
        hrow(cv, 5, 10, 13, d)  # horizontal plate seam
        put(cv, 5, 11, l); put(cv, 10, 11, d)
        hrow(cv, 5, 10, 15, "coal")
        put(cv, 7, 15, lk.accent or "steel"); put(cv, 8, 15, "steeldark")
    elif st == "camo":
        # mottled combat BDU with chest rig straps & ammo pouches
        spot = lk.accent or d
        rig = lk.under or "coal"
        hrow(cv, 6, 9, 10, d)
        for (cx, cy) in ((5, 11), (6, 13), (9, 11), (10, 12), (8, 14)):
            put(cv, cx, cy, spot)
        put(cv, 5, 12, l); put(cv, 9, 13, l)
        for y in range(10, 15):
            put(cv, 6, y, rig); put(cv, 9, y, rig)
        hrow(cv, 5, 6, 13, d); hrow(cv, 9, 10, 13, d)
        hrow(cv, 5, 10, 15, rig)
        put(cv, 7, 15, "brass"); put(cv, 8, 15, "brassdark")
    elif st == "overalls":
        ld, lb, ll = lk.legs
        u, u2 = lk.under or "bone", lk.under_b or "navy"
        for y in range(10, 15):
            hrow(cv, 4, 11, y, u if y % 2 == 0 else u2)
        block(cv, 5, 12, 10, 15, lb)
        put(cv, 5, 12, ll); put(cv, 10, 13, ld); put(cv, 10, 14, ld)
        put(cv, 5, 10, lb); put(cv, 5, 11, lb); put(cv, 10, 10, lb); put(cv, 10, 11, lb)
        put(cv, 6, 12, "brass"); put(cv, 9, 12, "brass")
        hrow(cv, 5, 10, 15, ld)
    elif st == "tracksuit":
        hrow(cv, 6, 9, 10, d)
        for y in range(11, 15):
            put(cv, 7, y, lk.stripe or "bone")
        put(cv, 7, 11, "steelight")
    elif st == "tank":
        # scooped neck and bare shoulders either side of the straps
        hrow(cv, 6, 9, 10, lk.skin[1]); put(cv, 7, 11, lk.skin[1]); put(cv, 8, 11, lk.skin[0])
        for y in (10, 11):
            put(cv, 4, y, lk.skin[2]); put(cv, 11, y, lk.skin[0])
    elif st == "gown":
        # sweetheart neckline: skin down to the pearls
        hrow(cv, 5, 10, 10, lk.skin[1]); hrow(cv, 6, 9, 11, lk.skin[1])
        put(cv, 10, 10, lk.skin[0]); put(cv, 9, 11, lk.skin[0])
        put(cv, 7, 12, lk.skin[0]); put(cv, 8, 12, lk.skin[0])
    elif st == "turtleneck":
        # high folded knit roll-neck collar + ribbed hem
        hrow(cv, 5, 10, 10, l); put(cv, 10, 10, d)
        hrow(cv, 6, 9, 11, d)
        if lk.stripe:
            hrow(cv, 5, 10, 12, lk.stripe)
        hrow(cv, 5, 10, 15, d)
    elif st == "vest":
        # waistcoat / sweater-vest over contrasting long-sleeve shirt
        u = lk.under or "bone"
        hrow(cv, 6, 9, 10, u)
        put(cv, 7, 11, u); put(cv, 8, 11, u)
        put(cv, 4, 11, u); put(cv, 11, 11, darker(u))
        for y in range(12, 15):
            put(cv, 7, y, d)
        btn = lk.accent or "brass"
        put(cv, 8, 12, btn); put(cv, 8, 14, btn)
    elif st == "trench":
        # double-breasted belted Moscow trench coat
        u = lk.under or "bone"
        put(cv, 7, 10, u); put(cv, 8, 10, u); put(cv, 7, 11, u); put(cv, 8, 11, u)
        put(cv, 5, 10, l); put(cv, 6, 10, l); put(cv, 6, 11, l); put(cv, 5, 11, l)
        put(cv, 9, 10, d); put(cv, 10, 10, d); put(cv, 9, 11, d)
        btn = lk.accent or "brass"
        put(cv, 6, 12, btn); put(cv, 9, 12, btn); put(cv, 6, 13, d); put(cv, 9, 13, d)
        hrow(cv, 4, 11, 14, d)
        put(cv, 7, 14, btn); put(cv, 8, 14, btn)
    elif st == "hoodie":
        # casual pullover hoodie with draped hood collar, drawstrings & kangaroo pocket
        hrow(cv, 5, 10, 10, l); put(cv, 10, 10, d)
        hrow(cv, 6, 9, 11, d)
        cord = lk.accent or "ivory"
        put(cv, 6, 12, cord); put(cv, 9, 12, cord)
        hrow(cv, 6, 9, 14, d); put(cv, 5, 13, d); put(cv, 10, 13, d)
    elif st == "furcoat":
        # plush Russian winter shuba with wide fur shawl collar and fur hem
        fu = lk.under or "bone"
        fu_d, fu_l = darker(fu), lighter(fu)
        hrow(cv, 4, 11, 10, fu_l)
        hrow(cv, 5, 10, 11, fu); put(cv, 10, 11, fu_d)
        put(cv, 6, 12, fu_d); put(cv, 7, 12, fu); put(cv, 8, 12, fu); put(cv, 9, 12, fu_d)
        for y in range(13, bottom):
            put(cv, 7, y, d)
        if not lk.skirt:
            hrow(cv, 4, 11, bottom, fu_d); hrow(cv, 5, 9, bottom, fu)
    elif st == "leather":
        # asymmetrical biker / Arbat leather jacket with diagonal silver zip
        u = lk.under or "white"
        put(cv, 7, 10, u); put(cv, 8, 10, u); put(cv, 7, 11, u)
        put(cv, 5, 10, l); put(cv, 6, 10, l); put(cv, 5, 11, l)
        put(cv, 9, 10, d); put(cv, 10, 10, d)
        z = lk.accent or "silver"
        put(cv, 9, 11, z); put(cv, 8, 12, z); put(cv, 8, 13, z); put(cv, 7, 14, z)
        put(cv, 5, 11, z)
        hrow(cv, 5, 10, 15, d); put(cv, 7, 15, z)
    elif st == "parka":
        # quilted winter parka with fur hood trim and snap placket
        fu = lk.under or "cream"
        hrow(cv, 5, 10, 10, fu); put(cv, 10, 10, darker(fu))
        hrow(cv, 5, 10, 12, d); hrow(cv, 5, 10, 14, d)
        for y in range(11, bottom):
            put(cv, 7, y, d)
        snap = lk.accent or "silver"
        put(cv, 8, 11, snap); put(cv, 8, 13, snap); put(cv, 8, 15, snap)
    if lk.necklace:
        if st == "gown":
            hrow(cv, 6, 9, 11, lk.necklace); put(cv, 9, 11, darker(lk.necklace))
        elif st == "tank":
            # cord from the neck down to a whistle on the chest
            put(cv, 6, 11, lk.necklace); put(cv, 7, 12, darker(lk.necklace)); put(cv, 7, 13, "chrome")
            put(cv, 8, 13, "steel")
    if lk.apron:
        ab, ad = lk.apron
        block(cv, 5, 12, 10, 18 if not lk.skirt else 17, ab)
        for y in range(12, 19 if not lk.skirt else 18):
            put(cv, 10, y, ad)
        put(cv, 5, 10, ab); put(cv, 5, 11, ab); put(cv, 10, 10, ab); put(cv, 10, 11, ab)
        hrow(cv, 5, 10, 18 if not lk.skirt else 17, ad)
        if lk.bloody_butcher:
            # heavy butcher apron bib, gruesome blood smears, handprint stain & dripping hem
            block(cv, 5, 11, 10, 19, ab)
            for y in range(11, 20):
                put(cv, 10, y, ad)
            hrow(cv, 5, 10, 19, ad)
            put(cv, 6, 10, ab); put(cv, 9, 10, ab)
            # upper chest blood smear & drips
            put(cv, 6, 12, "blood"); put(cv, 7, 12, "crimson"); put(cv, 8, 12, "blood")
            put(cv, 6, 13, "oxblood"); put(cv, 7, 13, "blood"); put(cv, 9, 13, "crimson")
            # soaked mid-apron butcher gore splash
            put(cv, 5, 14, "blood"); put(cv, 6, 14, "crimson"); put(cv, 7, 14, "oxblood"); put(cv, 8, 14, "blood")
            put(cv, 6, 15, "blood"); put(cv, 7, 15, "crimson"); put(cv, 8, 15, "oxblood"); put(cv, 9, 15, "blood")
            put(cv, 5, 16, "oxblood"); put(cv, 7, 16, "blood"); put(cv, 8, 16, "crimson"); put(cv, 9, 16, "oxblood")
            # bloody drips down the lower apron hem
            put(cv, 6, 17, "blood"); put(cv, 8, 17, "blood"); put(cv, 9, 17, "crimson")
            put(cv, 6, 18, "oxblood"); put(cv, 8, 18, "oxblood"); put(cv, 10, 18, "blood")
            put(cv, 5, 19, "blood"); put(cv, 8, 19, "crimson"); put(cv, 9, 19, "oxblood")


def torso_side(cv: Canvas, lk: Look) -> None:
    d, b, l = lk.top
    long_coat = lk.top_style in ("coat", "trench", "furcoat")
    bottom = 18 if long_coat else (16 if lk.top_style == "parka" else 15)
    if lk.skirt:
        bottom = 15
    block(cv, 5, 10, 10, bottom, b)
    put(cv, 5, 10, None)
    for y in range(11, bottom + 1):
        put(cv, 5, y, d)
        put(cv, 10, y, l if y < 13 else b)
    if lk.skirt:
        sd, sb, sl = lk.legs
        block(cv, 5, 16, 10, 18, sb)
        hrow(cv, 4, 11, 18, sb)
        put(cv, 4, 18, sd); put(cv, 5, 16, sd); put(cv, 5, 17, sd)
        put(cv, 10, 16, sl)
    elif not long_coat and lk.top_style != "parka":
        hrow(cv, 5, 10, 15, lk.legs[0])
    st = lk.top_style
    if st == "overalls":
        u, u2 = lk.under or "bone", lk.under_b or "navy"
        for y in range(10, 15):
            hrow(cv, 5, 10, y, u if y % 2 == 0 else u2)
        ld, lb, ll = lk.legs
        block(cv, 8, 12, 10, 15, lb)
        put(cv, 9, 10, lb); put(cv, 9, 11, lb)
    elif st in ("tank", "gown"):
        put(cv, 10, 10, lk.skin[1]); put(cv, 9, 10, lk.skin[0])
        if st == "tank":
            put(cv, 5, 10, lk.skin[0])
    elif st in ("jacket", "suit", "coat", "uniform", "shirt", "dress", "cardigan"):
        put(cv, 10, 10, lk.under or lighter(b, 2))
        put(cv, 10, 11, lk.under or lighter(b, 2))
        if st == "suit" and lk.accent:
            put(cv, 10, 12, lk.accent); put(cv, 10, 13, lk.accent)
        if st == "uniform":
            put(cv, 10, 12, lk.accent or "gold"); put(cv, 10, 14, lk.accent or "gold")
    elif st == "tactical":
        # side view of armored chest & back plate
        hrow(cv, 6, 10, 10, lk.under or "soot")
        put(cv, 10, 11, l); put(cv, 10, 12, l); put(cv, 10, 13, d); put(cv, 10, 14, b)
        hrow(cv, 5, 10, 15, "coal")
        put(cv, 10, 15, lk.accent or "steel")
    elif st == "camo":
        spot = lk.accent or d
        rig = lk.under or "coal"
        put(cv, 6, 11, spot); put(cv, 9, 12, spot); put(cv, 7, 14, spot)
        put(cv, 10, 11, rig); put(cv, 10, 12, rig); put(cv, 10, 13, d)
        hrow(cv, 5, 10, 15, rig)
        put(cv, 10, 15, "brass")
    elif st == "turtleneck":
        hrow(cv, 6, 10, 10, l); put(cv, 6, 10, d)
        if lk.stripe:
            hrow(cv, 5, 10, 12, lk.stripe)
    elif st == "vest":
        u = lk.under or "bone"
        put(cv, 10, 10, u); put(cv, 10, 11, u)
        put(cv, 10, 12, lk.accent or "brass")
    elif st == "trench":
        put(cv, 10, 10, lk.under or "bone"); put(cv, 10, 11, l)
        hrow(cv, 5, 10, 14, d); put(cv, 10, 14, lk.accent or "brass")
    elif st == "hoodie":
        put(cv, 5, 10, l); put(cv, 6, 10, l); put(cv, 5, 11, d); put(cv, 6, 11, d)
        put(cv, 10, 11, lk.accent or "ivory")
    elif st == "furcoat":
        fu = lk.under or "bone"
        fu_d, fu_l = darker(fu), lighter(fu)
        hrow(cv, 5, 10, 10, fu_l); put(cv, 9, 11, fu); put(cv, 10, 11, fu)
        if not lk.skirt:
            hrow(cv, 5, 10, bottom, fu_d); hrow(cv, 6, 9, bottom, fu)
    elif st == "leather":
        z = lk.accent or "silver"
        put(cv, 10, 10, l); put(cv, 10, 11, lk.under or "white"); put(cv, 10, 13, z)
    elif st == "parka":
        fu = lk.under or "cream"
        hrow(cv, 6, 10, 10, fu)
        hrow(cv, 5, 10, 12, d); hrow(cv, 5, 10, 14, d); hrow(cv, 5, 10, 16, d)
    if lk.apron:
        ab, ad = lk.apron
        for y in range(12, 19 if not lk.skirt else 18):
            put(cv, 10, y, ab); put(cv, 11, y, ad)
        put(cv, 9, 12, ab)
        if lk.bloody_butcher:
            for y in range(11, 20):
                put(cv, 10, y, ab); put(cv, 11, y, ad)
            put(cv, 9, 11, ab); put(cv, 9, 15, ad)
            for (bx, by, bc) in (
                (10, 12, "blood"), (11, 13, "crimson"), (10, 14, "oxblood"),
                (11, 14, "blood"), (10, 15, "crimson"), (11, 16, "oxblood"),
                (10, 17, "blood"), (11, 18, "blood"), (10, 19, "oxblood"),
                (6, 13, "oxblood"), (7, 15, "blood"),
            ):
                put(cv, bx, by, bc)


def arms_front(cv: Canvas, lk: Look, f: int) -> None:
    d, b, l = lk.top
    if lk.top_style == "vest":
        sb = lk.under or "bone"
        d, b, l = darker(sb), sb, lighter(sb)
    sleeve_end = 15
    short = lk.top_style == "overalls"
    fur_cuff = lk.top_style == "furcoat"
    if lk.top_style == "tank":
        # bare arms: skin all the way, lit on the left
        for side in ("l", "r"):
            if P.skip_arm in (side, "both"):
                continue
            swing = 0
            if f == 1:
                swing = -P.swing if side == "l" else P.swing
            elif f == 3:
                swing = P.swing if side == "l" else -P.swing
            xo, xi = (2, 3) if side == "l" else (13, 12)
            end = sleeve_end + swing - P.arm_raise
            for y in range(11, end + 2):
                put(cv, xo, y, lk.skin[2] if side == "l" else lk.skin[1])
                put(cv, xi, y, lk.skin[1] if side == "l" else lk.skin[0])
            put(cv, xi, 10, lk.skin[1])
        return
    for side in ("l", "r"):
        if P.skip_arm in (side, "both"):
            continue
        swing = 0
        if f == 1:
            swing = -P.swing if side == "l" else P.swing
        elif f == 3:
            swing = P.swing if side == "l" else -P.swing
        xo, xi = (2, 3) if side == "l" else (13, 12)
        end = sleeve_end + swing - P.arm_raise
        for y in range(11, end + 1):
            if short and y >= 13:
                c_o, c_i = lk.skin[1], lk.skin[0]
            elif short:
                c_o = lk.under or "bone"
                c_i = lk.under_b or "navy"
                c_o, c_i = (c_o, c_o) if y % 2 == 0 else (c_i, c_i)
            elif lk.top_style == "tactical":
                # tactical fatigues on sleeves (uses legs ramp) with dark elbow/cuff
                sd, sb, sl = lk.legs
                c_o = sl if side == "l" else sb
                c_i = sb if side == "l" else sd
                if y == end:
                    c_o, c_i = "soot", "coal"  # tactical gloves/cuffs
            elif fur_cuff and y == end:
                fu = lk.under or "bone"
                c_o, c_i = (lighter(fu), fu) if side == "l" else (fu, darker(fu))
            else:
                c_o = l if side == "l" else b
                c_i = b if side == "l" else d
            put(cv, xo, y, c_o)
            put(cv, xi, y, c_i)
            if lk.stripe and not short and lk.top_style not in ("uniform", "coat", "tactical", "turtleneck"):
                put(cv, xo, y, lk.stripe)
        put(cv, xi, 10, b)
        if lk.epaulettes:
            # crisp shoulder rank boards perched strictly on top of shoulders
            put(cv, xo, 11, lk.epaulettes)
            put(cv, xi, 10, lk.epaulettes)
            put(cv, xi, 11, darker(lk.epaulettes))
        # hand (tactical officers wear dark gloves; bloody butcher has blood-drenched hands & cuffs)
        if lk.bloody_butcher:
            put(cv, xo, end, "blood")
            put(cv, xi, end, "oxblood")
            put(cv, xo, end + 1, "crimson")
            put(cv, xi, end + 1, "blood")
        elif lk.top_style == "tactical":
            put(cv, xo, end + 1, "charcoal")
            put(cv, xi, end + 1, "soot")
        else:
            put(cv, xo, end + 1, lk.skin[1])
            put(cv, xi, end + 1, lk.skin[0] if side == "r" else lk.skin[1])


def arm_side(cv: Canvas, lk: Look, f: int) -> None:
    d, b, l = lk.top
    if lk.top_style == "vest":
        sb = lk.under or "bone"
        d, b, l = darker(sb), sb, lighter(sb)
    if P.skip_arm == "side":
        return
    hand_dx = {0: 0, 1: P.side_swing, 2: 0, 3: -P.side_swing}[f] - (1 if P.arm_raise else 0)
    short = lk.top_style == "overalls"
    fur_cuff = lk.top_style == "furcoat"
    if lk.top_style == "tank":
        for y in range(11, 17 - P.arm_raise):
            t = (y - 11) / 4
            x = round(7 + hand_dx * min(1.0, t))
            put(cv, x, y, lk.skin[1])
            put(cv, x + 1, y, lk.skin[0])
        return
    pts = []
    for y in range(11, 16 - P.arm_raise):
        t = (y - 11) / 4
        pts.append((round(7 + hand_dx * t), y))
    for i, (x, y) in enumerate(pts):
        if short and y >= 13:
            c, c2 = lk.skin[1], lk.skin[0]
        elif short:
            c = (lk.under or "bone") if y % 2 == 0 else (lk.under_b or "navy")
            c2 = c
        elif lk.top_style == "tactical":
            sd, sb, sl = lk.legs
            c, c2 = (sb, sd) if y < 15 else ("charcoal", "soot")
        elif fur_cuff and i == len(pts) - 1:
            fu = lk.under or "bone"
            c, c2 = fu, darker(fu)
        else:
            c, c2 = b, d
        put(cv, x, y, c)
        put(cv, x + 1, y, c2 if not lk.stripe or short or lk.top_style in ("uniform", "coat", "tactical", "turtleneck") else lk.stripe)
    if lk.epaulettes:
        put(cv, 7, 10, lk.epaulettes); put(cv, 8, 10, darker(lk.epaulettes))
    hx, hy = pts[-1]
    if lk.bloody_butcher:
        put(cv, hx, hy, "blood")
        put(cv, hx + 1, hy, "oxblood")
        put(cv, hx, hy + 1, "crimson")
        put(cv, hx + 1, hy + 1, "blood")
    elif lk.top_style == "tactical":
        put(cv, hx, hy + 1, "charcoal")
        put(cv, hx + 1, hy + 1, "soot")
    else:
        put(cv, hx, hy + 1, lk.skin[1])
        put(cv, hx + 1, hy + 1, lk.skin[0])


# ---------------------------------------------------------------- heads
def fish_head_front(cv: Canvas, lk: Look, back: bool) -> None:
    """Bipedal fish-person head (south / north): scaly ovoid skull, bulbous side eyes, gills, dorsal crest."""
    s0, s1, s2 = lk.skin
    fd, fb, fl = lk.hair  # dorsal fin ramp
    # Main scaly fish skull (wider cheeks for gills)
    block(cv, 4, 2, 11, 9, s1)
    put(cv, 4, 2, None); put(cv, 11, 2, None)
    put(cv, 4, 9, None); put(cv, 11, 9, None)
    # Cheek/gill flares
    for y in (5, 6, 7):
        put(cv, 3, y, s1 if y < 7 else s0)
        put(cv, 12, y, s0)
    # Upper-left scale sheen & right/bottom shading
    hrow(cv, 5, 7, 3, s2); put(cv, 5, 4, s2); put(cv, 6, 4, s2)
    for y in range(4, 9):
        put(cv, 11, y, s0)
    # Pale belly jaw/chin
    hrow(cv, 5, 10, 9, "sand" if lk.fish_head == "carp" else "fog")
    put(cv, 10, 9, s0)
    if back:
        # Dorsal spine ridge over the back of the head
        for y in range(0, 9):
            put(cv, 7, y, fl if y < 4 else fb)
            put(cv, 8, y, fb if y < 6 else fd)
        put(cv, 5, 5, s2); put(cv, 10, 6, s0); put(cv, 5, 7, s0)
        return
    # Top dorsal fin crest over crown (tall jagged fish crest)
    put(cv, 7, 0, fl); put(cv, 8, 0, fl)
    put(cv, 6, 1, fb); put(cv, 7, 1, fl); put(cv, 8, 1, fb); put(cv, 9, 1, fd)
    put(cv, 7, 2, fb); put(cv, 8, 2, fd)
    # Big bulbous glassy fish eyes set wide on the head
    put(cv, 4, 4, "signalyellow"); put(cv, 5, 4, "ivory")
    put(cv, 4, 5, "void"); put(cv, 5, 5, "signalyellow")
    put(cv, 10, 4, "ivory"); put(cv, 11, 4, "signalyellow")
    put(cv, 10, 5, "signalyellow"); put(cv, 11, 5, "void")
    # Gill slits on cheeks & subtle snout bridge shadow
    put(cv, 3, 6, fd); put(cv, 12, 6, fd)
    put(cv, 7, 6, s0); put(cv, 8, 6, s0)
    # Rounded gaping fish lips (less blocky than a flat rectangle)
    put(cv, 7, 7, "salmon" if lk.fish_head == "carp" else "stone")
    put(cv, 8, 7, "salmon" if lk.fish_head == "carp" else "stone")
    put(cv, 6, 8, "coral" if lk.fish_head == "carp" else "fog")
    put(cv, 7, 8, "void"); put(cv, 8, 8, "void")
    put(cv, 9, 8, "coral" if lk.fish_head == "carp" else "fog")
    if lk.fish_head == "catfish":
        # Drooping catfish barbels (whiskers)
        put(cv, 5, 8, "pebble"); put(cv, 4, 9, "slate")
        put(cv, 10, 8, "pebble"); put(cv, 11, 9, "slate")


def fish_head_side(cv: Canvas, lk: Look) -> None:
    """East-facing fish-person profile: protruding fish snout, big round eye, gill arch, swept dorsal fin."""
    s0, s1, s2 = lk.skin
    fd, fb, fl = lk.hair
    # Swept spiky dorsal fin crest along crown & down the nape
    for (x, y, c) in (
        (5, 0, fl), (7, 0, fl), (9, 0, fb),
        (4, 1, fl), (5, 1, fb), (6, 1, fb), (7, 1, fb), (8, 1, fb), (9, 1, fd),
        (3, 2, fb), (4, 2, fb), (5, 2, fd),
        (3, 3, fb), (4, 3, fd), (4, 4, fb), (4, 5, fd), (4, 6, fd),
    ):
        put(cv, x, y, c)
    # Rounded scaly skull
    block(cv, 5, 2, 11, 9, s1)
    put(cv, 5, 2, None); put(cv, 11, 2, None); put(cv, 5, 9, None)
    hrow(cv, 6, 9, 3, s2); put(cv, 6, 4, s2)
    for y in range(4, 9):
        put(cv, 5, y, s0)
    # Protruding fish snout & gaping mouth at right
    block(cv, 11, 5, 13, 8, s1)
    put(cv, 13, 5, None)
    put(cv, 12, 6, s2)
    put(cv, 13, 7, "void"); put(cv, 12, 7, "salmon" if lk.fish_head == "carp" else "stone")
    put(cv, 13, 8, "coral" if lk.fish_head == "carp" else "fog")
    hrow(cv, 7, 12, 9, "sand" if lk.fish_head == "carp" else "fog")
    # Big glossy side-profile fish eye
    put(cv, 9, 4, "ivory"); put(cv, 10, 4, "signalyellow")
    put(cv, 9, 5, "signalyellow"); put(cv, 10, 5, "void")
    # Curved gill arch
    put(cv, 7, 5, fd); put(cv, 6, 6, fd); put(cv, 7, 7, fd)
    if lk.fish_head == "catfish":
        put(cv, 13, 8, "pebble"); put(cv, 14, 9, "slate")


def pig_head_front(cv: Canvas, lk: Look, back: bool) -> None:
    """Scary butcher pig-head mask (south / north): fleshy pig skull, pointed ears, hollow red-lit eyes, snout, tusks, blood."""
    s0, s1, s2 = lk.skin  # ("lips", "blush", "pinklight")
    # Pointed/cropped pig ears flaring from the crown
    put(cv, 3, 0, s1); put(cv, 4, 0, s2)
    put(cv, 3, 1, s2); put(cv, 4, 1, "salmon"); put(cv, 5, 1, s1)
    put(cv, 4, 2, s1)
    put(cv, 12, 0, s0); put(cv, 11, 0, s1)
    put(cv, 12, 1, s0); put(cv, 11, 1, "lips"); put(cv, 10, 1, s0)
    put(cv, 11, 2, s0)

    # Heavy fleshy pig head & wide jowls
    block(cv, 4, 2, 11, 9, s1)
    put(cv, 3, 5, s1); put(cv, 3, 6, s1); put(cv, 3, 7, s0)
    put(cv, 12, 5, s0); put(cv, 12, 6, s0); put(cv, 12, 7, "oxblood")
    hrow(cv, 5, 9, 2, s2); put(cv, 5, 3, s2); put(cv, 4, 4, s2)
    for y in range(3, 9):
        put(cv, 11, y, s0)
    hrow(cv, 4, 11, 9, s0)

    if back:
        # Back of severed pig mask: coarse dark stitch seam & blood running down the nape
        for y in range(2, 9):
            put(cv, 7, y, "oxblood" if y % 2 == 0 else s0)
            put(cv, 8, y, "coal" if y % 2 == 1 else "blood")
        put(cv, 5, 6, s2); put(cv, 10, 7, "blood")
        hrow(cv, 5, 10, 9, "oxblood")
        put(cv, 6, 9, "blood"); put(cv, 9, 9, "crimson")
        return

    # Angry furrowed brow & hollow black sockets with glowing blood-red pinprick eyes
    put(cv, 5, 3, "oxblood"); put(cv, 6, 3, "oxblood")
    put(cv, 9, 3, "oxblood"); put(cv, 10, 3, "oxblood")
    put(cv, 4, 4, "void"); put(cv, 5, 4, "void"); put(cv, 6, 4, "signalred")
    put(cv, 9, 4, "signalred"); put(cv, 10, 4, "void"); put(cv, 11, 4, "void")
    put(cv, 5, 5, "void"); put(cv, 10, 5, "void")

    # Wide protruding flat pig snout with two gaping nostrils
    hrow(cv, 6, 9, 5, "peach")
    put(cv, 5, 6, "salmon"); put(cv, 6, 6, "void"); put(cv, 7, 6, "peach")
    put(cv, 8, 6, "salmon"); put(cv, 9, 6, "void"); put(cv, 10, 6, "lips")
    hrow(cv, 6, 9, 7, "lips"); put(cv, 7, 7, "salmon"); put(cv, 8, 7, "salmon")

    # Snarling bloody jaw with upturned boar tusks & dripping gore
    put(cv, 5, 8, "ivory"); put(cv, 6, 8, "void"); put(cv, 7, 8, "oxblood")
    put(cv, 8, 8, "void"); put(cv, 9, 8, "oxblood"); put(cv, 10, 8, "ivory")
    put(cv, 5, 9, "blood"); put(cv, 6, 9, "crimson"); put(cv, 7, 9, "oxblood")
    put(cv, 8, 9, "blood"); put(cv, 9, 9, "crimson"); put(cv, 10, 9, "oxblood")


def pig_head_side(cv: Canvas, lk: Look) -> None:
    """East-facing pig-head profile: protruding flat snout, glowing red eye, boar tusk, bloody jaw."""
    s0, s1, s2 = lk.skin
    # Pointed pig ear perched back-crown
    put(cv, 5, 0, s2); put(cv, 6, 0, s1)
    put(cv, 5, 1, s1); put(cv, 6, 1, "salmon"); put(cv, 7, 1, s0)
    put(cv, 6, 2, s0)

    # Heavy pig skull
    block(cv, 4, 2, 10, 9, s1)
    put(cv, 4, 2, None); put(cv, 10, 2, None)
    hrow(cv, 5, 9, 2, s2); put(cv, 5, 3, s2); put(cv, 6, 3, s2)
    for y in range(4, 9):
        put(cv, 4, y, s0)
    # Neck stitch & blood drip at back of mask
    put(cv, 4, 7, "oxblood"); put(cv, 5, 8, "blood"); put(cv, 5, 9, "oxblood")

    # Hollow black eye socket + menacing signalred pupil
    put(cv, 8, 3, "oxblood"); put(cv, 9, 3, "oxblood")
    put(cv, 8, 4, "void"); put(cv, 9, 4, "signalred"); put(cv, 10, 4, "void")
    put(cv, 9, 5, "void")

    # Long protruding flat pig snout jutting east
    block(cv, 11, 5, 13, 7, "salmon")
    put(cv, 11, 5, "peach"); put(cv, 12, 5, "peach"); put(cv, 13, 5, s1)
    put(cv, 12, 6, "void"); put(cv, 13, 6, "void")  # nostril on snout tip
    put(cv, 11, 7, "lips"); put(cv, 12, 7, "lips"); put(cv, 13, 7, s0)

    # Bloody snarling jaw & upturned ivory tusk
    put(cv, 9, 8, "void"); put(cv, 10, 8, "oxblood"); put(cv, 11, 8, "ivory")
    hrow(cv, 6, 11, 9, "blood")
    put(cv, 8, 9, "crimson"); put(cv, 10, 9, "oxblood")


def head_front(cv: Canvas, lk: Look, back: bool) -> None:
    if lk.fish_head:
        fish_head_front(cv, lk, back)
        return
    if lk.pig_head:
        pig_head_front(cv, lk, back)
        return
    s0, s1, s2 = lk.skin
    block(cv, 4, 2, 11, 9, s1)
    put(cv, 4, 2, None); put(cv, 11, 2, None); put(cv, 4, 9, None); put(cv, 11, 9, None)
    for y in range(4, 9):
        put(cv, 11, y, s0)
    hrow(cv, 5, 10, 9, s0)
    put(cv, 5, 4, s2); put(cv, 5, 5, s2)
    put(cv, 3, 6, s1); put(cv, 12, 6, s0)
    put(cv, 3, 7, s0); put(cv, 12, 7, s0)
    if not back:
        put(cv, 6, 6, lk.eye); put(cv, 9, 6, lk.eye)
        if lk.hair_style != "none":
            put(cv, 6, 5, darker(lk.hair[0]) if lk.hair_style != "bald" else s0)
            put(cv, 9, 5, darker(lk.hair[0]) if lk.hair_style != "bald" else s0)
        put(cv, 7, 7, s0)
        hrow(cv, 7, 8, 8, "lips" if lk.blush else s0)
        if lk.blush:
            put(cv, 5, 7, "blush"); put(cv, 10, 7, "blush")
        if lk.moustache:
            hrow(cv, 6, 9, 8, lk.hair[1] if lk.hair_style != "bald" else "hairgrey")
            put(cv, 7, 8, lk.hair[0] if lk.hair_style != "bald" else "ash")
        if lk.glasses:
            hrow(cv, 5, 7, 5, "steel"); hrow(cv, 8, 10, 5, "steel")
            put(cv, 5, 6, "steel"); put(cv, 10, 6, "steel")
            put(cv, 7, 6, "frost"); put(cv, 8, 6, "frost")
        if lk.beard:
            bd, bb, bl = lk.hair
            for (x, y) in ((4, 7), (4, 8), (5, 8), (5, 9), (6, 9), (6, 10), (7, 10)):
                put(cv, x, y, bl if y < 9 else bb)
            for (x, y) in ((11, 7), (11, 8), (10, 8), (10, 9), (9, 9), (9, 10), (8, 10)):
                put(cv, x, y, bb if y < 9 else bd)
            put(cv, 7, 9, bb); put(cv, 8, 9, bd); put(cv, 7, 11, bd)
            hrow(cv, 6, 9, 8, bb); put(cv, 7, 8, "lips" if lk.blush else bd); put(cv, 8, 8, bd)
    else:
        put(cv, 6, 9, s0)
    hair_front(cv, lk, back)


def hair_front(cv: Canvas, lk: Look, back: bool) -> None:
    hd, hb, hl = lk.hair
    st = "perm" if lk.hair_style == "fez" else ("short" if lk.hair_style == "beret" else lk.hair_style)
    if st in ("short", "bun", "long", "perm", "wild", "bob", "shag", "ponytail", "braids", "pomp", "twists"):
        top = 1 if st in ("perm", "wild", "pomp", "twists") else 2
        block(cv, 4, top, 11, 3, hb)
        hrow(cv, 5, 10, 1, hb)
        put(cv, 4, 1, None if st not in ("perm", "wild", "pomp") else hb)
        put(cv, 11, 1, None if st not in ("perm", "wild") else hb)
        hrow(cv, 6, 7, 2, hl); put(cv, 5, 3, hl)
        for y in (4, 5):
            put(cv, 4, y, hb); put(cv, 11, y, hd)
        if back:
            block(cv, 4, 4, 11, 8, hb)
            for y in range(4, 9):
                put(cv, 11, y, hd)
            hrow(cv, 5, 10, 8, hd)
            put(cv, 6, 4, hl); put(cv, 7, 5, hl)
        else:
            put(cv, 5, 4, hb); put(cv, 6, 4, hb); put(cv, 8, 4, hb); put(cv, 10, 4, hd)
        if st == "bun":
            hrow(cv, 6, 9, 0, hb); put(cv, 7, 0, hl)
            if back:
                block(cv, 6, 3, 9, 5, hb); hrow(cv, 6, 8, 3, hl); hrow(cv, 6, 9, 5, hd)
        if st == "long":
            for y in range(4, 14):
                put(cv, 3, y, hb); put(cv, 4, y, hb if y < 10 or back else hb)
                put(cv, 12, y, hd); put(cv, 11, y, hb if y < 10 or back else hd)
            if back:
                block(cv, 4, 8, 11, 13, hb)
                for y in range(8, 14):
                    put(cv, 11, y, hd)
                put(cv, 6, 10, hl); put(cv, 6, 11, hl)
            put(cv, 3, 6, hb); put(cv, 12, 6, hd)
        if st == "shag":
            # shoulder-length, choppy layered ends, full heavy fringe
            for y in range(3, 12):
                put(cv, 3, y, hb if y < 10 else hd); put(cv, 4, y, hb)
                put(cv, 12, y, hd); put(cv, 11, y, hd if y > 5 else hb)
            for x, end in ((3, 10), (4, 11), (11, 11), (12, 10)):     # ragged ends
                put(cv, x, end + 1, None)
            put(cv, 2, 8, hb); put(cv, 13, 9, hd)                     # flicked-out layers
            put(cv, 3, 6, hl)
            if not back:
                hrow(cv, 5, 10, 4, hb)                                 # fringe to the brows
                put(cv, 5, 5, hb); put(cv, 7, 5, hd); put(cv, 10, 5, hd)
                put(cv, 6, 4, hl); put(cv, 9, 4, hd)
            else:
                block(cv, 4, 4, 11, 11, hb)
                for y in range(4, 12):
                    put(cv, 11, y, hd)
                put(cv, 5, 11, None); put(cv, 8, 11, None); put(cv, 10, 11, None)
                hrow(cv, 5, 9, 10, hd)
                put(cv, 6, 5, hl); put(cv, 6, 6, hl); put(cv, 9, 7, hl)
        if st == "bob":
            for y in range(4, 9):
                put(cv, 3, y, hb); put(cv, 4, y, hb)
                put(cv, 12, y, hd); put(cv, 11, y, hd)
            put(cv, 4, 9, hb); put(cv, 11, 9, hd)
            if not back:
                hrow(cv, 5, 10, 4, hb); put(cv, 10, 4, hd)
            else:
                block(cv, 4, 4, 11, 8, hb)
                hrow(cv, 4, 11, 9, hd)
                for y in range(4, 9):
                    put(cv, 11, y, hd)
                hrow(cv, 5, 8, 5, hl)
        if st == "ponytail":
            if back:
                tie = lk.accent or hd
                put(cv, 7, 5, tie); put(cv, 8, 5, tie)
                block(cv, 7, 6, 8, 12, hb)
                put(cv, 7, 7, hl); put(cv, 8, 10, hd); put(cv, 8, 11, hd); put(cv, 8, 12, hd)
            else:
                put(cv, 7, 1, hl); put(cv, 8, 1, hb)
        if st == "braids":
            tie = lk.accent or "crimson"
            put(cv, 7, 2, hd)
            for y in range(4, 14):
                put(cv, 3, y, hl if y % 2 == 0 else hb)
                put(cv, 12, y, hb if y % 2 == 0 else hd)
            put(cv, 3, 12, tie); put(cv, 12, 12, tie)
            if back:
                for y in range(9, 13):
                    put(cv, 4, y, hb); put(cv, 11, y, hd)
                put(cv, 4, 12, tie); put(cv, 11, 12, tie)
        if st == "pomp":
            hrow(cv, 6, 10, 0, hb); hrow(cv, 6, 8, 0, hl)
            hrow(cv, 5, 11, 1, hb); hrow(cv, 5, 7, 1, hl)
            if not back:
                hrow(cv, 5, 10, 3, hd)
                put(cv, 5, 4, lk.skin[2]); put(cv, 6, 4, lk.skin[1]); put(cv, 8, 4, lk.skin[1])
        if st == "twists":
            # tapered sides, dense twists on top; the front ones hang over the forehead
            for x in (5, 7, 9):
                put(cv, x, 0, hb)
            put(cv, 7, 0, hl)
            for (x, y) in ((5, 1), (8, 1), (6, 2), (10, 2), (5, 3), (8, 3)):
                put(cv, x, y, hl)
            for (x, y) in ((7, 1), (9, 2), (7, 3), (10, 3)):
                put(cv, x, y, hd)
            if back:
                for (x, y) in ((5, 5), (8, 5), (9, 7)):
                    put(cv, x, y, hl)
                for (x, y) in ((7, 6), (10, 5), (6, 7)):
                    put(cv, x, y, hd)
            else:
                for x in range(5, 11):
                    put(cv, x, 4, hb if x % 2 else hd)
        if st in ("perm", "wild"):
            for (x, y) in ((3, 2), (12, 2), (3, 3), (12, 3), (3, 4), (12, 4), (3, 5), (12, 5)):
                put(cv, x, y, hb if x < 8 else hd)
            for (x, y) in ((5, 1), (8, 1), (10, 2), (4, 3), (9, 3)):
                put(cv, x, y, hl)
            if st == "wild":
                hrow(cv, 5, 10, 0, hb); put(cv, 2, 3, hb); put(cv, 13, 3, hd); put(cv, 13, 5, hd)
                put(cv, 7, 0, hl); put(cv, 2, 5, hb)
    elif st == "mohawk":
        end_y = 8 if back else 4
        for y in range(0, end_y + 1):
            put(cv, 7, y, hl if y <= 1 else hb)
            put(cv, 8, y, hb if y <= 1 else hd)
    elif st == "buzzcut":
        # close-cropped buzzcut hugging the skull
        hrow(cv, 5, 10, 2, hb); put(cv, 5, 2, hl); put(cv, 6, 2, hl); put(cv, 10, 2, hd)
        hrow(cv, 4, 11, 3, hb); put(cv, 5, 3, hl); put(cv, 11, 3, hd)
        put(cv, 4, 4, hb); put(cv, 11, 4, hd)
        if back:
            block(cv, 4, 3, 11, 7, hb)
            for y in range(3, 8):
                put(cv, 11, y, hd)
            hrow(cv, 5, 10, 7, hd)
            put(cv, 5, 4, hl); put(cv, 6, 4, hl)
    elif st == "bald":
        put(cv, 6, 2, lk.skin[2]); put(cv, 7, 2, lk.skin[2])
        for y in (4, 5, 6):
            put(cv, 4, y, hb); put(cv, 11, y, hd)
        if back:
            hrow(cv, 4, 11, 6, hb); hrow(cv, 5, 10, 7, hb); hrow(cv, 5, 10, 8, hd)
    if lk.hat:
        hat_front(cv, lk, back)


def hat_front(cv: Canvas, lk: Look, back: bool) -> None:
    d, b, l, acc = lk.hat
    st = lk.hair_style
    if st == "fez":
        # small flat-topped fez perched on the curls, tassel hanging to one side
        hrow(cv, 6, 9, 0, b); put(cv, 6, 0, l)
        hrow(cv, 5, 10, 1, b); put(cv, 5, 1, l); put(cv, 10, 1, d)
        hrow(cv, 5, 10, 2, d if back else b); put(cv, 10, 2, d)
        if back:
            put(cv, 7, 1, acc); put(cv, 7, 2, acc); put(cv, 7, 3, acc)
        else:
            put(cv, 8, 0, acc); put(cv, 11, 1, acc); put(cv, 11, 2, acc); put(cv, 11, 3, acc)
        return
    if st == "steel_helmet":
        # Classic SSh-68 rounded Soviet olive steel helmet dome + brow flare + chinstrap
        block(cv, 4, 0, 11, 3, b)
        hrow(cv, 5, 10, 0, b); put(cv, 4, 0, None); put(cv, 11, 0, None)
        hrow(cv, 5, 7, 1, l); put(cv, 5, 2, l); put(cv, 6, 0, l)
        for y in range(1, 4):
            put(cv, 11, y, d)
        hrow(cv, 3, 12, 3, b); hrow(cv, 3, 12, 4, d); put(cv, 3, 3, l); put(cv, 12, 3, d)
        if not back:
            put(cv, 4, 5, acc); put(cv, 11, 5, acc)
            put(cv, 4, 6, acc); put(cv, 11, 6, acc)
        else:
            block(cv, 4, 4, 11, 7, b)
            for y in range(4, 8):
                put(cv, 11, y, d)
            hrow(cv, 5, 10, 7, d)
        return
    if st == "balaclava_mask":
        # Full tactical ski-mask covering crown, cheeks, and chin; crisp eye slit in front
        block(cv, 4, 1, 11, 9, b)
        hrow(cv, 5, 10, 1, l); put(cv, 4, 2, l)
        for y in range(2, 10):
            put(cv, 11, y, d)
        hrow(cv, 5, 10, 9, d)
        if not back:
            hrow(cv, 5, 10, 5, lk.skin[1]); hrow(cv, 5, 10, 6, lk.skin[1])
            put(cv, 6, 6, lk.eye); put(cv, 9, 6, lk.eye)
            hrow(cv, 6, 9, 8, acc)
        return
    if st == "riot_helmet":
        # Rounded OMON ballistic helmet with ear guards, tinted polycarbonate visor, and balaclava
        block(cv, 4, 0, 11, 4, b)
        hrow(cv, 5, 10, 0, b); put(cv, 4, 0, None); put(cv, 11, 0, None)
        hrow(cv, 5, 7, 1, l); put(cv, 5, 2, l); put(cv, 6, 0, l)
        for y in range(1, 5):
            put(cv, 11, y, d)
        # Side shell wraps down over ears
        for y in range(3, 8):
            put(cv, 3, y, b if y < 6 else d)
            put(cv, 12, y, d)
        if not back:
            # Balaclava covering lower face & chin
            if lk.balaclava:
                block(cv, 4, 5, 11, 9, lk.balaclava)
                hrow(cv, 5, 10, 9, darker(lk.balaclava))
            # Dark visor frame + tinted polycarbonate shield with diagonal upper-left gleam
            hrow(cv, 4, 11, 4, d)
            hrow(cv, 4, 11, 5, acc)
            hrow(cv, 4, 11, 6, darker(acc))
            put(cv, 5, 5, "ice"); put(cv, 6, 5, "sky"); put(cv, 5, 6, "sky")
            put(cv, 10, 6, "navy"); put(cv, 11, 5, d); put(cv, 11, 6, d)
            # Subtle cheek/jaw highlight or mouth slit
            hrow(cv, 6, 9, 8, "charcoal")
        else:
            block(cv, 4, 4, 11, 8, b)
            for y in range(4, 9):
                put(cv, 11, y, d)
            hrow(cv, 5, 10, 8, d)
            hrow(cv, 5, 10, 4, d)  # rear helmet ridge
            hrow(cv, 5, 10, 9, lk.balaclava or "soot")
        return
    if st == "hardhat":
        # moulded dome with a centre ridge, then a full brim
        block(cv, 4, 0, 11, 3, b)
        hrow(cv, 5, 10, 0, b); put(cv, 4, 0, None); put(cv, 11, 0, None)
        hrow(cv, 5, 6, 1, l); put(cv, 5, 2, l); put(cv, 6, 0, l)
        for y in range(0, 4):
            put(cv, 11, y, d)
        put(cv, 7, 0, l); put(cv, 7, 1, l); put(cv, 8, 1, b); put(cv, 8, 2, d)  # ridge
        hrow(cv, 3, 12, 3, b); hrow(cv, 3, 12, 4, d); put(cv, 3, 3, l); put(cv, 12, 3, d)
        if not back:
            hrow(cv, 6, 9, 5, lk.skin[0])
            put(cv, 6, 6, lk.eye); put(cv, 9, 6, lk.eye)
            put(cv, 9, 2, acc)  # sticker
        else:
            block(cv, 4, 5, 11, 7, lk.hair[1]); hrow(cv, 5, 10, 8, lk.hair[0])
        return
    if st == "scarf":
        block(cv, 4, 1, 11, 3, b)
        hrow(cv, 5, 10, 0, b)
        for y in range(3, 11):
            put(cv, 3, y, b); put(cv, 4, y, b if y < 4 or back else l)
            put(cv, 12, y, d); put(cv, 11, y, b if y < 4 or back else d)
        hrow(cv, 5, 10, 3, b)
        hrow(cv, 6, 7, 1, l); put(cv, 5, 2, l)
        for (x, y) in ((6, 2), (9, 1), (10, 3), (4, 7), (8, 2)):
            put(cv, x, y, acc)
        if back:
            block(cv, 4, 3, 11, 10, b)
            for y in range(3, 11):
                put(cv, 11, y, d)
            hrow(cv, 6, 9, 11, b); hrow(cv, 7, 8, 12, d)
            for (x, y) in ((6, 5), (9, 7), (5, 9), (8, 10)):
                put(cv, x, y, acc)
        else:
            put(cv, 7, 10, b); put(cv, 8, 10, d); put(cv, 7, 11, d)
        return
    if st == "ushanka":
        block(cv, 4, 0, 11, 3, b)
        put(cv, 4, 0, None); put(cv, 11, 0, None)
        hrow(cv, 5, 8, 0, l); put(cv, 5, 1, l)
        for y in range(1, 4):
            put(cv, 11, y, d)
        for y in range(3, 9):
            put(cv, 3, y, l if y < 6 else b); put(cv, 4, y, b if y < 8 else d)
            put(cv, 12, y, b if y < 6 else d); put(cv, 11, y, d)
        put(cv, 3, 8, d); put(cv, 12, 8, d)
        if not back:
            hrow(cv, 5, 10, 2, l); hrow(cv, 5, 10, 3, b); hrow(cv, 5, 10, 4, d)
            put(cv, 7, 2, acc)
        else:
            block(cv, 4, 3, 11, 6, b)
            for y in range(3, 7):
                put(cv, 11, y, d)
            hrow(cv, 4, 11, 6, d)
            hrow(cv, 5, 10, 7, lk.hair[1]); hrow(cv, 5, 10, 8, lk.hair[0])
        return
    if st == "beanie":
        block(cv, 4, 1, 11, 3, b)
        hrow(cv, 6, 9, 0, b); put(cv, 6, 0, l); hrow(cv, 5, 7, 1, l)
        for y in range(1, 4):
            put(cv, 11, y, d)
        hrow(cv, 4, 11, 3, acc); hrow(cv, 4, 11, 4, d)
        if back:
            block(cv, 4, 5, 11, 7, lk.hair[1]); hrow(cv, 5, 10, 8, lk.hair[0])
        return
    if st == "beret":
        hrow(cv, 4, 10, 1, b); hrow(cv, 3, 11, 2, b); hrow(cv, 4, 11, 3, d)
        put(cv, 7, 0, d)
        hrow(cv, 4, 7, 1, l); put(cv, 4, 2, l); put(cv, 11, 2, d)
        hrow(cv, 5, 10, 3, acc)
        return
    if st == "fedora":
        block(cv, 5, 0, 10, 2, b)
        put(cv, 7, 0, d); put(cv, 8, 0, d)
        put(cv, 5, 1, l); put(cv, 6, 1, l); put(cv, 10, 1, d)
        hrow(cv, 5, 10, 2, acc)
        hrow(cv, 2, 13, 3, b); put(cv, 2, 3, l); put(cv, 3, 3, l); put(cv, 12, 3, d); put(cv, 13, 3, d)
        hrow(cv, 3, 12, 4, d)
        if back:
            block(cv, 4, 5, 11, 7, lk.hair[1]); hrow(cv, 5, 10, 8, lk.hair[0])
        return
    # caps: flat cap or peaked uniform cap
    peaked = st == "peaked"
    block(cv, 4, 0, 11, 3, b)
    hrow(cv, 5, 10, 0, b)
    put(cv, 4, 0, None); put(cv, 11, 0, None)
    if peaked:
        hrow(cv, 3, 12, 1, b); hrow(cv, 3, 12, 2, b)
        hrow(cv, 4, 11, 3, acc)
        put(cv, 7, 2, "gold") if not back else None
    hrow(cv, 5, 7, 1, l)
    for y in range(0, 4):
        put(cv, 11 if not peaked else 12, y, d)
    if not back:
        hrow(cv, 4, 11, 4, d)
        hrow(cv, 5, 10, 5, darker(d)) if not peaked else hrow(cv, 5, 10, 5, d)
        hrow(cv, 6, 9, 5, lk.skin[0])
        put(cv, 6, 6, lk.eye); put(cv, 9, 6, lk.eye)
    else:
        hrow(cv, 4, 11, 4, d)
        block(cv, 4, 5, 11, 7, lk.hair[1])
        hrow(cv, 5, 10, 8, lk.hair[0])


def head_side(cv: Canvas, lk: Look) -> None:
    """Facing east: face on the right, back of the head on the left."""
    if lk.fish_head:
        fish_head_side(cv, lk)
        return
    if lk.pig_head:
        pig_head_side(cv, lk)
        return
    s0, s1, s2 = lk.skin
    hd, hb, hl = lk.hair
    block(cv, 5, 2, 11, 9, s1)
    put(cv, 5, 2, None); put(cv, 11, 2, None); put(cv, 5, 9, None)
    put(cv, 12, 6, s1); put(cv, 12, 7, s0)          # nose
    hrow(cv, 7, 10, 9, s0)
    put(cv, 11, 9, None)
    put(cv, 10, 6, lk.eye)
    if lk.hair_style != "none":
        put(cv, 10, 5, darker(hd) if lk.hair_style != "bald" else s0)
    put(cv, 11, 8, "lips" if lk.blush else s0)
    put(cv, 7, 6, s0); put(cv, 7, 7, s0)            # ear
    put(cv, 8, 6, s1)
    if lk.blush:
        put(cv, 9, 7, "blush")
    if lk.moustache:
        put(cv, 10, 8, hb if lk.hair_style != "bald" else "hairgrey")
        put(cv, 11, 8, hb if lk.hair_style != "bald" else "hairgrey")
    if lk.glasses:
        put(cv, 11, 6, "frost"); hrow(cv, 9, 11, 5, "steel")
    if lk.beard:
        bd, bb, bl = lk.hair
        for (x, y) in ((8, 8), (9, 8), (8, 9), (9, 9), (10, 9), (11, 9), (9, 10), (10, 10), (8, 7)):
            put(cv, x, y, bb if y < 10 else bd)
        put(cv, 10, 8, bb); put(cv, 11, 8, "lips" if lk.blush else bd); put(cv, 12, 8, bb)
    st = "perm" if lk.hair_style == "fez" else ("short" if lk.hair_style == "beret" else lk.hair_style)
    if st in ("short", "bun", "long", "perm", "wild", "bob", "shag", "ponytail", "braids", "pomp", "twists"):
        top = 1
        block(cv, 5, 2, 11, 3, hb)
        hrow(cv, 6, 10, top, hb)
        block(cv, 5, 4, 6, 8, hb)
        put(cv, 7, 4, hb); put(cv, 7, 5, hb)
        put(cv, 11, 4, hb)
        hrow(cv, 7, 9, 2, hl); put(cv, 6, 3, hl)
        for y in range(4, 9):
            put(cv, 5, y, hd)
        put(cv, 6, 8, hd)
        if st == "bun":
            block(cv, 3, 3, 4, 5, hb); put(cv, 3, 3, hl); put(cv, 4, 5, hd)
        if st == "long":
            for y in range(4, 14):
                put(cv, 4, y, hd); put(cv, 5, y, hb); put(cv, 6, y, hb if y < 12 else hd)
            put(cv, 5, 6, hl)
        if st == "shag":
            for y in range(4, 12):
                put(cv, 4, y, hd); put(cv, 5, y, hb); put(cv, 6, y, hb if y < 9 else hd)
            put(cv, 3, 7, hb); put(cv, 3, 9, hd); put(cv, 4, 11, None); put(cv, 6, 11, None)
            put(cv, 5, 6, hl)
            put(cv, 10, 4, hb); put(cv, 11, 4, hb); put(cv, 11, 5, hd)          # fringe over the brow
        if st == "bob":
            block(cv, 4, 4, 7, 8, hb)
            for y in range(4, 9):
                put(cv, 4, y, hd)
            hrow(cv, 5, 8, 9, hd)
            put(cv, 6, 5, hl); put(cv, 10, 4, hb); put(cv, 11, 4, hb)
        if st == "ponytail":
            tie = lk.accent or hd
            put(cv, 4, 4, tie)
            for (x, y, c) in (
                (3, 4, hb), (3, 5, hl), (2, 6, hb), (3, 6, hb),
                (2, 7, hb), (3, 7, hd), (2, 8, hb), (3, 8, hd), (2, 9, hd)
            ):
                put(cv, x, y, c)
        if st == "braids":
            tie = lk.accent or "crimson"
            for y in range(4, 14):
                put(cv, 4, y, hb if y % 2 == 0 else hd)
                put(cv, 5, y, hl if y % 2 == 0 else hb)
            put(cv, 4, 12, tie); put(cv, 5, 12, tie)
        if st == "pomp":
            hrow(cv, 7, 12, 0, hb); hrow(cv, 8, 11, 0, hl)
            hrow(cv, 6, 12, 1, hb); hrow(cv, 7, 9, 1, hl); put(cv, 13, 1, hd)
            put(cv, 11, 4, lk.skin[1])
        if st == "twists":
            for x in (6, 8, 10):
                put(cv, x, 0, hb)
            put(cv, 8, 0, hl); put(cv, 6, 1, hl); put(cv, 9, 1, hl); put(cv, 10, 2, hd); put(cv, 8, 3, hd)
            put(cv, 12, 3, hb); put(cv, 12, 4, hd); put(cv, 10, 4, hb); put(cv, 11, 4, hd)  # twists over the brow
        if st in ("perm", "wild"):
            hrow(cv, 5, 11, 1, hb); put(cv, 4, 2, hb); put(cv, 4, 3, hb); put(cv, 4, 4, hd); put(cv, 4, 5, hd)
            put(cv, 12, 2, hb); put(cv, 12, 3, hd)
            put(cv, 6, 1, hl); put(cv, 9, 1, hl); put(cv, 5, 4, hl)
            if st == "wild":
                hrow(cv, 6, 10, 0, hb); put(cv, 3, 3, hb); put(cv, 3, 5, hd); put(cv, 13, 2, hb)
    elif st == "mohawk":
        for x in (5, 7, 9, 11):
            put(cv, x, 0, hl if x in (7, 9) else hb)
        hrow(cv, 4, 11, 1, hb); hrow(cv, 4, 10, 2, hd)
        put(cv, 4, 3, hb); put(cv, 4, 4, hb); put(cv, 4, 5, hd)
    elif st == "buzzcut":
        hrow(cv, 6, 10, 2, hb); put(cv, 6, 2, hl); put(cv, 7, 2, hl)
        hrow(cv, 5, 11, 3, hb); put(cv, 5, 3, hd); put(cv, 6, 3, hl)
        block(cv, 5, 4, 6, 6, hb); put(cv, 5, 4, hd); put(cv, 5, 5, hd); put(cv, 5, 6, hd)
    elif st == "bald":
        hrow(cv, 7, 9, 2, s2)
        block(cv, 5, 4, 6, 7, hb); put(cv, 5, 7, hd)
    if lk.hat:
        d, b, l, acc = lk.hat
        if st == "scarf":
            block(cv, 5, 1, 11, 3, b); hrow(cv, 6, 10, 0, b)
            block(cv, 4, 3, 7, 10, b)
            for y in range(3, 11):
                put(cv, 4, y, d)
            put(cv, 8, 4, b); put(cv, 11, 3, d)
            put(cv, 8, 10, b); put(cv, 9, 10, d); put(cv, 8, 11, d)
            hrow(cv, 7, 9, 1, l)
            for (x, y) in ((6, 2), (9, 2), (5, 6), (6, 9)):
                put(cv, x, y, acc)
            put(cv, 7, 6, b); put(cv, 7, 7, b)
        elif lk.hair_style == "fez":
            hrow(cv, 7, 10, 0, b); put(cv, 7, 0, l)
            hrow(cv, 6, 11, 1, b); put(cv, 6, 1, l); put(cv, 11, 1, d)
            hrow(cv, 6, 11, 2, b); put(cv, 11, 2, d)
            put(cv, 8, 0, acc); put(cv, 5, 1, acc); put(cv, 5, 2, acc); put(cv, 5, 3, acc)
        elif st == "steel_helmet":
            block(cv, 5, 0, 11, 3, b); put(cv, 5, 0, None); put(cv, 11, 0, None)
            hrow(cv, 6, 8, 1, l); put(cv, 6, 0, l)
            block(cv, 4, 2, 7, 6, b)
            for y in range(2, 7):
                put(cv, 4, y, d)
            hrow(cv, 4, 12, 3, b); hrow(cv, 4, 12, 4, d); put(cv, 12, 3, l)
            put(cv, 8, 5, acc); put(cv, 8, 6, acc); put(cv, 9, 7, acc)
        elif st == "balaclava_mask":
            block(cv, 5, 1, 11, 9, b); hrow(cv, 6, 10, 1, l)
            for y in range(2, 10):
                put(cv, 5, y, d)
            hrow(cv, 6, 11, 9, d)
            put(cv, 12, 6, b); put(cv, 12, 7, d)
            put(cv, 10, 5, lk.skin[1]); put(cv, 11, 5, lk.skin[1])
            put(cv, 10, 6, lk.skin[1]); put(cv, 11, 6, lk.eye)
        elif st == "riot_helmet":
            # Side profile of OMON ballistic helmet + protruding visor shield + rear neck guard
            block(cv, 5, 0, 11, 4, b); put(cv, 5, 0, None); put(cv, 11, 0, None)
            hrow(cv, 6, 8, 1, l); put(cv, 6, 0, l)
            block(cv, 4, 2, 7, 8, b)
            for y in range(2, 9):
                put(cv, 4, y, d)
            hrow(cv, 5, 11, 4, d)
            if lk.balaclava:
                block(cv, 8, 5, 11, 9, lk.balaclava)
                put(cv, 12, 6, lk.balaclava); put(cv, 12, 7, darker(lk.balaclava))
            # Curved tinted visor over front profile
            hrow(cv, 9, 12, 5, acc); hrow(cv, 9, 12, 6, darker(acc))
            put(cv, 10, 5, "ice"); put(cv, 11, 5, "sky")
            put(cv, 8, 5, d); put(cv, 8, 6, d)
        elif st == "hardhat":
            block(cv, 5, 0, 11, 3, b); put(cv, 5, 0, None); put(cv, 11, 0, None)
            hrow(cv, 6, 8, 1, l); put(cv, 6, 0, l)
            hrow(cv, 3, 13, 3, b); hrow(cv, 3, 13, 4, d); put(cv, 13, 3, l)
            put(cv, 10, 1, d); put(cv, 11, 2, d)
            block(cv, 5, 5, 6, 7, lk.hair[1])
        elif st == "ushanka":
            block(cv, 4, 0, 11, 3, b); put(cv, 4, 0, None); put(cv, 11, 0, None)
            hrow(cv, 6, 9, 0, l); put(cv, 11, 2, l); put(cv, 11, 3, d)
            hrow(cv, 8, 11, 4, d)
            block(cv, 5, 3, 7, 8, b)
            for y in range(3, 9):
                put(cv, 5, y, d)
            put(cv, 6, 4, l); put(cv, 6, 5, l); put(cv, 6, 8, d); put(cv, 7, 8, d)
            put(cv, 10, 2, acc)
        elif st == "beanie":
            block(cv, 5, 1, 11, 3, b); hrow(cv, 6, 10, 0, b); hrow(cv, 6, 8, 1, l)
            hrow(cv, 5, 11, 3, acc); hrow(cv, 5, 11, 4, d)
            block(cv, 5, 5, 6, 7, lk.hair[1])
        elif lk.hair_style == "beret":
            hrow(cv, 4, 10, 1, b); hrow(cv, 3, 11, 2, b); hrow(cv, 4, 11, 3, d)
            put(cv, 6, 0, d); hrow(cv, 5, 8, 1, l); hrow(cv, 5, 10, 3, acc)
        elif st == "fedora":
            block(cv, 5, 0, 10, 2, b); put(cv, 6, 1, l); hrow(cv, 5, 10, 2, acc)
            hrow(cv, 3, 13, 3, b); put(cv, 12, 3, l); put(cv, 13, 3, l)
            hrow(cv, 4, 13, 4, d)
            block(cv, 5, 5, 6, 7, lk.hair[1])
        else:
            peaked = st == "peaked"
            block(cv, 5, 0, 11, 3, b)
            put(cv, 5, 0, None)
            hrow(cv, 6, 8, 1, l)
            if peaked:
                hrow(cv, 4, 12, 1, b); hrow(cv, 4, 12, 2, b); hrow(cv, 5, 11, 3, acc)
                put(cv, 11, 2, "gold")
            hrow(cv, 10, 13, 4, d)
            hrow(cv, 5, 9, 4, d)
            block(cv, 5, 5, 6, 7, lk.hair[1])


# ---------------------------------------------------------------- hotdog suit
def hotdog_front(cv: Canvas, lk: Look, f: int, back: bool) -> None:
    """Full-body foam hotdog costume (south / north): tall sausage, toasted buns, mustard squiggle."""
    sd, sb, sl = lk.top                  # sausage ramp (brickdark, brick, bricklight)
    bd, bb, bl = "caramel", "toast", "biscuit"  # warm toasted hotdog bun
    b_deep = "sienna"
    hd, hb, hl = lk.hair                 # dirty-blonde buzzcut
    s0, s1, s2 = lk.skin
    must = lk.accent or "signalyellow"
    must_d = "gold"
    # tall rounded sausage dome rising above the buns + bottom tip peeking out
    hrow(cv, 6, 9, 0, sb); put(cv, 6, 0, sl); put(cv, 9, 0, sd)
    hrow(cv, 5, 10, 1, sb); put(cv, 5, 1, sl); put(cv, 6, 1, sl); put(cv, 10, 1, sd)
    hrow(cv, 5, 10, 2, sb); put(cv, 5, 2, sl); put(cv, 10, 2, sd)
    hrow(cv, 6, 9, 18, sb); put(cv, 6, 18, sl); put(cv, 8, 18, sd); put(cv, 9, 18, sd)
    if back:
        # toasted golden bun wrapping the back, with the red sausage peeking at top & bottom
        block(cv, 4, 3, 11, 16, bb)
        hrow(cv, 5, 10, 3, bb); hrow(cv, 4, 11, 17, bd)
        for y in range(4, 16):
            put(cv, 3, y, bl if y < 13 else bb)
            put(cv, 4, y, bl if y < 11 else bb)
            put(cv, 12, y, bd if y < 13 else b_deep)
            put(cv, 11, y, bd if y > 11 else bb)
        # vertical center crease of the bun back
        for y in range(4, 17):
            put(cv, 7, y, bd)
            put(cv, 8, y, b_deep if y > 13 else bd)
        # red sausage peeking cleanly above the bun collar
        hrow(cv, 5, 10, 2, sb); put(cv, 5, 2, sl); put(cv, 10, 2, sd)
    else:
        # toasted golden bun cushions flanking both sides (starting lower than the sausage dome!)
        put(cv, 4, 3, bl); put(cv, 11, 3, bd)
        put(cv, 4, 17, bd); put(cv, 11, 17, b_deep)
        for y in range(4, 17):
            put(cv, 3, y, bl if y < 13 else bb)
            put(cv, 4, y, bb if y < 14 else bd)
            put(cv, 11, y, bb if y < 14 else bd)
            put(cv, 12, y, bd if y < 13 else b_deep)
        # dark bun-to-sausage seam shading along inner bun edge
        for y in range(5, 16):
            put(cv, 4, y, bd if y >= 10 else bb)
            put(cv, 11, y, b_deep if y >= 10 else bd)
        # lower sausage body between the buns
        block(cv, 5, 10, 10, 17, sb)
        for y in range(10, 18):
            put(cv, 5, y, sl)
            put(cv, 6, y, sl if y < 15 else sb)
            put(cv, 10, y, sd)
        hrow(cv, 5, 10, 17, sd); put(cv, 5, 17, sb)
        # crisp yellow mustard squiggle down the center of the sausage
        for (x, y, c) in (
            (7, 11, must), (8, 11, must_d),
            (8, 12, must),
            (7, 13, must),
            (7, 14, must),
            (8, 15, must),
            (7, 16, must),
        ):
            put(cv, x, y, c)
        # dark foam rim framing the face opening inside the sausage
        hrow(cv, 5, 10, 3, sd)
        # face cutout inside the upper sausage
        block(cv, 5, 4, 10, 9, s1)
        put(cv, 5, 9, sd); put(cv, 10, 9, sd)
        hrow(cv, 6, 9, 9, s0)
        for y in range(5, 9):
            put(cv, 10, y, s0)
        put(cv, 5, 5, s2); put(cv, 5, 6, s2)
        # dirty-blonde buzzcut tight across the forehead inside the opening
        hrow(cv, 6, 9, 3, hb); put(cv, 6, 3, hl); put(cv, 9, 3, hd)
        hrow(cv, 5, 10, 4, hb); put(cv, 5, 4, hl); put(cv, 6, 4, hl); put(cv, 10, 4, hd)
        # eyes, brows, big friendly grin
        put(cv, 6, 5, hd); put(cv, 9, 5, hd)
        put(cv, 6, 6, lk.eye); put(cv, 9, 6, lk.eye)
        put(cv, 7, 7, s0)
        hrow(cv, 7, 8, 8, "lips")
    # bare arms sticking cleanly out the sides of the bun (staying inside x=1..14 so outline stays clean!)
    for side in ("l", "r"):
        swing = 0
        if f == 1:
            swing = -1 if side == "l" else 1
        elif f == 3:
            swing = 1 if side == "l" else -1
        xo = 2 if side == "l" else 13
        end = 15 + swing
        for y in range(11, end + 1):
            put(cv, xo, y, s2 if side == "l" else s1)
        put(cv, xo, end + 1, s1 if side == "l" else s0)


def hotdog_side(cv: Canvas, lk: Look, f: int) -> None:
    """East-facing full-body hotdog costume profile."""
    sd, sb, sl = lk.top
    bd, bb, bl = "caramel", "toast", "biscuit"
    b_deep = "sienna"
    hd, hb, hl = lk.hair
    s0, s1, s2 = lk.skin
    must = lk.accent or "signalyellow"
    # rounded sausage dome at top and tip at bottom
    hrow(cv, 6, 10, 0, sb); put(cv, 6, 0, sl); put(cv, 10, 0, sd)
    hrow(cv, 5, 10, 1, sb); put(cv, 5, 1, sl); put(cv, 6, 1, sl); put(cv, 10, 1, sd)
    hrow(cv, 5, 10, 2, sb); put(cv, 5, 2, sl)
    hrow(cv, 6, 10, 18, sd); put(cv, 6, 18, sb); put(cv, 7, 18, sb)
    # toasted golden bun shell wrapping the back & flank
    block(cv, 4, 4, 9, 17, bb)
    hrow(cv, 5, 9, 3, bl)
    hrow(cv, 5, 9, 17, bd)
    for y in range(5, 16):
        put(cv, 3, y, bl if y < 12 else bb)
        put(cv, 4, y, bl if y < 10 else bb)
        put(cv, 9, y, b_deep if y >= 10 else bd)
    # sausage chest bulging out front below the face
    block(cv, 10, 10, 11, 17, sb)
    for y in range(11, 16):
        put(cv, 12, y, sl if y < 14 else sb)
    for y in range(10, 18):
        put(cv, 10, y, sd)
    # crisp 1px yellow mustard zig-zag down the front edge of the sausage
    for (x, y) in ((11, 11), (12, 12), (11, 13), (12, 14), (11, 15), (11, 16)):
        put(cv, x, y, must)
    # face poking out of the front oval cutout
    block(cv, 7, 4, 11, 9, s1)
    put(cv, 7, 9, sd); put(cv, 11, 9, None)
    hrow(cv, 8, 10, 9, s0)
    put(cv, 12, 6, s1); put(cv, 12, 7, s0)  # nose
    put(cv, 10, 5, hd); put(cv, 10, 6, lk.eye)
    put(cv, 11, 8, "lips")
    # dirty-blonde buzzcut along top of face opening
    hrow(cv, 7, 10, 3, hb); put(cv, 7, 3, hl); put(cv, 8, 3, hl)
    hrow(cv, 7, 11, 4, hb); put(cv, 7, 4, hl); put(cv, 11, 4, hd)
    # swinging bare arm coming out the side of the bun
    hand_dx = {0: 0, 1: 2, 2: 0, 3: -2}[f]
    for y in range(11, 17):
        t = (y - 11) / 4
        x = round(7 + hand_dx * min(1.0, t))
        put(cv, x, y, s2 if y < 14 else s1)
        put(cv, x + 1, y, s1 if y < 14 else s0)


# ---------------------------------------------------------------- frames
def _body(lk: Look, direction: str, f: int) -> Canvas:
    """One raw frame (no outline; the west view is drawn east-facing and mirrored later)."""
    cv = Canvas(FW, FH)
    if lk.top_style == "hotdog":
        if direction in ("south", "north"):
            back = direction == "north"
            if not P.no_legs:
                legs_front(cv, lk, f, back)
            hotdog_front(cv, lk, f, back)
        else:
            if not P.no_legs:
                legs_side(cv, lk, f)
            hotdog_side(cv, lk, f)
    elif direction in ("south", "north"):
        back = direction == "north"
        if not P.no_legs:
            legs_front(cv, lk, f, back)
        torso_front(cv, lk, back)
        arms_front(cv, lk, f)
        head_front(cv, lk, back)
    else:
        if not P.no_legs:
            legs_side(cv, lk, f)
        torso_side(cv, lk)
        head_side(cv, lk)
        arm_side(cv, lk, f)
    if lk.stripes:
        # every other torso row in the stripe colour, shaded like the cloth it replaces
        d, b, l = lk.top
        to_stripe = {d: darker(lk.stripes), b: lk.stripes, l: lighter(lk.stripes)}
        for y in range(10, 16, 2):
            for x in range(2, 14):
                c = cv.get(x, y)
                if c in to_stripe:
                    cv.set(x, y, to_stripe[c])
    if lk.shorts:
        # below the hem the legs are bare: map the legs ramp onto the skin ramp
        d, b, l = lk.legs
        to_skin = {d: lk.skin[0], b: lk.skin[1], l: lk.skin[2]}
        for y in range(18, 21):
            for x in range(3, 13):
                c = cv.get(x, y)
                if c in to_skin:
                    cv.set(x, y, to_skin[c])
    return cv


def frame(lk: Look, direction: str, f: int, outline: bool = True) -> Canvas:
    """Column f of the sheet (see FRAMES) for one direction."""
    try:
        cv = _body(lk, direction, f) if f < 4 else _pose(lk, direction, f)
    finally:
        P.reset()
    if outline:
        cv.outline(None, darken=2)
    if direction == "west":
        m = Canvas(FW, FH)
        m.blit(cv, 0, 0, flipx=True)
        cv = m
    return cv


# ---------------------------------------------------------------- poses
def _shift(cv: Canvas, y0: int, y1: int, dx: int, dy: int) -> None:
    """Move rows y0..y1 by (dx, dy); moved pixels cover what is under them."""
    rows = [[cv.get(x, y) for x in range(cv.w)] for y in range(y0, y1 + 1)]
    for y in range(y0, y1 + 1):
        for x in range(cv.w):
            cv.set(x, y, None)
    # whatever is left below the moved block (legs) stays; the block is pasted over it
    for i, row in enumerate(rows):
        for x, c in enumerate(row):
            if c is not None and cv.inb(x + dx, y0 + i + dy):
                cv.set(x + dx, y0 + i + dy, c)


def _restore_under(cv: Canvas, base: Canvas, y0: int, y1: int) -> None:
    """Where a shift left holes in rows y0..y1, show the unshifted body (legs under a lowered torso)."""
    for y in range(y0, y1 + 1):
        for x in range(cv.w):
            if cv.get(x, y) is None and base.get(x, y) is not None:
                cv.set(x, y, base.get(x, y))


def _upper_shift(lk: Look, direction: str, f: int, dx: int, dy: int, top_row: int = 15) -> Canvas:
    """The walk frame f with head, torso and arms (rows 0..top_row) moved by (dx, dy) over the legs."""
    cv = _body(lk, direction, f)
    legs = cv.copy()
    for y in range(0, top_row + 1):
        for x in range(cv.w):
            legs.set(x, y, None)
    _shift(cv, 0, top_row, dx, dy)
    _restore_under(cv, legs, top_row + 1, FH - 1)
    return cv


def _sleeve(lk: Look) -> tuple[str, str, str]:
    """Outer sleeve, inner sleeve and hand colours for an arm the pose draws itself."""
    d, b, l = lk.top
    if lk.top_style == "vest":
        sb = lk.under or "bone"
        d, b, l = darker(sb), sb, lighter(sb)
    if lk.top_style in ("tank", "hotdog"):
        return lk.skin[1], lk.skin[0], lk.skin[1]
    if lk.top_style == "tactical":
        sd, sb, sl = lk.legs
        return sb, sd, "charcoal"
    return b, d, lk.skin[1]


def _side_legs_bent(cv: Canvas, lk: Look, hip_y: int, kneel: bool) -> None:
    """Side-view legs folded under a lowered body: the near thigh forward, shin down; a kneel drops the far knee."""
    d, b, l = lk.legs
    s0, s1 = lk.shoes
    if lk.skirt:
        sk = lk.stockings or lk.skin[0]
        d, b, l = darker(sk), sk, sk
    # near thigh out in front, shin straight down to the floor
    hrow(cv, 6, 11, hip_y, l)
    hrow(cv, 6, 11, hip_y + 1, b)
    for y in range(hip_y + 2, 21):
        put(cv, 10, y, b); put(cv, 11, y, d)
    hrow(cv, 10, 12, 21, s1)
    hrow(cv, 10, 12, 22, s0)
    if kneel:
        # far knee on the ground, shin back along the floor, toe behind
        hrow(cv, 4, 7, 21, d)
        hrow(cv, 4, 7, 22, d)
        put(cv, 3, 22, s0); put(cv, 3, 21, s1)


def _blood_stump(cv: Canvas, pts: list[tuple[int, int]]) -> None:
    for i, (x, y) in enumerate(pts):
        if cv.inb(x, y):
            cv.set(x, y, "blood" if i % 2 == 0 else "oxblood")


def _crawl(lk: Look, direction: str, f: int) -> Canvas:
    """Prone, legs gone, pulling along on the arms. f 0 or 1: which arm reaches."""
    P.no_legs = True
    side = direction in ("east", "west")
    src = _body(lk, "east" if side else "north", 0)
    hand_o, hand_i, hand = _sleeve(lk)
    cv = Canvas(FW, FH)
    if side:
        # lie the side view down: head toward the facing, back up, belly on the floor
        rot = Canvas(16, 16)
        for y in range(16):
            for x in range(16):
                c = src.get(x, y)
                if c is not None:
                    rot.set(15 - y, x, c)
        # fixed placement (never from the bounding box: hair must land on the same pixels for every outfit)
        drag = 0 if f == 0 else 1
        oy = 9
        ox = -1 + drag
        for y in range(16):
            for x in range(16):
                c = rot.get(x, y)
                if c is not None:
                    cv.put(x + ox, y + oy, c)
        floor = 22
        if f == 0:
            # near arm stretched out past the head, hand flat on the ground
            for x in range(9, 15):
                put(cv, x, floor - 1, hand_o)
            put(cv, 15, floor - 1, hand); put(cv, 15, floor, hand)
        else:
            # elbow planted under the chest, pulling
            put(cv, 10, floor - 2, hand_o); put(cv, 11, floor - 1, hand_o)
            put(cv, 12, floor, hand); put(cv, 13, floor, hand)
        # stumps at the hips
        hip_x = 1 + ox
        _blood_stump(cv, [(hip_x, floor - 2), (hip_x, floor - 1), (hip_x - 1, floor - 1)])
        return cv

    # north / south: seen from above, a squashed back of the head and back, arms out ahead of the head
    P.skip_arm = "both"
    src = _body(lk, "north", 0)
    head = [src_row for src_row in (0, 2, 3, 5, 6, 8, 9)]
    back = [11, 12, 14, 15]
    reach_l = f == 0
    toward = direction == "south"

    def paste(rows: list[int], top: int, flip: bool) -> None:
        order = list(reversed(rows)) if flip else rows
        for i, sy in enumerate(order):
            for x in range(16):
                c = src.get(x, sy)
                if c is not None:
                    cv.set(x, top + i, c)

    def arm(x: int, inward: int, y_from: int, y_to: int) -> None:
        step = 1 if y_to >= y_from else -1
        for y in range(y_from, y_to + step, step):
            put(cv, x, y, hand_o)
            put(cv, x + inward, y, hand_i)
        put(cv, x, y_to + step, hand)
        put(cv, x + inward, y_to + step, hand)

    if toward:
        paste(back, 9, False)          # back up top, hips furthest from the viewer
        paste(head, 13, True)          # crown of the head toward the viewer
        arm(3, 1, 12, 21 if reach_l else 16, )
        arm(11, 1, 12, 16 if reach_l else 21)
        _blood_stump(cv, [(6, 8), (9, 8), (7, 8), (8, 8)])
    else:
        paste(head, 7, False)
        paste(back, 14, False)
        arm(3, 1, 15, 6 if reach_l else 10)
        arm(11, 1, 15, 10 if reach_l else 6)
        _blood_stump(cv, [(6, 18), (9, 18), (7, 18), (8, 18)])
    return cv


def _reach(lk: Look, direction: str) -> Canvas:
    """One hand out at chest height: a door handle, a counter, something on the ground ahead."""
    o, i, hand = _sleeve(lk)
    if direction in ("east", "west"):
        P.skip_arm = "side"
        cv = _body(lk, direction, 0)
        for x in range(7, 13):
            put(cv, x, 11, o)
            put(cv, x, 12, i)
        put(cv, 13, 11, hand); put(cv, 13, 12, hand)
        return cv
    if direction == "south":
        P.skip_arm = "r"
        cv = _body(lk, direction, 0)
        # forearm comes toward the viewer: short sleeve, hand in front of the chest
        put(cv, 13, 11, o); put(cv, 12, 11, i)
        put(cv, 12, 12, o); put(cv, 11, 12, i)
        put(cv, 11, 13, hand); put(cv, 10, 13, hand)
        return cv
    P.skip_arm = "l"   # north: the far arm reaches ahead, hidden behind the body except the shoulder
    cv = _body(lk, direction, 0)
    put(cv, 2, 11, o); put(cv, 3, 11, i); put(cv, 2, 12, o)
    return cv


def _pose(lk: Look, direction: str, col: int) -> Canvas:
    side = direction in ("east", "west")
    if 4 <= col <= 7:
        # run: big strides and arm pumps, leaning into it
        P.lift, P.swing, P.side_swing, P.wide = 2, 2, 3, True
        phase = col - 4
        if side:
            return _upper_shift(lk, direction, phase, 1, 0, top_row=16)
        return _body(lk, direction, phase)
    if col == 8:      # breathe out / crouch
        return _upper_shift(lk, direction, 0, 0, 1)
    if col == 9:      # plant: a stride's weight thrown back on stopping
        if side:
            return _upper_shift(lk, direction, 1, -1, 1, top_row=16)
        return _upper_shift(lk, direction, 0, 0, 1)
    if col == 10:     # flinch: arms up, head and shoulders pulled in
        P.arm_raise = 2
        if side:
            return _upper_shift(lk, direction, 0, -1, 1, top_row=16)
        return _upper_shift(lk, direction, 0, 0, 1)
    if col == 11:
        return _reach(lk, direction)
    if col in (12, 13):   # sit / kneel: hips dropped to the floor
        kneel = col == 13
        if side:
            P.no_legs = True
            cv = _body(lk, direction, 0)
            _shift(cv, 0, 16, 1 if kneel else 0, 3)
            _side_legs_bent(cv, lk, 19, kneel)
            return cv
        return _upper_shift(lk, direction, 1 if kneel else 0, 0, 3)
    if col in (14, 15):
        return _crawl(lk, direction, col - 14)
    return _body(lk, direction, 0)


def sheet_for(lk: Look) -> Canvas:
    cv = Canvas(FW * FRAMES, FH * 4)
    for di, d in enumerate(DIRS):
        for f in range(FRAMES):
            cv.blit(frame(lk, d, f), f * FW, di * FH)
    return cv


LOOKS: dict[str, Look] = {
    # player: mustard work jacket over a cream tee, jeans
    "player": Look(hair=("hairdark", "hair", "barkmid"), top=("golddark", "mustard", "honey"), top_style="jacket",
                   under="cream", legs=("denimdark", "denimmid", "denimlight"), shoes=("soot", "rubber")),
    # babushka: floral headscarf, plum cardigan, dark skirt, thick stockings
    "npc_nina": Look(hair=("hairgrey", "hairwhite", "white"), hair_style="scarf",
                     hat=("maroon", "crimson", "coral", "honey"),
                     top=("aubergine", "mauve", "lavender"), top_style="cardigan", under="bone",
                     legs=("soot", "charcoal", "slate"), skirt=True, stockings="claydull",
                     shoes=("soot", "rubber"), blush=True, accent="bone"),
    # shopkeeper: short brown hair, clean-shaven, blue shop coat (khalat)
    "npc_ivan": Look(hair=("bark", "barkmid", "barklight"), hair_style="short",
                     top=("denimdark", "denimmid", "periwinkle"), top_style="coat", under="bone",
                     legs=("graphite", "gunsmoke", "stone"), shoes=("soot", "bark"), accent="fog"),
    # bartender: auburn bun, white blouse, burgundy dress, apron
    "npc_olga": Look(hair=("sienna", "auburn", "ginger"), hair_style="bun",
                     top=("oxblood", "maroon", "brickmid"), top_style="dress", under="white",
                     legs=("oxblood", "maroon", "brickmid"), skirt=True, stockings="skinmid",
                     apron=("ivory", "linen"), shoes=("soot", "charcoal"), blush=True),
    # conductor: peaked cap, navy uniform with brass buttons
    "npc_pavel": Look(hair=("hairdark", "beard", "barkmid"), hair_style="peaked",
                      hat=("coatdark", "navy", "indigo", "signalred"), moustache=True,
                      top=("coatdark", "navy", "indigo"), top_style="uniform", under="bone", accent="gold",
                      legs=("coatdark", "navy", "indigo"), shoes=("soot", "charcoal")),
    # neighbour: long light-brown hair, green sweater, jeans
    "npc_lena": Look(hair=("umber", "caramel", "blonde"), hair_style="long",
                     top=("emerald", "jade", "seafoam"), top_style="shirt", under="jade",
                     legs=("denimdark", "denim", "denimlight"), shoes=("soot", "wine"), blush=True),
    # mechanic: blue overalls over a striped telnyashka
    "npc_sergei": Look(hair=("hairdark", "hair", "barkmid"), hair_style="short",
                       top=("denimdark", "denimmid", "denimlight"), top_style="overalls",
                       under="bone", under_b="navy", legs=("navy", "denimmid", "denimlight"),
                       shoes=("soot", "bark")),
    # eccentric: wild white hair, glasses, dark suit, red tie
    "npc_hopstein": Look(hair=("hairgrey", "hairwhite", "white"), hair_style="wild", glasses=True,
                         top=("raven", "charcoal", "slate"), top_style="suit", under="ivory", accent="crimson",
                         legs=("raven", "charcoal", "slate"), shoes=("coal", "soot")),
    # ---- story cast (docs/story.md)
    # casino owner: platinum updo, emerald velvet gown, pearls
    "npc_barbu": Look(hair=("sand", "platinum", "cream"), hair_style="bun",
                      top=("thicket", "emerald", "jade"), top_style="gown", necklace="ivory",
                      legs=("thicket", "emerald", "jade"), skirt=True, stockings="soot",
                      shoes=("coal", "golddark"), blush=True),
    # notary: bald crown, grey fringe, round glasses, brown three-piece, burgundy tie
    "npc_gruzin": Look(hair=("ash", "hairgrey", "fog"), hair_style="bald", glasses=True,
                       top=("trunkshadow", "bark", "barkmid"), top_style="suit", under="ivory", accent="burgundy",
                       legs=("trunkshadow", "bark", "barkmid"), shoes=("coal", "soot")),
    # clerk: combed dark hair, moustache, mustard cardigan over a shirt and tie
    "npc_boris": Look(hair=("raven", "hairdark", "hair"), hair_style="short", moustache=True,
                      top=("golddark", "ochre", "mustard"), top_style="cardigan", under="paper", accent="brassdark",
                      legs=("graphite", "gunsmoke", "stone"), shoes=("soot", "bark")),
    # foreman: long dark-blue hair, orange hi-vis jacket, navy work trousers
    "npc_tamara": Look(hair=("abyss", "navy", "indigo"), hair_style="long",
                       top=("sienna", "burntorange", "apricot"), top_style="jacket", under="navy",
                       legs=("coatdark", "navy", "indigo"), shoes=("soot", "bark"), stripe="silver"),
    # lifeguard: sun-bleached hair, white vest, red shorts, whistle on a cord
    "npc_mitya": Look(hair=("toast", "blonde", "cream"), hair_style="short", skin=("skinshadow", "skintan", "skinmid"),
                      top=("silver", "white", "white"), top_style="tank", necklace="signalred",
                      legs=("oxblood", "signalred", "coral"), shorts=True, shoes=("tire", "rubber")),
    # baker: blonde perm, rose blouse, flour-white apron
    "npc_dusya": Look(hair=("honey", "blonde", "cream"), hair_style="perm",
                      top=("wine", "rosy", "pinklight"), top_style="shirt", under="pinklight",
                      legs=("aubergine", "mauve", "lavender"), skirt=True, stockings="skinmid",
                      apron=("ivory", "linen"), shoes=("soot", "charcoal"), blush=True),
    # caretaker: flat cap, grey beard, quilted telogreika, rubber boots
    "npc_gleb": Look(hair=("ash", "hairgrey", "fog"), hair_style="cap", beard=True,
                     hat=("trunkshadow", "bark", "barkmid", "bark"),
                     top=("pinedark", "thicket", "slategreen"), top_style="coat", under="wool",
                     legs=("soot", "graphite", "gunsmoke"), shoes=("coal", "rubber"), accent="iron"),
    # customs guard: olive peaked cap and uniform, moustache
    "npc_valera": Look(hair=("hairdark", "hair", "barkmid"), hair_style="peaked",
                       hat=("pinedark", "olive", "sage", "signalgreen"), moustache=True,
                       top=("pinedark", "olive", "sage"), top_style="uniform", under="khaki", accent="brass",
                       legs=("pinedark", "olive", "sage"), shoes=("coal", "soot")),
    # casino dealer (background): black waistcoat, white shirt, bow tie
    "civilian_dealer": Look(hair=("raven", "hairdark", "hair"), hair_style="short",
                            top=("coal", "raven", "charcoal"), top_style="suit", under="white", accent="crimson",
                            legs=("coal", "raven", "charcoal"), shoes=("coal", "soot")),
    # mourner (background): black headscarf, dark coat
    "civilian_mourner": Look(hair=("hairgrey", "hairwhite", "white"), hair_style="scarf",
                             hat=("coal", "raven", "charcoal", "graphite"),
                             top=("coal", "raven", "charcoal"), top_style="coat", under="graphite",
                             legs=("soot", "charcoal", "slate"), skirt=True, stockings="soot",
                             shoes=("coal", "soot")),
    # clinic receptionist: dirty-blond curls under a fez, red football jersey, thin moustache
    "npc_peter": Look(hair=("caramel", "toast", "honey"), hair_style="fez",
                      hat=("oxblood", "maroon", "crimson", "soot"), moustache=True,
                      top=("maroon", "crimson", "signalred"), top_style="shirt", under="maroon",
                      emblem="ivory", necklace="gold", earring="gold", eye="slateblue",
                      legs=("denimdark", "denim", "denimlight"), shoes=("soot", "bone")),
    # ---- Block 4 shops
    # barber, ex-theatre wig master: towering silver pompadour, pencil moustache, white tunic, magenta cravat, gold stud
    "npc_arkady": Look(hair=("ash", "hairgrey", "fog"), hair_style="pomp", moustache=True,
                       top=("silver", "white", "white"), top_style="uniform", under="magenta", accent="magenta",
                       earring="gold", necklace="gold",
                       legs=("coal", "raven", "charcoal"), shoes=("coal", "soot")),
    # clothes shop clerk, 21: burgundy shag with bangs, fitted blue-and-white striped tee, layered silver
    # necklaces with a blue crystal, baggy grey jeans on a studded belt, nose ring
    "npc_vika": Look(hair=("wine", "burgundy", "maroon"), hair_style="shag",
                     top=("periwinkle", "horizon", "frost"), top_style="shirt", under="frost",
                     stripes="indigo", necklace="skymid", earring="silver", nose_ring="silver",
                     legs=("graphite", "gunsmoke", "stone"), shoes=("coal", "soot")),
    # Peter's roommate: dirty-blonde buzzcut, full-body hotdog costume, athletic shorts & sneakers
    "npc_morrie": Look(hair=("barklight", "tan", "blonde"), hair_style="buzzcut",
                       top=("brickdark", "brick", "bricklight"), top_style="hotdog", accent="signalyellow",
                       eye="denimmid", legs=("coal", "charcoal", "slate"), shorts=True,
                       shoes=("soot", "bone")),
    # Peter and Morrie's friend on their couch: short dark twists over the forehead, navy crewneck
    # sweatshirt with a small orange chest logo, grey gym sweats, white sneakers
    "npc_carl": Look(hair=("raven", "hairdark", "bark"), hair_style="twists",
                     skin=("skinshadow", "skinmid", "skinwarm"),
                     top=("graphite", "coatdark", "storm"), top_style="shirt", under="graphite",
                     logo="burntorange", eye="seagreen",
                     legs=("graphite", "gunsmoke", "stone"), shoes=("silver", "white")),
    # ---- Walter Library (Carl's Item Four side quest; maps_walter.py)
    # head librarian, sixties: grey bun, half-moon glasses, burgundy cardigan, pearls, long dark skirt
    "npc_rimma": Look(hair=("hairgrey", "hairwhite", "white"), hair_style="bun", glasses=True,
                      top=("oxblood", "burgundy", "wine"), top_style="cardigan", under="bone", accent="gold",
                      necklace="ivory", eye="slate",
                      legs=("coal", "raven", "charcoal"), skirt=True, stockings="claydull", shoes=("coal", "soot")),
    # AXO president and scholarship chair: blonde high ponytail, navy AXO crewneck over a white collar,
    # pearl studs, black leggings, white sneakers
    "npc_sadie": Look(hair=("toast", "blonde", "cream"), hair_style="ponytail", accent="navy",
                      top=("abyss", "navy", "indigo"), top_style="shirt", under="white", letters="gold",
                      earring="ivory", eye="skymid", blush=True,
                      legs=("coal", "soot", "charcoal"), shoes=("silver", "white")),
    # the ex's best friend: dark claw-clip bun, oversized grey AXO hoodie, black leggings, nose ring
    "npc_brooke": Look(hair=("raven", "hairdark", "bark"), hair_style="bun",
                       skin=("skinmid", "skintan", "skin"),
                       top=("graphite", "gunsmoke", "stone"), top_style="shirt", under="gunsmoke", letters="crimson",
                       nose_ring="silver", earring="silver", eye="umber",
                       legs=("coal", "soot", "charcoal"), shoes=("coal", "white")),
    # dating Carl's friend Danny, tells him everything: copper bob, freckles, pink cardigan over a white tee
    "npc_bea": Look(hair=("sienna", "auburn", "ginger"), hair_style="bob",
                    top=("rosy", "pink", "pinklight"), top_style="cardigan", under="white", accent="white",
                    eye="seagreen", blush=True,
                    legs=("denimdark", "denim", "denimlight"), shoes=("coal", "bone")),
    # new member on door duty: two braids, pink AXO crewneck, a yellow lanyard, a clipboard she believes in
    "npc_kenzie": Look(hair=("raven", "hairdark", "bark"), hair_style="braids",
                       skin=("skinshadow", "skinmid", "skinwarm"),
                       top=("fuchsia", "neonpink", "pinklight"), top_style="shirt", under="white", letters="white",
                       necklace="signalyellow", eye="umber",
                       legs=("denimdark", "denimmid", "denimlight"), shoes=("silver", "white")),
    # Carl's ex: long dark hair, cream knit sweater, small gold hoops, dark jeans. She is fine. She is over it.
    "npc_hailey": Look(hair=("raven", "hairdark", "umber"), hair_style="long",
                       skin=("skinmid", "skintan", "skinwarm"),
                       top=("biscuit", "linen", "cream"), top_style="shirt", under="linen",
                       earring="gold", eye="sepia",
                       legs=("denimdark", "denimmid", "denimlight"), shoes=("coal", "sepia")),
    # AXO sisters at the table (background)
    "civilian_axo_a": Look(hair=("sepia", "toast", "tan"), hair_style="ponytail", accent="white",
                           top=("abyss", "navy", "indigo"), top_style="shirt", under="navy", letters="white",
                           legs=("coal", "soot", "charcoal"), shoes=("silver", "white")),
    "civilian_axo_b": Look(hair=("toast", "blonde", "cream"), hair_style="long",
                           top=("wine", "crimson", "coral"), top_style="shirt", under="crimson", letters="white",
                           legs=("graphite", "gunsmoke", "stone"), shoes=("silver", "white")),
    # the grad student who runs the stacks: beanie, glasses, olive hoodie, three days awake
    "bg_walter_grad": Look(hair=("hairdark", "hair", "barkmid"), hair_style="beanie", glasses=True,
                           hat=("pinedark", "olive", "sage", "olive"),
                           top=("pinedark", "olive", "sage"), top_style="hoodie",
                           legs=("graphite", "gunsmoke", "stone"), shoes=("soot", "rubber")),
    # students in the reading room (background)
    "civilian_student_a": Look(hair=("umber", "sepia", "toast"), hair_style="short", glasses=True,
                               top=("thicket", "emerald", "jade"), top_style="cardigan", under="white",
                               legs=("coal", "soot", "charcoal"), shoes=("coal", "soot")),
    "civilian_student_b": Look(hair=("hairdark", "hair", "barkmid"), hair_style="cap",
                               hat=("navy", "indigo", "denimmid", "white"),
                               skin=("skinshadow", "skinmid", "skinwarm"),
                               top=("maroon", "burgundy", "crimson"), top_style="hoodie",
                               legs=("graphite", "gunsmoke", "stone"), shoes=("white", "silver")),
    # ---- Chipotle (Item Six; maps_chipotle.py)
    # shift lead, nine years on the line: dark hair scraped back in a ponytail, black crew shirt with the
    # maroon roundel, brown apron, small silver studs
    "npc_zoya": Look(hair=("raven", "hairdark", "bark"), hair_style="ponytail", accent="maroon",
                     top=("coal", "graphite", "gunsmoke"), top_style="shirt", under="soot", logo="maroon",
                     apron=("sepia", "umber"), earring="silver", eye="umber",
                     legs=("coal", "soot", "charcoal"), shoes=("coal", "soot")),
    # line cooks (background): same black cap and shirt, brown apron
    "bg_chipotle_grill": Look(hair=("hairdark", "hair", "barkmid"), hair_style="cap",
                              hat=("soot", "graphite", "gunsmoke", "maroon"),
                              skin=("skinshadow", "skinmid", "skinwarm"),
                              top=("coal", "graphite", "gunsmoke"), top_style="shirt", under="soot", logo="maroon",
                              apron=("sepia", "umber"), legs=("coal", "soot", "charcoal"), shoes=("coal", "soot")),
    "bg_chipotle_line": Look(hair=("caramel", "toast", "honey"), hair_style="cap",
                             hat=("soot", "graphite", "gunsmoke", "maroon"),
                             top=("coal", "graphite", "gunsmoke"), top_style="shirt", under="soot", logo="maroon",
                             apron=("sepia", "umber"), legs=("coal", "soot", "charcoal"), shoes=("coal", "soot")),
    # ---- RecWell regulars (Carl's leg-day side quest): they are on every machine
    # squat-rack hog: buzzcut, white tank, black shorts, knee sleeves
    "civilian_gym_a": Look(hair=("umber", "sepia", "toast"), hair_style="buzzcut",
                           skin=("skinshadow", "skintan", "skinmid"),
                           top=("silver", "white", "white"), top_style="tank",
                           legs=("coal", "soot", "charcoal"), shorts=True, shoes=("soot", "white")),
    # curl guy in a grey hoodie and a backwards cap
    "civilian_gym_b": Look(hair=("hairdark", "hair", "barkmid"), hair_style="cap",
                           hat=("coal", "soot", "charcoal", "crimson"),
                           top=("gunsmoke", "stone", "coolgrey"), top_style="hoodie",
                           legs=("coal", "soot", "charcoal"), shoes=("soot", "white")),
    # treadmill girl: high ponytail, magenta tank, black leggings
    "civilian_gym_c": Look(hair=("toast", "blonde", "cream"), hair_style="ponytail", accent="magenta",
                           top=("aubergine", "magenta", "pinklight"), top_style="tank",
                           legs=("coal", "soot", "charcoal"), shoes=("silver", "white"), blush=True),
    # leg-press giant: bald, beard, maroon stringer, gold shorts
    "civilian_gym_d": Look(hair=("hairdark", "hair", "barkmid"), hair_style="bald", beard=True,
                           skin=("skinbrown", "skinshadow", "skintan"),
                           top=("oxblood", "maroon", "crimson"), top_style="tank",
                           legs=("golddark", "ochre", "gold"), shorts=True, shoes=("soot", "bone")),
    # cable-tower guy: man bun, neon tank, grey joggers
    "civilian_gym_e": Look(hair=("bark", "barkmid", "caramel"), hair_style="bun",
                           top=("mossdark", "neongreen", "mint"), top_style="tank",
                           legs=("graphite", "gunsmoke", "stone"), shoes=("soot", "white")),
    # ---- Moscow
    # ticket cashier: dyed burgundy bob, navy railway blouse, brass badge
    "npc_zhanna": Look(hair=("oxblood", "burgundy", "wine"), hair_style="perm",
                       top=("coatdark", "navy", "indigo"), top_style="uniform", under="ivory", accent="gold",
                       legs=("coatdark", "navy", "indigo"), skirt=True, stockings="skinmid",
                       shoes=("coal", "soot"), blush=True),
    # bank teller: slicked hair, grey suit a size too big, teal tie
    "npc_kostya": Look(hair=("raven", "hairdark", "hair"), hair_style="short",
                       top=("gunsmoke", "slate", "stone"), top_style="suit", under="white", accent="seagreen",
                       legs=("gunsmoke", "slate", "stone"), shoes=("coal", "soot")),
    # casino host: bald, heavy, black suit, gold chain
    "npc_rustam": Look(hair=("hairdark", "hair", "barkmid"), hair_style="bald", moustache=True,
                       top=("coal", "raven", "charcoal"), top_style="suit", under="crimson", accent="gold",
                       necklace="gold", legs=("coal", "raven", "charcoal"), shoes=("coal", "golddark")),
    # militia sergeant: grey-blue peaked cap and uniform, red band
    "npc_kovalyov": Look(hair=("toast", "sepia", "khaki"), hair_style="peaked",
                         hat=("storm", "slateblue", "periwinkle", "signalred"),
                         top=("storm", "slateblue", "periwinkle"), top_style="uniform", under="bone", accent="gold",
                         legs=("coatdark", "storm", "slateblue"), shoes=("coal", "soot")),
    # Registry: the Rîbniţa Representation; Boris's older brother, grey comb-over, worn brown suit
    "npc_fyodor": Look(hair=("hairgrey", "ash", "fog"), hair_style="short", moustache=True, glasses=True,
                       top=("trunkshadow", "bark", "barkmid"), top_style="suit", under="bone", accent="maroon",
                       legs=("trunkshadow", "bark", "barkmid"), shoes=("coal", "soot")),
    # Moscow crowd
    "civilian_guard": Look(hair=("hairdark", "hair", "barkmid"), hair_style="peaked",
                           hat=("coal", "raven", "charcoal", "silver"),
                           top=("coal", "raven", "charcoal"), top_style="uniform", under="graphite", accent="silver",
                           legs=("coal", "raven", "charcoal"), shoes=("coal", "soot")),
    "civilian_teller": Look(hair=("umber", "caramel", "blonde"), hair_style="bun",
                            top=("coatdark", "navy", "indigo"), top_style="cardigan", under="white", accent="gold",
                            legs=("coatdark", "navy", "indigo"), skirt=True, stockings="skinmid",
                            shoes=("coal", "soot"), blush=True),
    "civilian_tourist": Look(hair=("toast", "blonde", "cream"), hair_style="short",
                             top=("sienna", "burntorange", "apricot"), top_style="jacket", under="white",
                             legs=("khaki", "sand", "biscuit"), shoes=("soot", "bone"), glasses=True),
    "civilian_muscovite": Look(hair=("hairdark", "raven", "hair"), hair_style="long",
                               top=("coal", "raven", "charcoal"), top_style="coat", under="crimson",
                               legs=("coal", "raven", "charcoal"), skirt=True, stockings="soot",
                               shoes=("coal", "soot")),
    # Moscow crowd variants (non-talkable pedestrians, commuters, patrons, officers)
    "civilian_msk_suit": Look(hair=("raven", "hairdark", "hair"), hair_style="short", glasses=True,
                              top=("graphite", "charcoal", "slate"), top_style="suit", under="white", accent="burgundy",
                              legs=("graphite", "charcoal", "slate"), shoes=("coal", "soot")),
    "civilian_msk_coat": Look(hair=("soildark", "soil", "wood"), hair_style="cap", moustache=True,
                              hat=("graphite", "charcoal", "slate", "slate"),
                              top=("cinder", "warmgrey", "wool"), top_style="coat", under="maroon", accent="soot",
                              legs=("coal", "graphite", "slate"), shoes=("coal", "bark")),
    "civilian_msk_babushka": Look(hair=("hairgrey", "hairwhite", "white"), hair_style="scarf",
                                  hat=("coatdark", "harbor", "skydeep", "horizon"),
                                  top=("sienna", "cinnamon", "adobe"), top_style="cardigan", under="cream",
                                  accent="brassdark",
                                  legs=("soot", "charcoal", "slate"), skirt=True, stockings="soot",
                                  shoes=("coal", "soot"), blush=True),
    "civilian_msk_student": Look(hair=("sienna", "ginger", "apricot"), hair_style="wild",
                                 top=("pinedark", "olive", "sage"), top_style="jacket", under="cream",
                                 legs=("denimdark", "denim", "denimlight"), shoes=("soot", "bone")),
    "civilian_msk_militia": Look(hair=("hairdark", "hair", "barkmid"), hair_style="peaked",
                                 hat=("coal", "coatdark", "storm", "signalred"),
                                 top=("coal", "coatdark", "storm"), top_style="coat", under="graphite", accent="silver",
                                 legs=("coal", "soot", "charcoal"), shoes=("coal", "soot")),
    "civilian_msk_gopnik": Look(hair=("hairdark", "hair", "barkmid"), hair_style="cap",
                                hat=("coal", "charcoal", "slate", "bone"),
                                top=("oxblood", "maroon", "crimson"), top_style="tracksuit", stripe="cream",
                                legs=("oxblood", "maroon", "crimson"), shoes=("soot", "bone")),
    "civilian_msk_socialite": Look(hair=("toast", "blonde", "cream"), hair_style="bun", blush=True,
                                   top=("oxblood", "wine", "crimson"), top_style="gown", necklace="ivory",
                                   legs=("oxblood", "wine", "crimson"), skirt=True, stockings="soot",
                                   shoes=("coal", "golddark")),
    "civilian_msk_worker": Look(hair=("hairdark", "hair", "barkmid"), hair_style="cap", beard=True,
                                hat=("pinedark", "olive", "sage", "olive"),
                                top=("graphite", "charcoal", "slate"), top_style="overalls",
                                under="steelight", under_b="horizon",
                                legs=("graphite", "charcoal", "slate"), shoes=("coal", "rubber")),
    "civilian_msk_tourist_b": Look(hair=("umber", "caramel", "toast"), hair_style="perm", glasses=True, blush=True,
                                   top=("thicket", "teal", "sky"), top_style="jacket", under="white",
                                   legs=("sepia", "khaki", "sand"), skirt=True, stockings="skinmid",
                                   shoes=("soot", "bone")),
    "civilian_msk_elder": Look(hair=("hairgrey", "hairwhite", "white"), hair_style="short", beard=True, glasses=True,
                               top=("trunkshadow", "bark", "barkmid"), top_style="cardigan", under="cream", accent="brass",
                               legs=("soot", "charcoal", "slate"), shoes=("coal", "soot")),
    "civilian_msk_courier": Look(hair=("hairdark", "hair", "barkmid"), hair_style="cap",
                                 hat=("coal", "charcoal", "slate", "gold"),
                                 top=("brickdark", "brick", "terracotta"), top_style="jacket", under="ivory",
                                 legs=("graphite", "charcoal", "slate"), shoes=("soot", "bone")),
    "civilian_msk_porter": Look(hair=("hairgrey", "ash", "fog"), hair_style="peaked", moustache=True,
                                hat=("pinedark", "thicket", "slategreen", "gold"),
                                top=("pinedark", "thicket", "slategreen"), top_style="uniform", under="bone", accent="gold",
                                legs=("coal", "charcoal", "slate"), shoes=("coal", "soot")),
    # ---- Moscow crowd expansion: winter, Arbat artists/youth, opera/casino/bank, commuters & tourists (+32 variants)
    "civilian_msk_ushanka": Look(hair=("hairdark", "hair", "barkmid"), hair_style="ushanka", beard=True,
                                 hat=("trunkshadow", "bark", "barkmid", "brass"),
                                 top=("soildark", "wood", "woodlight"), top_style="furcoat", under="cream",
                                 legs=("coal", "charcoal", "slate"), shoes=("coal", "soot")),
    "civilian_msk_shuba": Look(hair=("sienna", "auburn", "ginger"), hair_style="bob", blush=True,
                               top=("aubergine", "velvet", "mauve"), top_style="furcoat", under="ivory",
                               legs=("coal", "raven", "charcoal"), skirt=True, stockings="soot",
                               shoes=("coal", "soot")),
    "civilian_msk_parka_blue": Look(hair=("sienna", "ginger", "apricot"), hair_style="beanie",
                                    hat=("oxblood", "maroon", "crimson", "cream"),
                                    top=("coatdark", "harbor", "skydeep"), top_style="parka", under="bone", accent="silver",
                                    legs=("graphite", "charcoal", "slate"), shoes=("coal", "soot")),
    "civilian_msk_parka_red": Look(hair=("raven", "hairdark", "hair"), hair_style="ponytail", blush=True,
                                   top=("brickdark", "brick", "bricklight"), top_style="parka", under="cream", accent="gold",
                                   legs=("coatdark", "navy", "indigo"), shoes=("soot", "bone")),
    "civilian_msk_trench_tan": Look(hair=("hairdark", "hair", "barkmid"), hair_style="fedora", moustache=True,
                                    hat=("coal", "charcoal", "slate", "burgundy"),
                                    top=("sepia", "khaki", "sand"), top_style="trench", under="maroon", accent="brass",
                                    legs=("coal", "graphite", "slate"), shoes=("coal", "bark")),
    "civilian_msk_trench_navy": Look(hair=("umber", "bark", "caramel"), hair_style="bob", glasses=True, blush=True,
                                     top=("coatdark", "navy", "denimmid"), top_style="trench", under="ivory", accent="brass",
                                     legs=("coal", "charcoal", "slate"), skirt=True, stockings="soot",
                                     shoes=("coal", "soot")),
    "civilian_msk_babushka_b": Look(hair=("hairgrey", "hairwhite", "white"), hair_style="scarf", blush=True,
                                    hat=("aubergine", "velvet", "mauve", "gold"),
                                    top=("pinedark", "pine", "moss"), top_style="furcoat", under="cream",
                                    legs=("soot", "charcoal", "slate"), skirt=True, stockings="soot",
                                    shoes=("coal", "soot")),
    "civilian_msk_ushanka_grey": Look(hair=("hairgrey", "ash", "fog"), hair_style="ushanka", moustache=True,
                                      hat=("graphite", "gunsmoke", "fog", "steel"),
                                      top=("pinedark", "slategreen", "sage"), top_style="parka", under="wool", accent="brass",
                                      legs=("coal", "soot", "charcoal"), shoes=("coal", "soot")),
    "civilian_msk_artist": Look(hair=("umber", "bark", "caramel"), hair_style="beret", glasses=True,
                                hat=("oxblood", "crimson", "coral", "oxblood"),
                                top=("coal", "graphite", "slate"), top_style="turtleneck", stripe="ivory",
                                legs=("soildark", "corduroy", "burlap"), shoes=("coal", "bark")),
    "civilian_msk_poet": Look(hair=("hairdark", "bark", "barkmid"), hair_style="pomp", beard=True,
                              top=("oxblood", "burgundy", "wine"), top_style="turtleneck",
                              legs=("graphite", "charcoal", "slate"), shoes=("coal", "bark")),
    "civilian_msk_punk": Look(hair=("oxblood", "crimson", "signalred"), hair_style="mohawk",
                              top=("graphite", "charcoal", "slate"), top_style="leather", under="bone", accent="chrome",
                              legs=("coal", "soot", "charcoal"), shoes=("coal", "soot")),
    "civilian_msk_punk_green": Look(hair=("emerald", "signalgreen", "neongreen"), hair_style="mohawk",
                                    top=("coal", "raven", "charcoal"), top_style="leather", under="crimson", accent="silver",
                                    legs=("denimdark", "denim", "denimlight"), shoes=("coal", "soot")),
    "civilian_msk_stilyaga": Look(hair=("umber", "caramel", "toast"), hair_style="pomp",
                                  top=("thicket", "turquoise", "seafoam"), top_style="jacket", under="white",
                                  legs=("coal", "charcoal", "slate"), shoes=("soot", "bone")),
    "civilian_msk_hoodie_olive": Look(hair=("toast", "blonde", "cream"), hair_style="ponytail", blush=True,
                                      top=("pinedark", "olive", "moss"), top_style="hoodie", accent="cream",
                                      legs=("graphite", "charcoal", "slate"), shoes=("soot", "bone")),
    "civilian_msk_hoodie_burgundy": Look(hair=("hairdark", "hair", "barkmid"), hair_style="beanie",
                                         hat=("thicket", "teal", "turquoise", "cream"),
                                         top=("oxblood", "maroon", "crimson"), top_style="hoodie", accent="bone",
                                         legs=("denimdark", "denim", "denimlight"), shoes=("soot", "bone")),
    "civilian_msk_bohemian": Look(hair=("sienna", "auburn", "ginger"), hair_style="wild", beard=True,
                                  top=("sienna", "terracotta", "adobe"), top_style="vest", under="ivory", accent="brass",
                                  legs=("denimdark", "denim", "denimlight"), shoes=("coal", "bark")),
    "civilian_msk_opera": Look(hair=("raven", "hairdark", "hair"), hair_style="bob", blush=True,
                               top=("coatdark", "navy", "indigo"), top_style="gown", necklace="ivory",
                               legs=("coatdark", "navy", "indigo"), skirt=True, stockings="soot",
                               shoes=("coal", "soot")),
    "civilian_msk_diva": Look(hair=("sienna", "ginger", "apricot"), hair_style="bun", blush=True,
                              top=("aubergine", "violet", "lavender"), top_style="gown", necklace="gold",
                              legs=("aubergine", "violet", "lavender"), skirt=True, stockings="soot",
                              shoes=("coal", "golddark")),
    "civilian_msk_diplomat": Look(hair=("hairgrey", "ash", "fog"), hair_style="short", glasses=True,
                                  skin=("skinshadow", "skintan", "skinmid"),
                                  top=("coatdark", "navy", "denimmid"), top_style="suit", under="white", accent="gold",
                                  legs=("coatdark", "navy", "denimmid"), shoes=("coal", "soot")),
    "civilian_msk_jazz": Look(hair=("coal", "raven", "charcoal"), hair_style="fedora", moustache=True,
                              skin=("skindeep", "skinbrown", "skinolive"),
                              hat=("trunkshadow", "bark", "wood", "gold"),
                              top=("oxblood", "burgundy", "wine"), top_style="vest", under="cream", accent="gold",
                              legs=("coal", "charcoal", "slate"), shoes=("coal", "soot")),
    "civilian_msk_banker": Look(hair=("ash", "hairgrey", "fog"), hair_style="bald", glasses=True,
                                top=("pinedark", "slategreen", "sage"), top_style="suit", under="ivory", accent="maroon",
                                legs=("pinedark", "slategreen", "sage"), shoes=("coal", "soot")),
    "civilian_msk_professor": Look(hair=("hairgrey", "hairwhite", "white"), hair_style="beret", beard=True, glasses=True,
                                   hat=("coatdark", "navy", "denimmid", "gold"),
                                   top=("soildark", "wood", "woodlight"), top_style="vest", under="horizon", accent="brass",
                                   legs=("graphite", "charcoal", "slate"), shoes=("coal", "bark")),
    "civilian_msk_secretary": Look(hair=("toast", "blonde", "cream"), hair_style="braids", blush=True,
                                   top=("roofshadow", "roofmid", "rooflight"), top_style="cardigan", under="white", accent="crimson",
                                   legs=("coatdark", "navy", "indigo"), skirt=True, stockings="skinmid",
                                   shoes=("coal", "soot")),
    "civilian_msk_dandy": Look(hair=("raven", "hairdark", "hair"), hair_style="pomp", moustache=True,
                               top=("cinder", "linen", "ivory"), top_style="suit", under="coal", accent="crimson",
                               legs=("coal", "charcoal", "slate"), shoes=("coal", "soot")),
    "civilian_msk_braids_blue": Look(hair=("umber", "barkmid", "caramel"), hair_style="braids", blush=True,
                                     top=("coatdark", "harbor", "sky"), top_style="turtleneck", stripe="white", accent="gold",
                                     legs=("sepia", "khaki", "sand"), skirt=True, stockings="skinmid",
                                     shoes=("coal", "bark")),
    "civilian_msk_cafe": Look(hair=("hairdark", "hair", "barkmid"), hair_style="ponytail", blush=True,
                              top=("pinedark", "pine", "moss"), top_style="shirt", under="ivory", accent="crimson",
                              legs=("coal", "charcoal", "slate"), skirt=True, stockings="soot",
                              apron=("ivory", "linen"), shoes=("coal", "soot")),
    "civilian_msk_tracksuit_blue": Look(hair=("hairdark", "hair", "barkmid"), hair_style="beanie",
                                        hat=("coal", "charcoal", "slate", "signalred"),
                                        top=("denimdark", "river", "sky"), top_style="tracksuit", stripe="white",
                                        legs=("denimdark", "river", "sky"), shoes=("soot", "bone")),
    "civilian_msk_tracksuit_green": Look(hair=("sienna", "ginger", "apricot"), hair_style="ponytail", blush=True,
                                         top=("pinedark", "emerald", "mint"), top_style="tracksuit", stripe="cream", accent="cream",
                                         legs=("pinedark", "emerald", "mint"), shoes=("soot", "bone")),
    "civilian_msk_tourist_c": Look(hair=("raven", "hairdark", "hair"), hair_style="short", glasses=True,
                                   skin=("skindeep", "skinolive", "skintan"),
                                   top=("golddark", "ochre", "honey"), top_style="vest", under="white", accent="brassdark",
                                   legs=("sepia", "khaki", "sand"), shorts=True, shoes=("soot", "bone")),
    "civilian_msk_tourist_d": Look(hair=("sand", "blonde", "cream"), hair_style="bob", blush=True,
                                   top=("aubergine", "violet", "lavender"), top_style="turtleneck", stripe="cream",
                                   legs=("denimdark", "denim", "denimlight"), shoes=("soot", "bone")),
    "civilian_msk_vendor": Look(hair=("umber", "bark", "barkmid"), hair_style="cap", beard=True,
                                hat=("graphite", "slate", "fog", "slate"),
                                top=("soildark", "corduroy", "burlap"), top_style="vest", under="cream", accent="brassdark",
                                legs=("trunkshadow", "bark", "barkmid"), shoes=("coal", "rubber")),
    "civilian_msk_conductor_off": Look(hair=("ash", "hairgrey", "fog"), hair_style="bald", moustache=True,
                                       top=("trunkshadow", "bark", "wood"), top_style="leather", under="fog", accent="brass",
                                       legs=("graphite", "charcoal", "slate"), shoes=("coal", "soot")),
    # locals
    "civilian_a": Look(hair=("hairgrey", "ash", "fog"), hair_style="cap", hat=("cinder", "warmgrey", "putty", "warmgrey"),
                       top=("ashtray", "khaki", "canvas"), top_style="jacket", under="bone",
                       legs=("graphite", "gunsmoke", "stone"), shoes=("soot", "bark"), moustache=True),
    "civilian_b": Look(hair=("sienna", "ginger", "apricot"), hair_style="perm",
                       top=("magenta", "pink", "pinklight"), top_style="shirt", under="pinklight",
                       legs=("navy", "slateblue", "periwinkle"), skirt=True, stockings="skinmid",
                       shoes=("soot", "charcoal"), blush=True),
    "civilian_c": Look(hair=("hairdark", "raven", "hair"), hair_style="short",
                       top=("navy", "indigo", "denimmid"), top_style="tracksuit", stripe="bone",
                       legs=("navy", "indigo", "denimmid"), shoes=("soot", "bone")),
    # ---- Militsiya / Police response units (content/data/police.json)
    # 1-2 star patrolman: classic slate-blue Militsiya service tunic, red cap band & shoulder tabs, dark hair
    "militia_patrol": Look(hair=("hairdark", "hair", "barkmid"), hair_style="peaked",
                           hat=("denimdark", "denim", "denimlight", "signalred"),
                           top=("denimdark", "denim", "denimlight"), top_style="uniform", under="bone", accent="gold",
                           epaulettes="signalred",
                           legs=("coatdark", "navy", "denim"), shoes=("coal", "soot")),
    # 2-4 star sergeant: veteran navy uniform, crimson cap band & trouser piping, gold rank epaulettes, thick moustache
    "militia_sergeant": Look(hair=("ash", "hairgrey", "fog"), hair_style="peaked", moustache=True,
                             hat=("coatdark", "navy", "indigo", "crimson"),
                             top=("coatdark", "navy", "indigo"), top_style="uniform", under="paper", accent="gold",
                             epaulettes="gold", stripe="crimson",
                             legs=("coal", "coatdark", "navy"), shoes=("coal", "soot")),
    # 4-5 star OMON riot trooper: rounded ballistic helmet + tinted blue visor, balaclava, heavy armored flak vest
    "militia_riot": Look(hair=("coal", "soot", "charcoal"), hair_style="riot_helmet",
                         hat=("coal", "charcoal", "steeldark", "neonblue"), balaclava="soot",
                         top=("coal", "graphite", "steeldark"), top_style="tactical", under="coal", accent="steelight",
                         legs=("denimdark", "navy", "denim"), shoes=("coal", "soot")),
    # 5 star detachment commander: crimson-crowned officer peaked cap with dark band & gold cockade, heavy dark greatcoat, gold rank boards
    "militia_commander": Look(hair=("ash", "hairgrey", "fog"), hair_style="peaked", moustache=True,
                              hat=("maroon", "crimson", "coral", "coal"),
                              top=("coal", "graphite", "slate"), top_style="coat", under="crimson", accent="gold",
                              epaulettes="gold", stripe="crimson",
                              legs=("coal", "soot", "charcoal"), shoes=("coal", "soot")),
    # ---- Chapters 4-6: Moscow
    # Station Square boss: grey crew cut, heavy, black zip jacket over a charcoal turtleneck
    "npc_dolgov": Look(hair=("ash", "hairgrey", "fog"), hair_style="short",
                       top=("void", "coal", "soot"), top_style="leather", under="graphite", accent="silver",
                       legs=("coal", "soot", "graphite"), shoes=("void", "coal")),
    # Dolgov's young guy: buzzcut, black tracksuit with white stripes, sunflower seeds
    "npc_vitya": Look(hair=("sepia", "toast", "tan"), hair_style="buzzcut",
                      top=("coal", "soot", "charcoal"), top_style="tracksuit", stripe="white",
                      legs=("coal", "soot", "charcoal"), shoes=("white", "silver")),
    # Dolgov's practical guy: brown leather jacket, grey shirt, a folder under the arm
    "npc_sanya": Look(hair=("hairdark", "hair", "barkmid"), hair_style="short",
                      top=("trunkshadow", "bark", "barkmid"), top_style="leather", under="gunsmoke",
                      legs=("graphite", "gunsmoke", "stone"), shoes=("coal", "soot")),
    # Window 7: tight perm, mustard cardigan, glasses on a chain
    "npc_inna": Look(hair=("umber", "sienna", "cinnamon"), hair_style="perm", glasses=True,
                     top=("golddark", "mustard", "honey"), top_style="cardigan", under="ivory", accent="bone",
                     legs=("graphite", "gunsmoke", "stone"), skirt=True, stockings="skinmid", shoes=("coal", "soot")),
    # hotel desk: blonde bun, burgundy waistcoat over a white blouse
    "npc_lyuda": Look(hair=("golddark", "blonde", "honey"), hair_style="bun",
                      top=("oxblood", "burgundy", "wine"), top_style="vest", under="white", accent="gold",
                      legs=("coal", "soot", "charcoal"), skirt=True, stockings="skinmid", shoes=("coal", "soot"), blush=True),
    # ex-dispatcher: slicked hair, slightly shiny grey blazer, open collar
    "npc_zhenya": Look(hair=("raven", "hairdark", "hair"), hair_style="short",
                       top=("gunsmoke", "steel", "steelight"), top_style="suit", under="slateblue", accent="chrome",
                       legs=("coal", "soot", "graphite"), shoes=("coal", "sepia")),
    # the same blazer, with a knitted sock pulled over his head
    "npc_zhenya_mask": Look(hair=("coal", "soot", "charcoal"), hair_style="beanie",
                            hat=("coal", "soot", "charcoal", "graphite"),
                            top=("gunsmoke", "steel", "steelight"), top_style="suit", under="slateblue", accent="chrome",
                            legs=("coal", "soot", "graphite"), shoes=("coal", "sepia"), balaclava="soot"),
    # branch manager: grey bob, navy skirt suit, purple brooch, glasses
    "npc_galina": Look(hair=("ash", "hairgrey", "silver"), hair_style="bob", glasses=True,
                       top=("abyss", "navy", "indigo"), top_style="suit", under="ivory", accent="violet",
                       legs=("abyss", "navy", "indigo"), skirt=True, stockings="skinmid", shoes=("coal", "soot")),
    # surplus dealer: grey crop, moustache, olive army vest over a telnyashka
    "npc_petya": Look(hair=("ash", "hairgrey", "fog"), hair_style="buzzcut", moustache=True,
                      top=("mossdark", "olive", "khaki"), top_style="vest", under="white", under_b="navy",
                      legs=("mossdark", "olive", "khaki"), shoes=("coal", "soot")),
    # lockup mechanic: beanie, oily blue overalls, vape
    "npc_tolik": Look(hair=("sepia", "toast", "tan"), hair_style="beanie",
                      hat=("maroon", "crimson", "coral", "bone"),
                      top=("denimdark", "denimmid", "periwinkle"), top_style="overalls", under="gunsmoke",
                      legs=("denimdark", "denimmid", "periwinkle"), shoes=("soot", "rubber")),
    # dacha broker: camel suit, pink tie, glasses, muddy dress shoes
    "npc_edik": Look(hair=("hairdark", "hair", "barkmid"), hair_style="pomp", glasses=True,
                     top=("toast", "caramel", "tan"), top_style="suit", under="white", accent="salmon",
                     legs=("toast", "caramel", "tan"), shoes=("umber", "mud")),
    # liquor distributor's men: leather, flat caps
    "thug_liquor": Look(hair=("hairdark", "hair", "barkmid"), hair_style="cap",
                        hat=("soot", "graphite", "gunsmoke", "graphite"),
                        top=("void", "coal", "soot"), top_style="leather", under="maroon",
                        legs=("denimdark", "denimmid", "denimlight"), shoes=("coal", "soot")),
    "thug_liquor_b": Look(hair=("sienna", "auburn", "ginger"), hair_style="short", moustache=True,
                          top=("trunkshadow", "bark", "barkmid"), top_style="leather", under="graphite",
                          legs=("coal", "soot", "charcoal"), shoes=("coal", "soot")),
    # embankment scavengers: hoods up
    "thug_scav": Look(hair=("hairdark", "hair", "barkmid"), hair_style="beanie",
                      hat=("pinedark", "olive", "sage", "olive"),
                      top=("pinedark", "olive", "sage"), top_style="hoodie",
                      legs=("graphite", "gunsmoke", "stone"), shoes=("soot", "rubber")),
    "thug_scav_b": Look(hair=("sepia", "toast", "tan"), hair_style="buzzcut",
                        top=("maroon", "burgundy", "crimson"), top_style="hoodie",
                        legs=("denimdark", "denimmid", "denimlight"), shoes=("white", "silver")),
    # State Bank guards: black uniform, peaked cap, silver badge
    "guard_bank": Look(hair=("hairdark", "hair", "barkmid"), hair_style="peaked",
                       hat=("coal", "raven", "charcoal", "silver"),
                       top=("coal", "raven", "charcoal"), top_style="tactical", under="graphite", accent="silver",
                       legs=("coal", "raven", "charcoal"), shoes=("coal", "soot")),
    # rival crew (Slava's loaders, the north-district boys)
    "thug_loader": Look(hair=("hairdark", "hair", "barkmid"), hair_style="buzzcut",
                        top=("denimdark", "denimmid", "periwinkle"), top_style="overalls", under="white",
                        legs=("denimdark", "denimmid", "periwinkle"), shoes=("coal", "soot")),
    "npc_slava": Look(hair=("ash", "hairgrey", "fog"), hair_style="bald", moustache=True,
                      top=("trunkshadow", "bark", "barkmid"), top_style="vest", under="bone", accent="gold",
                      necklace="gold", legs=("coal", "soot", "charcoal"), shoes=("coal", "soot")),
    "npc_roza": Look(hair=("hairgrey", "hairwhite", "white"), hair_style="scarf",
                     hat=("linen", "bone", "white", "coral"),
                     top=("bone", "ivory", "white"), top_style="dress", under="white",
                     legs=("graphite", "gunsmoke", "stone"), skirt=True, stockings="claydull",
                     apron=("linen", "biscuit"), shoes=("soot", "rubber"), blush=True),
    # ---- side missions (Rîbniţa)
    # roulette whale: loud check shirt, gold chain, slicked grey
    "npc_borislav": Look(hair=("ash", "hairgrey", "fog"), hair_style="short", moustache=True,
                         top=("oxblood", "plaidred", "salmon"), top_style="shirt", under="white", accent="gold",
                         necklace="gold", legs=("denimdark", "denimmid", "denimlight"), shoes=("coal", "sepia")),
    # rec-league forward: tall, ponytail, grey sweatpants, worn sneakers
    "npc_katya": Look(hair=("hairdark", "hair", "barkmid"), hair_style="ponytail",
                      top=("navy", "indigo", "denimmid"), top_style="tank", under="white",
                      legs=("graphite", "gunsmoke", "stone"), shoes=("white", "silver")),
    # ---- Instagram Notes (Como Tap / the clinic picket)
    # Vivian: dark red shag with a heavy fringe, very pale, black slip dress, sheer black stockings, choker
    "enc_vivian": Look(hair=("blood", "oxblood", "crimson"), hair_style="shag",
                       skin=("skin", "skinfair", "skinpale"),
                       top=("void", "coal", "soot"), top_style="dress", under="coal",
                       necklace="coal", earring="silver", nose_ring="silver",
                       legs=("void", "coal", "soot"), skirt=True, stockings="raven", shoes=("void", "coal")),
    # her friends: the same bangs, every one. dyed shags, black clothes, piercings
    "enc_alt_a": Look(hair=("coal", "raven", "charcoal"), hair_style="shag",
                      skin=("skin", "skinfair", "skinpale"),
                      top=("void", "coal", "soot"), top_style="tank", under="coal", necklace="silver",
                      nose_ring="silver", legs=("void", "coal", "soot"), shoes=("void", "coal")),
    "enc_alt_b": Look(hair=("indigo", "violet", "lavender"), hair_style="shag",
                      top=("void", "coal", "soot"), top_style="leather", under="graphite", earring="silver",
                      legs=("void", "coal", "soot"), skirt=True, stockings="coal", shoes=("void", "coal")),
    "enc_alt_c": Look(hair=("platinum", "bleached", "white"), hair_style="shag",
                      skin=("skin", "skinfair", "skinpale"),
                      top=("void", "coal", "soot"), top_style="hoodie", nose_ring="silver",
                      legs=("graphite", "gunsmoke", "stone"), shoes=("void", "coal")),
    "enc_alt_d": Look(hair=("aubergine", "fuchsia", "neonpink"), hair_style="shag",
                      top=("void", "coal", "soot"), top_style="shirt", under="coal", stripes="graphite",
                      earring="silver", legs=("void", "coal", "soot"), shoes=("void", "coal")),
    "enc_alt_e": Look(hair=("emerald", "seagreen", "mint"), hair_style="shag",
                      skin=("skinshadow", "skinmid", "skinwarm"),
                      top=("void", "coal", "soot"), top_style="dress", under="coal", necklace="silver",
                      legs=("void", "coal", "soot"), skirt=True, stockings="raven", shoes=("void", "coal")),
    "enc_alt_f": Look(hair=("navy", "neonblue", "skymid"), hair_style="shag",
                      top=("void", "coal", "soot"), top_style="leather", under="coal", nose_ring="silver",
                      legs=("void", "coal", "soot"), shoes=("void", "coal")),
    "enc_alt_g": Look(hair=("sienna", "burntorange", "apricot"), hair_style="shag",
                      skin=("skin", "skinfair", "skinpale"),
                      top=("void", "coal", "soot"), top_style="turtleneck", earring="silver",
                      legs=("void", "coal", "soot"), skirt=True, stockings="coal", shoes=("void", "coal")),
    # the picket: windbreaker-and-glasses leader, then the regulars in winter coats
    "enc_protest_leader": Look(hair=("umber", "bark", "barkmid"), hair_style="short", beard=True, glasses=True,
                               top=("navy", "teal", "turquoise"), top_style="jacket", under="bone",
                               legs=("khaki", "sand", "biscuit"), shoes=("sepia", "umber")),
    "enc_protest_a": Look(hair=("hairgrey", "ash", "fog"), hair_style="ushanka",
                          hat=("trunkshadow", "bark", "barkmid", "wool"), moustache=True,
                          top=("trunkshadow", "bark", "barkmid"), top_style="coat", under="wool",
                          legs=("coal", "soot", "charcoal"), shoes=("coal", "soot")),
    "enc_protest_b": Look(hair=("hairgrey", "hairwhite", "white"), hair_style="scarf",
                          hat=("oxblood", "maroon", "plaidred", "bone"),
                          top=("mossdark", "olive", "sage"), top_style="coat", under="bone",
                          legs=("graphite", "gunsmoke", "stone"), skirt=True, stockings="claydull",
                          shoes=("soot", "rubber"), blush=True),
    "enc_protest_c": Look(hair=("hairdark", "hair", "barkmid"), hair_style="beanie",
                          hat=("navy", "indigo", "denimmid", "white"),
                          top=("coal", "soot", "charcoal"), top_style="parka", under="crimson",
                          legs=("denimdark", "denimmid", "denimlight"), shoes=("coal", "soot")),
    "enc_protest_d": Look(hair=("toast", "blonde", "cream"), hair_style="bun", glasses=True,
                          top=("wine", "burgundy", "maroon"), top_style="coat", under="cream",
                          legs=("coal", "soot", "charcoal"), skirt=True, stockings="coal", shoes=("coal", "soot")),
    "enc_protest_e": Look(hair=("ash", "hairgrey", "fog"), hair_style="cap",
                          hat=("cinder", "warmgrey", "putty", "warmgrey"), beard=True,
                          top=("khaki", "sand", "biscuit"), top_style="parka", under="graphite",
                          legs=("coal", "soot", "charcoal"), shoes=("sepia", "umber")),
    "enc_protest_f": Look(hair=("sienna", "auburn", "ginger"), hair_style="beanie",
                          hat=("oxblood", "crimson", "salmon", "white"),
                          top=("slate", "storm", "steel"), top_style="coat", under="crimson",
                          legs=("denimdark", "denimmid", "denimlight"), shoes=("coal", "soot")),
    "enc_protest_g": Look(hair=("hairgrey", "ash", "fog"), hair_style="ushanka",
                          hat=("coal", "soot", "charcoal", "hairgrey"), glasses=True,
                          top=("pinedark", "pine", "pinelight"), top_style="furcoat", under="bone",
                          legs=("coal", "soot", "charcoal"), shoes=("coal", "soot")),
    # ---- Aquarium Exhibit 7: Dniester Fish People (armed Adidas-tracksuit carp & catfish)
    "npc_fishman": Look(fish_head="carp",
                        skin=("mossdark", "moss", "sage"),
                        hair=("pinedark", "emerald", "leafmid"),
                        top=("coal", "soot", "charcoal"), top_style="tracksuit", stripe="silver",
                        legs=("coal", "soot", "charcoal"), shoes=("coal", "rubber")),
    "npc_fishman_b": Look(fish_head="catfish",
                          skin=("deepwater", "harbor", "seafoam"),
                          hair=("navy", "lagoon", "turquoise"),
                          top=("oxblood", "maroon", "brickmid"), top_style="tracksuit", stripe="bone",
                          legs=("oxblood", "maroon", "brickmid"), shoes=("coal", "rubber")),
    # ---- Manhunt Hunter: Piggy (scary severed pig head + bloody butcher apron costume)
    "piggy": Look(pig_head=True,
                  bloody_butcher=True,
                  skin=("lips", "blush", "pinklight"),
                  hair=("oxblood", "blood", "crimson"),
                  top=("coal", "soot", "charcoal"), top_style="shirt", under="oxblood",
                  apron=("linen", "putty"),
                  legs=("coal", "soot", "charcoal"), shoes=("coal", "rubber")),
}


def generate() -> list[tuple[str, Canvas]]:
    out = []
    for cid, lk in LOOKS.items():
        cv = sheet_for(lk)
        write_character(cv, cid, FW, FH, FRAMES)
        out.append((cid, cv))
    return out


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/characters.png")
    sheet(items, out, scale=4, cols=3)
    print(f"wrote {len(items)} -> {out}")
