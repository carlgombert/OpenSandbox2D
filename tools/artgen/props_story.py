"""Story props (docs/story.md): civic quarter, cemetery, customs post, admin / casino / lost-property rooms.

Same rules as props_outdoor / props_interior: light from the upper left, palette
ramps for shading, selective outlines. Wall-mounted pieces anchor below their
sprite so a map object on the floor line sits on the back wall.

Run:  python3 props_story.py [preview.png]
"""
from __future__ import annotations

import math
import random

from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, vnoise, write_prop
from shapes import box, cylinder, foliage, text, text_center, text_width, window

OUT: list[tuple[str, Canvas]] = []

SIL = lambda s=1.0: {"mode": "silhouette", "scale": s}
BLOB = lambda s=1.0: {"mode": "blob", "scale": s}
NONE = {"mode": "none"}

WOOD = RAMPS["wood"]
DARKWOOD = RAMPS["darkwood"]
POLISH = ["trunkshadow", "bark", "sienna", "cinnamon", "caramel", "toast", "biscuit"]
GOLD = ["brassdark", "golddark", "brass", "gold", "honey", "cream"]
GRANITE = ["coal", "soot", "graphite", "gunmetal", "slate", "pebble"]
STONE = ["graphite", "cinder", "pavement", "concrete", "cement", "sidewalk", "fog", "silver"]
IRON_BLUE = ["navy", "indigo", "denimmid", "periwinkle", "horizon"]
IRON_GREEN = ["thicket", "emerald", "jade", "seafoam", "mint"]
IRON_SILVER = ["graphite", "lead", "steel", "silver", "white"]
VELVET = ["void", "oxblood", "burgundy", "maroon", "crimson"]


def save(cv, pid, anchor, hitbox=None, shadow=None, sub="", **extra):
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, subdir=sub, **extra)
    OUT.append((pid, cv))


def grain(r, base, seed=0, horiz=True):
    def f(x, y):
        g = math.sin((y if horiz else x) * 1.3 + hash2(x // 7, 0, seed) * 6) * 0.4
        return rstep(r, base + g + (hash2(x, y, seed) - 0.5) * 0.5)
    return f


# ======================================================================== civic quarter
def monument_tractor():
    """'The Tractor That Waited': a red tractor on a tall granite plinth with a bronze plaque."""
    cv = Canvas(64, 78)
    box(cv, 2, 64, 60, 5, 8, STONE, top_i=6, front_i=4)               # wide step
    box(cv, 6, 30, 52, 5, 30, GRANITE, top_i=4.4, front_i=3.2,
        front_tex=lambda x, y: rstep(GRANITE, 3.0 + (hash2(x // 2, y // 2, 9) - 0.5) * 0.9 + (0.6 if x < 4 else 0)))
    # plaque
    cv.rect(9, 42, 46, 13, "brassdark"); cv.rect(10, 43, 44, 11, "brass"); cv.hline(10, 43, 44, "gold")
    text_center(cv, 32, 44, "THE TRACTOR", "brassdark")
    text_center(cv, 32, 50, "THAT WAITED", "brassdark")
    # flowers left at the foot
    for (x, c) in ((14, "signalred"), (17, "coral"), (47, "signalred"), (50, "signalyellow")):
        cv.vline(x, 63, 3, "leafmid"); cv.set(x, 62, c); cv.set(x + 1, 62, darker(c))
    # tractor on top (facing east, three-quarter): cab, bonnet, big rear wheel
    r = ["oxblood", "brickdeep", "maroon", "crimson", "signalred", "coral"]
    ty = 6
    box(cv, 26, ty + 12, 26, 4, 8, r, top_i=4.5, front_i=3)            # bonnet
    for x in range(28, 50, 3):
        cv.vline(x, ty + 18, 5, "oxblood")                           # grille louvres
    cv.rect(12, ty, 16, 22, "soot")                                  # cab frame
    for y in range(ty + 2, ty + 14):
        for x in range(13, 27):
            cv.set(x, y, rstep(RAMPS["glass"], 3 + ((x + y) % 8 == 2) * 2.5 - (y > ty + 10)))
    cv.rect(11, ty - 2, 18, 3, r[3]); cv.hline(11, ty - 2, 18, r[5])
    cv.rect(13, ty + 14, 14, 8, r[3]); cv.hline(13, ty + 14, 14, r[4])
    cv.rect(48, ty + 4, 2, 9, "graphite"); cv.set(48, ty + 3, "soot")   # exhaust
    # wheels
    cv.ellipse(18, ty + 27, 10, 10, "tire")
    cv.ellipse(18, ty + 27, 9, 9, lambda x, y, dx, dy: "rubber" if (int(math.atan2(dy, dx) * 6) % 2) else "tire")
    cv.ellipse(18, ty + 27, 5, 5, "signalred"); cv.ellipse(17, ty + 26, 2, 2, "coral")
    cv.ellipse(18, ty + 27, 1.5, 1.5, "graphite")
    cv.ellipse(45, ty + 29, 6, 6, "tire"); cv.ellipse(45, ty + 29, 3, 3, "signalred")
    cv.set(44, ty + 28, "coral")
    cv.outline(None, darken=2)
    save(cv, "monument_tractor", (32, 77), (4, 62, 56, 15), SIL(0.95), fadeBehind=True)


def kiosk_bread():
    """Courtyard bread kiosk: cream cabin, striped awning, a window full of loaves."""
    cv = Canvas(48, 50)
    box(cv, 3, 10, 42, 10, 30, ["sepia", "tan", "biscuit", "linen", "cream", "ivory"], top_i=4.5, front_i=3.4)
    # roof slab
    box(cv, 1, 4, 46, 6, 3, ["soot", "graphite", "gunmetal", "pebble", "gunsmoke"], top_i=3.5)
    # sign
    cv.rect(8, 9, 32, 7, "crimson"); cv.hline(8, 9, 32, "coral"); cv.hline(8, 15, 32, "maroon")
    text_center(cv, 24, 10, "BREAD", "ivory")
    # awning stripes
    for x in range(3, 45):
        for y in range(20, 25):
            c = "crimson" if (x // 4) % 2 == 0 else "ivory"
            if y == 24:
                c = darker(c)
            cv.set(x, y + (1 if (x % 4 == 2 and y == 24) else 0), c)
    for x in range(3, 45):
        c = cv.get(x, 26)
        if c and bayer(x, 0) < 0.6:
            cv.set(x, 26, darker(c))
    # service window with loaves
    cv.rect(8, 27, 32, 11, "umber")
    for y in range(27, 38):
        for x in range(8, 40):
            cv.set(x, y, rstep(RAMPS["glass_warm"], 2.5 + (bayer(x, y) - 0.5)))
    loaf = ["umber", "toast", "caramel", "biscuit", "cream"]
    for (lx, ly, rx, ry) in ((13, 35, 4, 2.4), (21, 35, 4.5, 2.5), (30, 35, 4, 2.4), (17, 31, 5, 2), (28, 31, 6, 1.8),
                             (36, 34, 3, 3)):
        cv.ellipse(lx, ly, rx, ry, lambda x, y, dx, dy: rstep(loaf, 3.2 - dy * 1.3 - dx * 0.6))
        cv.set(lx - 1, ly - 1, "sawdust")
    cv.rect(6, 38, 36, 3, "wood"); cv.hline(6, 38, 36, "woodlight")       # counter ledge
    cv.rect(33, 36, 4, 2, "tin")                                           # scales
    cv.vline(6, 27, 11, "linen"); cv.vline(41, 27, 11, "tan")
    save(cv, "kiosk_bread", (24, 49), (3, 38, 42, 11), SIL(0.9))


def tree_spruce(seed=51):
    """Blue spruce, the regulation tree in front of every administration building."""
    cv = Canvas(30, 62)
    r = ["pinedark", "slategreen", "oxidized", "verdigris", "sage", "mint"]
    cv.rect(14, 52, 3, 9, "bark"); cv.vline(14, 52, 9, "barkmid")
    for tier in range(9):
        y0 = 4 + tier * 5
        hw = 2.5 + tier * 1.45
        for y in range(y0, y0 + 9):
            t = (y - y0) / 9
            w = hw * (0.35 + 0.65 * t)
            for x in range(int(15 - w), int(15 + w) + 1):
                u = (x - 15) / max(1.0, w)
                v = 3.4 - u * 1.6 - t * 1.0 + (hash2(x, y, seed) - 0.5) * 1.3
                if t > 0.85 and hash2(x, y, seed + 1) < 0.5:
                    continue
                cv.set(x, y, rstep(r, v))
    for (x, y) in ((11, 14), (9, 25), (8, 36), (7, 46), (13, 8)):
        cv.set(x, y, "mint")
    cv.set(15, 2, "verdigris"); cv.set(15, 3, "sage")
    cv.outline("pinedark")
    save(cv, "tree_spruce", (15, 61), (12, 56, 7, 5), SIL(0.95), fadeBehind=True)


def flagpole():
    cv = Canvas(30, 70)
    cv.vline(6, 6, 62, "silver"); cv.vline(7, 6, 62, "steel"); cv.vline(8, 6, 62, "lead")
    cv.ellipse(7, 5, 2, 2, "gold")
    cv.rect(3, 66, 9, 3, "cement"); cv.hline(3, 66, 9, "fog")
    # town flag: green field, gold sun over a white river line, catching wind
    for y in range(8, 24):
        for x in range(9, 29):
            wave = int(round(math.sin((x - 9) / 4.0) * 1.2))
            yy = y + wave
            c = "emerald" if (y - 8) < 9 else "jade"
            if y in (17, 18):
                c = "ivory"
            if (x - 15) ** 2 + (y - 13) ** 2 <= 9 and y < 17:
                c = "gold" if y < 15 else "honey"
            if (x - 9) % 8 >= 6:
                c = darker(c)
            cv.set(x, yy, c)
    save(cv, "flagpole", (7, 69), (4, 65, 7, 4), SIL(0.7))


def board_honor():
    """'Board of Honor': a pediment board with rows of little portraits of model citizens."""
    cv = Canvas(58, 48)
    for x in (6, 50):
        cv.rect(x, 26, 3, 21, "concrete"); cv.vline(x, 26, 21, "fog")
    box(cv, 2, 2, 54, 2, 26, ["navy", "indigo", "denimmid", "periwinkle", "horizon"], top_i=3.5, front_i=1.5)
    cv.rect(2, 4, 54, 6, "crimson"); cv.hline(2, 4, 54, "coral")
    text_center(cv, 29, 5, "BOARD OF HONOR", "gold")
    rng = random.Random(8)
    for row in range(2):
        for i in range(6):
            px, py = 6 + i * 8, 12 + row * 8
            cv.rect(px, py, 6, 7, "bone"); cv.rect(px + 1, py + 1, 4, 5, "fog")
            skin = rng.choice(["skin", "skinmid", "skinpale"])
            cv.rect(px + 2, py + 2, 2, 2, skin)
            cv.rect(px + 1, py + 4, 4, 2, rng.choice(["graphite", "navy", "maroon", "slate"]))
            cv.hline(px + 2, py + 1, 2, rng.choice(["hairdark", "hairgrey", "auburn", "blonde"]))
    # one empty frame (nobody remembers whose)
    cv.rect(46, 20, 4, 5, "periwinkle")
    save(cv, "board_honor", (29, 47), (5, 43, 48, 4), SIL(0.8))


def topiary_gold():
    cv = Canvas(20, 34)
    cylinder(cv, 10, 22, 6, 2, 8, GOLD)
    foliage(cv, [(10, 12, 8)], RAMPS["foliage"], 61, clump=2.2, sky_hi="leafbright")
    cv.vline(10, 18, 4, "bark")
    save(cv, "topiary_gold", (10, 33), (4, 26, 12, 7), BLOB(0.7))


def velvet_rope():
    cv = Canvas(36, 20)
    for x in (3, 31):
        cv.rect(x, 4, 2, 13, "gold"); cv.vline(x, 4, 13, "honey")
        cv.ellipse(x + 1, 3, 2, 2, "gold"); cv.set(x, 2, "cream")
        cv.ellipse(x + 1, 17, 3, 1.4, "golddark")
    for x in range(5, 31):
        y = 6 + int(round(4 * math.sin((x - 5) / 26 * math.pi)))
        cv.set(x, y, "crimson"); cv.set(x, y + 1, "maroon")
    save(cv, "velvet_rope", (18, 19), (2, 15, 32, 4), BLOB(0.5))


def street_clock():
    cv = Canvas(18, 58)
    cv.vline(8, 12, 44, "irondark"); cv.vline(9, 12, 44, "iron")
    cv.rect(6, 52, 6, 5, "irondark"); cv.hline(6, 52, 6, "lead")
    cv.ellipse(9, 8, 8, 8, "irondark"); cv.ellipse(9, 8, 7, 7, "bone"); cv.ellipse(8, 7, 5, 5, "ivory")
    cv.vline(9, 4, 5, "ink"); cv.line(9, 8, 12, 9, "ink")  # 6:41 (nearly)
    for a in range(0, 360, 30):
        r = math.radians(a)
        cv.set(int(9 + math.cos(r) * 6), int(8 + math.sin(r) * 6), "graphite")
    save(cv, "street_clock", (9, 57), (6, 53, 6, 4), SIL(0.6))


# ======================================================================== cemetery
def _iron_fence(cv, x0, y0, w, d, r, h=7):
    """Painted iron plot railing seen in 3/4: back rail, side rails, front rail with finials."""
    hi, mid, lo = r[3], r[2], r[1]
    for x in range(x0, x0 + w):
        cv.set(x, y0, mid)
        cv.set(x, y0 + d, hi)
        cv.set(x, y0 + d + h - 2, mid)
    for y in range(y0, y0 + d + h):
        cv.set(x0, y, hi if y > y0 + d else mid)
        cv.set(x0 + w - 1, y, lo)
    for x in range(x0, x0 + w, 3):
        cv.vline(x, y0 + d, h, mid if x > x0 else hi)
        cv.set(x, y0 + d - 1, hi)                 # finial
        if (x - x0) % 6 == 0:
            cv.vline(x, y0 - 4, 5, lo)            # back railing posts
            cv.set(x, y0 - 5, mid)
    for y in range(y0 - 3, y0):
        for x in range(x0, x0 + w):
            if (x - x0) % 3 == 0:
                cv.set(x, y, lo)


def grave_plot(pid, kind, fence, seed):
    """A whole family plot: painted fence, mound, headstone, and the little table + bench."""
    cv = Canvas(40, 48)
    rng = random.Random(seed)
    # mound + flowers
    cv.ellipse(20, 32, 11, 5, lambda x, y, dx, dy: rstep(RAMPS["soil"], 3.6 - dy * 1.5 - dx * 0.5 + (hash2(x, y, seed) - 0.5)))
    for _ in range(7):
        x, y = rng.randrange(11, 29), rng.randrange(29, 35)
        cv.set(x, y, rng.choice(["signalred", "coral", "signalyellow", "lavender", "white"]))
        cv.set(x, y + 1, "leafmid")
    # headstone
    if kind == "cross":
        r = fence
        cv.rect(19, 4, 3, 26, r[2]); cv.vline(19, 4, 26, r[3]); cv.vline(21, 4, 26, r[1])
        cv.rect(13, 10, 15, 3, r[2]); cv.hline(13, 10, 15, r[3])
        cv.rect(16, 6, 9, 2, r[2])
        cv.line(15, 21, 25, 18, r[2]); cv.line(15, 22, 25, 19, r[1])
        # little roof over the cross
        cv.line(13, 4, 20, 0, r[3]); cv.line(21, 0, 28, 4, r[1])
        cv.ellipse(20, 15, 2, 2.5, "bone"); cv.set(20, 15, "skinmid")
    elif kind == "obelisk":
        for y in range(4, 30):
            hw = 3 + (y - 4) * 0.12
            for x in range(int(20 - hw), int(20 + hw) + 1):
                u = (x - 20) / hw
                cv.set(x, y, rstep(IRON_SILVER, 3.2 - u * 1.4))
        for (dx, dy) in ((0, -2), (-1, -1), (0, -1), (1, -1), (-2, 0), (-1, 0), (0, 0), (1, 0), (2, 0), (-1, 1), (1, 1)):
            cv.set(20 + dx, 3 + dy, "signalred")
        cv.ellipse(20, 14, 2.4, 3, "bone"); cv.ellipse(20, 14, 1.4, 2, "skinmid")
        cv.rect(14, 28, 13, 3, "cement"); cv.hline(14, 28, 13, "fog")
    elif kind == "slab":
        box(cv, 12, 6, 17, 2, 21, GRANITE, top_i=4.5, front_i=1.6)
        cv.ellipse(20, 15, 4, 5, "graphite"); cv.ellipse(20, 15, 3, 4, "pebble")
        cv.rect(19, 13, 3, 3, "slate"); cv.rect(18, 17, 5, 2, "slate")
        for yy in (22, 24):
            cv.hline(16, yy, 9, "pebble")
    # little table and bench inside the railing (east side)
    cv.rect(31, 28, 6, 2, "woodlight"); cv.vline(33, 30, 4, "bark")
    cv.rect(31, 36, 6, 2, "wood"); cv.vline(32, 38, 2, "bark"); cv.vline(35, 38, 2, "bark")
    # railing
    _iron_fence(cv, 2, 24, 37, 14, fence)
    cv.outline(None, darken=2)
    save(cv, pid, (20, 47), (2, 38, 37, 8), BLOB(1.1))


def grave_grisha(pid, kind):
    """One of Grisha's three headstones. Same name, three entirely different men."""
    cv = Canvas(40, 46)
    cv.ellipse(20, 38, 12, 5, lambda x, y, dx, dy: rstep(RAMPS["soil"], 3.8 - dy * 1.5 + (hash2(x, y, 4) - 0.5)))
    cv.ellipse(20, 37, 10, 3, lambda x, y, dx, dy: "signalred" if hash2(x, y, 7) < 0.3 else ("leafmid" if hash2(x, y, 8) < 0.5 else "leaf"))
    if kind == "magician":
        # black lacquer top hat on a plinth, white-gloved wand leaning
        box(cv, 3, 18, 34, 3, 16, ["coal", "soot", "graphite", "gunmetal", "slate"], top_i=4, front_i=2)
        text_center(cv, 20, 23, "VALKOV", "silver")
        text_center(cv, 20, 29, "MAGICIAN", "pebble")
        cv.rect(14, 6, 12, 10, "soot"); cv.hline(14, 6, 12, "graphite"); cv.rect(14, 12, 12, 2, "crimson")
        cv.ellipse(20, 16, 9, 2, "coal"); cv.hline(12, 15, 17, "graphite")
        cv.line(29, 2, 33, 17, "soot"); cv.set(29, 2, "white"); cv.set(30, 3, "white")
    elif kind == "chess":
        # white marble with a carved knight, chequered base
        box(cv, 6, 8, 28, 3, 26, ["putty", "stucco", "plaster", "limewash", "ivory", "white"], top_i=4.5, front_i=3)
        for y in range(32, 36):
            for x in range(6, 34):
                cv.set(x, y, "soot" if ((x - 6) // 3 + (y - 32) // 2) % 2 else "ivory")
        kx, ky = 17, 13
        for (dx, dy) in ((2, 0), (3, 0), (1, 1), (2, 1), (3, 1), (4, 1), (0, 2), (1, 2), (2, 2), (3, 2), (4, 2),
                         (0, 3), (2, 3), (3, 3), (4, 3), (2, 4), (3, 4), (4, 4), (1, 5), (2, 5), (3, 5), (4, 5),
                         (0, 6), (1, 6), (2, 6), (3, 6), (4, 6), (5, 6)):
            cv.set(kx + dx, ky + dy, "ash")
        text_center(cv, 20, 22, "VALKOV", "slate")
        text_center(cv, 20, 27, "CHECK", "ash")
    else:
        # plain, very small, slightly too new; someone keeps polishing it
        box(cv, 14, 20, 12, 2, 13, ["graphite", "lead", "steel", "silver", "white"], top_i=4, front_i=2.6)
        text_center(cv, 20, 25, "G V", "graphite")
        cv.set(16, 22, "white"); cv.set(17, 22, "white")
        cv.ellipse(20, 16, 2.5, 1.5, "soot"); cv.hline(17, 16, 7, "graphite")   # sunglasses left on top
        cv.set(19, 16, "neonblue"); cv.set(22, 16, "neonblue")
    cv.outline(None, darken=2)
    save(cv, pid, (20, 45), (6, 34, 28, 10), BLOB(0.9))


def cemetery_gate():
    cv = Canvas(64, 64)
    r = IRON_BLUE
    for px in (4, 56):
        box(cv, px, 8, 6, 3, 52, ["sepia", "putty", "stucco", "plaster", "limewash", "ivory"], top_i=4.5, front_i=3)
        cv.rect(px - 1, 6, 8, 3, "limewash")
    # arch
    for x in range(10, 56):
        dx = (x - 33) / 23
        y = int(round(16 - 9 * math.sqrt(max(0.0, 1 - dx * dx))))
        cv.set(x, y, r[3]); cv.set(x, y + 1, r[2])
    cv.vline(33, 0, 8, "gold"); cv.hline(30, 2, 7, "gold"); cv.line(31, 6, 35, 5, "gold")
    # open gate leaves (swung inward, foreshortened)
    for lx, d in ((11, 1), (54, -1)):
        for k in range(9):
            x = lx + k * d
            cv.vline(x, 26 + k // 3, 34 - k // 3, r[2] if k % 2 else r[3])
        cv.line(lx, 28, lx + 8 * d, 30, r[1]); cv.line(lx, 52, lx + 8 * d, 52, r[1])
    cv.outline(None, darken=2)
    save(cv, "cemetery_gate", (33, 63), None, SIL(0.7), fadeBehind=True)


def cemetery_wall():
    cv = Canvas(32, 24)
    box(cv, 0, 4, 32, 4, 16, ["sepia", "putty", "stucco", "plaster", "limewash", "ivory"], top_i=5, front_i=3.3,
        front_tex=lambda x, y: rstep(["sepia", "putty", "stucco", "plaster", "limewash"],
                                      2.8 + (vnoise(x / 4, y / 3, 70) - 0.5) * 1.6 - (0.9 if hash2(x // 5, y // 4, 71) < 0.08 else 0)),
        outline=False)
    cv.hline(0, 3, 32, "limewash"); cv.hline(0, 4, 32, "ivory")
    for x in range(0, 32):
        if hash2(x, 0, 72) < 0.15:
            cv.set(x, 21, "mossmid")
    save(cv, "cemetery_wall", (16, 23), (0, 8, 32, 15), SIL(0.6))


def wreath():
    cv = Canvas(20, 22)
    cv.ellipse(10, 10, 8.5, 9, lambda x, y, dx, dy: rstep(RAMPS["pine"], 3.5 - dx - dy + (hash2(x, y, 3) - 0.5) * 1.2))
    cv.ellipse(10, 10, 4.5, 5, None)
    for yy in range(6, 15):
        for xx in range(6, 15):
            if (xx - 10) ** 2 / 20 + (yy - 10) ** 2 / 25 <= 1:
                cv.px[yy][xx] = None
    for (x, y, c) in ((4, 6, "signalred"), (15, 5, "white"), (3, 13, "signalyellow"), (16, 13, "signalred"),
                      (9, 2, "coral"), (11, 17, "lavender")):
        cv.set(x, y, c); cv.set(x + 1, y, darker(c))
    cv.rect(7, 16, 6, 5, "crimson"); cv.set(7, 20, "maroon"); cv.set(12, 20, "maroon")
    cv.vline(4, 19, 3, "bark"); cv.vline(15, 19, 3, "bark")
    save(cv, "wreath", (10, 21), (5, 18, 10, 3), BLOB(0.5))


def water_barrel():
    cv = Canvas(16, 22)
    cylinder(cv, 8, 4, 6, 2.2, 14, ["navy", "indigo", "denimmid", "neonblue", "skymid"])
    cv.ellipse(8, 6.2, 4.6, 1.4, "harbor")
    cv.hline(4, 6, 2, "waterlight")
    cv.line(10, 2, 13, 7, "steel"); cv.ellipse(13, 8, 1.6, 1.2, "steel")
    save(cv, "water_barrel", (8, 21), (3, 16, 10, 5), BLOB(0.6))


def crow():
    cv = Canvas(10, 9)
    for (x, y) in ((3, 3), (4, 3), (5, 3), (2, 4), (3, 4), (4, 4), (5, 4), (6, 4), (3, 5), (4, 5), (5, 5), (6, 5),
                   (7, 5), (8, 6), (6, 2), (7, 2), (7, 3)):
        cv.set(x, y, "soot")
    cv.set(8, 3, "graphite"); cv.set(7, 2, "coal"); cv.set(7, 3, "coal")
    cv.set(8, 2, "golddark")
    cv.set(4, 6, "graphite"); cv.set(5, 6, "graphite"); cv.set(4, 7, "lead"); cv.set(6, 7, "lead")
    cv.set(4, 3, "slate")
    save(cv, "crow", (5, 8), None, BLOB(0.3))


# ======================================================================== terminus / customs
def barrier_boom():
    """Red-and-white boom barrier, raised at an angle. Nobody raised it."""
    cv = Canvas(80, 46)
    box(cv, 2, 28, 10, 3, 14, ["oxblood", "crimson", "signalred", "coral", "salmon"], top_i=3, front_i=2.4)
    cv.rect(4, 33, 6, 3, "ivory")
    cv.ellipse(7, 26, 3.2, 3.2, "lead"); cv.ellipse(6, 25, 1.4, 1.4, "silver")
    cv.rect(0, 26, 4, 4, "graphite")                         # counterweight
    # pole from the pivot up and to the right (about 22 degrees)
    ang = math.radians(-22)
    for i in range(0, 74):
        x = 7 + i * math.cos(ang)
        y = 26 + i * math.sin(ang)
        c = "signalred" if (i // 8) % 2 == 0 else "ivory"
        cv.set(int(round(x)), int(round(y)), c)
        cv.set(int(round(x)), int(round(y)) + 1, darker(c))
        cv.set(int(round(x)), int(round(y)) - 1, lighter(c) if c == "signalred" else "white")
    # rest post on the far side (empty)
    cv.rect(74, 33, 3, 10, "ivory"); cv.rect(74, 33, 3, 3, "signalred"); cv.vline(76, 33, 10, "fog")
    cv.rect(72, 31, 7, 2, "signalred")
    save(cv, "barrier_boom", (7, 45), (2, 38, 10, 7), SIL(0.6))


def guard_booth():
    cv = Canvas(28, 52)
    stripes = lambda x, y: ("ivory" if ((y // 5) % 2) else "signalgreen") if x < 22 else None
    box(cv, 3, 8, 22, 8, 34, ["thicket", "emerald", "jade", "seafoam", "mint"], top_i=3.5, front_i=2.6,
        front_tex=lambda x, y: ("ivory" if ((y + 2) // 6) % 2 else "emerald"))
    # hip roof
    for y in range(0, 10):
        hw = 6 + y * 1.1
        for x in range(int(14 - hw), int(14 + hw) + 1):
            cv.set(x, y, rstep(["thicket", "emerald", "jade", "seafoam"], 3 - abs(x - 14) / hw * 1.5 - (x > 14)))
    cv.rect(13, 0, 3, 1, "lead")
    # window
    cv.rect(7, 20, 14, 10, "soot")
    for y in range(21, 29):
        for x in range(8, 20):
            cv.set(x, y, rstep(RAMPS["glass"], 3.5 + ((x + y) % 7 == 2) * 2))
    cv.rect(10, 26, 4, 3, "olive")   # a cap on the sill
    cv.rect(6, 30, 16, 2, "bone")
    save(cv, "guard_booth", (14, 51), (3, 40, 22, 11), SIL(0.85))


def watchtower():
    cv = Canvas(40, 84)
    w = ["trunkshadow", "bark", "barkmid", "wood", "woodmid", "woodlight"]
    for (x0, x1) in ((8, 12), (32, 28)):
        cv.line(x0, 82, x1, 30, "barkmid"); cv.line(x0 + 1, 82, x1 + 1, 30, "bark")
    for y in range(40, 82, 11):
        cv.line(10, y, 30, y + 9, "bark"); cv.line(30, y, 10, y + 9, "bark")
    cv.line(18, 82, 18, 32, "barkmid"); cv.line(19, 82, 19, 32, "trunkshadow")
    for y in range(36, 82, 4):
        cv.hline(17, y, 4, "woodlight")                              # ladder rungs
    box(cv, 4, 20, 32, 4, 10, w, top_i=4.5, front_i=3)               # cabin floor + walls
    for x in range(6, 34, 3):
        cv.vline(x, 24, 10, "bark")
    cv.rect(8, 12, 24, 8, "soot")                                     # cabin open window
    cv.vline(8, 12, 8, "bark"); cv.vline(31, 12, 8, "bark")
    for y in range(4, 12):                                           # pyramid roof
        hw = 5 + (y - 4) * 2.2
        for x in range(int(20 - hw), int(20 + hw) + 1):
            cv.set(x, y, rstep(RAMPS["roof_tin"], 4 - abs(x - 20) / hw * 1.6 - (x > 20)))
    cv.rect(19, 0, 2, 4, "lead")
    cv.ellipse(28, 15, 2, 1.5, "silver")                              # searchlight
    cv.set(27, 15, "white")
    cv.outline(None, darken=2)
    save(cv, "watchtower", (20, 83), (8, 76, 24, 7), SIL(0.9), fadeBehind=True)


def pigeon_coop():
    cv = Canvas(40, 56)
    for x in (8, 30):
        cv.rect(x, 28, 2, 27, "bark"); cv.vline(x, 28, 27, "barkmid")
    cv.line(9, 50, 30, 34, "bark")
    box(cv, 3, 14, 34, 4, 14, ["sepia", "tan", "biscuit", "linen", "cream", "ivory"], top_i=4, front_i=3,
        front_tex=lambda x, y: rstep(["sepia", "tan", "biscuit", "linen", "cream"], 3 - (0.9 if x % 5 == 0 else 0)))
    for y in range(4, 14):
        hw = 6 + (y - 4) * 1.6
        for x in range(int(20 - hw), int(20 + hw) + 1):
            cv.set(x, y, rstep(RAMPS["roof_red"], 4 - abs(x - 20) / hw * 1.6 - (x > 20)))
    for hx in (9, 18, 27):
        cv.rect(hx, 21, 5, 5, "soot"); cv.hline(hx - 1, 26, 7, "woodlight")
    # pigeons on the ledge and the roof
    for (px, py) in ((7, 26), (24, 26), (14, 10), (33, 26)):
        cv.rect(px, py - 2, 3, 2, "slate"); cv.set(px + 2, py - 3, "ash"); cv.set(px + 3, py - 3, "coral")
        cv.set(px, py - 1, "periwinkle")
    save(cv, "pigeon_coop", (20, 55), (7, 50, 26, 5), SIL(0.8))


def concrete_block():
    cv = Canvas(30, 18)
    box(cv, 1, 2, 28, 4, 10, STONE, top_i=6, front_i=4,
        front_tex=lambda x, y: ("signalred" if ((x + y) // 4) % 2 else "ivory") if 3 <= y <= 7 else None)
    save(cv, "concrete_block", (15, 17), (1, 6, 28, 11), BLOB(0.9))


def road_sign_customs():
    cv = Canvas(36, 44)
    cv.vline(17, 18, 25, "steel"); cv.vline(18, 18, 25, "irondark")
    cv.rect(1, 2, 34, 18, "white"); cv.frame(1, 2, 34, 18, "signalred"); cv.frame(2, 3, 32, 16, "signalred")
    text_center(cv, 18, 6, "STOP", "soot")
    text_center(cv, 18, 12, "CUSTOMS", "signalred")
    save(cv, "road_sign_customs", (18, 43), (15, 40, 6, 3), SIL(0.6))


# ======================================================================== interiors: administration
def service_window(pid, label, bg="navy"):
    """Wall-mounted service hatch: label plate, glass with a speaking slot, a small ledge."""
    cv = Canvas(34, 36)
    cv.rect(0, 0, 34, 30, "bone"); cv.frame(0, 0, 34, 30, "putty")
    cv.rect(3, 2, 28, 6, bg); cv.hline(3, 2, 28, lighter(bg))
    text_center(cv, 17, 3, label, "ivory")
    for y in range(10, 25):
        for x in range(4, 30):
            cv.set(x, y, rstep(RAMPS["glass"], 3.4 + ((x + y) % 9 == 2) * 2 - (y > 21)))
    cv.rect(12, 21, 10, 4, "soot"); cv.hline(12, 21, 10, "graphite")
    cv.ellipse(17, 15, 3, 2, "steel"); cv.ellipse(17, 15, 2, 1, "lead")    # speaking grille
    cv.rect(1, 25, 32, 5, "warmgrey"); cv.hline(1, 25, 32, "putty")
    save(cv, pid, (17, 36), None, NONE)


def filing_cabinet():
    cv = Canvas(16, 30)
    box(cv, 1, 1, 14, 3, 25, ["graphite", "gunsmoke", "stone", "coolgrey", "fog", "mist"], top_i=4.5, front_i=3)
    for i in range(4):
        y = 6 + i * 6
        cv.hline(2, y, 12, "gunsmoke"); cv.rect(6, y + 2, 4, 1, "chrome"); cv.rect(7, y + 3, 2, 1, "paper")
    cv.rect(4, 0, 6, 2, "paper"); cv.set(9, 0, "signalred")   # stack of forms
    save(cv, "filing_cabinet", (8, 29), (1, 18, 14, 11), BLOB(0.7))


def coat_rack_full():
    """The coat rack that holds every coat ever left in the building."""
    cv = Canvas(30, 46)
    cv.vline(14, 6, 38, "bark"); cv.vline(15, 6, 38, "barkmid")
    cv.line(10, 44, 15, 40, "bark"); cv.line(20, 44, 15, 40, "bark")
    rng = random.Random(9)
    coats = ["navy", "olive", "maroon", "graphite", "khaki", "slategreen", "storm", "sepia", "aubergine", "mustard"]
    for i in range(14):
        ang = (i / 14) * math.pi * 2
        cx = 15 + math.cos(ang) * (7 + rng.random() * 4)
        top = 5 + int(abs(math.sin(ang)) * 3)
        c = coats[i % len(coats)]
        h = rng.randrange(16, 28)
        wdt = rng.randrange(5, 8)
        for y in range(top, top + h):
            spread = wdt * (0.6 + 0.4 * (y - top) / h)
            for x in range(int(cx - spread / 2), int(cx + spread / 2) + 1):
                cv.set(x, y, c if x < cx else darker(c))
        cv.set(int(cx), top, lighter(c))
    for (x, y, c) in ((11, 2, "graphite"), (17, 1, "soot"), (14, 0, "maroon")):   # hats
        cv.rect(x, y, 5, 3, c); cv.hline(x - 1, y + 2, 7, darker(c))
    cv.rect(21, 30, 4, 3, "signalred")   # a scarf end
    cv.outline(None, darken=2)
    save(cv, "coat_rack_full", (15, 45), (10, 40, 10, 5), BLOB(0.7))


def desk_office(pid="desk_office", lamp=True, typewriter=True):
    cv = Canvas(44, 30)
    box(cv, 1, 4, 42, 10, 14, POLISH, top_i=4.5, front_tex=grain(POLISH, 2.8, 5, horiz=False), front_i=2.8)
    cv.rect(4, 6, 20, 7, "jade"); cv.frame(4, 6, 20, 7, "emerald")      # green leather inlay
    for (x, y) in ((6, 7), (13, 8), (19, 7)):                           # papers
        cv.rect(x, y, 5, 4, "paper"); cv.hline(x + 1, y + 1, 3, "ash")
    if typewriter:
        box(cv, 26, 3, 12, 4, 4, ["soot", "graphite", "gunmetal", "slate", "pebble"], top_i=3.5)
        cv.rect(28, 1, 8, 3, "paper"); cv.hline(29, 2, 6, "ash")
    if lamp:
        cv.vline(40, 0, 7, "brass"); cv.rect(37, 0, 6, 3, "emerald"); cv.hline(37, 0, 6, "jade")
        cv.hline(38, 3, 4, "lamplight")
    cv.rect(6, 18, 12, 2, "bark"); cv.rect(11, 19, 2, 1, "brass")
    cv.rect(28, 18, 12, 2, "bark"); cv.rect(33, 19, 2, 1, "brass")
    save(cv, pid, (22, 29), (1, 10, 42, 19), BLOB(1.0),
         lights=[{"offset": [18, -27], "radius": 46, "color": [1.0, 0.85, 0.55], "intensity": 0.7}] if lamp else None)


def stamp_desk():
    """Clerk's counter desk: rotary stamp carousel, ink pads, a mountain of forms."""
    cv = Canvas(40, 30)
    box(cv, 1, 6, 38, 8, 14, ["cinder", "ashtray", "warmgrey", "mortardark", "grout", "putty"], top_i=4.5, front_i=3)
    for i, (x, h) in enumerate(((4, 10), (9, 14), (14, 8))):
        for k in range(h):
            cv.hline(x, 12 - k, 5, "paper" if k % 3 else "bone")
    cylinder(cv, 28, 2, 6, 2, 6, ["graphite", "lead", "steel", "steelight", "chrome"])
    for k, c in enumerate(("crimson", "navy", "emerald", "brass", "violet")):
        cv.rect(23 + k * 2, 0, 1, 4, "bark"); cv.set(23 + k * 2, 0, c)
    cv.rect(33, 9, 4, 2, "navy"); cv.rect(33, 11, 4, 1, "indigo")      # ink pad
    save(cv, "stamp_desk", (20, 29), (1, 12, 38, 17), BLOB(1.0))


def queue_machine():
    cv = Canvas(14, 30)
    box(cv, 2, 4, 10, 3, 22, ["oxblood", "maroon", "crimson", "signalred", "coral"], top_i=3.5, front_i=2.6)
    cv.rect(4, 9, 6, 4, "soot"); cv.set(5, 10, "signalred"); cv.set(7, 10, "signalred")
    cv.rect(5, 16, 4, 2, "paper"); cv.set(6, 18, "paper")
    text(cv, 3, 1, "No", "ink")
    save(cv, "queue_machine", (7, 29), (2, 24, 10, 5), BLOB(0.5))


def portrait_wall(pid="portrait_wall", subject="tractor"):
    cv = Canvas(24, 28)
    cv.rect(0, 0, 24, 22, "golddark"); cv.frame(1, 1, 22, 20, "gold"); cv.hline(1, 1, 22, "honey")
    for y in range(3, 19):
        for x in range(3, 21):
            cv.set(x, y, "sky" if y < 12 else "lawn")
    if subject == "tractor":
        cv.rect(7, 10, 10, 4, "signalred"); cv.rect(7, 7, 4, 4, "crimson"); cv.ellipse(9, 15, 2.5, 2.5, "tire")
        cv.ellipse(16, 15.5, 1.6, 1.6, "tire")
    else:  # horse
        cv.rect(7, 9, 10, 4, "sienna"); cv.rect(15, 6, 3, 5, "sienna"); cv.set(16, 5, "umber")
        for x in (8, 10, 14, 16):
            cv.vline(x, 13, 4, "umber")
    save(cv, pid, (12, 32), None, NONE)


def flag_stand():
    cv = Canvas(18, 44)
    cv.vline(5, 2, 40, "golddark"); cv.vline(6, 2, 40, "gold")
    cv.ellipse(6, 2, 1.6, 1.6, "honey")
    for y in range(4, 26):
        for x in range(7, 16):
            c = "emerald" if y < 15 else "jade"
            if y in (17, 18):
                c = "ivory"
            if x > 13:
                c = darker(c)
            cv.set(x, y + (1 if x > 11 else 0), c)
    cv.ellipse(10, 9, 2, 2, "gold")
    cv.ellipse(6, 41, 4, 1.6, "golddark")
    save(cv, "flag_stand", (6, 43), (3, 40, 6, 3), BLOB(0.4))


# ======================================================================== interiors: casino
def cashier_cage():
    cv = Canvas(48, 40)
    box(cv, 1, 16, 46, 4, 20, POLISH, top_i=4.5, front_tex=grain(POLISH, 2.6, 8, horiz=False), front_i=2.6)
    cv.rect(1, 0, 46, 17, "golddark")
    for y in range(2, 16):
        for x in range(3, 45):
            cv.set(x, y, rstep(RAMPS["glass_warm"], 2.2 + (bayer(x, y) - 0.5)))
    for x in range(3, 45, 4):
        cv.vline(x, 2, 14, "gold")
    cv.hline(1, 0, 46, "honey"); cv.rect(9, 1, 30, 6, "oxblood")
    text_center(cv, 24, 1, "CASHIER", "honey")
    cv.rect(18, 12, 12, 4, "soot")                       # the slot
    # chip racks on the counter
    for k, c in enumerate(("signalred", "navy", "emerald", "signalyellow")):
        cv.rect(6 + k * 4, 17, 3, 2, c)
    save(cv, "cashier_cage", (24, 39), (1, 20, 46, 19), BLOB(1.0))


def desk_barbu():
    """Madame Barbu's desk: ebony and gold, the ledger open, a single rose, a green banker's lamp."""
    cv = Canvas(54, 34)
    eb = ["coal", "soot", "trunkshadow", "bark", "barkmid", "sepia"]
    box(cv, 1, 6, 52, 12, 14, eb, top_i=4.2, front_i=2.5,
        front_tex=lambda x, y: ("gold" if y in (1, 12) else rstep(eb, 2.4 + (0.8 if x % 12 == 1 else 0))))
    cv.rect(16, 8, 22, 9, "bone"); cv.vline(27, 8, 9, "putty")            # the ledger
    for yy in range(9, 16, 2):
        cv.hline(18, yy, 8, "ash"); cv.hline(29, yy, 7, "ash")
    cv.hline(29, 15, 5, "crimson")                                          # "LOST", underlined in red
    cv.rect(6, 8, 6, 6, "emerald"); cv.vline(9, 4, 4, "gold"); cv.hline(5, 4, 9, "jade")
    cv.hline(6, 7, 6, "lamplight")
    cv.vline(44, 3, 7, "leafmid"); cv.ellipse(44, 3, 1.6, 1.6, "crimson")   # rose in a glass
    cv.rect(43, 8, 3, 3, "frost")
    for k in range(3):                                                      # chip stack
        cv.hline(48, 12 - k, 3, ("signalred", "ivory", "signalred")[k])
    cv.rect(10, 22, 34, 2, "gold")
    save(cv, "desk_barbu", (27, 33), (1, 14, 52, 19), BLOB(1.0),
         lights=[{"offset": [-18, -27], "radius": 54, "color": [0.75, 1.0, 0.7], "intensity": 0.6}])


def ledger_lectern():
    """The bet, in Grisha's handwriting, with the timetable stapled to it."""
    cv = Canvas(20, 34)
    cv.rect(8, 12, 4, 20, "bark"); cv.vline(8, 12, 20, "barkmid")
    cv.ellipse(10, 32, 6, 1.6, "trunkshadow")
    for y in range(2, 12):
        dx = (11 - y) // 2
        for x in range(2 + dx, 18 - dx):
            cv.set(x, y, "bark" if y > 9 else "sepia")
    cv.rect(3, 1, 14, 8, "bone"); cv.vline(10, 1, 8, "putty")
    for yy in (3, 5, 7):
        cv.hline(4, yy, 5, "ash"); cv.hline(11, yy, 5, "ash")
    cv.rect(12, 2, 4, 3, "paper"); cv.set(12, 2, "steel")                 # stapled timetable
    cv.vline(10, 0, 9, "crimson")                                          # ribbon bookmark
    save(cv, "ledger_lectern", (10, 33), (5, 28, 10, 5), BLOB(0.6))


def safe_big():
    cv = Canvas(26, 34)
    box(cv, 1, 2, 24, 4, 26, ["coal", "soot", "graphite", "gunmetal", "slate", "pebble"], top_i=4, front_i=2.6)
    cv.frame(3, 8, 20, 20, "brassdark")
    cv.ellipse(13, 17, 5, 5, "brass"); cv.ellipse(13, 17, 3.5, 3.5, "golddark"); cv.ellipse(12, 16, 1.5, 1.5, "honey")
    for a in range(0, 360, 45):
        r = math.radians(a)
        cv.set(int(13 + math.cos(r) * 4.5), int(17 + math.sin(r) * 4.5), "cream")
    cv.rect(19, 14, 2, 6, "brass")
    text_center(cv, 13, 29, "1997", "golddark")
    save(cv, "safe_big", (13, 33), (1, 18, 24, 15), BLOB(0.8))


def sofa_velvet():
    cv = Canvas(46, 26)
    box(cv, 3, 1, 40, 2, 10, VELVET, top_i=4, front_i=3)
    for x in range(6, 42, 6):
        cv.set(x, 6, "gold")                                     # tufting buttons
        cv.set(x + 3, 9, "gold")
    box(cv, 2, 11, 42, 5, 6, VELVET, top_i=4, front_i=2.6)
    box(cv, 0, 6, 5, 3, 14, VELVET, top_i=4, front_i=3)
    box(cv, 41, 6, 5, 3, 14, VELVET, top_i=4, front_i=2)
    for x in (3, 41):
        cv.rect(x, 22, 2, 3, "gold")
    save(cv, "sofa_velvet", (23, 25), (1, 12, 44, 13), BLOB(1.0))


def column_marble():
    cv = Canvas(16, 56)
    for y in range(6, 50):
        for x in range(3, 13):
            u = (x - 8) / 5
            v = 4.4 - u * 1.8 + (0.6 if hash2(x, y // 3, 5) < 0.06 else 0)
            if (x + y // 2) % 11 == 0 and hash2(x, y, 6) < 0.5:
                v -= 1.5                                          # marble veins
            cv.set(x, y, rstep(["putty", "stucco", "plaster", "limewash", "ivory", "white"], v))
    box(cv, 1, 1, 14, 2, 3, GOLD, top_i=4.5, front_i=3)
    box(cv, 1, 49, 14, 2, 5, GOLD, top_i=4.5, front_i=2.6)
    save(cv, "column_marble", (8, 55), (2, 48, 12, 7), SIL(0.7))


def palm_pot():
    cv = Canvas(30, 44)
    cylinder(cv, 15, 32, 6, 2, 9, GOLD)
    cv.vline(15, 14, 20, "bark"); cv.vline(16, 16, 18, "barkmid")
    for (ang, ln) in ((-150, 13), (-120, 14), (-90, 11), (-60, 14), (-30, 13), (-170, 10), (-10, 10)):
        r = math.radians(ang)
        for i in range(ln):
            x = 15 + math.cos(r) * i
            y = 15 + math.sin(r) * i * 0.7 + (i * i) * 0.05
            c = "leaf" if i < ln * 0.6 else "leafmid"
            cv.set(int(x), int(y), c); cv.set(int(x), int(y) + 1, "canopy")
            if i % 2 == 0:
                cv.set(int(x) + 1, int(y) + 2, "leafdeep")
    save(cv, "palm_pot", (15, 43), (9, 36, 12, 7), BLOB(0.7))


# ======================================================================== interiors: lost property
UMB = ["navy", "maroon", "slategreen", "soot", "mustard", "crimson", "storm", "aubergine", "jade", "signalyellow"]


def umbrella_stand():
    cv = Canvas(20, 32)
    rng = random.Random(3)
    for i in range(9):
        x = 4 + i * 1.5 + rng.uniform(-1, 1)
        c = UMB[(i * 3) % len(UMB)]
        top = rng.randrange(0, 7)
        cv.line(int(x), top + 2, int(x) + rng.choice((-1, 0, 1)), 20, c)
        cv.set(int(x), top, "bark"); cv.set(int(x) + 1, top, "bark"); cv.set(int(x) + 1, top + 1, "bark")
    cylinder(cv, 10, 16, 8, 2.4, 12, ["graphite", "lead", "steel", "steelight", "chrome"])
    save(cv, "umbrella_stand", (10, 31), (2, 24, 16, 7), BLOB(0.7))


def umbrella_pile():
    """About four thousand umbrellas. Approximately."""
    cv = Canvas(56, 34)
    rng = random.Random(11)
    for _ in range(46):
        x0, y0 = rng.uniform(4, 50), rng.uniform(8, 30)
        ang = rng.uniform(-0.6, 0.6)
        ln = rng.randrange(10, 20)
        c = rng.choice(UMB)
        x1, y1 = x0 + math.cos(ang) * ln, y0 + math.sin(ang) * ln * 0.4
        hump = 1 - abs((y0 - 20) / 18)
        for t in range(ln):
            x = int(x0 + (x1 - x0) * t / ln)
            y = int(y0 + (y1 - y0) * t / ln - hump * 6)
            cv.set(x, y, c); cv.set(x, y + 1, darker(c))
            if t % 4 == 0:
                cv.set(x, y - 1, lighter(c))
        cv.set(int(x1), int(y1 - hump * 6), "bark"); cv.set(int(x1) + 1, int(y1 - hump * 6) - 1, "bark")
    # an open one on top
    cv.ellipse(30, 6, 9, 4, lambda x, y, dx, dy: ("crimson" if (int((math.atan2(dy, dx) + 3.2) * 2.5) % 2) else "ivory") if dy < 0.4 else None)
    cv.vline(30, 6, 7, "soot")
    cv.outline(None, darken=2)
    save(cv, "umbrella_pile", (28, 33), (3, 18, 50, 15), BLOB(1.1))


def umbrella_wall():
    """Wall rail with umbrellas hanging by their crooks."""
    cv = Canvas(60, 34)
    cv.rect(0, 2, 60, 2, "brass"); cv.hline(0, 2, 60, "honey")
    for i, x in enumerate(range(3, 58, 5)):
        c = UMB[(i * 7) % len(UMB)]
        cv.set(x, 4, "bark"); cv.set(x + 1, 5, "bark"); cv.set(x + 1, 6, "bark")
        ln = 18 + (i * 5) % 8
        for y in range(7, 7 + ln):
            w = 1 + (y - 7) // 5
            for xx in range(x + 1 - w // 2, x + 2 + w // 2):
                cv.set(xx, y, c if xx <= x + 1 else darker(c))
        cv.set(x + 1, 7 + ln, "steel")
        cv.set(x + 1, 8 + (i % 3) * 3, "paper")    # tag
    save(cv, "umbrella_wall", (30, 40), None, NONE)


def shelf_lost():
    """Lost-property racking: suitcases, a tuba, a birdcage, boots, one rubber chicken. All tagged."""
    cv = Canvas(52, 48)
    box(cv, 1, 1, 50, 3, 44, ["graphite", "lead", "steel", "steelight", "chrome", "white"], top_i=3.5, front_i=1.2)
    for sy in (14, 28, 42):
        cv.rect(2, sy, 48, 2, "steel"); cv.hline(2, sy, 48, "steelight")
    def tag(x, y):
        cv.set(x, y, "paper"); cv.set(x + 1, y, "paper"); cv.set(x, y - 1, "ash")
    # top shelf: suitcases
    for (x, w, c) in ((4, 12, "sienna"), (17, 9, "navy"), (27, 13, "olive"), (41, 8, "maroon")):
        cv.rect(x, 6, w, 8, c); cv.hline(x, 6, w, lighter(c)); cv.rect(x + w // 2 - 1, 4, 3, 2, "soot")
        tag(x + 1, 10)
    # middle: a tuba, a birdcage, a pair of boots
    cv.ellipse(10, 22, 6, 5, lambda x, y, dx, dy: rstep(GOLD, 4 - dx * 1.5 - dy))
    cv.ellipse(10, 22, 3, 2.5, "brassdark"); cv.line(14, 18, 20, 16, "brass"); tag(16, 26)
    for x in range(24, 34, 2):
        cv.vline(x, 18, 10, "gold")
    cv.hline(24, 18, 10, "gold"); cv.hline(24, 27, 10, "golddark"); cv.set(29, 16, "gold"); cv.set(29, 17, "gold")
    cv.rect(28, 23, 2, 2, "signalyellow"); tag(31, 25)
    for x in (37, 43):
        cv.rect(x, 19, 4, 8, "soot"); cv.rect(x, 25, 6, 2, "soot"); cv.vline(x, 19, 8, "graphite")
    tag(46, 22)
    # bottom: a rubber chicken, a stack of hats, a chess set
    cv.rect(5, 36, 10, 4, "signalyellow"); cv.rect(13, 33, 3, 3, "signalyellow"); cv.set(16, 34, "burntorange")
    cv.set(14, 32, "signalred"); tag(4, 39)
    for k, c in enumerate(("soot", "olive", "maroon")):
        cv.rect(21, 37 - k * 3, 8, 3, c); cv.hline(20, 39 - k * 3, 10, darker(c))
    for y in range(34, 41):
        for x in range(34, 46):
            cv.set(x, y, "ivory" if ((x - 34) // 2 + (y - 34) // 2) % 2 else "soot")
    tag(46, 39)
    save(cv, "shelf_lost", (26, 47), (1, 38, 50, 9), BLOB(0.9))


def counter_lost():
    cv = Canvas(40, 26)
    box(cv, 1, 2, 38, 7, 15, ["cinder", "ashtray", "warmgrey", "mortardark", "grout", "putty"], top_i=4.5, front_i=3)
    cv.rect(6, 3, 12, 6, "bone"); cv.vline(12, 3, 6, "putty")              # the logbook
    for yy in (4, 6):
        cv.hline(7, yy, 4, "ash"); cv.hline(13, yy, 4, "ash")
    cv.ellipse(26, 6, 2.5, 1.5, "brass"); cv.set(26, 4, "gold"); cv.set(25, 5, "honey")   # desk bell
    # the wrench, tagged "SMALL IRON UMBRELLA"
    cv.line(29, 5, 36, 3, "steel"); cv.line(29, 6, 36, 4, "lead")
    cv.rect(36, 2, 2, 3, "steel"); cv.set(28, 5, "steelight")
    cv.rect(33, 6, 3, 2, "paper")
    cv.rect(4, 12, 32, 2, "signalyellow"); text_center(cv, 20, 15, "ASK", "soot")
    save(cv, "counter_lost", (20, 25), (1, 9, 38, 16), BLOB(1.0))


def suitcase_stack():
    cv = Canvas(22, 28)
    for k, (w, c) in enumerate(((20, "sienna"), (17, "navy"), (14, "olive"), (11, "burgundy"))):
        y = 22 - k * 6
        x = 1 + (20 - w) // 2 + (k % 2)
        box(cv, x, y - 2, w, 2, 4, [darker(c, 2), darker(c), c, lighter(c), lighter(c, 2)], top_i=3.5, front_i=2)
        cv.rect(x + w // 2 - 1, y - 3, 3, 1, "soot")
        cv.set(x + 2, y + 1, "paper")
    save(cv, "suitcase_stack", (11, 27), (1, 20, 20, 7), BLOB(0.8))


# ======================================================================== family planning clinic
WHITE_ENAMEL = ["steel", "coolgrey", "fog", "mist", "white"]
MINT = ["slategreen", "oxidized", "jade", "seafoam", "mint", "frost"]


def _heart(cv, cx, cy, c, hi=None):
    """5x4 pixel heart, top-left lobe at (cx-2, cy)."""
    for (dx, dy) in ((-2, 0), (-1, 0), (1, 0), (2, 0), (-2, 1), (-1, 1), (0, 1), (1, 1), (2, 1),
                     (-1, 2), (0, 2), (1, 2), (0, 3)):
        cv.set(cx + dx, cy + dy, c)
    if hi:
        cv.set(cx - 2, cy, hi)


def clinic_reception():
    """Reception counter: white top, mint front with the heart logo, a beige CRT, a bell and tulips."""
    cv = Canvas(50, 32)
    box(cv, 1, 10, 48, 6, 14, MINT, top_i=4.4, front_i=3.2,
        top_tex=lambda x, y: rstep(WHITE_ENAMEL, 3.4 + (0.6 if y == 0 else 0)))
    cv.hline(1, 21, 48, "frost")
    cv.ellipse(25, 22, 5, 4, "ivory"); cv.ellipse(25, 22, 4, 3, "frost")
    _heart(cv, 25, 21, "coral", "salmon")
    # computer: putty CRT seen from behind-left, keyboard
    box(cv, 6, 2, 12, 3, 8, ["warmgrey", "putty", "bone", "linen", "ivory"], top_i=3.6, front_i=2.4)
    cv.rect(8, 6, 8, 5, "windowdark"); cv.hline(9, 7, 4, "neoncyan"); cv.hline(9, 9, 6, "harbor")
    cv.rect(7, 13, 11, 2, "bone"); cv.hline(7, 13, 11, "ivory")
    # bell, appointment book, tulips in a jar
    cv.ellipse(30, 13, 2, 1.5, "chrome"); cv.set(30, 11, "steel"); cv.set(29, 12, "white")
    cv.rect(34, 11, 7, 4, "paper"); cv.vline(37, 11, 4, "ash"); cv.hline(35, 12, 2, "ash")
    for (x, c) in ((44, "signalred"), (46, "signalyellow"), (45, "pink")):
        cv.vline(x, 6, 6, "leafmid"); cv.rect(x - 1, 4 + (x % 2), 2, 2, c)
    cv.rect(43, 10, 5, 4, "frost"); cv.hline(43, 10, 5, "white")
    save(cv, "clinic_reception", (25, 31), (1, 14, 48, 17), BLOB(1.0))


def exam_bed():
    """Padded examination couch with its paper roll, chrome legs and a two-step stool."""
    cv = Canvas(44, 28)
    for x in (5, 36):
        cv.vline(x, 12, 14, "steel"); cv.vline(x + 1, 12, 14, "chrome")
    cv.hline(5, 22, 32, "steel")
    box(cv, 3, 6, 36, 6, 5, MINT, top_i=4.2, front_i=2.6)
    box(cv, 3, 2, 9, 5, 4, MINT, top_i=4.6, front_i=3)                  # raised head end
    cv.rect(14, 6, 24, 6, "paper"); cv.vline(14, 6, 6, "ash")            # paper sheet
    cv.rect(38, 5, 3, 8, "white"); cv.vline(40, 5, 8, "fog")             # the roll
    box(cv, 26, 18, 10, 3, 6, ["graphite", "gunmetal", "steel", "coolgrey", "fog"], top_i=3.6, front_i=2.2)
    cv.hline(26, 19, 10, "rubber")
    save(cv, "exam_bed", (22, 27), (1, 8, 42, 18), BLOB(1.0))


def privacy_screen():
    """Three-panel folding screen: chrome frames, pale curtains pleated by the light."""
    cv = Canvas(40, 36)
    panels = ((1, 2, 12), (14, 0, 12), (27, 2, 12))
    for (x, top, w) in panels:
        for y in range(top + 2, 31):
            for xx in range(x + 1, x + w - 1):
                fold = ((xx - x) % 4)
                v = 3.8 + (0.7 if fold == 1 else -0.5 if fold == 3 else 0) - (0.7 if x > 20 else 0)
                cv.set(xx, y, rstep(MINT, v))
        cv.frame(x, top, w, 31 - top, "steel")
        cv.hline(x, top, w, "chrome")
        cv.vline(x, top, 31 - top, "chrome")
        for fx in (x + 1, x + w - 2):
            cv.vline(fx, 31, 4, "steel")
            cv.set(fx, 35, "rubber")
    save(cv, "privacy_screen", (20, 35), (1, 30, 38, 5), BLOB(0.9))


def scale_medical():
    """Beam balance with a sliding weight, height rod raised."""
    cv = Canvas(18, 42)
    box(cv, 1, 31, 16, 5, 4, ["graphite", "gunmetal", "steel", "coolgrey", "fog", "mist"], top_i=4.2, front_i=2.4)
    cv.rect(3, 32, 12, 3, "rubber")
    cv.vline(13, 2, 30, "steel"); cv.vline(14, 2, 30, "chrome")
    cv.rect(3, 12, 13, 2, "chrome"); cv.hline(3, 13, 13, "steel")
    for x in range(4, 15, 2):
        cv.set(x, 12, "graphite")
    cv.rect(7, 11, 2, 4, "brass")
    cv.rect(5, 1, 10, 2, "steel"); cv.hline(5, 1, 10, "chrome")          # height arm
    cv.rect(14, 18, 2, 5, "ivory"); cv.set(14, 19, "signalred")
    save(cv, "scale_medical", (9, 41), (1, 33, 16, 8), BLOB(0.7))


def water_cooler():
    cv = Canvas(14, 34)
    box(cv, 2, 14, 10, 3, 16, WHITE_ENAMEL, top_i=3.6, front_i=2.4)
    cv.rect(4, 21, 2, 2, "signalred"); cv.rect(8, 21, 2, 2, "neonblue")
    cv.rect(4, 25, 6, 1, "graphite")
    for y in range(1, 14):                                               # the blue bottle
        w = 4 if y < 3 else 5
        for x in range(7 - w, 7 + w):
            cv.set(x, y, rstep(RAMPS["water"], 5.2 + (1.4 if x < 5 else 0) - (1 if x > 9 else 0)))
    cv.rect(5, 0, 4, 2, "neonblue")
    cv.hline(3, 7, 8, "skymid")
    save(cv, "water_cooler", (7, 33), (2, 26, 10, 7), BLOB(0.5))


def cabinet_medical():
    """White cabinet with glass doors: boxes, bottles, a green cross on top."""
    cv = Canvas(22, 38)
    box(cv, 1, 4, 20, 3, 31, WHITE_ENAMEL, top_i=3.6, front_i=2.6)
    for (x0, x1) in ((3, 10), (12, 19)):
        for y in range(9, 26):
            for x in range(x0, x1):
                cv.set(x, y, rstep(RAMPS["glass"], 5.4 + ((x + y) % 7 == 1) * 1.6))
    for yy in (14, 20):
        cv.hline(3, yy, 16, "steel")
    rng = random.Random(4)
    for (y, n) in ((10, 4), (15, 4), (21, 4)):
        for k in range(n):
            x = 4 + k * 4 + (k >= 2) * 1
            c = rng.choice(["amber", "paper", "signalgreen", "ivory", "coral"])
            cv.rect(x, y + 1, 2, 3, c); cv.set(x, y, "white")
    cv.vline(10, 8, 18, "steel"); cv.vline(11, 8, 18, "steel")
    cv.rect(3, 28, 16, 5, "fog"); cv.hline(3, 28, 16, "mist"); cv.rect(9, 30, 4, 1, "chrome")
    cv.rect(9, 0, 4, 4, "emerald"); cv.rect(8, 1, 6, 2, "emerald"); cv.set(10, 1, "jade")
    save(cv, "cabinet_medical", (11, 37), (1, 26, 20, 11), BLOB(0.7))


def brochure_rack():
    cv = Canvas(16, 30)
    cv.vline(7, 4, 24, "steel"); cv.vline(8, 4, 24, "chrome")
    cv.ellipse(8, 28, 5, 1.2, "graphite")
    cols = ["coral", "seafoam", "periwinkle", "signalyellow", "pink", "mint"]
    for row in range(3):
        y = 4 + row * 7
        cv.rect(1, y + 4, 14, 2, "steel")
        for k in range(3):
            c = cols[(row * 3 + k) % len(cols)]
            cv.rect(2 + k * 4, y, 4, 5, c); cv.hline(2 + k * 4, y, 4, lighter(c)); cv.set(3 + k * 4, y + 2, "ink")
    save(cv, "brochure_rack", (8, 29), (4, 26, 8, 3), BLOB(0.5))


def poster_clinic(pid, title, lines, bg):
    """Wall poster: coloured header, heart, two lines of small print."""
    cv = Canvas(30, 36)
    cv.rect(0, 0, 30, 28, "ivory"); cv.frame(0, 0, 30, 28, "putty")
    cv.rect(1, 1, 28, 7, bg); cv.hline(1, 1, 28, lighter(bg))
    text_center(cv, 15, 2, title, "white")
    _heart(cv, 15, 10, "coral", "salmon")
    for i, s in enumerate(lines):
        text_center(cv, 15, 15 + i * 6, s, "graphite")
    cv.set(1, 1, "steel"); cv.set(28, 1, "steel")                      # pins
    save(cv, pid, (15, 36), None, NONE)


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    monument_tractor(); kiosk_bread(); tree_spruce(); flagpole(); board_honor(); topiary_gold(); velvet_rope()
    street_clock()
    grave_plot("grave_plot_blue", "cross", IRON_BLUE, 1)
    grave_plot("grave_plot_green", "obelisk", IRON_GREEN, 2)
    grave_plot("grave_plot_silver", "slab", IRON_SILVER, 3)
    grave_plot("grave_plot_blue_b", "slab", IRON_BLUE, 4)
    grave_plot("grave_plot_green_b", "cross", IRON_GREEN, 5)
    grave_grisha("grave_grisha_magician", "magician")
    grave_grisha("grave_grisha_chess", "chess")
    grave_grisha("grave_grisha_plain", "plain")
    cemetery_gate(); cemetery_wall(); wreath(); water_barrel(); crow()
    barrier_boom(); guard_booth(); watchtower(); pigeon_coop(); concrete_block(); road_sign_customs()
    service_window("window_notary", "NOTARY", "burgundy")
    service_window("window_stamps", "STAMPS", "navy")
    service_window("window_forms", "FORMS", "slategreen")
    filing_cabinet(); coat_rack_full(); desk_office(); stamp_desk(); queue_machine()
    portrait_wall("portrait_tractor", "tractor"); portrait_wall("portrait_horse", "horse"); flag_stand()
    cashier_cage(); desk_barbu(); ledger_lectern(); safe_big(); sofa_velvet(); column_marble(); palm_pot()
    umbrella_stand(); umbrella_pile(); umbrella_wall(); shelf_lost(); counter_lost(); suitcase_stack()
    clinic_reception(); exam_bed(); privacy_screen(); scale_medical(); water_cooler(); cabinet_medical()
    brochure_rack()
    poster_clinic("poster_clinic_ask", "ASK US", ["FREE", "PRIVATE"], "jade")
    poster_clinic("poster_clinic_plan", "PLAN", ["YOUR", "CHOICE"], "periwinkle")
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/story_props.png")
    sheet(items, out, scale=3, cols=8)
    print("wrote", len(items), "->", out)
