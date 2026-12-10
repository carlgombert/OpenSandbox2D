"""Story buildings (docs/story.md): casino, administration, depot, chapel, hut, customs post.

Built on buildings.build() so facades, windows and roofs share one look, then
dressed per building. The casino's rooftop letters and blade sign also get an
emissive overlay prop (`*_glow`) placed on top of the building at night.

Run:  python3 buildings_civic.py [preview.png]
"""
from __future__ import annotations

import math
import random

from buildings import Door, Sign, Spec, T, build, facade_height
from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, vnoise, write_prop
from shapes import box, cylinder, text, text_center, text_width, window

OUT: list[tuple[str, Canvas]] = []

CREAM = RAMPS["plaster_cream"]
GOLD = ["brassdark", "golddark", "brass", "gold", "honey", "cream"]
WOODWALL = ["trunkshadow", "bark", "barkmid", "wood", "woodmid", "woodlight", "plank"]


def save_building(cv: Canvas, bid: str, d: int, fh: int, cast: int | None = None, **extra) -> None:
    W, H = cv.w, cv.h
    write_prop(cv, bid, anchor=(0, H), hitbox=(0, H - d * T, W, d * T), subdir="buildings",
               building=True, castHeight=cast or int(fh * 0.55), shadow={"mode": "none"}, **extra)
    OUT.append((bid, cv))


def save_overlay(cv: Canvas, pid: str, hours=(18, 6), lights=None) -> None:
    """A full-size transparent layer drawn over a building (signs that glow at night)."""
    extra = {"emissive": True, "emissiveHours": list(hours)}
    if lights:
        extra["lights"] = lights
    # anchored 1px below the sprite: placed 1px below the building's anchor it lines up exactly
    # but sorts after it, so the glow always draws on top
    write_prop(cv, pid, anchor=(0, cv.h + 1), hitbox=None, subdir="buildings", shadow={"mode": "none"}, **extra)
    OUT.append((pid, cv))


def lift(cv: Canvas, extra: int) -> Canvas:
    """Grow the canvas upward by `extra` px (for domes / rooftop signs above the roof)."""
    out = Canvas(cv.w, cv.h + extra)
    out.blit(cv, 0, extra)
    return out


def bulbs_row(cv: Canvas, x0: int, x1: int, y: int, lit: bool, step: int = 3, phase: int = 0) -> None:
    for x in range(x0, x1, step):
        on = ((x - x0) // step + phase) % 2 == 0
        if lit:
            cv.set(x, y, "cream" if on else "lamplight")
        else:
            cv.set(x, y, "honey" if on else "amber")


# ======================================================================== casino (SHELVED)
# A stand-alone grand casino with a rooftop sign and a night-glow overlay. Not generated or placed:
# the casino is the existing bar. Call casino() from generate() to bring it back.
CASINO = Spec("bld_casino", w=15, d=5, floors=3, wall="plaster", wall_ramp=CREAM, trim="ivory", roof="pitched",
              roof_ramp=RAMPS["roof_green"], columns=1,
              ground_h=40, floor_h=24, bay=24, win_w=12, win_h=15, arched=True, lit_share=0.7,
              doors=[Door(7, "shop", canopy=False, lamp=False)], seed=41, roof_props=False, grime=0.25,
              windows_ground=True)
SIGN_EXTRA = 26  # px of rooftop sign above the roof


def casino_sign(cv: Canvas, W: int, fy: int, lit: bool) -> None:
    """Rooftop letters on a steel truss + bulb frame. fy = facade top in cv coords."""
    word = "CASINO"
    sc = 3
    tw = text_width(word, sc)
    x0 = W // 2 - tw // 2
    top = fy - SIGN_EXTRA + 2
    if not lit:
        # truss legs down to the roof front edge
        for lx in range(x0 - 4, x0 + tw + 6, 12):
            cv.vline(lx, top + 10, fy - top - 8, "steeldark")
            cv.vline(lx + 1, top + 10, fy - top - 8, "lead")
        for y in range(top + 12, fy - 2, 5):
            cv.line(x0 - 4, y, x0 + tw + 4, y, "irondark") if (y // 5) % 2 else None
        # backing board
        cv.rect(x0 - 6, top, tw + 12, 20, "soot")
        cv.hline(x0 - 6, top, tw + 12, "graphite")
        cv.hline(x0 - 6, top + 19, tw + 12, "coal")
    # letters: drop shadow, body, lit upper edge
    face = "cream" if lit else "golddark"
    body = "lamplight" if lit else "brass"
    text(cv, x0 + 1, top + 3, word, "brassdark" if not lit else "amber", scale=sc)
    text(cv, x0, top + 2, word, body, scale=sc)
    for x in range(x0, x0 + tw):
        for y in range(top + 2, top + 2 + 5 * sc):
            if cv.get(x, y) == body and cv.get(x, y - 1) not in (body, face):
                cv.set(x, y, face)
    # bulb frame
    bulbs_row(cv, x0 - 5, x0 + tw + 6, top + 1 - 0, lit, phase=0)
    bulbs_row(cv, x0 - 5, x0 + tw + 6, top + 18, lit, phase=1)
    for y in range(top + 1, top + 19, 3):
        cv.set(x0 - 5, y, "cream" if lit else "amber")
        cv.set(x0 + tw + 5, y, "lamplight" if lit else "honey")


def casino_blade(cv: Canvas, x: int, y0: int, lit: bool, word: str = "BARBU") -> None:
    """Vertical neon blade sign: the house name stacked letter by letter."""
    h = len(word) * 7 + 5
    if not lit:
        cv.rect(x, y0, 9, h, "void")
        cv.frame(x, y0, 9, h, "golddark")
        cv.vline(x, y0, h, "gold")
        # brackets to the wall
        cv.hline(x - 3, y0 + 4, 3, "iron"); cv.hline(x - 3, y0 + h - 5, 3, "iron")
    for i, ch in enumerate(word):
        text(cv, x + 3, y0 + 3 + i * 7, ch, "pinklight" if lit else "magenta")
        if lit:
            for yy in range(5):
                for xx in range(3):
                    if cv.get(x + 3 + xx, y0 + 3 + i * 7 + yy) == "pinklight" and (xx + yy) % 3 == 0:
                        cv.set(x + 3 + xx, y0 + 3 + i * 7 + yy, "white")
    if lit:
        cv.frame(x, y0, 9, h, "neonpink")


def casino(blade: str = "BARBU") -> None:
    """The grand casino; Moscow builds it with its own blade sign (buildings_moscow.py)."""
    s = CASINO
    base, fh = build(s)
    W = base.w
    cv = lift(base, SIGN_EXTRA)
    fy = s.d * T + SIGN_EXTRA
    gy0 = fy + fh - s.ground_h
    cx = W // 2
    rng = random.Random(41)

    # rusticated maroon ground floor: banded stone with deep joints
    rr = ["oxblood", "burgundy", "maroon", "brickmid", "terracotta"]
    for y in range(gy0, fy + fh - 4):
        for x in range(W):
            band = (y - gy0) % 6
            v = 2.6 + (vnoise(x / 7, y / 5, 41) - 0.5) * 0.9 + (0.8 if band == 1 else 0)
            if band == 0:
                v = 0.4
            cv.set(x, y, rstep(rr, v))
    cv.hline(0, gy0, W, "ivory"); cv.hline(0, gy0 + 1, W, "bone"); cv.hline(0, gy0 + 2, W, "putty")

    # tall arched ground-floor windows, warm light, gold frames
    for wx in (14, 46, 78, 146, 178, 210):
        for y in range(gy0 + 10, fy + fh - 10):
            for x in range(wx - 6, wx + 7):
                v = 4.2 - (y - gy0 - 10) * 0.08 + (bayer(x, y) - 0.5) * 0.8
                cv.set(x, y, rstep(RAMPS["glass_warm"], v))
        for x in range(wx - 7, wx + 8):
            dx = (x - wx) / 7.5
            hh = int(round(4 * math.sqrt(max(0.0, 1 - dx * dx))))
            for k in range(hh):
                cv.set(x, gy0 + 10 - k, rstep(RAMPS["glass_warm"], 5))
            cv.set(x, gy0 + 9 - hh, "gold")
        cv.vline(wx - 7, gy0 + 10, fh - s.ground_h + 20 - 20, "gold")
        for y in range(gy0 + 10, fy + fh - 10):
            cv.set(wx - 7, y, "gold"); cv.set(wx + 7, y, "golddark"); cv.set(wx, y, "brassdark")
        cv.hline(wx - 8, fy + fh - 10, 17, "bone"); cv.hline(wx - 7, fy + fh - 9, 15, "putty")
        # a silhouette at the tables inside
        if rng.random() < 0.6:
            px = wx + rng.choice((-3, 2))
            cv.rect(px, fy + fh - 17, 3, 6, "sepia"); cv.rect(px, fy + fh - 20, 3, 3, "toast")

    # portico: four columns with gold capitals around a recessed arched entrance
    cv.rect(cx - 38, gy0 - 4, 76, fh - (gy0 - fy) + 0, "maroon") if False else None
    for x in range(cx - 22, cx + 23):
        for y in range(gy0 - 2, fy + fh - 4):
            cv.set(x, y, rstep(rr, 1.2 + (bayer(x, y) < 0.3)))
    # entrance arch with glass doors and warm light spilling
    for x in range(cx - 13, cx + 14):
        dx = (x - cx) / 13.5
        top = gy0 + 4 + int(round(8 * (1 - math.sqrt(max(0.0, 1 - dx * dx)))))
        for y in range(top, fy + fh - 4):
            cv.set(x, y, rstep(RAMPS["glass_warm"], 5.5 - (y - top) * 0.07 + (bayer(x, y) - 0.5)))
        cv.set(x, top - 1, "gold"); cv.set(x, top - 2, "golddark")
    for y in range(gy0 + 12, fy + fh - 4):
        cv.set(cx, y, "brassdark"); cv.set(cx - 7, y, "gold"); cv.set(cx + 7, y, "golddark")
    cv.rect(cx - 2, gy0 + 7, 5, 4, "gold"); cv.set(cx, gy0 + 8, "cream")  # keystone
    for colx in (cx - 34, cx - 20, cx + 19, cx + 33):
        for y in range(gy0 - 6, fy + fh - 4):
            for k, c in enumerate(("bone", "ivory", "limewash", "plaster", "stucco", "putty")):
                cv.set(colx - 2 + k, y, c)
        for k in range(3):
            cv.hline(colx - 4, gy0 - 8 + k, 10, ("gold", "honey", "golddark")[k])
        cv.hline(colx - 3, fy + fh - 6, 8, "putty"); cv.hline(colx - 3, fy + fh - 5, 8, "stucco")

    # marquee canopy across the portico, bulbs on its lip
    my = gy0 - 14
    cv.rect(cx - 44, my, 88, 4, "gold"); cv.hline(cx - 44, my, 88, "cream"); cv.hline(cx - 44, my + 1, 88, "honey")
    cv.rect(cx - 44, my + 4, 88, 7, "oxblood")
    cv.hline(cx - 44, my + 4, 88, "maroon")
    text_center(cv, cx, my + 5, "OPEN ALL NIGHT", "honey")
    cv.hline(cx - 44, my + 11, 88, "golddark")
    bulbs_row(cv, cx - 43, cx + 44, my + 12, lit=False)
    for x in range(cx - 42, cx + 43):
        for k in (13, 14):
            c = cv.get(x, my + k)
            if c and bayer(x, k) < 0.6:
                cv.set(x, my + k, darker(c))

    # red carpet down the steps
    for y in range(fy + fh - 4, fy + fh):
        for x in range(cx - 8, cx + 9):
            cv.set(x, y, "crimson" if y < fy + fh - 1 else "maroon")
        cv.set(cx - 9, y, "gold"); cv.set(cx + 9, y, "golddark")

    # gilded cornice + balustrade on the parapet
    for x in range(W):
        cv.set(x, fy, "cream"); cv.set(x, fy + 1, "honey"); cv.set(x, fy + 2, "gold")
        cv.set(x, fy + 3, "golddark")
    for x in range(4, W - 4, 4):
        cv.rect(x, fy - 6, 2, 6, "limewash"); cv.vline(x + 1, fy - 6, 6, "putty")
    cv.hline(2, fy - 7, W - 4, "ivory"); cv.hline(2, fy - 8, W - 4, "limewash")

    # upper-floor balconettes with gold railings under the arched windows
    for fl in (1, 2):
        top = gy0 - fl * s.floor_h
        for b in range(W // s.bay):
            bx = int(b * s.bay + s.bay / 2)
            if abs(bx - cx) < 56:
                continue
            cv.hline(bx - 8, top + 20, 17, "bone"); cv.hline(bx - 8, top + 21, 17, "putty")
            for x in range(bx - 7, bx + 9, 2):
                cv.vline(x, top + 16, 4, "gold")
            cv.hline(bx - 8, top + 16, 17, "honey")

    # tall central window over the marquee: two storeys of warm light in a gold frame
    wt, wb = fy + 9, gy0 - 16
    for x in range(cx - 11, cx + 12):
        dx = (x - cx) / 11.5
        top = wt + int(round(6 * (1 - math.sqrt(max(0.0, 1 - dx * dx)))))
        for y in range(top, wb):
            cv.set(x, y, rstep(RAMPS["glass_warm"], 5.2 - (y - wt) * 0.05 + (bayer(x, y) - 0.5)))
        cv.set(x, top - 1, "gold"); cv.set(x, top - 2, "golddark")
    for y in range(wt + 4, wb):
        cv.set(cx - 12, y, "gold"); cv.set(cx + 12, y, "golddark")
        cv.set(cx, y, "brassdark")
    for y in range(wt + 10, wb, 9):
        cv.hline(cx - 11, y, 23, "brassdark")
    # chandelier glimpsed through the glass
    cv.hline(cx - 5, wt + 14, 11, "cream"); cv.hline(cx - 4, wt + 15, 9, "honey")
    for x in range(cx - 4, cx + 5, 2):
        cv.set(x, wt + 16, "white")
    cv.hline(cx - 12, wb, 25, "bone"); cv.hline(cx - 12, wb + 1, 25, "putty")
    casino_sign(cv, W, fy, lit=False)
    casino_blade(cv, W - 26, gy0 - 52, lit=False, word=blade)
    # lights for the night: windows + marquee + sign glow
    H = cv.h
    lights = [
        {"offset": [cx, -(H - (my + 12))], "radius": 80, "color": [1.0, 0.78, 0.45], "intensity": 1.2,
         "nightOnly": True, "flicker": {"amp": 0.04, "speed": 3.0}},
        {"offset": [cx, -(H - (fy - 14))], "radius": 90, "color": [1.0, 0.85, 0.5], "intensity": 0.9,
         "nightOnly": True},
        {"offset": [W - 22, -(H - (gy0 - 34))], "radius": 50, "color": [1.0, 0.35, 0.75], "intensity": 0.9,
         "nightOnly": True, "flicker": {"amp": 0.08, "speed": 5.0}},
    ]
    save_building(cv, s.id, s.d, fh, cast=int(fh * 0.6), lights=lights)

    glow = Canvas(cv.w, cv.h)
    casino_sign(glow, W, fy, lit=True)
    casino_blade(glow, W - 26, gy0 - 52, lit=True, word=blade)
    bulbs_row(glow, cx - 43, cx + 44, my + 12, lit=True)
    text_center(glow, cx, my + 5, "OPEN ALL NIGHT", "cream")
    save_overlay(glow, "bld_casino_glow")


# ======================================================================== administration
ADMIN = Spec("bld_admin", w=16, d=4, floors=3, wall="panel", wall_ramp=RAMPS["warmconcrete"], trim="bone",
             roof="flat", ground_h=36, floor_h=30, bay=16, win_w=10, win_h=16,
             doors=[Door(8, "double", canopy=False, lamp=False)], seed=42, balconies=0.0, grime=0.35,
             windows_ground=True)


def admin() -> None:
    s = ADMIN
    cv, fh = build(s)
    W = cv.w
    fy = s.d * T
    gy0 = fy + fh - s.ground_h
    cx = s.doors[0].col * T + T // 2
    # vertical concrete fins between the window bays (modernist rhythm)
    for x in range(0, W, s.bay):
        if abs(x - cx) < 30:
            continue
        for y in range(fy + 6, fy + fh - 4):
            cv.set(x, y, "plaster"); cv.set(x + 1, y, "stucco")
            if x + 2 < W:
                cv.set(x + 2, y, darker(cv.get(x + 2, y)))
    # projecting central risalit: clad in pale travertine
    trav = ["mortardark", "grout", "putty", "stucco", "plaster", "limewash"]
    for y in range(fy + 6, fy + fh - 4):
        for x in range(cx - 28, cx + 28):
            slab = ((y - fy) // 8 + (x - cx + 28) // 14) % 2
            v = 3.6 + slab * 0.5 + (hash2(x // 3, y // 2, 42) - 0.5) * 0.7
            if (y - fy) % 8 == 0 or (x - cx + 28) % 14 == 0:
                v = 1.5
            cv.set(x, y, rstep(trav, v))
    cv.vline(cx - 29, fy + 6, fh - 10, "limewash"); cv.vline(cx + 28, fy + 6, fh - 10, "mortardark")
    # tall stair-hall window strip over the door
    for y in range(fy + 34, gy0 - 2):
        for x in range(cx - 10, cx + 11):
            cv.set(x, y, rstep(RAMPS["glass"], 4.6 - (y - fy) * 0.03 + ((x + y) % 11 == 3) * 1.5))
    for x in range(cx - 10, cx + 11, 5):
        cv.vline(x, fy + 34, gy0 - fy - 36, "bone")
    for y in range(fy + 34, gy0 - 2, 8):
        cv.hline(cx - 10, y, 21, "bone")
    # crest: wreath of wheat around a sun rising over a river, red ribbon
    ex, ey = cx, fy + 20
    cv.ellipse(ex, ey, 11, 11, "golddark")
    cv.ellipse(ex, ey, 10, 10, "gold")
    cv.ellipse(ex, ey, 8, 8, "skymid")
    for y in range(ey, ey + 8):
        for x in range(ex - 8, ex + 9):
            if (x - ex) ** 2 + (y - ey) ** 2 <= 64:
                cv.set(x, y, "jade" if y > ey + 3 else ("waterlight" if (x + y) % 4 else "river"))
    cv.ellipse(ex, ey + 1, 4, 4, None)
    for x in range(ex - 4, ex + 5):
        for y in range(ey - 4, ey + 1):
            if (x - ex) ** 2 + (y - ey) ** 2 <= 16:
                cv.set(x, y, "signalyellow" if y < ey - 1 else "honey")
    for a in range(0, 360, 30):
        r = math.radians(a)
        cv.set(int(ex + math.cos(r) * 10.5), int(ey + math.sin(r) * 10.5), "honey")
    cv.hline(ex - 8, ey + 10, 17, "crimson"); cv.hline(ex - 6, ey + 11, 13, "signalred")
    cv.set(ex - 9, ey + 11, "crimson"); cv.set(ex + 9, ey + 11, "crimson")
    # gilt letters on the parapet band
    cv.rect(cx - 36, fy + 6, 72, 8, "graphite")
    cv.hline(cx - 36, fy + 6, 72, "gunsmoke")
    text_center(cv, cx, fy + 7, "ADMINISTRATION", "gold", shadow="brassdark")
    # entrance: deep canopy slab on two pilotis, glass wall behind
    cy = gy0 + 4
    cv.rect(cx - 26, cy, 52, 4, "fog"); cv.hline(cx - 26, cy, 52, "silver"); cv.hline(cx - 26, cy + 4, 52, "concrete")
    for k in range(1, 4):
        for x in range(cx - 25, cx + 26):
            c = cv.get(x, cy + 4 + k)
            if c and bayer(x, k) < 1 - k * 0.28:
                cv.set(x, cy + 4 + k, darker(c))
    for px in (cx - 22, cx + 20):
        cv.rect(px, cy + 4, 3, fy + fh - 4 - cy - 4, "silver")
        cv.vline(px, cy + 4, fy + fh - 4 - cy - 4, "white"); cv.vline(px + 2, cy + 4, fy + fh - 4 - cy - 4, "concrete")
    # wide granite steps
    for k in range(4):
        y = fy + fh - 4 + k
        cv.hline(cx - 30 + k, y, 60 - 2 * k, ("stonelight", "stone", "coolgrey", "gunsmoke")[k])
    # notice by the door
    cv.rect(cx + 10, gy0 + 14, 7, 9, "paper"); cv.frame(cx + 10, gy0 + 14, 7, 9, "brassdark")
    for yy in (16, 18, 20):
        cv.hline(cx + 11, gy0 + yy, 5, "ash")
    # roof: flagpole stub + lift motor room handled by build(); add a weathervane mast
    save_building(cv, s.id, s.d, fh)


# ======================================================================== depot
DEPOT = Spec("bld_depot", w=14, d=5, floors=1, wall="brick", roof="pitched", roof_ramp=RAMPS["roof_tin"],
             ground_h=58, doors=[Door(12, "metal", canopy=True, lamp=True, label="LP")],
             windows_ground=False, seed=43, grime=0.8)


def depot() -> None:
    s = DEPOT
    cv, fh = build(s)
    W = cv.w
    fy = s.d * T
    base = fy + fh - 4
    # two tall arched engine bays
    for i, bx in enumerate((40, 104)):
        bw = 44
        x0 = bx - bw // 2
        top = base - 46
        for x in range(x0 - 3, x0 + bw + 3):
            dx = (x - bx) / (bw / 2 + 3)
            arch = int(round(9 * (1 - math.sqrt(max(0.0, 1 - dx * dx)))))
            for y in range(top - 3 + arch, top + arch):
                cv.set(x, y, "brickpale" if (x // 3) % 2 == 0 else "bricklight")
        for x in range(x0, x0 + bw):
            dx = (x - bx) / (bw / 2)
            arch = int(round(9 * (1 - math.sqrt(max(0.0, 1 - dx * dx)))))
            for y in range(top + arch, base):
                cv.set(x, y, "coal" if bayer(x, y) < 0.8 else "soot")
        if i == 0:
            # the 6:40 itself, nose out of the shed: cream and red, round headlamp
            lx0, lx1 = bx - 16, bx + 16
            for y in range(top + 10, base - 2):
                for x in range(lx0, lx1):
                    u = (x - bx) / 16
                    band = "cream" if y < top + 24 else ("crimson" if y < base - 9 else "oxblood")
                    c = band
                    if u < -0.7:
                        c = lighter(band)
                    elif u > 0.7:
                        c = darker(band)
                    cv.set(x, y, c)
            for x in range(lx0 + 2, lx1 - 2):
                for y in range(top + 6, top + 10):
                    cv.set(x, y, "crimson" if y > top + 7 else "maroon")
            # windscreen
            for x in range(lx0 + 4, lx1 - 4):
                if x in (bx - 1, bx, bx + 1):
                    continue
                for y in range(top + 13, top + 21):
                    cv.set(x, y, rstep(RAMPS["glass"], 3.5 + ((x + y) % 7 == 1) * 2))
            cv.ellipse(bx, top + 28, 3.5, 3.5, "brassdark")
            cv.ellipse(bx, top + 28, 2.5, 2.5, "cream")
            cv.set(bx - 1, top + 27, "white")
            cv.hline(lx0 + 3, base - 6, lx1 - lx0 - 6, "gold")
            text_center(cv, bx, top + 31, "640", "cream")
            cv.rect(lx0 - 2, base - 3, lx1 - lx0 + 4, 2, "irondark")
            for x in range(lx0, lx1, 5):
                cv.set(x, base - 2, "steel")
        else:
            # closed bay: plank doors, one leaf ajar
            for x in range(x0, x0 + bw):
                dx = (x - bx) / (bw / 2)
                arch = int(round(9 * (1 - math.sqrt(max(0.0, 1 - dx * dx)))))
                if x > bx + 6 or x < bx - 1:
                    for y in range(top + arch, base):
                        v = 3.0 + (0.8 if x % 5 == 0 else 0) - (0.9 if x % 5 == 4 else 0)
                        cv.set(x, y, rstep(["slategreen", "oxidized", "verdigris", "sage", "lichen"], v - (y > base - 8) * 0.7))
            for y in (top + 18, base - 12):
                cv.hline(x0, y, bw, "thicket")
            cv.line(x0 + 2, top + 18, bx - 3, base - 12, "thicket")
            cv.line(bx + 8, top + 18, x0 + bw - 2, base - 12, "thicket")
        # rails running out of the bay onto the apron
        for rx in (bx - 9, bx + 8):
            cv.vline(rx, base - 1, 5, "steel")
    # name plate + round clock between the bays
    cv.rect(58, fy + 10, 28, 9, "navy"); cv.frame(57, fy + 9, 30, 11, "ivory")
    text_center(cv, 72, fy + 12, "DEPOT 2", "ivory")
    cv.ellipse(72, fy + 30, 6, 6, "graphite"); cv.ellipse(72, fy + 30, 5, 5, "bone")
    cv.vline(72, fy + 26, 4, "ink"); cv.hline(72, fy + 30, 3, "ink")
    # lost property sign over the side door
    cv.rect(178, fy + 18, 40, 9, "signalyellow"); cv.frame(177, fy + 17, 42, 11, "soot")
    text_center(cv, 198, fy + 20, "LOST", "soot")
    cv.rect(178, fy + 28, 40, 8, "signalyellow"); cv.frame(177, fy + 27, 42, 10, "soot")
    text_center(cv, 198, fy + 29, "PROPERTY", "soot")
    save_building(cv, s.id, s.d, fh)


# ======================================================================== chapel
CHAPEL = Spec("bld_chapel", w=7, d=3, floors=1, wall="plaster", wall_ramp=["sepia", "putty", "stucco", "plaster",
                                                                             "limewash", "ivory", "white"],
              roof="pitched", roof_ramp=RAMPS["roof_green"], ground_h=44, trim="ivory",
              doors=[Door(3, "double", canopy=False, lamp=False)], windows_ground=False, seed=44, grime=0.3,
              roof_props=False)
DOME_EXTRA = 54


def chapel() -> None:
    s = CHAPEL
    base_cv, fh = build(s)
    W = base_cv.w
    cv = lift(base_cv, DOME_EXTRA)
    fy = s.d * T + DOME_EXTRA
    cx = W // 2
    # arched door surround with an icon above
    dy = fy + fh - 4 - 22
    for x in range(cx - 9, cx + 10):
        dx = (x - cx) / 9.5
        hh = int(round(6 * math.sqrt(max(0.0, 1 - dx * dx))))
        for k in range(hh):
            cv.set(x, dy - 1 - k, "trunkshadow")
        cv.set(x, dy - 1 - hh, "sky")
        cv.set(x, dy - 2 - hh, "skydeep")
    cv.rect(cx - 3, dy - 19, 7, 8, "gold"); cv.rect(cx - 2, dy - 18, 5, 6, "sepia")
    cv.rect(cx - 1, dy - 17, 3, 3, "skin"); cv.set(cx, dy - 16, "umber")
    cv.hline(cx - 1, dy - 14, 3, "crimson")
    # narrow arched windows either side
    for wx in (cx - 30, cx + 30):
        window(cv, wx - 4, fy + 14, 8, 16, frame="ivory", seed=wx, mullion=False, sill=None)
        for x in range(wx - 4, wx + 5):
            dx = (x - wx) / 4.5
            cv.set(x, fy + 13 - int(round(3 * math.sqrt(max(0.0, 1 - dx * dx)))), "skydeep")
    # drum + onion dome + cross rising from the ridge
    ridge = DOME_EXTRA + int(s.d * T * 0.36)
    drum_top = ridge - 26
    for y in range(drum_top, ridge + 4):
        for x in range(cx - 9, cx + 10):
            u = (x - cx) / 9
            v = 5.5 - u * 2.2 - (1 if u > 0.6 else 0)
            cv.set(x, y, rstep(["putty", "stucco", "plaster", "limewash", "ivory", "white", "white"], v))
    cv.rect(cx - 1, drum_top + 8, 3, 9, "skydeep"); cv.set(cx, drum_top + 7, "skydeep")
    cv.vline(cx + 1, drum_top + 8, 9, "night")
    cv.hline(cx - 2, drum_top + 17, 5, "putty")
    cv.hline(cx - 9, drum_top + 2, 19, "ivory"); cv.hline(cx - 9, drum_top + 3, 19, "putty")
    # onion: widest a third of the way up, pointed top
    dome_base = drum_top + 1
    blue = ["navy", "indigo", "denimmid", "neonblue", "skymid", "sky"]
    for y in range(dome_base - 28, dome_base + 1):
        t = (dome_base - y) / 28          # 0 at base .. 1 at tip
        hw = 15 * math.sin(math.pi * min(1.0, t * 1.35 + 0.12)) * (1 - t) ** 0.5 + 0.6
        for x in range(int(cx - hw - 1), int(cx + hw + 2)):
            u = (x + 0.5 - cx) / max(0.8, hw)
            if abs(u) > 1:
                continue
            nz = math.sqrt(max(0.0, 1 - u * u))
            lam = -u * 0.65 + nz * 0.7 + (0.3 - t * 0.3)
            cv.set(x, y, rstep(blue, 1 + lam * 3.6 + (bayer(x, y) - 0.5) * 0.6))
    # gold stars on the dome
    for (sx, sy) in ((-5, -8), (2, -12), (6, -5), (-2, -4), (-7, -14), (4, -17), (-1, -19)):
        cv.set(cx + sx, dome_base + sy, "gold")
    # orthodox cross
    tip = dome_base - 29
    cv.vline(cx, tip - 15, 16, "gold"); cv.vline(cx + 1, tip - 15, 16, "golddark")
    cv.hline(cx - 4, tip - 10, 10, "gold"); cv.hline(cx - 2, tip - 13, 6, "honey")
    cv.line(cx - 3, tip - 4, cx + 4, tip - 6, "gold")
    cv.set(cx, tip - 16, "cream")
    save_building(cv, s.id, s.d, fh, cast=int(fh * 0.7))


# ======================================================================== caretaker hut
HUT = Spec("bld_hut", w=4, d=3, floors=1, wall="plaster", wall_ramp=WOODWALL, roof="pitched",
           roof_ramp=RAMPS["rust"], ground_h=32, doors=[Door(1, "entrance", canopy=False, lamp=True)],
           windows_ground=False, seed=45, grime=0.7, trim="bone")


def hut() -> None:
    s = HUT
    cv, fh = build(s)
    W = cv.w
    fy = s.d * T
    # horizontal log/plank cladding
    for y in range(fy + 6, fy + fh - 4):
        for x in range(W):
            c = cv.get(x, y)
            if c in WOODWALL or c is None:
                k = (y - fy) % 5
                v = 3.6 + (hash2(x // 9, (y - fy) // 5, 45) - 0.5) * 1.4 - (2.2 if k == 4 else 0) + (0.8 if k == 0 else 0)
                cv.set(x, y, rstep(WOODWALL, v))
    # window with lace curtains + blue carved shutters
    wx, wy = 38, fy + 12
    window(cv, wx, wy, 12, 11, frame="ivory", seed=45, curtains="paper")
    for sxx in (wx - 4, wx + 13):
        cv.rect(sxx, wy, 4, 12, "denimmid"); cv.vline(sxx, wy, 12, "periwinkle"); cv.vline(sxx + 3, wy, 12, "navy")
        cv.set(sxx + 1, wy + 3, "ivory"); cv.set(sxx + 2, wy + 8, "ivory")
    # stovepipe
    cv.rect(50, 2, 3, 14, "irondark"); cv.vline(50, 2, 14, "lead"); cv.hline(49, 1, 5, "soot")
    save_building(cv, s.id, s.d, fh)


# ======================================================================== customs post
CUSTOMS = Spec("bld_customs", w=8, d=4, floors=1, wall="plaster", wall_ramp=RAMPS["plaster_cream"], roof="flat",
               ground_h=34, doors=[Door(2, "metal", canopy=True, lamp=True)], seed=46, roof_props=False,
               windows_ground=False, grime=0.6)
CUSTOMS_EXTRA = 18


def customs() -> None:
    s = CUSTOMS
    base_cv, fh = build(s)
    W = base_cv.w
    cv = lift(base_cv, CUSTOMS_EXTRA)
    fy = s.d * T + CUSTOMS_EXTRA
    gy0 = fy + fh - s.ground_h
    # green band + plinth stripe
    for y in range(gy0 - 2, gy0 + 4):
        for x in range(W):
            cv.set(x, y, "emerald" if y < gy0 + 2 else "thicket")
    # big service window with a counter shutter half raised
    wx, wy = 64, gy0 + 7
    cv.rect(wx - 1, wy - 1, 42, 21, "soot")
    for y in range(wy, wy + 19):
        for x in range(wx, wx + 40):
            cv.set(x, y, rstep(RAMPS["glass"], 4.0 - (y - wy) * 0.1 + ((x + y) % 9 == 2) * 1.6))
    for y in range(wy, wy + 7):
        for x in range(wx, wx + 40):
            cv.set(x, y, "steel" if y % 2 else "lead")
    cv.rect(wx - 2, wy + 18, 44, 3, "putty"); cv.hline(wx - 2, wy + 18, 44, "bone")
    cv.vline(wx + 20, wy + 7, 12, "steel")
    # a cap and a teacup visible on the counter inside
    cv.rect(wx + 6, wy + 14, 6, 2, "olive"); cv.hline(wx + 5, wy + 16, 8, "pinedark")
    cv.rect(wx + 28, wy + 13, 3, 3, "ivory"); cv.set(wx + 31, wy + 14, "ivory")
    # rooftop board
    bw = 92
    bx0 = W // 2 - bw // 2 + 6
    top = fy - CUSTOMS_EXTRA + 2
    for lx in (bx0 + 6, bx0 + bw - 8):
        cv.vline(lx, top + 12, CUSTOMS_EXTRA - 8, "steeldark")
    cv.rect(bx0, top, bw, 13, "emerald"); cv.frame(bx0 - 1, top - 1, bw + 2, 15, "ivory")
    cv.hline(bx0, top, bw, "jade")
    text_center(cv, bx0 + bw // 2, top + 2, "CUSTOMS", "ivory", shadow="thicket", scale=2)
    # rooftop beacon
    cv.rect(16, fy - 6, 5, 6, "signalred"); cv.hline(16, fy - 6, 5, "coral"); cv.rect(15, fy - 1, 7, 2, "graphite")
    save_building(cv, s.id, s.d, fh)

# ======================================================================== apartment block with shops
SHOPS = Spec("bld_khrush_shops", w=14, d=4, floors=5, wall="panel", balconies=0.45, glazed=0.5,
             doors=[Door(2, "shop", canopy=False, lamp=False), Door(7, "metal", label="4"),
                    Door(11, "shop", canopy=False, lamp=False)],
             windows_ground=False, seed=47, trim="bone",
             signs=[Sign("CLOTHES", 0.4, 4.6, bg="aubergine", fg="pinklight", frame="steel"),
                    Sign("BARBER", 9.4, 13.6, bg="navy", fg="ivory", frame="steel")])


def shopfront(cv: Canvas, x0: int, x1: int, gy: int, bottom: int, kind: str) -> None:
    """Ground-floor shop window with a little scene behind the glass."""
    top = gy + 8
    cv.rect(x0 - 1, top - 1, x1 - x0 + 2, bottom - top + 1, "graphite")
    for y in range(top, bottom - 3):
        for x in range(x0, x1):
            cv.set(x, y, rstep(RAMPS["glass"], 3.6 - (y - top) * 0.08 + ((x + y) % 11 == 3) * 1.8))
    if kind == "clothes":
        # two mannequins in coats and a rail of hanging garments
        for mx, coat in ((x0 + 6, "maroon"), (x0 + 16, "slategreen")):
            cv.ellipse(mx, top + 3, 1.6, 1.6, "bone")
            cv.rect(mx - 2, top + 5, 5, 9, coat); cv.vline(mx + 2, top + 5, 9, darker(coat))
            cv.vline(mx, top + 14, 3, "steel")
        cv.hline(x0 + 22, top + 3, x1 - x0 - 24, "steel")
        for k, x in enumerate(range(x0 + 23, x1 - 2, 3)):
            c = ("coral", "skymid", "mustard", "lavender", "jade", "ivory")[k % 6]
            cv.rect(x, top + 4, 2, 8, c)
        cv.rect(x0 + 1, bottom - 7, x1 - x0 - 2, 3, "aubergine")
    else:
        # barber's chair, the big mirror, a red-and-white pole outside
        cv.rect(x0 + 3, top + 1, 14, 9, "frost"); cv.frame(x0 + 3, top + 1, 14, 9, "golddark")
        cv.rect(x0 + 7, top + 9, 6, 5, "oxblood"); cv.rect(x0 + 6, top + 6, 8, 3, "crimson")
        cv.vline(x0 + 10, top + 14, 3, "chrome")
        cv.rect(x0 + 20, top + 2, 3, 3, "ivory"); cv.rect(x0 + 24, top + 2, 3, 3, "skymid")   # bottles
        cv.rect(x0 + 1, bottom - 7, x1 - x0 - 2, 3, "navy")
    cv.hline(x0 - 1, bottom - 4, x1 - x0 + 2, "cement")


def barber_pole(cv: Canvas, x: int, y: int, h: int = 14) -> None:
    cv.ellipse(x + 1, y - 1, 2, 1.4, "chrome")
    for k in range(h):
        for dx in range(3):
            stripe = ((k + dx * 2) // 2) % 3
            cv.set(x + dx, y + k, ("signalred", "ivory", "neonblue")[stripe] if dx < 2 else "steel")
    cv.ellipse(x + 1, y + h, 2, 1.4, "chrome")


def khrush_shops() -> None:
    s = SHOPS
    cv, fh = build(s)
    fy = s.d * T
    gy = fy + fh - s.ground_h
    bottom = fy + fh - 4
    shopfront(cv, 6, 28, gy, bottom, "clothes")
    shopfront(cv, 50, 74, gy, bottom, "clothes")
    shopfront(cv, 154, 176, gy, bottom, "barber")
    shopfront(cv, 198, 222, gy, bottom, "barber")
    barber_pole(cv, 194, gy + 8)
    save_building(cv, s.id, s.d, fh)


# ======================================================================== family planning clinic
CLINIC = Spec("bld_clinic", w=9, d=4, floors=2, wall="plaster", wall_ramp=RAMPS["plaster_green"], trim="ivory",
              roof="flat", ground_h=34, floor_h=24, bay=24, win_w=12, win_h=14,
              doors=[Door(4, "shop", canopy=False, lamp=False)], seed=48, grime=0.25, roof_props=True)


def clinic() -> None:
    s = CLINIC
    cv, fh = build(s)
    W = cv.w
    fy = s.d * T
    gy = fy + fh - s.ground_h
    cx = W // 2
    bottom = fy + fh - 4
    # white tiled ground floor
    for y in range(gy, bottom):
        for x in range(W):
            c = cv.get(x, y)
            if c in RAMPS["plaster_green"] or c is None:
                v = 4.8 - (0.9 if (x % 6 == 0 or (y - gy) % 6 == 0) else 0) + (hash2(x // 6, (y - gy) // 6, 48) - 0.5) * 0.4
                cv.set(x, y, rstep(["mortardark", "grout", "putty", "stucco", "limewash", "ivory", "white"], v))
    # big ground windows with blinds half down
    for wx in (10, 104):
        cv.rect(wx - 1, gy + 7, 32, 18, "steel")
        for y in range(gy + 8, gy + 24):
            for x in range(wx, wx + 30):
                c = rstep(RAMPS["glass"], 4.2 - (y - gy) * 0.06 + ((x + y) % 9 == 2) * 1.6)
                if y < gy + 15:
                    c = "bone" if (y - gy) % 2 else "linen"
                cv.set(x, y, c)
        cv.hline(wx - 1, gy + 25, 32, "silver")
    # entrance: glass doors under a canopy, plus a ramp with a rail
    cv.rect(cx - 30, gy + 1, 60, 4, "silver"); cv.hline(cx - 30, gy + 1, 60, "white")
    cv.hline(cx - 30, gy + 5, 60, "concrete")
    for k in range(1, 3):
        for x in range(cx - 29, cx + 30):
            c = cv.get(x, gy + 5 + k)
            if c and bayer(x, k) < 0.7:
                cv.set(x, gy + 5 + k, darker(c))
    cv.line(cx + 12, bottom - 1, cx + 30, bottom - 6, "steel")
    cv.line(cx + 12, bottom - 4, cx + 30, bottom - 9, "silver")
    # sign band with a heart-in-a-circle mark
    cv.rect(16, fy + 6, W - 32, 9, "white"); cv.frame(15, fy + 5, W - 30, 11, "seafoam")
    text_center(cv, cx + 6, fy + 8, "PLANNED PARENTHOOD", "jade")
    hx, hy = 24, fy + 10
    cv.ellipse(hx, hy, 4, 4, "jade"); cv.ellipse(hx, hy, 3, 3, "white")
    for (dx, dy) in ((-1, -1), (1, -1), (-2, 0), (-1, 0), (0, 0), (1, 0), (2, 0), (-1, 1), (0, 1), (1, 1), (0, 2)):
        cv.set(hx + dx, hy + dy, "coral")
    # hours plaque by the door
    cv.rect(cx - 22, gy + 12, 9, 11, "white"); cv.frame(cx - 22, gy + 12, 9, 11, "jade")
    for yy in (14, 16, 18, 20):
        cv.hline(cx - 20, gy + yy, 5, "seafoam")
    save_building(cv, s.id, s.d, fh)


# ======================================================================== aquarium
AQUARIUM = Spec("bld_aquarium", w=11, d=4, floors=2, wall="plaster", wall_ramp=RAMPS["plaster_blue"], trim="ivory",
                roof="flat", ground_h=36, floor_h=30, bay=24, win_w=12, win_h=14,
                doors=[Door(5, "shop", canopy=False, lamp=False)], seed=53, grime=0.2, roof_props=True)
WATER = ["abyss", "navy", "deepwater", "harbor", "lagoon", "teal", "turquoise", "waterlight", "foam"]


def fish(cv: Canvas, x: int, y: int, body: str, fin: str, left: bool) -> None:
    """A 6x3 pixel fish: body, tail and an eye; faces left or right."""
    s = -1 if left else 1
    for dx in range(-2, 3):
        cv.set(x + dx * s, y, body)
    for dx in (-1, 0, 1):
        cv.set(x + dx * s, y - 1, body); cv.set(x + dx * s, y + 1, fin if dx else body)
    cv.set(x - 3 * s, y - 1, fin); cv.set(x - 3 * s, y + 1, fin); cv.set(x - 3 * s, y, fin)
    cv.set(x + 2 * s, y - 1, "abyss")


def tank(cv: Canvas, x0: int, y0: int, w: int, h: int, seed: int) -> None:
    """A big glazed display tank seen through the street window: light from above, weed, sand, fish."""
    rng = random.Random(seed)
    for y in range(y0, y0 + h):
        for x in range(x0, x0 + w):
            v = 6.6 - (y - y0) / h * 4.6 + (hash2(x // 3, y // 2, seed) - 0.5) * 0.6
            if (x * 2 + y) % 17 == 0 and y < y0 + h * 0.6:      # god rays
                v += 1.0
            cv.set(x, y, rstep(WATER, v + bayer(x, y) * 0.5))
    cv.hline(x0, y0, w, "foam")
    for x in range(x0, x0 + w):                                     # sand bed and pebbles
        sh = 2 + int(hash2(x // 4, 1, seed) * 2)
        for k in range(sh):
            cv.set(x, y0 + h - 1 - k, rstep(RAMPS["sand"], 3.5 + k * 0.5 + hash2(x, k, seed) * 1.2))
    for _ in range(w // 6):                                         # swaying weed
        wx = x0 + 2 + rng.randrange(w - 4)
        wh = rng.randrange(h // 3, h * 2 // 3)
        for k in range(wh):
            sx = wx + int(math.sin(k * 0.55 + wx) * 1.2)
            if x0 <= sx < x0 + w:
                cv.set(sx, y0 + h - 3 - k, "jade" if k % 3 else "emerald")
    for _ in range(2):                                              # a coral head
        cx = x0 + 4 + rng.randrange(w - 8)
        for dx, dy in ((0, 0), (-1, -1), (1, -1), (0, -2), (-2, -2), (2, -3), (0, -3)):
            cv.set(cx + dx, y0 + h - 3 + dy, "coral" if dy % 2 else "salmon")
    palettes = (("signalyellow", "honey"), ("coral", "salmon"), ("white", "ice"), ("turquoise", "seafoam"))
    for i in range(w // 9):                                         # fish
        b, f = palettes[i % len(palettes)]
        fish(cv, x0 + 5 + rng.randrange(w - 10), y0 + 4 + rng.randrange(h - 12), b, f, rng.random() < 0.5)
    for _ in range(w // 5):                                         # bubbles
        bx = x0 + 1 + rng.randrange(w - 2)
        by = y0 + 2 + rng.randrange(h - 6)
        cv.set(bx, by, "foam"); cv.set(bx + 1, by - 3, "waterlight")


def porthole(cv: Canvas, cx: int, cy: int, r: int, seed: int) -> None:
    cv.ellipse(cx, cy, r + 2, r + 2, "brassdark")
    cv.ellipse(cx, cy, r + 1, r + 1, "brass")
    for y in range(cy - r, cy + r + 1):
        for x in range(cx - r, cx + r + 1):
            if (x - cx) ** 2 + (y - cy) ** 2 <= r * r:
                v = 6.0 - (y - cy + r) / (2 * r) * 4.0 + (1.2 if x - y == cx - cy - r // 2 else 0)
                cv.set(x, y, rstep(WATER, v))
    for a in range(0, 360, 60):                                     # rivets
        t = math.radians(a + 30)
        cv.set(int(round(cx + math.cos(t) * (r + 1.5))), int(round(cy + math.sin(t) * (r + 1.5))), "gold")
    if seed % 2:
        fish(cv, cx + (1 if seed % 4 == 1 else -1), cy + 1, "signalyellow", "honey", seed % 4 == 1)
    cv.set(cx - r // 2, cy - r // 2, "white")


def aquarium() -> None:
    s = AQUARIUM
    cv, fh = build(s)
    W = cv.w
    fy = s.d * T
    gy = fy + fh - s.ground_h
    cx = s.doors[0].col * T + T // 2
    bottom = fy + fh - 4
    # upper floor: smooth sea-blue render with a wave frieze instead of the stock windows
    for y in range(fy + 6, gy):
        for x in range(W):
            v = 4.2 + (hash2(x // 2, y // 2, 53) - 0.5) * 0.5 - (0.6 if y > gy - 3 else 0)
            cv.set(x, y, rstep(RAMPS["plaster_blue"], v + bayer(x, y) * 0.3))
    for x in range(W):                                              # running-wave frieze
        k = x % 12
        wy = gy - 6 + (0 if k < 4 else 1 if k < 6 else 2 if k < 8 else 1 if k < 10 else 0)
        for y in range(wy, gy - 2):
            cv.set(x, y, "teal" if y == wy else "harbor")
        cv.set(x, wy - 1, "foam" if k in (2, 3) else cv.get(x, wy - 1))
    cv.hline(0, gy - 2, W, "ivory"); cv.hline(0, gy - 1, W, "ice")
    for i, dx in enumerate((-68, -46, -24, 24, 46, 68)):
        porthole(cv, cx + dx, fy + 24, 6, 53 + i)
    # crest over the door: a big leaping fish in a ring
    ex, ey = cx, fy + 25
    cv.ellipse(ex, ey, 11, 11, "brassdark"); cv.ellipse(ex, ey, 10, 10, "gold"); cv.ellipse(ex, ey, 8, 8, "teal")
    for y in range(ey - 8, ey + 9):
        for x in range(ex - 8, ex + 9):
            if (x - ex) ** 2 + (y - ey) ** 2 <= 64 and y > ey + 2:
                cv.set(x, y, "harbor" if (x + y) % 5 else "lagoon")
    for k in range(-5, 6):                                          # arched fish body
        yy = ey - int(round(math.cos(k / 5 * 1.3) * 4)) + 1
        cv.set(ex + k, yy, "coral"); cv.set(ex + k, yy + 1, "salmon")
        if abs(k) < 4:
            cv.set(ex + k, yy - 1, "coral")
    cv.set(ex + 5, ey + 1, "coral"); cv.set(ex + 6, ey + 3, "coral"); cv.set(ex + 7, ey + 2, "coral")
    cv.set(ex - 3, ey - 3, "abyss")
    cv.hline(ex - 7, ey + 4, 3, "foam"); cv.hline(ex + 4, ey + 5, 3, "foam")
    # parapet sign band
    cv.rect(cx - 34, fy + 6, 68, 9, "navy"); cv.frame(cx - 35, fy + 5, 70, 11, "brass")
    text_center(cv, cx, fy + 7, "AQUARIUM", "foam", shadow="harbor")
    for bx in (cx - 30, cx + 27):
        fish(cv, bx + 1, fy + 10, "turquoise", "seafoam", bx > cx)
    # ground floor: pale ceramic tiling, two long display tanks either side of the doors
    for y in range(gy, bottom):
        for x in range(W):
            c = cv.get(x, y)
            if c in RAMPS["plaster_blue"] or c is None:
                v = 4.9 - (1.0 if (x % 8 == 0 or (y - gy) % 4 == 0) else 0) + (hash2(x // 8, (y - gy) // 4, 54) - 0.5) * 0.5
                cv.set(x, y, rstep(["storm", "slateblue", "periwinkle", "horizon", "mist", "ice", "frost"], v))
    for tx0, tx1 in ((6, cx - 22), (cx + 22, W - 6)):
        tw = tx1 - tx0
        cv.rect(tx0 - 2, gy + 6, tw + 4, 24, "steeldark")
        cv.hline(tx0 - 2, gy + 6, tw + 4, "steel")
        tank(cv, tx0, gy + 8, tw, 20, 53 + tx0)
        for mx in range(tx0 + tw // 3, tx1 - 2, tw // 3):           # mullions
            cv.vline(mx, gy + 8, 20, "steel")
        cv.hline(tx0 - 2, gy + 29, tw + 4, "silver")
        cv.hline(tx0 - 1, gy + 30, tw + 2, "steel")
    # entrance: rounded glass doors framed in teal, a shell canopy
    for y in range(gy + 8, bottom):
        for x in range(cx - 12, cx + 12):
            if y < gy + 13 and (x - cx) ** 2 / 144 + (y - gy - 13) ** 2 / 25 > 1:
                continue
            cv.set(x, y, rstep(RAMPS["glass"], 4.5 - (y - gy) * 0.05 + ((x + y) % 9 == 2) * 1.5))
    cv.vline(cx, gy + 8, bottom - gy - 8, "teal")
    cv.vline(cx - 13, gy + 11, bottom - gy - 11, "teal"); cv.vline(cx + 12, gy + 11, bottom - gy - 11, "teal")
    cv.hline(cx - 3, gy + 22, 2, "brass"); cv.hline(cx + 2, gy + 22, 2, "brass")
    for x in range(cx - 18, cx + 18):                               # scalloped canopy
        d = abs(x - cx)
        top = gy + 2 + d * d // 160
        for y in range(top, gy + 6):
            cv.set(x, y, "seafoam" if (x // 4) % 2 else "turquoise")
        cv.set(x, top, "frost")
        if (x - cx) % 4 == 0:
            cv.set(x, gy + 6, "teal")
    for k in range(1, 3):
        for x in range(cx - 17, cx + 18):
            c = cv.get(x, gy + 6 + k)
            if c and bayer(x, k) < 0.7:
                cv.set(x, gy + 6 + k, darker(c))
    # steps
    for k in range(4):
        cv.hline(cx - 16 + k, bottom + k, 32 - 2 * k, ("stonelight", "stone", "coolgrey", "gunsmoke")[k])
    # opening-hours plaque and a little ticket window
    cv.rect(cx + 14, gy + 12, 5, 8, "white"); cv.frame(cx + 14, gy + 12, 5, 8, "teal")
    for yy in (14, 16, 18):
        cv.hline(cx + 15, gy + yy, 3, "harbor")
    lights = [
        {"offset": [lx, -(cv.h - (gy + 18))], "radius": 60, "color": [0.45, 0.85, 1.0],
         "intensity": 0.8, "nightOnly": True, "flicker": {"amp": 0.05, "speed": 1.2}}
        for lx in (36, W - 36)
    ]
    save_building(cv, s.id, s.d, fh, lights=lights)


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    # casino() is built by buildings_moscow.py (Casino Troika); the town's casino lives in the bar
    admin(); depot(); chapel(); hut(); customs(); khrush_shops(); clinic(); aquarium()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/civic.png")
    sheet(items, out, scale=2, cols=3)
    print("wrote", len(items), "->", out)
