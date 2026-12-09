"""Buyable apartment furniture that is not in props_interior.py, plus turned views.

Turned views ("<id>_side", "<id>_back") are drawn, never rotated sprites: the game picks
the view from furniture.json "rotations". A side view faces east; west is the same
sprite mirrored (":flip"). Footprints swap for side views (a 3x1 sofa becomes 1x3), so
the side sprite is as wide as the short side and as deep as the long one.

Run:  python3 props_furniture.py [preview.png]
"""
from __future__ import annotations

import random

from pix import Canvas, RAMPS, bayer, lighter, rstep, write_prop
from shapes import box

OUT: list[tuple[str, Canvas]] = []

BLOB = lambda s=1.0: {"mode": "blob", "scale": s}
NONE = {"mode": "none"}
POLISH = ["trunkshadow", "bark", "sienna", "cinnamon", "caramel", "toast", "biscuit"]
MUSTARD = ["umber", "golddark", "brassdark", "mustard", "gold", "honey"]
PLUM = ["aubergine", "wine", "velvet", "mauve", "lavender"]
RED_SEAT = ["sepia", "maroon", "crimson", "coral", "salmon"]
CREAM = ["putty", "stucco", "bone", "ivory", "white"]


def save(cv, pid, anchor, hitbox=None, shadow=None, **extra):
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, **extra)
    OUT.append((pid, cv))


def oilcloth(x, y):
    c = "linen" if ((x // 3 + y // 3) % 2) else "bone"
    return "salmon" if (x // 3 + y // 3) % 4 == 0 else c


# ---------------------------------------------------------------- seating
def armchair():
    cv = Canvas(18, 24)
    box(cv, 3, 1, 12, 2, 9, MUSTARD, top_i=4, front_i=3)          # backrest
    for x in range(5, 14, 3):
        cv.vline(x, 4, 7, MUSTARD[2])                                # corduroy ribs
    box(cv, 3, 12, 12, 4, 4, MUSTARD, top_i=4.4, front_i=3)        # cushion
    for x0 in (1, 14):                                               # wooden arms
        box(cv, x0, 9, 3, 6, 6, POLISH, top_i=5, front_i=3)
    for x in (2, 15):
        cv.vline(x, 21, 2, POLISH[1])
    save(cv, "armchair", (9, 23), None, BLOB(0.7))


def armchair_side():
    """Seat faces east: backrest on the west, near arm along the south."""
    cv = Canvas(18, 24)
    box(cv, 6, 7, 10, 2, 3, POLISH, top_i=5, front_i=3.4)           # far arm
    box(cv, 2, 2, 4, 10, 10, MUSTARD, top_i=4, front_i=2.6)         # backrest, edge-on
    for y in range(4, 12, 3):
        cv.hline(3, y, 2, MUSTARD[2])
    box(cv, 6, 10, 10, 6, 4, MUSTARD, top_i=4.4, front_i=3)         # cushion
    box(cv, 5, 15, 11, 2, 3, POLISH, top_i=5, front_i=3)            # near arm
    cv.vline(6, 20, 1, POLISH[1]); cv.vline(15, 20, 1, POLISH[1])
    save(cv, "armchair_side", (9, 23), None, BLOB(0.7))


def armchair_back():
    cv = Canvas(18, 24)
    for x0 in (1, 14):
        box(cv, x0, 6, 3, 5, 6, POLISH, top_i=5, front_i=3)
    box(cv, 3, 3, 12, 2, 16, MUSTARD, top_i=4, front_i=2.5)         # back of the backrest
    for y in range(7, 19, 4):
        cv.hline(4, y, 10, MUSTARD[1])
    for x in (4, 13):
        cv.vline(x, 21, 2, POLISH[1])
    save(cv, "armchair_back", (9, 23), None, BLOB(0.7))


def chair_side():
    cv = Canvas(14, 22)
    box(cv, 2, 1, 3, 9, 9, POLISH, top_i=4, front_i=3)              # back, edge-on
    box(cv, 4, 10, 8, 4, 2, RED_SEAT, top_i=3)                      # seat
    for x in (4, 10):
        cv.rect(x, 17, 2, 4, POLISH[1])
    save(cv, "chair_side", (7, 21), None, BLOB(0.6))


def chair_back():
    cv = Canvas(14, 22)
    box(cv, 1, 9, 12, 3, 2, RED_SEAT, top_i=3)
    box(cv, 2, 2, 10, 2, 13, POLISH, top_i=4, front_i=2.6)
    for y in (6, 10):
        cv.hline(3, y, 8, POLISH[1])
    for x in (2, 10):
        cv.rect(x, 18, 2, 3, POLISH[1])
    save(cv, "chair_back", (7, 21), None, BLOB(0.6))


def sofa_side():
    """3-seat sofa facing east: footprint 1x3."""
    cv = Canvas(20, 58)
    box(cv, 4, 1, 14, 5, 11, PLUM, top_i=3, front_i=2)              # far (north) arm
    box(cv, 2, 4, 5, 44, 10, PLUM, top_i=3, front_i=1.6)            # backrest along the west
    box(cv, 6, 10, 11, 38, 5, PLUM, top_i=3.2, front_i=2)           # seat
    for y in (22, 35):
        cv.hline(6, y, 11, PLUM[1])                                 # cushion seams
    box(cv, 4, 43, 14, 5, 9, PLUM, top_i=3, front_i=2)              # near (south) arm
    for x in (5, 16):
        cv.rect(x, 55, 2, 2, "bark")
    save(cv, "sofa_side", (10, 57), None, BLOB(1.2))


# ---------------------------------------------------------------- beds and tables
def bed_side():
    """Headboard on the west; the bed still covers 2x2 tiles."""
    cv = Canvas(34, 38)
    for y in range(4, 31):
        for x in range(5, 33):
            c = "ivory" if x < 11 else rstep(["wine", "maroon", "crimson", "plaidred", "coral"],
                                             2.5 + ((x // 4 + y // 4) % 2) * 0.9 - (y > 27) * 1)
            if x >= 11 and (x % 8 == 3 or (y - 4) % 8 == 0):
                c = "gold" if bayer(x, y) < 0.5 else "golddark"
            cv.set(x, y, c)
    for py in (5, 18):                                              # pillows
        cv.rect(5, py, 6, 11, "white")
        cv.vline(10, py, 11, "silver")
        cv.hline(5, py + 10, 6, "fog")
    cv.vline(11, 4, 27, "plaidred")
    cv.rect(5, 31, 28, 5, POLISH[3])                                # side panel
    cv.hline(5, 31, 28, POLISH[5])
    cv.hline(5, 35, 28, POLISH[1])
    box(cv, 1, 1, 4, 30, 6, POLISH, top_i=5, front_i=3.4)          # headboard
    cv.outline(POLISH[0])
    save(cv, "bed_side", (17, 37), None, BLOB(1.2))


def table_side():
    cv = Canvas(18, 40)
    box(cv, 1, 1, 16, 26, 3, ["sepia", "corduroy", "linen", "bone", "ivory"], top_tex=oilcloth, front_i=2)
    for y in (2, 24):
        cv.rect(2, 31, 3, 8, POLISH[2]) if y == 24 else None
    for x in (2, 13):
        cv.rect(x, 31, 3, 8, POLISH[2])
        cv.vline(x, 31, 8, POLISH[4])
    cv.ellipse(8, 9, 3, 2.4, lambda x, y, dx, dy: rstep(RAMPS["red"], 4 - dy * 1.5 - dx))
    cv.rect(7, 18, 3, 3, "ivory")
    save(cv, "table_side", (9, 39), None, BLOB(1.0))


def desk_lamp(cv, x, y):
    cv.ellipse(x, y, 3, 1.6, lambda px, py, dx, dy: "jade" if dy < 0 else "emerald")
    cv.vline(x, y + 1, 3, "brass")
    cv.hline(x - 2, y + 4, 5, "brassdark")
    cv.set(x - 1, y - 1, "mint")


def desk():
    cv = Canvas(34, 28)
    box(cv, 1, 5, 32, 8, 13, POLISH, top_i=5, front_i=3.4)
    cv.rect(3, 14, 13, 11, "trunkshadow")                           # knee hole
    cv.rect(4, 14, 11, 2, POLISH[1])
    for i, y in enumerate((14, 18, 22)):                            # drawers
        cv.frame(18, y, 13, 4, POLISH[1])
        cv.set(24, y + 2, "brass")
    for x in (2, 31):
        cv.vline(x, 25, 2, POLISH[0])
    desk_lamp(cv, 6, 2)
    cv.rect(13, 7, 8, 5, "ivory"); cv.hline(14, 9, 6, "fog"); cv.hline(14, 10, 5, "fog")   # papers
    cv.rect(25, 8, 2, 2, "navy")                                    # inkwell
    save(cv, "desk", (17, 27), None, BLOB(1.0))


def desk_side():
    cv = Canvas(18, 42)
    box(cv, 1, 6, 16, 24, 10, POLISH, top_i=5, front_i=3.4)
    cv.rect(3, 31, 12, 4, POLISH[1]); cv.set(9, 33, "brass")
    for x in (2, 15):
        cv.vline(x, 40, 1, POLISH[0])
    desk_lamp(cv, 9, 4)
    cv.rect(4, 16, 9, 7, "ivory"); cv.hline(5, 18, 7, "fog"); cv.hline(5, 20, 6, "fog")
    save(cv, "desk_side", (9, 41), None, BLOB(1.0))


# ---------------------------------------------------------------- storage
def nightstand():
    cv = Canvas(16, 22)
    box(cv, 2, 7, 12, 5, 8, POLISH, top_i=5, front_i=3.4)
    cv.hline(3, 15, 10, POLISH[1]); cv.set(8, 14, "brass")
    for x in (3, 12):
        cv.vline(x, 20, 1, POLISH[0])
    cv.ellipse(7, 6, 2.6, 2.6, lambda x, y, dx, dy: "white" if dx * dx + dy * dy < 0.5 else "signalred")   # alarm clock
    cv.set(5, 3, "chrome"); cv.set(9, 3, "chrome")
    cv.set(7, 5, "ink"); cv.set(8, 6, "ink")
    save(cv, "nightstand", (8, 21), None, BLOB(0.6))


def bookshelf():
    cv = Canvas(32, 46)
    box(cv, 1, 1, 30, 3, 41, POLISH, top_i=5, front_i=3.6)
    rng = random.Random(11)
    for sy in (13, 23, 33):                                         # three shelves of books
        x = 4
        while x < 28:
            w = rng.choice((1, 1, 2))
            h = rng.randrange(6, 9)
            c = rng.choice(["crimson", "navy", "jade", "mustard", "sienna", "bone", "maroon", "slateblue"])
            cv.rect(x, sy - h, w, h, c)
            cv.set(x, sy - h, lighter(c))
            x += w + (1 if rng.random() < 0.15 else 0)
        cv.hline(3, sy, 26, POLISH[1])
    for (x0, y0) in ((5, 6), (18, 6)):                              # glass doors: one soft glint each
        for i in range(7):
            cv.set(x0 + i, y0 + 6 - i, "frost" if i % 2 else "ice")
    cv.frame(2, 4, 14, 31, POLISH[1]); cv.frame(15, 4, 14, 31, POLISH[1])
    cv.frame(2, 36, 27, 6, POLISH[1]); cv.set(15, 38, "brass")
    save(cv, "bookshelf", (16, 45), None, BLOB(1.0))


def coat_rack():
    cv = Canvas(16, 40)
    cv.vline(8, 4, 33, "barkmid"); cv.vline(9, 4, 33, "bark")
    for dx in (-4, 4):
        cv.line(8, 36, 8 + dx, 38, "bark")
    for dx in (-3, 3):
        cv.line(8, 5, 8 + dx, 3, "bark")
    cv.ellipse(8, 3, 2, 1, "barklight")
    # a grey coat on the left hook and a hat on top
    for y in range(6, 24):
        hw = 2 + min(4, (y - 6) // 3)
        for x in range(5 - hw // 2, 5 + hw // 2 + 2):
            cv.set(x, y, rstep(RAMPS["fabric_grey"], 3.6 - (x > 5) * 1.2 - (y > 20) * 0.6))
    cv.vline(5, 9, 14, "graphite")
    cv.ellipse(9, 2, 4, 1.4, "navy"); cv.rect(7, 0, 5, 2, "navy"); cv.hline(7, 1, 5, "indigo")
    cv.outline("trunkshadow")
    save(cv, "coat_rack", (8, 39), None, BLOB(0.5))


# ---------------------------------------------------------------- electrics and decor
def radiogram():
    cv = Canvas(34, 28)
    wood = RAMPS["wood"]
    box(cv, 1, 3, 32, 7, 13, wood, top_i=6, front_i=4.2)
    cv.hline(2, 6, 30, wood[3])                                     # lid seam
    for y in range(12, 22):                                         # speaker cloth
        for x in range(3, 18):
            cv.set(x, y, "burlap" if (x + y) % 2 else "canvas")
    cv.frame(2, 11, 17, 12, wood[2])
    cv.rect(20, 12, 11, 3, "soot")                                  # dial strip
    cv.hline(21, 13, 9, "amber"); cv.set(24, 13, "signalred")
    cv.ellipse(25, 18, 1.6, 1.6, "signalgreen"); cv.set(25, 18, "neongreen")   # tuning eye
    cv.set(21, 19, "brass"); cv.set(29, 19, "brass")
    for x in (3, 30):
        cv.line(x, 24, x + (1 if x < 10 else -1) * -1, 26, wood[1])
    save(cv, "radiogram", (17, 27), None, BLOB(1.0))


def aquarium():
    cv = Canvas(34, 36)
    box(cv, 1, 22, 32, 3, 10, RAMPS["darkwood"], top_i=6, front_i=3.5)   # stand
    cv.frame(3, 26, 13, 5, "trunkshadow"); cv.frame(17, 26, 14, 5, "trunkshadow")
    water = RAMPS["water"]
    for y in range(4, 22):
        for x in range(2, 32):
            cv.set(x, y, rstep(water, 6.2 - (y - 4) / 5 - (x > 28) * 0.8))
    for y in range(18, 22):                                         # gravel
        for x in range(2, 32):
            cv.set(x, y, rstep(["umber", "toast", "tan", "biscuit"], 1.5 + ((x * 7 + y * 3) % 5) / 2.5))
    for (x, h) in ((6, 9), (8, 12), (26, 8), (28, 11)):            # weed
        for i in range(h):
            cv.set(x + (i // 3) % 2, 18 - i, "jade" if i % 2 else "emerald")
    for (x, y, c) in ((13, 10, "signalred"), (20, 13, "saffron"), (17, 7, "coral")):   # fish
        cv.hline(x, y, 3, c); cv.set(x - 1, y - 1, c); cv.set(x - 1, y + 1, c); cv.set(x + 2, y, "ink")
    for (x, y) in ((22, 6), (23, 9), (22, 12)):
        cv.set(x, y, "foam")
    cv.rect(1, 2, 32, 2, "graphite"); cv.hline(1, 2, 32, "lead")   # lid
    cv.vline(1, 4, 18, "steel"); cv.vline(32, 4, 18, "steeldark")
    cv.vline(3, 5, 12, "frost")
    save(cv, "aquarium", (17, 35), None, BLOB(1.0))


def rug_round():
    cv = Canvas(32, 32)
    rings = ["navy", "denimmid", "cream", "skymid", "navy", "cream", "denimmid", "ivory"]
    for y in range(32):
        for x in range(32):
            d = ((x - 15.5) ** 2 + (y - 15.5) ** 2) ** 0.5
            if d > 15.6:
                continue
            i = int((15.6 - d) / 2)
            c = rings[min(i, len(rings) - 1)]
            if (x * 3 + y) % 5 == 0 and c != "ivory":                # braid texture
                c = rstep(RAMPS["blue"], 2) if c in ("navy", "denimmid") else "bone"
            cv.set(x, y, c)
    save(cv, "rug_round", (16, 32), None, NONE)


def generate():
    OUT.clear()
    armchair(); armchair_side(); armchair_back(); chair_side(); chair_back(); sofa_side()
    bed_side(); table_side(); desk(); desk_side()
    nightstand(); bookshelf(); coat_rack()
    radiogram(); aquarium(); rug_round()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/furniture.png")
    sheet(items, out, scale=4, cols=8, bg=(140, 110, 80))
    print("wrote", len(items), "->", out)
