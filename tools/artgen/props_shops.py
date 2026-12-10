"""Block 4 shop props: the barber (chair, mirror station, basin, hood dryer) and the clothes
shop (rails, mannequins, fitting booth, standing mirror, shelves of folded knitwear).

Same rules as props_story: light from the upper left, palette ramps for shading, selective
outlines. Wall-mounted pieces anchor below their sprite so a map object on the floor line
sits on the back wall.

Run:  python3 props_shops.py [preview.png]
"""
from __future__ import annotations

import random

from pix import Canvas, RAMPS, darker, hash2, lighter, rstep, write_prop
from shapes import box, text_center

OUT: list[tuple[str, Canvas]] = []

BLOB = lambda s=1.0: {"mode": "blob", "scale": s}
NONE = {"mode": "none"}

CHROME = ["graphite", "lead", "steel", "silver", "chrome", "white"]
LEATHER = ["void", "oxblood", "burgundy", "maroon", "crimson", "coral"]
POLISH = ["trunkshadow", "bark", "sienna", "cinnamon", "caramel", "toast", "biscuit"]
GOLD = ["brassdark", "golddark", "brass", "gold", "honey", "cream"]
ENAMEL = ["ash", "fog", "mist", "frost", "white"]
CURTAIN = ["void", "aubergine", "mauve", "lavender", "pinklight"]
GARMENTS = ["maroon", "navy", "slategreen", "mustard", "storm", "coral", "jade", "aubergine",
            "khaki", "skymid", "graphite", "wine", "sienna", "periwinkle"]


def save(cv, pid, anchor, hitbox=None, shadow=None, **extra):
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, **extra)
    OUT.append((pid, cv))


def mirror_glass(cv: Canvas, x0: int, y0: int, w: int, h: int, seed: int = 0) -> None:
    """Silvered glass: cool gradient with two diagonal glints."""
    for y in range(y0, y0 + h):
        for x in range(x0, x0 + w):
            v = 3.4 - (y - y0) / h * 1.2 + (hash2(x, y, seed) - 0.5) * 0.3
            d = (x - x0) + (y - y0)
            if d % 13 in (3, 4) or d % 13 == 9:
                v += 1.6
            cv.set(x, y, rstep(RAMPS["glass"], v))


# ======================================================================== barber
def barber_chair():
    """Hydraulic barber's chair: oxblood leather, chrome arms and footrest, pump pedal."""
    cv = Canvas(28, 42)
    # chrome column and round base
    cv.ellipse(14, 38, 10, 2.6, "graphite")
    cv.ellipse(14, 37, 9, 2.2, "steel")
    cv.hline(7, 36, 12, "chrome")
    for y in range(26, 37):
        cv.set(12, y, "steel"); cv.set(13, y, "chrome"); cv.set(14, y, "silver"); cv.set(15, y, "lead")
    cv.rect(19, 34, 5, 2, "lead"); cv.hline(19, 34, 5, "silver")            # pump pedal
    # footrest
    cv.rect(8, 31, 12, 2, "silver"); cv.hline(8, 31, 12, "white"); cv.hline(8, 33, 12, "graphite")
    cv.vline(10, 27, 4, "steel"); cv.vline(17, 27, 4, "steel")
    # back + headrest
    box(cv, 6, 3, 16, 2, 12, LEATHER, top_i=4.4, front_i=3.0)
    for y in range(7, 16, 3):                                               # tufted seams
        cv.hline(8, y, 12, "burgundy")
    box(cv, 9, 0, 10, 1, 2, LEATHER, top_i=4.4, front_i=3.4)
    cv.vline(13, 1, 2, "chrome")
    # seat
    box(cv, 4, 17, 20, 4, 5, LEATHER, top_i=4.6, front_i=2.8)
    # arms
    for x in (2, 22):
        box(cv, x, 15, 4, 3, 3, CHROME, top_i=4.6, front_i=3.2)
        cv.vline(x + 1, 21, 4, "steel")
    cv.hline(5, 26, 18, "graphite")
    save(cv, "barber_chair", (14, 40), (3, 30, 22, 10), BLOB(0.8))


def barber_mirror():
    """Wall mirror in a gilt frame over a marble shelf: tonic bottles, comb jar, strop."""
    cv = Canvas(34, 32)
    cv.rect(2, 0, 30, 22, "brassdark")
    cv.frame(3, 1, 28, 20, "gold")
    cv.hline(3, 1, 28, "honey")
    mirror_glass(cv, 5, 3, 24, 16, seed=3)
    cv.rect(4, 2, 1, 1, "cream"); cv.rect(29, 2, 1, 1, "cream")
    # marble shelf
    box(cv, 0, 22, 34, 2, 3, ENAMEL, top_i=3.6, front_i=2.2)
    for (x, c, h) in ((3, "emerald", 5), (6, "amber", 6), (9, "skymid", 4), (25, "crimson", 5), (28, "ivory", 4)):
        cv.rect(x, 22 - h, 2, h, c); cv.set(x, 22 - h, lighter(c)); cv.set(x, 21 - h, "chrome")
    # comb jar (blue barbicide)
    cv.rect(15, 17, 5, 5, "neonblue"); cv.vline(15, 17, 5, "skymid")
    for x in (16, 17, 18):
        cv.vline(x, 14, 3, "ink")
    cv.rect(21, 19, 3, 3, "bone"); cv.set(21, 19, "white")                   # shaving soap
    cv.vline(32, 6, 14, "sepia"); cv.vline(33, 6, 14, "bark")              # leather strop
    save(cv, "barber_mirror", (17, 34), None, NONE)


def barber_basin():
    """Backwash basin on a tiled cabinet: white bowl, chrome mixer tap, folded towels."""
    cv = Canvas(30, 26)
    box(cv, 1, 4, 28, 6, 14, ["coatdark", "navy", "indigo", "slateblue", "periwinkle"], top_i=3.2, front_i=2.0)
    for y in range(11, 24, 4):
        cv.hline(1, y, 28, "indigo")
    for x in range(1, 29, 6):
        cv.vline(x, 10, 14, "indigo")
    cv.ellipse(12, 6, 7, 2.4, "fog")
    cv.ellipse(12, 6, 5.6, 1.6, "frost")
    cv.ellipse(12, 6.4, 1, 0.6, "steel")
    cv.vline(12, 1, 3, "chrome"); cv.hline(11, 1, 4, "chrome"); cv.set(14, 2, "steel")
    for k, c in enumerate(("white", "skymid", "white")):                      # towel stack
        cv.rect(21, 6 - k * 2, 6, 2, c); cv.hline(21, 6 - k * 2, 6, lighter(c) if c != "white" else "frost")
    save(cv, "barber_basin", (15, 25), (1, 9, 28, 16), BLOB(0.9))


def hair_dryer():
    """Salon hood dryer on a chrome stalk over a vinyl chair."""
    cv = Canvas(24, 44)
    # chair
    box(cv, 3, 24, 18, 3, 6, ["void", "pinedark", "thicket", "emerald", "jade"], top_i=4.2, front_i=2.6)
    box(cv, 4, 14, 16, 2, 9, ["void", "pinedark", "thicket", "emerald", "jade"], top_i=4.0, front_i=3.0)
    for x in (4, 19):
        cv.vline(x, 33, 8, "steel")
    cv.hline(3, 41, 18, "graphite")
    # stalk + hood
    cv.vline(21, 4, 36, "steel"); cv.vline(22, 4, 36, "chrome")
    cv.ellipse(21, 41, 3, 1, "graphite")
    for y in range(0, 12):
        w = 6 + int(y * 0.7)
        for x in range(12 - w, 12 + w):
            v = 4.6 - (x - (12 - w)) / (2 * w) * 2.2 - y * 0.05
            cv.set(x, y, rstep(["lead", "steel", "silver", "chrome", "frost", "white"], v))
    cv.hline(3, 12, 18, "steel"); cv.hline(3, 11, 18, "lead")
    cv.rect(10, 3, 4, 2, "signalred")                                         # dial
    cv.outline(None, darken=2)
    save(cv, "hair_dryer", (12, 42), (3, 32, 18, 10), BLOB(0.7))


def sign_barber():
    """Wall sign: crossed scissors and comb on navy enamel."""
    cv = Canvas(34, 22)
    cv.rect(0, 0, 34, 22, "navy"); cv.frame(0, 0, 34, 22, "silver"); cv.hline(1, 1, 32, "indigo")
    text_center(cv, 17, 3, "BARBER", "ivory")
    # scissors
    for t in range(9):
        cv.set(9 + t, 9 + t // 2 + 2, "chrome"); cv.set(9 + t, 17 - t // 2 - 2, "chrome")
    cv.ellipse(8, 11, 1.6, 1.6, "chrome"); cv.ellipse(8, 15, 1.6, 1.6, "chrome")
    cv.set(8, 11, "navy"); cv.set(8, 15, "navy")
    # comb
    cv.hline(21, 12, 9, "coral")
    for x in range(21, 30, 2):
        cv.vline(x, 13, 3, "coral")
    save(cv, "sign_barber", (17, 32), None, NONE)


def barber_pole_wall():
    """Short spiral pole on a wall bracket, red / white / blue."""
    cv = Canvas(8, 26)
    cv.ellipse(4, 2, 3, 1.6, "chrome"); cv.ellipse(4, 23, 3, 1.6, "chrome")
    for y in range(3, 23):
        for x in range(1, 7):
            stripe = ((y + x) // 2) % 3
            c = ("signalred", "ivory", "neonblue")[stripe]
            cv.set(x, y, darker(c) if x >= 5 else c)
        cv.set(1, y, "frost")
    save(cv, "barber_pole_wall", (4, 32), None, NONE)


# ======================================================================== clothes
def clothes_rail(pid: str, seed: int):
    """Chrome garment rail: hangers, coats and shirts in a run of colours."""
    cv = Canvas(40, 38)
    rng = random.Random(seed)
    for x in (2, 37):
        cv.vline(x, 3, 32, "steel"); cv.vline(x + 1, 3, 32, "chrome")
        cv.hline(x - 2, 35, 6, "graphite"); cv.set(x - 2, 36, "rubber"); cv.set(x + 3, 36, "rubber")
    cv.hline(2, 3, 37, "chrome"); cv.hline(2, 4, 37, "steel")
    x = 5
    while x < 35:
        c = rng.choice(GARMENTS)
        w = rng.randrange(4, 6)
        long = rng.random() < 0.4
        h = rng.randrange(20, 26) if long else rng.randrange(12, 16)
        cv.set(x + w // 2, 5, "silver")
        for y in range(6, 6 + h):
            spread = w if y > 8 else w - 1
            for xx in range(x, x + spread):
                v = 3.0 + (0.8 if xx == x else 0) - (0.8 if xx == x + spread - 1 else 0)
                cv.set(xx, y, c if v >= 3 else darker(c))
                if v > 3:
                    cv.set(xx, y, lighter(c))
        if not long:
            cv.vline(x + w // 2, 8, h - 3, darker(c))                         # placket
        x += w - 1
    cv.outline(None, darken=2)
    save(cv, pid, (20, 37), (1, 32, 38, 5), BLOB(0.9))


def mannequin(pid: str, look: str):
    """Dress form on a tripod in this season's look: coat, dress or suit."""
    cv = Canvas(18, 42)
    cv.vline(8, 28, 10, "bark"); cv.vline(9, 28, 10, "barkmid")
    cv.line(9, 37, 3, 41, "bark"); cv.line(9, 37, 15, 41, "bark"); cv.vline(9, 38, 4, "bark")
    cv.ellipse(9, 3, 3, 3, "bone"); cv.ellipse(8, 2, 1.4, 1.4, "ivory")      # head
    cv.vline(9, 6, 2, "bone")
    ramps = {
        "coat": ("oxblood", "maroon", "brickmid"),
        "dress": ("aubergine", "mauve", "lavender"),
        "suit": ("coal", "raven", "charcoal"),
    }
    d, b, l = ramps[look]
    bottom = 30 if look != "suit" else 26
    for y in range(8, bottom):
        hw = 5 if y < 12 else 4 if y < 18 else (4 + (y - 18) // 3 if look != "suit" else 4)
        for x in range(9 - hw, 9 + hw):
            c = l if x < 7 else b if x < 11 else d
            cv.set(x, y, c)
    if look == "suit":
        cv.vline(9, 9, 10, "white"); cv.vline(9, 11, 6, "crimson")
        cv.line(7, 8, 9, 14, "raven"); cv.line(11, 8, 9, 14, "raven")
    elif look == "coat":
        for y in (12, 17, 22):
            cv.set(10, y, "gold")
        cv.hline(5, 8, 9, "bone")                                             # fur collar
    else:
        cv.hline(5, 17, 9, "pinklight")                                       # belt
        cv.set(9, 10, "ivory"); cv.set(8, 11, "ivory"); cv.set(10, 11, "ivory")   # pearls
    cv.outline(None, darken=2)
    save(cv, pid, (9, 41), (5, 36, 8, 5), BLOB(0.5))


def fitting_booth():
    """Fitting booth: brass rail, plum velvet curtain drawn back, a stool and a hook inside."""
    cv = Canvas(34, 48)
    # booth walls
    box(cv, 1, 4, 32, 2, 40, POLISH, top_i=4.6, front_i=1.6)
    for y in range(7, 45):                                                    # dark interior
        for x in range(3, 31):
            cv.set(x, y, rstep(["void", "ink", "coal", "soot"], 1.2 + (x - 3) * 0.04 + (hash2(x, y, 7) - 0.5) * 0.3))
    cv.rect(18, 36, 8, 3, "sienna"); cv.hline(18, 36, 8, "caramel")          # stool
    cv.vline(19, 39, 5, "bark"); cv.vline(24, 39, 5, "bark")
    cv.rect(25, 12, 2, 2, "brass"); cv.rect(23, 14, 5, 10, "skymid")         # a shirt on the hook
    cv.vline(23, 14, 10, "storm")
    # rail and curtain gathered left
    cv.hline(1, 6, 32, "gold"); cv.hline(1, 7, 32, "brassdark")
    for x in range(2, 16):
        fold = x % 3
        for y in range(8, 45):
            sway = 0 if y < 30 else (y - 30) // 4
            if x + sway > 16:
                continue
            v = 3.2 + (0.9 if fold == 0 else -0.6 if fold == 2 else 0) - (x - 2) * 0.05
            cv.set(x, y, rstep(CURTAIN, v))
    cv.hline(2, 26, 12, "gold")                                               # tie-back
    text_center(cv, 17, 0, "FITTING", "brassdark")
    save(cv, "fitting_booth", (17, 47), (1, 40, 32, 7), BLOB(1.0))


def mirror_tall():
    """Cheval mirror: tall oval in a walnut frame on swivel legs."""
    cv = Canvas(18, 44)
    for y in range(0, 36):
        for x in range(0, 18):
            dx = (x - 8.5) / 8.5
            dy = (y - 17.5) / 17.5
            r = dx * dx + dy * dy
            if r <= 1.0:
                cv.set(x, y, "bark" if r > 0.78 else None)
    for y in range(2, 34):
        for x in range(2, 16):
            dx = (x - 8.5) / 6.6
            dy = (y - 17.5) / 15.4
            if dx * dx + dy * dy <= 1.0:
                v = 3.6 - (y / 34) * 1.2 + (1.6 if (x + y) % 11 in (2, 3) else 0)
                cv.set(x, y, rstep(RAMPS["glass"], v))
    cv.set(5, 6, "sienna"); cv.set(12, 6, "sienna")
    cv.vline(1, 16, 26, "bark"); cv.vline(16, 16, 26, "bark")
    cv.hline(0, 42, 5, "trunkshadow"); cv.hline(13, 42, 5, "trunkshadow")
    cv.outline(None, darken=2)
    save(cv, "mirror_tall", (9, 43), (2, 38, 14, 5), BLOB(0.5))


def shelf_knitwear():
    """Open shelves of folded sweaters, jeans and a row of hat boxes on top."""
    cv = Canvas(46, 44)
    box(cv, 1, 4, 44, 3, 38, POLISH, top_i=4.4, front_i=1.8)
    rng = random.Random(11)
    for sy in (9, 19, 29):
        cv.hline(2, sy + 8, 42, "caramel"); cv.hline(2, sy + 9, 42, "bark")
        x = 3
        while x < 40:
            c = rng.choice(GARMENTS + ["denimmid", "denimmid"])
            stack = rng.randrange(2, 4)
            for k in range(stack):
                y = sy + 7 - k * 2
                cv.rect(x, y - 1, 7, 2, c); cv.hline(x, y - 1, 7, lighter(c)); cv.set(x + 6, y, darker(c))
            x += 8
    for (x, c) in ((4, "pinklight"), (14, "skymid"), (26, "ivory"), (36, "mint")):
        box(cv, x, 0, 7, 2, 2, [darker(c), c, lighter(c), "white"], top_i=3, front_i=1.6)
        cv.hline(x, 3, 7, "signalred")
    save(cv, "shelf_knitwear", (23, 43), (1, 36, 44, 7), BLOB(0.9))


def sign_clothes():
    """Wall sign: a coat hanger and the word, aubergine enamel."""
    cv = Canvas(36, 22)
    cv.rect(0, 0, 36, 22, "aubergine"); cv.frame(0, 0, 36, 22, "silver"); cv.hline(1, 1, 34, "mauve")
    text_center(cv, 18, 3, "CLOTHES", "pinklight")
    cv.set(18, 10, "chrome"); cv.set(19, 11, "chrome"); cv.set(18, 12, "chrome")
    cv.line(18, 13, 10, 17, "chrome"); cv.line(18, 13, 26, 17, "chrome"); cv.hline(10, 17, 17, "chrome")
    save(cv, "sign_clothes", (18, 32), None, NONE)


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    barber_chair(); barber_mirror(); barber_basin(); hair_dryer(); sign_barber(); barber_pole_wall()
    clothes_rail("clothes_rail", 3); clothes_rail("clothes_rail_b", 8)
    mannequin("mannequin_coat", "coat"); mannequin("mannequin_dress", "dress"); mannequin("mannequin_suit", "suit")
    fitting_booth(); mirror_tall(); shelf_knitwear(); sign_clothes()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/props_shops.png")
    sheet(items, out, scale=4, cols=5)
    print(f"wrote {len(items)} -> {out}")
