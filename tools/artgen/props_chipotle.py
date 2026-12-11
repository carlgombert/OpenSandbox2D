"""Chipotle props (Item Six): the request-stop sign on the tin wall, the platform sign, the steel partition and
the kitchen behind it, the serving line with its fifteen pans (and the same line with the chicken pan empty), the
register, queue rope, plywood tables, drinks, bins, the restroom box, and a sandwich board for the bad news.
Also the hen coop and feed trough in Sergei's yard on the farm.

Same rules as props_interior: light from the upper left, 3/4 view (top faces above front faces), palette names
only. Free-standing pieces are anchored at the bottom centre (feet); wall pieces at the floor line.

The serving line is one prop, 20 tiles wide, whose hitbox is exactly its bottom row: the crew stand on the row
behind it and you talk to them across it (World/NpcTalkProbe).

Run:  python3 props_chipotle.py [preview.png]
"""
from __future__ import annotations

from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, write_prop
from shapes import box, text, text_center, text_width

OUT: list[tuple[str, Canvas]] = []

BLOB = lambda s=1.0: {"mode": "blob", "scale": s}
SIL = lambda s=0.7: {"mode": "silhouette", "scale": s}
NONE = {"mode": "none"}
T = 16
STEEL = RAMPS["metal"]                                      # soot .. chrome
TIN = RAMPS["tin"]
PLY = ["bark", "barkmid", "wood", "woodmid", "woodlight", "plank", "sawdust"]

# the line, left to right: (name, three-step ramp, fleck colour or None)
PANS = [
    ("tortillas", ("bone", "ivory", "cream"), None),
    ("white rice", ("linen", "ivory", "white"), "leafbright"),
    ("brown rice", ("tan", "biscuit", "sawdust"), "leafbright"),
    ("black beans", ("coal", "ink", "graphite"), None),
    ("pinto beans", ("sienna", "clay", "terracotta"), None),
    ("chicken", ("cinnamon", "caramel", "toast"), "sepia"),
    ("steak", ("oxblood", "sienna", "umber"), None),
    ("barbacoa", ("peat", "umber", "sepia"), None),
    ("carnitas", ("sepia", "toast", "caramel"), None),
    ("fajita veg", ("leaf", "leafbright", "signalyellow"), "burntorange"),
    ("pico", ("signalred", "coral", "ivory"), "leafbright"),
    ("corn", ("mustard", "gold", "honey"), "signalred"),
    ("sour cream", ("bone", "white", "ivory"), None),
    ("cheese", ("mustard", "honey", "cream"), None),
    ("guac", ("olive", "applegreen", "chartreuse"), None),
]
CHICKEN_PAN = 5


def save(cv, pid, anchor, hitbox=None, shadow=None, **extra):
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, **extra)
    OUT.append((pid, cv))


def ply(cv: Canvas, x0: int, y0: int, w: int, h: int, base: float, seed: int) -> None:
    """A plywood face: long pale grain, a darker band at the bottom."""
    for y in range(y0, y0 + h):
        for x in range(x0, x0 + w):
            v = base + (hash2(x // 18, (y - y0) // 3, seed) - 0.5) * 0.7 + (bayer(x, y) - 0.5) * 0.3
            if y >= y0 + h - 2:
                v -= 1.2
            cv.set(x, y, rstep(PLY, v))


def roundel(cv: Canvas, cx: int, cy: int, r: int) -> None:
    """The maroon roundel with a little ivory pepper in it."""
    for y in range(-r, r + 1):
        for x in range(-r, r + 1):
            d = x * x + y * y
            if d <= r * r:
                cv.set(cx + x, cy + y, "oxblood" if d > (r - 1) * (r - 1) else "maroon")
    for (dx, dy) in ((0, -4), (1, -4), (0, -3), (-1, -2), (0, -2), (1, -2), (-2, -1), (-1, -1), (0, -1), (1, -1),
                     (-2, 0), (-1, 0), (0, 0), (1, 0), (-2, 1), (-1, 1), (0, 1), (-1, 2), (0, 2), (0, 3), (1, 4)):
        if abs(dx) < r - 1 and abs(dy) < r:
            cv.set(cx + dx, cy + dy, "ivory")
    cv.set(cx + 1, cy - 5, "leafbright") if r > 6 else None


# ---------------------------------------------------------------------- the wall and the platform
def wall_sign() -> None:
    """CHIPOTLE / REQUEST STOP on a plywood board, screwed to the tin over the tracks."""
    W, H = 224, 22
    cv = Canvas(W, H)
    ply(cv, 0, 0, W, H, 5.0, 2)
    cv.frame(0, 0, W, H, "soot")
    for x in (3, W - 4):
        for y in (3, H - 4):
            cv.set(x, y, "steel")
    roundel(cv, 20, 11, 9)
    text_center(cv, W // 2 + 12, 2, "CHIPOTLE", "maroon", shadow="sawdust", scale=2)
    text_center(cv, W // 2 + 12, 14, "REQUEST STOP", "soot")
    save(cv, "chipotle_sign", (W // 2, H + 4), None, NONE)


def platform_sign() -> None:
    """Navy station sign on two posts: the name and the timetable."""
    msg = "CHIPOTLE  -  NEXT TRAIN: WHENEVER"
    W = text_width(msg) + 12
    H = 30
    cv = Canvas(W, H)
    cv.rect(0, 0, W, 11, "navy")
    cv.hline(0, 0, W, "skydeep")
    cv.hline(0, 10, W, "abyss")
    cv.vline(0, 0, 11, "abyss"); cv.vline(W - 1, 0, 11, "abyss")
    text_center(cv, W // 2, 3, msg, "ivory")
    for x in (6, W - 7):
        cv.vline(x, 11, H - 11, "iron"); cv.vline(x + 1, 11, H - 11, "irondark")
        cv.hline(x - 1, H - 1, 4, "graphite")
    save(cv, "chipotle_platform_sign", (W // 2, H - 1), None, SIL(0.4))


def sandwich_board() -> None:
    """A chalk A-board for the platform. Somebody wrote it in a hurry."""
    W, H = 30, 26
    cv = Canvas(W, H)
    cv.rect(1, 0, W - 2, 22, "barkmid")
    cv.rect(3, 2, W - 6, 18, "soot")
    cv.dither(3, 2, W - 6, 18, "soot", "graphite", 0.12)
    text_center(cv, W // 2, 3, "SORRY", "chalk")
    text_center(cv, W // 2, 9, "NO", "chalk")
    text_center(cv, W // 2, 15, "CHKN", "signalyellow")
    cv.hline(5, 21, W - 10, "bark")
    for x in (3, W - 4):
        cv.vline(x, 22, 4, "bark")
    save(cv, "chipotle_board_no_chicken", (W // 2, H - 1), (4, H - 4, W - 8, 3), SIL(0.5))


# ---------------------------------------------------------------------- the kitchen
def partition() -> None:
    """Waist-high brushed-steel partition between the platform and the kitchen; four tiles a piece."""
    W, H = 4 * T, 24
    cv = Canvas(W, H)
    box(cv, 0, 0, W, 6, 16, STEEL, top_i=6.4, front_i=4.6)
    for y in range(7, 22):                                  # brushed grain
        for x in range(1, W - 1):
            if hash2(x // 9, y, 3) > 0.82:
                cv.set(x, y, "steelight")
    cv.vline(0, 6, 16, "lead"); cv.vline(W - 1, 6, 16, "steeldark")
    cv.hline(0, 0, W, "chrome")
    cv.rect(0, H - 2, W, 2, "graphite")
    save(cv, "chipotle_partition", (W // 2, H - 1), (0, H - 15, W, 14), NONE)


def grill() -> None:
    """The flat-top: black griddle, steak and fajita veg going, squeeze bottles, a scraper."""
    W, H = 5 * T, 30
    cv = Canvas(W, H)
    box(cv, 0, 2, W, 12, 14, STEEL, top_i=5.6, front_i=4.0)
    cv.rect(3, 4, W - 6, 9, "coal")
    cv.dither(3, 4, W - 6, 9, "coal", "soot", 0.25)
    for i in range(14):                                     # meat and veg on the steel
        x = 6 + int(hash2(i, 1, 4) * (W - 14))
        y = 5 + int(hash2(i, 2, 4) * 6)
        c = ("sienna", "umber", "leaf", "signalyellow", "burntorange", "oxblood")[i % 6]
        cv.set(x, y, c); cv.set(x + 1, y, darker(c))
    for x in (8, 12, 16):                                   # squeeze bottles on the back edge
        cv.rect(x, 0, 2, 4, "signalred" if x != 12 else "signalyellow"); cv.set(x, 0, "ivory")
    cv.hline(W - 18, 8, 8, "chrome"); cv.rect(W - 11, 7, 3, 3, "soot")   # scraper
    for x in range(6, W - 6, 12):                           # knobs on the front
        cv.set(x, 19, "soot"); cv.set(x + 1, 19, "graphite")
    cv.rect(0, H - 2, W, 2, "graphite")
    save(cv, "chipotle_grill", (W // 2, H - 1), (0, H - 15, W, 14), NONE)


def rice_station() -> None:
    """Rice: two steel pots under lids, a hotel pan of cilantro, a bowl of cut limes."""
    W, H = 4 * T, 30
    cv = Canvas(W, H)
    box(cv, 0, 6, W, 10, 12, STEEL, top_i=5.8, front_i=4.2)
    for cx in (12, 30):
        cv.ellipse(cx, 6, 8, 5, "steel")
        cv.ellipse(cx, 5, 7, 4, "chrome" if cx == 12 else "steelight")
        cv.rect(cx - 1, 0, 3, 3, "graphite"); cv.set(cx, 0, "lead")
        if cx == 30:
            cv.ellipse(cx + 2, 6, 5, 2, "ivory")            # lid off, the rice showing
    cv.rect(42, 9, 14, 6, "leafbright"); cv.dither(42, 9, 14, 6, "leafbright", "leaf", 0.4)
    cv.frame(42, 9, 14, 6, "chrome")
    cv.ellipse(48, 4, 5, 3, "chrome")
    for (x, y) in ((46, 3), (48, 4), (50, 3), (47, 5)):
        cv.set(x, y, "chartreuse"); cv.set(x + 1, y, "leafbright")
    cv.rect(0, H - 2, W, 2, "graphite")
    save(cv, "chipotle_rice", (W // 2, H - 1), (0, H - 15, W, 14), NONE)


def prep_table() -> None:
    """Steel prep table: a cutting board, a heap of avocados, the guac bowl, a knife."""
    W, H = 5 * T, 28
    cv = Canvas(W, H)
    box(cv, 0, 2, W, 12, 12, STEEL, top_i=6.0, front_i=4.2)
    cv.rect(6, 4, 20, 8, "woodlight"); cv.hline(6, 4, 20, "plank"); cv.hline(6, 11, 20, "woodmid")
    cv.hline(10, 7, 10, "chrome"); cv.rect(20, 6, 4, 3, "soot")          # knife
    for i in range(9):                                      # avocados
        x = 32 + (i % 5) * 4 + (i // 5) * 2
        y = 5 + (i // 5) * 3
        cv.ellipse(x, y, 2, 1.5, "thicket"); cv.set(x - 1, y - 1, "olive")
    cv.ellipse(64, 8, 8, 4, "chrome")
    cv.ellipse(64, 8, 6, 3, "applegreen")
    cv.set(62, 7, "chartreuse"); cv.set(66, 8, "olive"); cv.set(64, 9, "ivory")
    cv.rect(0, H - 2, W, 2, "graphite")
    save(cv, "chipotle_prep", (W // 2, H - 1), (0, H - 15, W, 14), NONE)


# ---------------------------------------------------------------------- the line
def _pan(cv: Canvas, x: int, y: int, w: int, h: int, food, seed: int) -> None:
    ramp, fleck = food
    cv.rect(x, y, w, h, "steeldark")
    cv.hline(x, y, w, "chrome")
    for yy in range(y + 1, y + h - 1):
        for xx in range(x + 1, x + w - 1):
            n = hash2(xx // 2, yy, seed)
            c = ramp[0] if n < 0.25 else (ramp[2] if n > 0.78 else ramp[1])
            if yy == y + 1:
                c = ramp[2]
            cv.set(xx, yy, c)
    if fleck:
        for i in range(4):
            cv.set(x + 2 + int(hash2(i, seed, 9) * (w - 4)), y + 2 + int(hash2(seed, i, 9) * (h - 4)), fleck)
    cv.hline(x, y + h - 1, w, "lead")


def _empty_pan(cv: Canvas, x: int, y: int, w: int, h: int) -> None:
    """Scraped down to the steel: grease, three crumbs, and a folded card standing in it."""
    cv.rect(x, y, w, h, "steeldark")
    cv.hline(x, y, w, "chrome")
    cv.rect(x + 1, y + 1, w - 2, h - 2, "lead")
    cv.dither(x + 1, y + 1, w - 2, h - 2, "lead", "steel", 0.2)
    for (dx, dy, c) in ((3, 4, "caramel"), (9, 2, "sepia"), (13, 5, "toast"), (6, 5, "sepia")):
        cv.set(x + dx, y + dy, c)
    cv.hline(x, y + h - 1, w, "lead")
    # the card: white tent, red OUT
    cx, cy = x + 2, y - 4
    cv.rect(cx, cy, 15, 7, "white")
    cv.hline(cx, cy, 15, "paper")
    cv.hline(cx, cy + 7, 15, "fog")
    text(cv, cx + 2, cy + 1, "OUT", "signalred")


def serving_line(no_chicken: bool) -> None:
    """Fifteen pans under the sneeze guard on a steel top, a plywood front with the rules on it."""
    W, H = 20 * T, 40
    cv = Canvas(W, H)
    top_y, front_y = 11, 23
    # steel top
    for y in range(top_y, front_y):
        for x in range(W):
            cv.set(x, y, rstep(STEEL, 5.6 + (bayer(x, y) - 0.5) * 0.5 - (0.6 if y > front_y - 3 else 0)))
    cv.hline(0, top_y, W, "chrome")
    cv.hline(0, front_y - 1, W, "steelight")
    # pans
    n = len(PANS)
    pw, gap = 18, 2
    x0 = (W - n * (pw + gap) + gap) // 2
    for i, (name, ramp, fleck) in enumerate(PANS):
        px = x0 + i * (pw + gap)
        if no_chicken and i == CHICKEN_PAN:
            _empty_pan(cv, px, top_y + 2, pw, 8)
        else:
            _pan(cv, px, top_y + 2, pw, 8, (ramp, fleck), 40 + i)
        if name in ("white rice", "black beans", "chicken", "sour cream", "guac"):     # a spoon resting in it
            cv.hline(px + 10, top_y + 3, 6, "chrome"); cv.set(px + 9, top_y + 4, "steel")
    # sneeze guard: thin glass over the back of the pans, a chrome rail, posts
    for y in range(1, top_y):
        for x in range(W):
            if bayer(x, y) < 0.04 or (x + 2 * y) % 37 == 0:
                cv.set(x, y, "frost")
    cv.hline(0, 0, W, "chrome")
    cv.hline(0, top_y - 1, W, "ice")
    for x in range(0, W, 64):
        cv.vline(x + 2, 0, top_y + 1, "steel"); cv.vline(x + 3, 0, top_y + 1, "lead")
    cv.vline(W - 3, 0, top_y + 1, "steel")
    # plywood front with the rules
    ply(cv, 0, front_y, W, H - front_y - 2, 5.0, 9)
    cv.hline(0, front_y, W, "steeldark")
    text_center(cv, W // 2, front_y + 5, "DOUBLE CHICKEN IS TWO SCOOPS. GUAC IS EXTRA.", "soot")
    cv.rect(W - 46, front_y + 4, 18, 7, "steeldark"); cv.rect(W - 45, front_y + 5, 16, 5, "steel")   # tray rail
    cv.rect(0, H - 2, W, 2, "soot")
    pid = "chipotle_line_no_chicken" if no_chicken else "chipotle_line"
    save(cv, pid, (W // 2, H - 1), (0, H - 16, W, 15), NONE)


def register() -> None:
    """End of the line: the till with its screen, the receipt printer, a tip jar, a stack of bowls in foil."""
    W, H = 4 * T, 40
    cv = Canvas(W, H)
    for y in range(11, 23):
        for x in range(W):
            cv.set(x, y, rstep(STEEL, 5.2 + (bayer(x, y) - 0.5) * 0.5))
    cv.hline(0, 11, W, "chrome")
    cv.rect(0, 23, W, H - 25, "maroon")
    cv.dither(0, 23, W, H - 25, "maroon", "oxblood", 0.15)
    cv.hline(0, 23, W, "steeldark")
    roundel(cv, W // 2, 31, 5)
    cv.rect(0, H - 2, W, 2, "soot")
    # Zoya stands behind the middle of it, so only low things sit there; the screen is on a stalk at the right
    cv.rect(3, 15, 5, 7, "ice"); cv.rect(4, 18, 3, 3, "leaflight"); cv.hline(3, 15, 5, "frost")   # tip jar
    for i in range(3):                                                           # bowls in foil, stacked
        cv.rect(10, 18 - i * 2, 6, 2, "chrome" if i == 2 else "silver")
    cv.rect(38, 0, 16, 11, "graphite"); cv.rect(39, 1, 14, 8, "neoncyan")
    cv.dither(39, 1, 14, 8, "neoncyan", "teal", 0.2)
    cv.hline(40, 3, 8, "white"); cv.hline(40, 5, 10, "ice")
    cv.vline(45, 11, 3, "iron")
    cv.rect(56, 15, 6, 5, "soot"); cv.hline(57, 14, 4, "paper")                   # receipt printer
    save(cv, "chipotle_register", (W // 2, H - 1), (0, H - 16, W, 15), NONE)


def end_panel() -> None:
    """Steel end wall that closes the kitchen off at each end of the line: four tiles deep, one wide."""
    W, D, F = T, 4 * T, 18
    cv = Canvas(W, D + F)
    box(cv, 0, 0, W, D, F, STEEL, top_i=6.2, front_i=4.4)
    cv.vline(0, 0, D, "chrome")
    for y in range(4, D, 16):
        cv.hline(2, y, W - 4, "steelight")
    cv.rect(0, D + F - 2, W, 2, "graphite")
    save(cv, "chipotle_end_panel", (W // 2, D + F - 1), (0, F - 1, W, D), NONE)


def line_sign() -> None:
    """LINE STARTS HERE, on a stanchion post."""
    W, H = 28, 32
    cv = Canvas(W, H)
    cv.rect(0, 0, W, 19, "maroon")
    cv.frame(0, 0, W, 19, "oxblood")
    text_center(cv, W // 2, 1, "LINE", "ivory")
    text_center(cv, W // 2, 7, "STARTS", "ivory")
    text_center(cv, W // 2, 13, "HERE", "signalyellow")
    cv.vline(W // 2, 19, 11, "chrome"); cv.vline(W // 2 + 1, 19, 11, "steel")
    cv.hline(W // 2 - 3, H - 2, 8, "graphite"); cv.hline(W // 2 - 2, H - 1, 6, "soot")
    save(cv, "chipotle_line_sign", (W // 2, H - 1), (W // 2 - 3, H - 3, 8, 3), SIL(0.4))


def stanchion(end: bool) -> None:
    """Queue post on a weighted base; the segment carries maroon rope to the next post, two tiles on."""
    W = 6 if end else 2 * T + 2
    H = 16
    cv = Canvas(W, H)
    if not end:
        for k in range(2, W - 1):
            t = (k - 2) / (W - 4)
            sag = int(round(3 * (1 - (2 * t - 1) ** 2)))
            cv.set(k, 3 + sag, "maroon"); cv.set(k, 4 + sag, "oxblood")
    cv.vline(2, 1, 13, "chrome"); cv.vline(3, 1, 13, "steel")
    cv.hline(1, 0, 4, "steelight")
    cv.hline(0, 14, 6, "graphite"); cv.hline(1, 15, 4, "soot")
    hit = (0, H - 4, W, 4)
    save(cv, "chipotle_stanchion_end" if end else "chipotle_stanchion", (2, H - 1), hit, SIL(0.4))


# ---------------------------------------------------------------------- dining
def table(variant: str) -> None:
    """A plywood two-top on black steel legs, with whatever the last people left on it."""
    W, H = 2 * T, 20
    cv = Canvas(W, H)
    for y in range(1, 11):
        for x in range(W):
            v = 4.4 + (0.5 if y < 3 else 0) + (hash2(x // 10, y // 3, 6) - 0.5) * 0.6 + (bayer(x, y) - 0.5) * 0.3
            cv.set(x, y, rstep(PLY, v))
    cv.hline(0, 0, W, "barkmid")
    for y in range(11, 15):
        for x in range(W):
            cv.set(x, y, "woodmid" if (x + y) % 3 else "wood")
    cv.hline(0, 15, W, "bark")
    for x in (2, W - 4):
        cv.rect(x, 16, 2, 4, "soot")
    if variant == "a":                                      # a bowl in foil, a fork
        cv.rect(6, 3, 9, 5, "steel"); cv.hline(6, 3, 9, "chrome"); cv.hline(7, 4, 7, "silver")
        cv.set(8, 5, "leafbright"); cv.set(11, 5, "applegreen"); cv.set(9, 6, "signalred")
        cv.hline(19, 5, 6, "white")
    else:                                                   # a cup with a lid and a straw, a napkin
        cv.rect(20, 3, 5, 6, "white"); cv.hline(20, 3, 5, "fog"); cv.vline(23, 0, 3, "signalred")
        roundel(cv, 22, 6, 1)
        cv.rect(5, 6, 7, 3, "paper"); cv.hline(5, 6, 7, "white")
    save(cv, f"chipotle_table_{variant}", (W // 2, H - 1), (0, 8, W, 11), BLOB(1.0))


def drinks() -> None:
    """Self-serve soda fountain: six valves, the ice lever, cups and lids on the side."""
    W, H = 40, 38
    cv = Canvas(W, H)
    box(cv, 0, 10, W, 8, 20, STEEL, top_i=5.4, front_i=4.4)
    cv.rect(2, 0, W - 4, 12, "graphite")                    # the tower
    for i, c in enumerate(("signalred", "navy", "signalyellow", "leaf", "coral", "ivory")):
        x = 4 + i * 5
        cv.rect(x, 2, 4, 6, c); cv.hline(x, 2, 4, lighter(c)); cv.set(x + 1, 9, "chrome"); cv.set(x + 2, 9, "chrome")
    cv.rect(4, 22, W - 8, 4, "steeldark"); cv.dither(4, 22, W - 8, 4, "steeldark", "lead", 0.3)   # drip tray
    cv.rect(W - 9, 12, 6, 6, "white"); cv.hline(W - 9, 12, 6, "fog")                             # cup stack
    cv.rect(W - 16, 13, 5, 3, "frost")                                                           # lids
    cv.rect(0, H - 2, W, 2, "graphite")
    save(cv, "chipotle_drinks", (W // 2, H - 1), (0, H - 12, W, 11), BLOB(1.0))


def bins() -> None:
    """Compost, recycling, landfill. Everyone stands in front of them for a while."""
    W, H = 36, 26
    cv = Canvas(W, H)
    for i, (c, label) in enumerate((("leaf", "C"), ("navy", "R"), ("graphite", "L"))):
        x = i * 12
        box(cv, x, 0, 12, 5, 19, [darker(c, 2), darker(c), c, lighter(c), lighter(c, 2)], top_i=3.4, front_i=2.2)
        cv.rect(x + 3, 1, 6, 2, "soot")
        text(cv, x + 4, 9, label, "white")
    cv.rect(0, H - 2, W, 2, "soot")
    save(cv, "chipotle_bins", (W // 2, H - 1), (0, H - 8, W, 7), BLOB(0.9))


def pickup_shelf() -> None:
    """Digital order pickup: a plywood shelf of brown bags with stapled tickets."""
    W, H = 26, 38
    cv = Canvas(W, H)
    cv.rect(0, 0, W, H - 2, "woodmid")
    cv.rect(2, 7, W - 4, H - 11, "bark")
    cv.rect(0, 0, W, 6, "maroon")
    text_center(cv, W // 2, 1, "PICKUP", "ivory")
    for sy in (8, 17, 26):
        cv.hline(2, sy + 8, W - 4, "plank")
        for bx in (3, 13):
            if (sy + bx) % 3 != 1:
                cv.rect(bx, sy, 9, 8, "biscuit"); cv.hline(bx, sy, 9, "sawdust"); cv.rect(bx + 3, sy + 2, 3, 3, "white")
    cv.rect(0, H - 2, W, 2, "soot")
    save(cv, "chipotle_pickup", (W // 2, H - 1), (1, H - 8, W - 2, 7), BLOB(0.8))


def restroom() -> None:
    """The restroom: a tin box in the corner with a maroon door and the code rule over it."""
    W, H = 4 * T, 58
    cv = Canvas(W, H)
    roof, front = 30, 26
    for y in range(roof):
        for x in range(W):
            cv.set(x, y, rstep(TIN, 4.6 + (0.6 if x % 6 in (0, 1) else 0) + (bayer(x, y) - 0.5) * 0.3))
    cv.frame(0, 0, W, roof, "steeldark")
    for y in range(roof, roof + front):
        for x in range(W):
            v = 3.3 + {0: 1.1, 1: 0.6, 2: 0.0, 3: -0.4, 4: -0.8, 5: 0.2}[x % 6]
            cv.set(x, y, rstep(TIN, v + (bayer(x, y) - 0.5) * 0.3))
    cv.hline(0, roof, W, "chrome")
    cv.rect(1, roof + 1, W - 2, 7, "ivory")                 # the rule, on a strip of tape across the tin
    text_center(cv, W // 2, roof + 2, "CODE ON RECEIPT", "soot")
    dx, dw = W // 2 - 9, 18
    cv.rect(dx, roof + 9, dw, front - 9, "maroon")
    cv.dither(dx, roof + 9, dw, front - 9, "maroon", "oxblood", 0.1)
    cv.frame(dx - 1, roof + 8, dw + 2, front - 8, "graphite")
    text_center(cv, W // 2, roof + 12, "WC", "ivory")
    cv.set(dx + dw - 3, roof + 18, "chrome"); cv.set(dx + dw - 3, roof + 19, "steel")
    cv.rect(0, H - 2, W, 2, "soot")
    save(cv, "chipotle_wc", (W // 2, H - 1), (0, H - 32, W, 31), BLOB(1.6))


# ---------------------------------------------------------------------- the farm
def coop() -> None:
    """Sergei's hen house: a plank box up on legs, tin roof, a pop-hole and a ramp, straw poking out."""
    W, H = 3 * T, 46
    cv = Canvas(W, H)
    # roof (tin, seen from above)
    for y in range(0, 14):
        for x in range(2, W - 2):
            v = 3.8 + (0.8 if x % 5 in (0, 1) else 0) - (y / 14) * 0.8 + (bayer(x, y) - 0.5) * 0.3
            if hash2(x // 7, y // 4, 12) > 0.84:
                c = rstep(RAMPS["rust"], 3.4)
            else:
                c = rstep(TIN, v)
            cv.set(x, y, c)
    cv.hline(1, 14, W - 2, "steeldark")
    # plank body
    for y in range(15, 34):
        for x in range(4, W - 4):
            v = 3.4 + (hash2(x, (y - 15) // 4, 5) - 0.5) * 0.6 - (0.7 if (y - 15) % 4 == 3 else 0)
            cv.set(x, y, rstep(RAMPS["wood"], v))
    cv.vline(4, 15, 19, "barkmid"); cv.vline(W - 5, 15, 19, "trunkshadow")
    cv.rect(10, 22, 7, 8, "soot"); cv.hline(10, 22, 7, "trunkshadow")          # pop-hole
    for (x, y) in ((12, 29), (15, 29), (14, 28), (11, 28)):
        cv.set(x, y, "hay")
    cv.rect(28, 19, 12, 9, "barkmid"); cv.frame(28, 19, 12, 9, "bark")         # nest box hatch
    cv.set(38, 23, "iron")
    for x in range(6, W - 6, 5):                                                # straw under the eaves
        cv.set(x, 15, "hay"); cv.set(x + 1, 16, "drygrass")
    # legs and the ramp down to the yard
    for x in (6, W - 8):
        cv.rect(x, 34, 2, 10, "bark")
    for i in range(10):
        cv.hline(9 + i, 30 + i, 4, "woodmid" if i % 3 else "barkmid")
    cv.rect(2, H - 2, W - 4, 2, "trunkshadow")
    save(cv, "chicken_coop", (W // 2, H - 1), (3, H - 14, W - 6, 13), BLOB(1.4))


def trough() -> None:
    """A split-log feed trough with grain in it."""
    W, H = 2 * T, 12
    cv = Canvas(W, H)
    box(cv, 0, 0, W, 5, 6, RAMPS["wood"], top_i=4.2, front_i=2.6)
    cv.rect(2, 1, W - 4, 3, "hay")
    cv.dither(2, 1, W - 4, 3, "hay", "gold", 0.35)
    for x in (2, W - 4):
        cv.rect(x, 11, 2, 1, "bark")
    save(cv, "feed_trough", (W // 2, H - 1), (0, H - 6, W, 5), BLOB(0.8))


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    wall_sign(); platform_sign(); sandwich_board()
    partition(); grill(); rice_station(); prep_table()
    serving_line(False); serving_line(True); register(); end_panel(); line_sign(); stanchion(False); stanchion(True)
    table("a"); table("b"); drinks(); bins(); pickup_shelf(); restroom()
    coop(); trough()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/chipotle_props.png")
    sheet(items, out, scale=3, cols=4, bg=(110, 104, 96))
    print("wrote", len(items), "->", out)
