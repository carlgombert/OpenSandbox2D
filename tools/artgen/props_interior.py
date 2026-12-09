"""Interior props: apartment, shop, bar, station hall, factory floor.

Wall-mounted pieces (window_wall, wall_carpet, posters, shelves on the wall...)
are anchored at the bottom edge of the wall face, so a map object placed at
the floor line (top of the first floor row) sits on the back wall and always
sorts behind actors standing on the floor.
"""
from __future__ import annotations

import math
import random

from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, write_prop
from shapes import box, cylinder, foliage, text, text_center, text_width, window

OUT: list[tuple[str, Canvas]] = []

BLOB = lambda s=1.0: {"mode": "blob", "scale": s}
NONE = {"mode": "none"}
WOOD = RAMPS["wood"]
DARKWOOD = RAMPS["darkwood"]
POLISH = ["trunkshadow", "bark", "sienna", "cinnamon", "caramel", "toast", "biscuit"]


def save(cv, pid, anchor, hitbox=None, shadow=None, **extra):
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, **extra)
    OUT.append((pid, cv))


def grain(r, base, seed=0, horiz=True):
    def f(x, y):
        g = math.sin((y if horiz else x) * 1.3 + hash2(x // 7, 0, seed) * 6) * 0.4
        return rstep(r, base + g + (hash2(x, y, seed) - 0.5) * 0.5)
    return f


# ---------------------------------------------------------------- apartment
def bed():
    cv = Canvas(34, 38)
    # headboard (north)
    box(cv, 1, 1, 32, 3, 8, POLISH, top_i=5, front_i=3.5)
    # mattress + blanket seen from above
    for y in range(12, 31):
        for x in range(2, 32):
            c = "ivory" if y < 17 else rstep(["wine", "maroon", "crimson", "plaidred", "coral"],
                                             2.5 + ((x // 4 + y // 4) % 2) * 0.9 - (x > 28) * 1)
            if y >= 17 and (x % 8 == 0 or (y - 17) % 8 == 0):
                c = "gold" if bayer(x, y) < 0.5 else "golddark"
            cv.set(x, y, c)
    # pillows
    for px in (5, 18):
        cv.rect(px, 12, 11, 5, "white")
        cv.hline(px, 16, 11, "silver")
        cv.vline(px + 10, 12, 5, "fog")
    # blanket fold
    cv.hline(2, 17, 30, "plaidred")
    # front side panel
    cv.rect(1, 31, 32, 5, POLISH[3])
    cv.hline(1, 31, 32, POLISH[5])
    cv.hline(1, 35, 32, POLISH[1])
    cv.outline(POLISH[0])
    save(cv, "bed", (17, 37), (1, 10, 32, 27), BLOB(1.2))


def table():
    cv = Canvas(34, 24)
    # oilcloth top
    def top(x, y):
        c = "linen" if ((x // 3 + y // 3) % 2) else "bone"
        if (x // 3 + y // 3) % 4 == 0:
            c = "salmon"
        return c
    box(cv, 1, 1, 32, 10, 3, ["sepia", "corduroy", "linen", "bone", "ivory"], top_tex=top, front_i=2)
    for x in (2, 29):
        cv.rect(x, 15, 3, 8, POLISH[2])
        cv.vline(x, 15, 8, POLISH[4])
    # a teapot and cup
    cv.ellipse(10, 6, 3, 2.4, lambda x, y, dx, dy: rstep(RAMPS["red"], 4 - dy * 1.5 - dx))
    cv.set(13, 5, "maroon")
    cv.rect(20, 5, 3, 3, "ivory"); cv.set(23, 6, "ivory")
    save(cv, "table", (17, 23), (1, 4, 32, 18), BLOB(1.0))


def chair():
    cv = Canvas(14, 22)
    box(cv, 2, 1, 10, 2, 9, POLISH, top_i=4, front_i=3)
    for y in (3, 6):
        cv.hline(3, y, 8, POLISH[2])
    box(cv, 1, 11, 12, 4, 2, ["sepia", "maroon", "crimson", "coral", "salmon"], top_i=3)
    for x in (2, 10):
        cv.rect(x, 18, 2, 3, POLISH[1])
    save(cv, "chair", (7, 21), (2, 14, 10, 7), BLOB(0.6))


def sofa():
    cv = Canvas(44, 26)
    r = ["aubergine", "wine", "velvet", "mauve", "lavender"]
    box(cv, 3, 1, 38, 3, 9, r, top_i=3, front_i=2)
    for x in (16, 28):
        cv.vline(x, 5, 8, r[1])
    box(cv, 3, 12, 38, 5, 5, r, top_i=3, front_i=2)
    box(cv, 1, 8, 5, 3, 13, r, top_i=3, front_i=1.5)
    box(cv, 38, 8, 5, 3, 13, r, top_i=3, front_i=1.5)
    for x in (4, 38):
        cv.rect(x, 22, 2, 3, "bark")
    save(cv, "sofa", (22, 25), (1, 12, 42, 13), BLOB(1.2))


def wardrobe():
    cv = Canvas(28, 46)
    box(cv, 1, 1, 26, 4, 39, POLISH, top_i=5, front_tex=grain(POLISH, 3.6, 3, horiz=False), front_i=3.6)
    cv.vline(14, 6, 38, POLISH[0])
    for x in (12, 16):
        cv.rect(x, 22, 1, 4, "brass")
    for (x0, x1) in ((3, 12), (16, 25)):
        cv.frame(x0, 8, x1 - x0 + 1, 30, POLISH[1])
    cv.rect(2, 41, 24, 3, POLISH[1])
    # suitcase on top
    cv.rect(6, 0, 14, 3, "sienna"); cv.hline(6, 0, 14, "caramel")
    save(cv, "wardrobe", (14, 45), (1, 34, 26, 11), BLOB(1.0))


def stenka():
    """The Soviet wall unit: polished cabinets, glass vitrine with crystal, books, TV niche."""
    cv = Canvas(62, 50)
    box(cv, 1, 1, 60, 4, 43, POLISH, top_i=5, front_tex=grain(POLISH, 3.8, 7, horiz=False), front_i=3.8)
    # vitrine (left) with crystal
    cv.rect(4, 8, 18, 20, "abyss")
    for y in range(8, 28):
        for x in range(4, 22):
            cv.set(x, y, rstep(RAMPS["glass"], 1.5 + ((x + y) % 9 == 3) * 2.5))
    for sy in (14, 21):
        cv.hline(4, sy, 18, "ice")
    rng = random.Random(4)
    for sy in (13, 20, 27):
        for x in range(6, 21, 3):
            cv.set(x, sy, "frost"); cv.set(x, sy - 1, "ice"); cv.set(x + 1, sy, "chrome")
    cv.frame(3, 7, 20, 22, POLISH[1])
    # books (middle)
    for x in range(25, 38):
        h = rng.randrange(6, 9)
        c = rng.choice(["crimson", "navy", "jade", "mustard", "sienna", "bone"])
        cv.vline(x, 16 - h, h, c)
        cv.set(x, 16 - h, lighter(c))
    cv.hline(25, 16, 13, POLISH[1])
    # TV niche (right) with CRT
    cv.rect(40, 8, 18, 18, POLISH[1])
    cv.rect(42, 11, 14, 13, "graphite")
    cv.rect(43, 12, 10, 9, "slateblue")
    for y in range(12, 21):
        for x in range(43, 53):
            cv.set(x, y, rstep(["abyss", "storm", "slateblue", "periwinkle"], 1.6 + ((x + y) % 6 == 0) - (x > 50)))
    cv.set(54, 13, "signalred"); cv.set(54, 15, "steel"); cv.set(54, 17, "steel")
    # lower doors
    for (x0, w) in ((3, 18), (23, 16), (41, 17)):
        cv.frame(x0, 31, w, 11, POLISH[1])
        cv.set(x0 + w // 2, 36, "brass")
    save(cv, "stenka", (31, 49), (1, 38, 60, 11), BLOB(1.0))


def tv():
    cv = Canvas(20, 24)
    box(cv, 1, 1, 18, 3, 14, POLISH, top_i=5, front_i=3)
    cv.rect(3, 6, 11, 9, "graphite")
    for y in range(7, 14):
        for x in range(4, 13):
            cv.set(x, y, rstep(["abyss", "storm", "slateblue", "periwinkle"], 1.8 + ((x + y) % 5 == 0)))
    cv.set(16, 7, "signalred"); cv.set(16, 10, "steel"); cv.set(16, 12, "steel")
    cv.line(7, 0, 4, -3, "steel")
    for x in (3, 15):
        cv.vline(x, 19, 4, "graphite")
    cv.set(9, 0, "steel"); cv.set(10, 0, "steel")
    save(cv, "tv", (10, 23), (2, 14, 16, 9), BLOB(0.7))


def fridge():
    cv = Canvas(18, 38)
    r = ["putty", "stucco", "bone", "ivory", "white"]
    box(cv, 1, 1, 16, 3, 33, r, top_i=4, front_i=3)
    cv.hline(2, 14, 14, "stucco")
    cv.rect(14, 8, 1, 5, "chrome"); cv.rect(14, 18, 1, 8, "chrome")
    cv.rect(4, 6, 6, 2, "chrome")
    text(cv, 4, 6, "ZIL", "steel")
    save(cv, "fridge", (9, 37), (1, 26, 16, 11), BLOB(0.8))


def stove():
    cv = Canvas(18, 24)
    r = ["putty", "stucco", "bone", "ivory", "white"]
    box(cv, 1, 1, 16, 7, 14, r, top_i=3.5, front_i=3)
    for (x, y) in ((5, 3), (12, 3), (5, 6), (12, 6)):
        cv.ellipse(x, y, 2.2, 1.3, "graphite")
        cv.set(x, y, "steel")
    cv.rect(3, 11, 12, 8, "graphite")
    cv.rect(4, 12, 10, 4, "soot")
    cv.hline(4, 10, 10, "chrome")
    cv.ellipse(12, 2, 3, 2, "navy")  # kettle
    save(cv, "stove", (9, 23), (1, 9, 16, 14), BLOB(0.8))


def plant_pot():
    cv = Canvas(18, 28)
    cylinder(cv, 9, 20, 4, 1.5, 4, RAMPS["redwood"], outline=False)
    blobs = [(6, 12, 4.5), (12, 11, 4.5), (9, 6, 5), (9, 15, 4)]
    foliage(cv, blobs, RAMPS["foliage"], 9, clump=1.8)
    cv.outline("trunkshadow")
    save(cv, "plant_pot", (9, 27), (5, 22, 8, 5), BLOB(0.5))


def lamp_floor():
    cv = Canvas(14, 36)
    cv.vline(7, 10, 24, "brass")
    cv.ellipse(7, 34, 4, 1.5, "brassdark")
    for y in range(1, 10):
        hw = 2 + y // 2
        for x in range(7 - hw, 7 + hw + 1):
            cv.set(x, y, "honey" if x < 7 else "amber")
    cv.hline(2, 10, 11, "golddark")
    save(cv, "lamp_floor", (7, 35), (5, 32, 5, 4), BLOB(0.4), emissive=True,
         lights=[{"offset": [0, -28], "radius": 48, "color": [1.0, 0.78, 0.45], "intensity": 1.0}])


def radiator():
    cv = Canvas(22, 14)
    for x in range(1, 21):
        c = "white" if x % 3 == 0 else ("bone" if x % 3 == 1 else "putty")
        cv.vline(x, 1, 11, c)
    cv.hline(1, 1, 20, "white"); cv.hline(1, 12, 20, "stucco")
    cv.outline("ashtray")
    save(cv, "radiator", (11, 13), None, NONE)


# ---------------------------------------------------------------- wall mounted (anchor = bottom of wall face)
def window_wall(pid="window_wall", night=False):
    cv = Canvas(26, 34)
    cv.rect(1, 2, 24, 24, "ivory")
    cv.frame(1, 2, 24, 24, "putty")
    for y in range(4, 24):
        for x in range(3, 23):
            v = 6.2 - (y - 4) * 0.12 + ((x + y) % 11 == 2) * 1.2
            c = rstep(RAMPS["glass"], v)
            if y > 18:
                c = "ivy" if (x * 7 + y) % 5 else "mossmid"  # treetops outside
            cv.set(x, y, c)
    cv.vline(12, 4, 20, "ivory"); cv.vline(13, 4, 20, "bone")
    cv.hline(3, 10, 20, "ivory")
    # tulle curtains
    for y in range(2, 26):
        for x in list(range(1, 5)) + list(range(21, 25)):
            if (x + y) % 2 == 0:
                cv.set(x, y, "silk" if (x + y) % 4 else "frost")
    cv.rect(0, 26, 26, 3, "white")
    cv.hline(0, 28, 26, "stucco")
    # radiator under the window
    for x in range(3, 23):
        cv.vline(x, 30, 4, "white" if x % 3 == 0 else "bone")
    save(cv, pid, (13, 33), None, NONE)


def wall_carpet():
    cv = Canvas(44, 30)
    for y in range(30):
        for x in range(44):
            dx, dy = abs(x - 22) / 22, abs(y - 15) / 15
            d = dx + dy
            c = "wine"
            if x < 2 or x > 41 or y < 2 or y > 27:
                c = "oxblood" if (x + y) % 2 else "gold"
            elif x < 4 or x > 39 or y < 4 or y > 25:
                c = "navy"
            elif d < 0.25:
                c = "gold" if (x + y) % 2 else "honey"
            elif d < 0.33:
                c = "ivory"
            elif d < 0.55:
                c = "crimson" if ((x // 2 + y // 2) % 2) else "maroon"
            elif d < 0.62:
                c = "gold"
            elif (x * 3 + y * 5) % 11 == 0:
                c = "teal"
            cv.set(x, y, c)
    for x in range(0, 44, 2):  # fringe
        cv.set(x, 29, "linen")
    save(cv, "wall_carpet", (22, 34), None, NONE)


def picture(pid, kind, seed=1):
    cv = Canvas(16, 14)
    cv.rect(0, 0, 16, 13, "golddark")
    cv.frame(0, 0, 16, 13, "brassdark")
    for y in range(2, 11):
        for x in range(2, 14):
            if kind == "landscape":
                c = "skymid" if y < 6 else ("lawn" if y < 9 else "mossdark")
                if y == 6 and x % 3 == 0:
                    c = "pine"
            else:
                c = "sepia"
                if (x - 8) ** 2 + (y - 5) ** 2 < 6:
                    c = "skinmid"
                if y > 8:
                    c = "navy"
            cv.set(x, y, c)
    cv.hline(1, 13, 14, "graphite")
    save(cv, pid, (8, 30), None, NONE)


def clock_wall():
    cv = Canvas(12, 12)
    cv.ellipse(6, 6, 5.5, 5.5, "graphite")
    cv.ellipse(6, 6, 4.5, 4.5, "ivory")
    cv.vline(6, 3, 4, "ink"); cv.hline(6, 6, 3, "ink")
    save(cv, "clock_wall", (6, 34), None, NONE)


def poster(pid, lines, bg, fg):
    w = max(18, max(text_width(t) for t in lines) + 4)
    w += w % 2
    cv = Canvas(w, 24)
    cv.rect(0, 0, w, 24, bg)
    cv.hline(0, 0, w, lighter(bg))
    for i, t in enumerate(lines):
        text_center(cv, w // 2, 2 + i * 6, t, fg)
    cv.ellipse(w // 2, 17, 4, 4, fg)
    cv.ellipse(w // 2, 17, 2, 2, bg)
    cv.set(1, 1, "steel"); cv.set(w - 2, 1, "steel")
    save(cv, pid, (w // 2, 30), None, NONE)


def shelf_goods():
    cv = Canvas(48, 44)
    box(cv, 1, 1, 46, 3, 40, ["sepia", "barkmid", "wood", "woodmid", "woodlight", "plank"], top_i=4, front_i=2)
    rng = random.Random(7)
    for sy in (6, 16, 26):
        cv.hline(2, sy + 8, 44, "woodlight")
        cv.hline(2, sy + 9, 44, "bark")
        x = 3
        while x < 44:
            kind = rng.choice(["jar", "can", "box", "bottle", "bread"])
            if kind == "jar":
                cv.rect(x, sy + 3, 4, 5, rng.choice(["coral", "honey", "jade"]))
                cv.hline(x, sy + 2, 4, "chrome"); cv.set(x, sy + 4, "frost"); x += 5
            elif kind == "can":
                cv.rect(x, sy + 4, 3, 4, "tin"); cv.hline(x, sy + 5, 3, rng.choice(["crimson", "navy", "signalgreen"]))
                x += 4
            elif kind == "box":
                c = rng.choice(["signalyellow", "skymid", "salmon", "bone"])
                cv.rect(x, sy + 1, 5, 7, c); cv.vline(x + 4, sy + 1, 7, darker(c)); x += 6
            elif kind == "bottle":
                c = rng.choice(["emerald", "umber", "frost"])
                cv.rect(x, sy + 3, 2, 5, c); cv.set(x, sy + 2, c); cv.set(x, sy + 1, "crimson"); x += 3
            else:
                cv.ellipse(x + 3, sy + 6, 3.4, 2, "toast"); cv.hline(x + 1, sy + 5, 4, "caramel"); x += 7
    save(cv, "shelf_goods", (24, 43), (1, 36, 46, 7), BLOB(0.9))


def counter():
    cv = Canvas(34, 24)
    box(cv, 1, 1, 32, 6, 15, POLISH, top_i=5, front_tex=grain(POLISH, 3.2, 2, horiz=False), front_i=3.2)
    # glass display front
    for y in range(9, 19):
        for x in range(4, 30):
            cv.set(x, y, rstep(RAMPS["glass"], 3.5 + ((x + y) % 8 == 3) * 2))
    cv.frame(3, 8, 28, 12, POLISH[1])
    # cash register
    box(cv, 20, 0, 10, 3, 5, ["graphite", "lead", "steel", "steelight", "chrome"], top_i=3)
    cv.rect(21, 1, 4, 1, "neongreen")
    save(cv, "counter", (17, 23), (1, 7, 32, 16), BLOB(1.0))


def bar_counter():
    cv = Canvas(34, 26)
    box(cv, 1, 2, 32, 6, 16, ["trunkshadow", "bark", "barkmid", "sienna", "cinnamon", "caramel"], top_i=5,
        front_tex=lambda x, y: ("brass" if y == 13 else rstep(DARKWOOD, 3.5 - (x % 6 == 5) * 1.2)), front_i=3)
    for (x, c) in ((6, "emerald"), (10, "umber"), (24, "frost")):
        cv.rect(x, 0, 2, 5, c); cv.set(x, -1, c)
    cv.rect(15, 3, 3, 3, "frost"); cv.set(16, 3, "honey")
    save(cv, "bar", (17, 25), (1, 8, 32, 17), BLOB(1.0))


def bottle_shelf():
    cv = Canvas(56, 30)
    for sy in (3, 15):
        cv.rect(0, sy + 9, 56, 2, "barkmid")
        cv.hline(0, sy + 9, 56, "caramel")
        rng = random.Random(sy)
        x = 2
        while x < 53:
            c = rng.choice(["emerald", "umber", "frost", "amber", "crimson", "ice", "honey"])
            h = rng.randrange(5, 9)
            cv.rect(x, sy + 9 - h, 2, h, c)
            cv.set(x, sy + 9 - h - 1, "chrome" if c == "frost" else darker(c))
            cv.set(x, sy + 9 - h + 1, lighter(c))
            x += 3
    cv.rect(0, 27, 56, 3, "soot")
    save(cv, "bottle_shelf", (28, 30), None, NONE)


def stool():
    cv = Canvas(10, 16)
    cv.ellipse(5, 3, 4, 2, lambda x, y, dx, dy: "crimson" if dy < 0.3 else "maroon")
    cv.vline(5, 5, 9, "chrome"); cv.vline(4, 5, 9, "steel")
    cv.ellipse(5, 14, 3.5, 1.2, "steel")
    save(cv, "stool", (5, 15), (2, 12, 6, 4), BLOB(0.4))


def table_round():
    cv = Canvas(24, 22)
    cv.ellipse(12, 7, 11, 5, "graphite")
    cv.ellipse(12, 6, 11, 5, lambda x, y, dx, dy: rstep(POLISH, 4.5 - dy - dx * 0.5))
    cv.vline(12, 11, 9, "bark"); cv.vline(11, 11, 9, "sienna")
    cv.ellipse(12, 20, 5, 1.3, "bark")
    cv.rect(8, 4, 2, 3, "frost"); cv.set(8, 4, "honey")
    save(cv, "table_round", (12, 21), (4, 14, 16, 7), BLOB(0.9))


def slot_machine():
    cv = Canvas(18, 34)
    box(cv, 1, 2, 16, 3, 28, RAMPS["red"], top_i=5, front_i=3)
    cv.rect(3, 8, 12, 8, "soot")
    for i, c in enumerate(("signalred", "gold", "neongreen")):
        cv.rect(4 + i * 4, 9, 3, 6, "ivory")
        cv.set(5 + i * 4, 11, c); cv.set(5 + i * 4, 12, c)
    cv.rect(3, 4, 12, 3, "gold")
    text(cv, 4, 4, "777", "crimson")
    cv.vline(17, 8, 8, "chrome"); cv.set(17, 7, "signalred")
    cv.rect(4, 20, 10, 3, "golddark")
    save(cv, "slot_machine", (9, 33), (1, 22, 16, 11), BLOB(0.8), emissive=True,
         lights=[{"offset": [0, -22], "radius": 30, "color": [1.0, 0.45, 0.5], "intensity": 0.7}])


def neon_wall(pid, word, color, frame):
    w = len(word) * 8 + 8
    cv = Canvas(w, 16)
    cv.rect(0, 0, w, 16, "soot")
    cv.frame(0, 0, w, 16, frame)
    text_center(cv, w // 2, 3, word, color, shadow=darker(color, 2), scale=2)
    save(cv, pid, (w // 2, 30), None, NONE, emissive=True)


# ---------------------------------------------------------------- station hall
def bench_station():
    cv = Canvas(50, 20)
    box(cv, 1, 1, 48, 2, 7, POLISH, top_i=5, front_i=3.5)
    for y in (3, 6):
        cv.hline(2, y, 46, POLISH[2])
    box(cv, 1, 10, 48, 4, 2, POLISH, top_i=5, front_i=3)
    for x in (2, 23, 45):
        cv.rect(x, 16, 3, 4, "iron")
    save(cv, "bench_station", (25, 19), (1, 10, 48, 9), BLOB(1.2))


def ticket_window():
    cv = Canvas(36, 34)
    cv.rect(0, 0, 36, 30, "bone")
    cv.frame(0, 0, 36, 30, "golddark")
    cv.rect(3, 3, 30, 5, "navy")
    text_center(cv, 18, 3, "TICKETS", "ivory")
    for y in range(10, 25):
        for x in range(5, 31):
            cv.set(x, y, rstep(RAMPS["glass"], 3.6 + ((x + y) % 9 == 2) * 2 - (y > 20)))
    cv.rect(13, 22, 10, 3, "soot")
    cv.rect(2, 25, 32, 5, "putty"); cv.hline(2, 25, 32, "ivory")
    save(cv, "ticket_window", (18, 34), None, NONE)


def timetable():
    cv = Canvas(42, 26)
    cv.rect(0, 0, 42, 24, "soot")
    cv.frame(0, 0, 42, 24, "steel")
    rows = ["BEACH  10:15", "FARM   11:40", "PRESS  12:05"]
    for i, r in enumerate(rows):
        text(cv, 2, 3 + i * 7, r[:10], "amber")
    save(cv, "timetable", (21, 32), None, NONE, emissive=True)


# ---------------------------------------------------------------- factory floor
def press_machine():
    cv = Canvas(42, 56)
    m = ["soot", "graphite", "slategreen", "oxidized", "verdigris", "sage", "lichen"]
    # frame columns
    box(cv, 3, 4, 8, 4, 44, m, top_i=5, front_i=3.5)
    box(cv, 31, 4, 8, 4, 44, m, top_i=5, front_i=3.5)
    # crown
    box(cv, 1, 0, 40, 6, 10, m, top_i=5.5, front_i=4)
    cv.rect(14, 10, 14, 4, "signalyellow")
    for x in range(14, 28, 4):
        cv.rect(x, 10, 2, 4, "soot")
    # ram + die
    box(cv, 12, 18, 18, 4, 9, RAMPS["metal"], top_i=5)
    cv.vline(20, 14, 4, "chrome"); cv.vline(21, 14, 4, "steel")
    box(cv, 9, 36, 24, 6, 6, RAMPS["metal"], top_i=4)
    # cans on the die
    for x in (15, 21, 27):
        cv.rect(x, 37, 3, 3, "tin"); cv.hline(x, 38, 3, "crimson")
    # base
    box(cv, 0, 48, 42, 3, 5, ["coal", "soot", "graphite", "gunmetal", "pebble"], top_i=3)
    cv.rect(33, 24, 5, 7, "soot"); cv.set(34, 25, "signalred"); cv.set(36, 25, "neongreen")
    save(cv, "can_press_machine", (21, 55), (0, 40, 42, 15), BLOB(1.4), fadeBehind=True)


def conveyor():
    cv = Canvas(66, 22)
    box(cv, 1, 2, 64, 8, 6, ["coal", "soot", "graphite", "asphalt", "charcoal", "gunmetal"], top_i=3,
        top_tex=lambda x, y: "graphite" if x % 4 == 0 else ("charcoal" if y % 2 else "asphalt"))
    for x in (1, 64):
        cv.vline(x, 2, 14, "signalyellow")
    for x in range(4, 64, 10):
        cv.ellipse(x, 13, 1.6, 1.6, "steel")
    for x in (6, 30, 58):
        cv.rect(x, 16, 2, 5, "iron")
    rng = random.Random(2)
    for x in range(6, 60, 7):
        if rng.random() < 0.7:
            cylinder(cv, x, 1, 2, 1, 3, RAMPS["red"] if rng.random() < 0.5 else RAMPS["tin"], outline=False)
    save(cv, "conveyor_belt", (33, 21), (1, 8, 64, 9), BLOB(1.4))


def lockers():
    cv = Canvas(40, 42)
    m = ["graphite", "slateblue", "periwinkle", "horizon", "mist"]
    box(cv, 1, 1, 38, 3, 37, m, top_i=4, front_i=2)
    for x in range(1, 39, 9):
        cv.vline(x, 4, 37, m[0])
        for y in (8, 10, 12):
            cv.hline(x + 3, y, 4, m[0])
        cv.set(x + 7, 22, "chrome")
    save(cv, "lockers", (20, 41), (1, 32, 38, 9), BLOB(1.0))


def workbench():
    cv = Canvas(40, 26)
    box(cv, 1, 4, 38, 8, 4, ["trunkshadow", "bark", "barkmid", "wood", "woodmid"], top_i=4)
    for x in (2, 35):
        cv.rect(x, 16, 3, 9, "irondark")
    cv.hline(3, 21, 34, "iron")
    # vise, tools, pegboard bits
    box(cv, 4, 1, 7, 3, 4, RAMPS["metal"], top_i=4)
    cv.line(16, 7, 22, 9, "steel"); cv.set(23, 9, "crimson")
    cv.rect(26, 6, 6, 3, "signalred")
    cv.set(14, 10, "brass"); cv.set(30, 10, "brass")
    save(cv, "workbench", (20, 25), (1, 10, 38, 15), BLOB(1.0))


def wall_fan():
    cv = Canvas(22, 22)
    cv.rect(0, 0, 22, 22, "graphite")
    cv.frame(0, 0, 22, 22, "steel")
    cv.ellipse(11, 11, 9, 9, "soot")
    for a in range(3):
        ang = a * 2.1
        cv.line(11, 11, int(11 + math.cos(ang) * 8), int(11 + math.sin(ang) * 8), "lead")
    cv.ellipse(11, 11, 2, 2, "steel")
    save(cv, "wall_fan", (11, 32), None, NONE)


def pipes_wall():
    cv = Canvas(64, 16)
    for (y, r) in ((2, RAMPS["yellow"]), (8, RAMPS["metal"])):
        for x in range(64):
            for k in range(4):
                cv.set(x, y + k, rstep(r, 5 - abs(k - 1) * 1.5))
        for x in range(6, 64, 16):
            cv.vline(x, y - 1, 6, "irondark")
    save(cv, "pipes_wall", (32, 24), None, NONE)


def doormat():
    cv = Canvas(16, 8)
    for y in range(8):
        for x in range(16):
            cv.set(x, y, "burlap" if (x + y) % 2 else "felt")
    cv.frame(0, 0, 16, 8, "sepia")
    save(cv, "doormat", (8, 8), None, NONE)


def rug():
    cv = Canvas(48, 32)
    for y in range(32):
        for x in range(48):
            dx, dy = abs(x - 23.5) / 24, abs(y - 15.5) / 16
            c = "burgundy"
            if x < 2 or x > 45 or y < 2 or y > 29:
                c = "gold" if (x + y) % 2 else "golddark"
            elif x < 4 or x > 43 or y < 4 or y > 27:
                c = "navy"
            elif dx + dy < 0.35:
                c = "crimson" if (x + y) % 3 else "gold"
            elif dx + dy < 0.42:
                c = "ivory"
            elif (x // 3 + y // 3) % 5 == 0:
                c = "wine"
            cv.set(x, y, c)
    save(cv, "rug", (24, 32), None, NONE)


def generate():
    OUT.clear()
    bed(); table(); chair(); sofa(); wardrobe(); stenka(); tv(); fridge(); stove(); plant_pot(); lamp_floor()
    radiator(); window_wall(); wall_carpet(); picture("picture_landscape", "landscape"); picture("picture_portrait", "portrait")
    clock_wall(); poster("poster_work", ("WORK", "SAFE"), "crimson", "ivory"); poster("poster_sport", ("GTO", "SPORT"), "navy", "signalyellow")
    poster("poster_train", ("RAIL", "WAYS"), "jade", "ivory")
    shelf_goods(); counter(); bar_counter(); bottle_shelf(); stool(); table_round(); slot_machine()
    neon_wall("neon_casino", "CASINO", "lamplight", "amber"); neon_wall("neon_bar", "BAR", "neonpink", "magenta")
    bench_station(); ticket_window(); timetable()
    press_machine(); conveyor(); lockers(); workbench(); wall_fan(); pipes_wall(); doormat(); rug()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/interior.png")
    sheet(items, out, scale=3, cols=9, bg=(140, 110, 80))
    print("wrote", len(items), "->", out)
