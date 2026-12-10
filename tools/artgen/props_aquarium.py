"""Aquarium hall props: the big viewing panels (whales, shark reef, jellyfish theater), the
free-standing octopus, garden eel and electric eel tanks, info lightboxes, plaques, benches
and the ticket desk.

Same rules as props_story: light from the upper left, palette ramps for shading.
Wall-mounted pieces anchor at their bottom centre so a map object placed on the floor
line sits on the back wall (the aquarium hall has a five-row back wall: 80 px).

Run:  python3 props_aquarium.py [preview.png]
"""
from __future__ import annotations

import math
import random

from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, write_prop
from shapes import box, text_center, text_width

OUT: list[tuple[str, Canvas]] = []
NONE = {"mode": "none"}
BLOB = lambda s=1.0: {"mode": "blob", "scale": s}

WATER = ["abyss", "navy", "deepwater", "harbor", "lagoon", "teal", "turquoise", "waterlight", "foam"]
DEEP = ["abyss", "night", "navy", "deepwater", "harbor", "lagoon", "teal"]
REEF = ["deepwater", "harbor", "lagoon", "teal", "turquoise", "seafoam", "waterlight", "foam"]
STEEL = ["coal", "soot", "graphite", "gunmetal", "steeldark", "lead", "steel", "silver"]
VELVET_BLUE = ["abyss", "navy", "indigo", "denimmid", "periwinkle"]


def save(cv: Canvas, pid: str, anchor, hitbox=None, shadow=None, **extra) -> None:
    if shadow is not None:
        extra["shadow"] = shadow
    write_prop(cv, pid, anchor, hitbox, **extra)
    OUT.append((pid, cv))


# ---------------------------------------------------------------------- glass contents
def water_fill(cv: Canvas, x0: int, y0: int, w: int, h: int, ramp: list[str], top: float, bot: float, seed: int,
               shafts: bool = True) -> None:
    for y in range(y0, y0 + h):
        t = (y - y0) / max(1, h - 1)
        for x in range(x0, x0 + w):
            v = top + (bot - top) * t + (hash2(x // 5, y // 3, seed) - 0.5) * 0.45
            if shafts and t < 0.8 and (x - y // 2 + seed) % 31 in (0, 1, 2) and bayer(x, y) < 0.7 - t * 0.6:
                v += 0.9
            cv.set(x, y, rstep(ramp, v + bayer(x, y) * 0.4))


def silhouette_whale(cv: Canvas, x: int, y: int, length: int, body: str, belly: str | None, left: bool,
                     flipper: str | None = None) -> None:
    """A side-on whale silhouette `length` px long, head at the leading end."""
    s = -1 if left else 1
    thick = max(3, length // 7)
    for i in range(length):
        t = i / (length - 1)                      # 0 = tail end, 1 = snout
        if t < 0.6:
            half = thick * max(0.25, (t / 0.6) ** 1.1)
        else:
            half = thick * math.sqrt(max(0.0, 1 - ((t - 0.6) / 0.42) ** 2))
        hi = int(round(half))
        px = x + s * (i - length // 2)
        for dy in range(-hi, hi + 1):
            c = body
            if belly and dy > hi * 0.35 and 0.3 < t < 0.95:
                c = belly
            cv.set(px, y + dy, c)
    tx = x + s * (-length // 2 - 1)             # fluke
    for k in range(1, max(3, length // 10)):
        cv.set(tx - s * (k // 2), y - k, body); cv.set(tx - s * (k // 2), y + k, body)
    if flipper:
        fx = x + s * (length // 6)
        for k in range(max(3, length // 5)):
            cv.set(fx - s * (k // 2), y + thick - 1 + k // 2, flipper)
            cv.set(fx - s * (k // 2) + s, y + thick - 1 + k // 2, flipper)
    cv.set(x + s * (length // 2 - 3), y - 1, "abyss")


def silhouette_shark(cv: Canvas, x: int, y: int, length: int, body: str, belly: str | None, left: bool,
                     hammer: bool = False) -> None:
    s = -1 if left else 1
    for i in range(length):
        t = i / (length - 1)
        half = 2.6 * math.sin(min(1.0, t * 1.1) * math.pi * 0.62) * length / 26
        hi = max(0, int(round(half)))
        px = x + s * (i - length // 2)
        for dy in range(-hi, hi + 1):
            cv.set(px, y + dy, belly if belly and dy > 0 and 0.2 < t < 0.9 else body)
    d = x + s * (length // 10)                  # dorsal fin
    fin = max(3, length // 6)
    for k in range(fin):
        for j in range(fin - k):
            cv.set(d - s * (j // 2) + s * (k // 3), y - 2 - k, body)
    tx = x - s * (length // 2)                  # crescent tail
    for k in range(1, max(3, length // 7) + 1):
        cv.set(tx - s * (k // 2), y - k, body)
        if k < length // 9 + 1:
            cv.set(tx - s * (k // 2), y + k, body)
    hx = x + s * (length // 2)
    if hammer:
        for k in range(-3, 4):
            cv.set(hx, y + k, body); cv.set(hx - s, y + k, body)
        cv.set(hx, y - 3, "abyss"); cv.set(hx, y + 3, "abyss")
    else:
        cv.set(hx - s * 3, y - 1, "abyss")


def fish_dot(cv: Canvas, x: int, y: int, c: str, fin: str, left: bool) -> None:
    s = -1 if left else 1
    cv.set(x, y, c); cv.set(x + s, y, c); cv.set(x - s, y, fin); cv.set(x, y - 1, c); cv.set(x + 2 * s, y, c)


def glass_glints(cv: Canvas, x0: int, y0: int, w: int, h: int, seed: int) -> None:
    """Two diagonal reflections across the glass."""
    for (off, width) in ((w // 5, 5), (w // 5 + 9, 2)):
        for y in range(y0, y0 + h):
            for k in range(width):
                x = x0 + off + (h - (y - y0)) // 2 + k
                if x0 <= x < x0 + w and bayer(x, y) < 0.45:
                    cv.set(x, y, lighter(cv.get(x, y), 2) if cv.get(x, y) else None)


def bezel(cv: Canvas, x0: int, y0: int, w: int, h: int, plate: str) -> None:
    """Heavy riveted steel frame around a viewing window, with a brass nameplate on the sill."""
    t = 5
    for y in range(y0, y0 + h):
        for x in range(x0, x0 + w):
            inner = x0 + t <= x < x0 + w - t and y0 + t <= y < y0 + h - t - 6
            if inner:
                continue
            v = 4.2
            if y < y0 + 2 or x < x0 + 2:
                v = 5.6                                             # lit top/left lip
            elif y >= y0 + h - 2 or x >= x0 + w - 2:
                v = 1.8
            elif x0 + t - 1 <= x < x0 + w - t + 1 and y0 + t - 1 <= y < y0 + h - t - 5:
                v = 1.2                                             # inner shadow line
            cv.set(x, y, rstep(STEEL, v))
    for x in range(x0 + 6, x0 + w - 5, 10):                         # rivets
        cv.set(x, y0 + 2, "silver"); cv.set(x, y0 + h - 4, "steel")
    for y in range(y0 + 8, y0 + h - 8, 10):
        cv.set(x0 + 2, y, "silver"); cv.set(x0 + w - 3, y, "steel")
    # sill ledge with a nameplate
    sy = y0 + h - t - 6
    cv.rect(x0 + t, sy, w - 2 * t, 6, "gunmetal")
    cv.hline(x0 + t, sy, w - 2 * t, "lead")
    pw = text_width(plate) + 10
    px = x0 + w // 2 - pw // 2
    cv.rect(px, sy - 1, pw, 8, "brass"); cv.frame(px, sy - 1, pw, 8, "brassdark")
    cv.hline(px + 1, sy, pw - 2, "gold")
    text_center(cv, x0 + w // 2, sy + 1, plate, "coal")


# ---------------------------------------------------------------------- the viewing panels
def panel_whale() -> None:
    W, H = 240, 74
    cv = Canvas(W, H)
    gx, gy, gw, gh = 5, 5, W - 10, H - 16
    water_fill(cv, gx, gy, gw, gh, DEEP, 6.4, 0.6, 11)
    rng = random.Random(4)
    for _ in range(60):                                              # marine snow
        cv.set(gx + rng.randrange(gw), gy + rng.randrange(gh), "harbor" if rng.random() < 0.6 else "lagoon")
    silhouette_whale(cv, gx + 46, gy + 38, 44, "night", None, False)          # far, deep
    silhouette_whale(cv, gx + 186, gy + 16, 30, "deepwater", None, True)
    silhouette_whale(cv, gx + 120, gy + 30, 96, "navy", "slateblue", True, flipper="periwinkle")  # humpback
    silhouette_whale(cv, gx + 150, gy + 44, 42, "storm", "slateblue", True, flipper="horizon")    # calf
    for (bx, by) in ((gx + 60, gy + 14), (gx + 78, gy + 20), (gx + 66, gy + 26)):                  # belugas
        silhouette_whale(cv, bx, by, 20, "ice", "frost", False)
    for _ in range(14):                                              # bubbles
        bx = gx + rng.randrange(gw)
        by = gy + rng.randrange(gh - 6)
        cv.set(bx, by, "foam"); cv.set(bx, by - 3, "waterlight")
    for x in range(gx, gx + gw):                                     # surface shimmer along the top
        if (x // 3) % 3 == 0:
            cv.set(x, gy, "waterlight")
        cv.set(x, gy + 1, "teal" if (x // 4) % 2 else "lagoon")
    glass_glints(cv, gx, gy, gw, gh, 3)
    bezel(cv, 0, 0, W, H, "THE WHALE TANK")
    save(cv, "aq_panel_whale", (W // 2, H), None, NONE)


def coral_clump(cv: Canvas, x: int, y: int, kind: str, seed: int) -> None:
    rng = random.Random(seed)
    if kind == "brain":
        cv.ellipse(x, y - 3, 6, 4, "brassdark")
        cv.ellipse(x, y - 4, 5, 3, "mustard")
        for k in range(-4, 5, 2):
            cv.set(x + k, y - 4 + (k % 3 == 0), "golddark")
    elif kind == "branch":
        for b in range(5):
            bx = x - 4 + b * 2
            h = rng.randrange(5, 10)
            for k in range(h):
                cv.set(bx + (k // 3) * (1 if b % 2 else -1), y - k, "coral" if k < h - 1 else "salmon")
    elif kind == "fan":
        for k in range(12):
            for j in range(-k // 2, k // 2 + 1):
                if (j + k) % 2 == 0:
                    cv.set(x + j, y - 12 + k // 1 - (k // 2), "violet" if (j + k) % 4 else "lavender")
        cv.vline(x, y - 6, 6, "aubergine")
    elif kind == "anemone":
        cv.ellipse(x, y - 1, 3, 2, "fuchsia")
        for j in range(-4, 5):
            cv.set(x + j, y - 3 - abs(j) // 2 - (j % 2), "pinklight")
    else:  # table
        cv.hline(x - 6, y - 5, 13, "applegreen"); cv.hline(x - 5, y - 4, 11, "leafmid")
        cv.vline(x, y - 4, 4, "leafmid")


def panel_shark() -> None:
    W, H = 192, 66
    cv = Canvas(W, H)
    gx, gy, gw, gh = 5, 5, W - 10, H - 16
    water_fill(cv, gx, gy, gw, gh, REEF, 7.0, 1.4, 21)
    floor = gy + gh - 7
    for x in range(gx, gx + gw):                                     # sand and rock bed
        top = floor + int(round(math.sin(x * 0.11) * 1.5 + hash2(x // 6, 2, 5) * 2))
        for y in range(top, gy + gh):
            cv.set(x, y, rstep(RAMPS["sand"], 4.2 - (y - top) * 0.3 + hash2(x, y, 6) * 0.8))
    for i, (cx, kind) in enumerate(((gx + 10, "branch"), (gx + 24, "brain"), (gx + 38, "fan"), (gx + 52, "anemone"),
                                    (gx + 70, "table"), (gx + 92, "branch"), (gx + 108, "fan"), (gx + 124, "brain"),
                                    (gx + 140, "anemone"), (gx + 156, "branch"), (gx + 172, "table"))):
        coral_clump(cv, cx, floor + 3, kind, i)
    silhouette_shark(cv, gx + 140, gy + 14, 22, "harbor", None, True)            # distant
    silhouette_shark(cv, gx + 60, gy + 22, 34, "storm", "frost", False, hammer=True)
    silhouette_shark(cv, gx + 130, gy + 30, 26, "slate", "frost", True)
    silhouette_shark(cv, gx + 30, gy + 36, 22, "slate", "frost", False)
    rng = random.Random(9)
    cols = (("signalyellow", "honey"), ("neonblue", "skymid"), ("coral", "white"), ("amber", "honey"))
    for _ in range(26):
        c, f = cols[rng.randrange(len(cols))]
        fish_dot(cv, gx + 4 + rng.randrange(gw - 8), gy + 6 + rng.randrange(gh - 18), c, f, rng.random() < 0.5)
    for _ in range(10):
        bx = gx + rng.randrange(gw)
        by = gy + rng.randrange(gh - 10)
        cv.set(bx, by, "foam")
    for x in range(gx, gx + gw):
        if (x // 3) % 3 == 0:
            cv.set(x, gy, "foam")
    glass_glints(cv, gx, gy, gw, gh, 5)
    bezel(cv, 0, 0, W, H, "SHARK REEF")
    save(cv, "aq_panel_shark", (W // 2, H), None, NONE)


# ---------------------------------------------------------------------- the jellyfish theater
JELLY_WATER = ["void", "abyss", "night", "navy", "indigo", "denimdark"]


def tiny_jelly(cv: Canvas, x: int, y: int, r: int, bell: str, rim: str, trail: str) -> None:
    """A jelly a few pixels across: a dome and a few trailing threads."""
    for dy in range(-r, 1):
        half = int(round(math.sqrt(max(0, r * r - dy * dy)) * 1.2))
        for dx in range(-half, half + 1):
            cv.set(x + dx, y + dy, rim if dy == -r or abs(dx) == half else bell)
    for k in range(-r + 1, r, 2):
        for j in range(1, r + 3):
            if (j + k) % 3:
                cv.set(x + k + (j // 3) * (1 if k > 0 else -1 if k < 0 else 0), y + j, trail)


def round_window(cv: Canvas, cx: int, cy: int, r: int, seed: int, jellies: list[tuple]) -> None:
    """Dark water in a round window, lit from above, with jellies glowing in it and a brass ring."""
    for y in range(cy - r, cy + r + 1):
        for x in range(cx - r, cx + r + 1):
            d = math.hypot(x - cx, y - cy) / r
            if d > 1:
                continue
            v = 4.6 - (y - cy + r) / (2 * r) * 3.6 - d ** 3 * 1.2 + (hash2(x // 4, y // 3, seed) - 0.5) * 0.4
            cv.set(x, y, rstep(JELLY_WATER, v + bayer(x, y) * 0.4))
    for (jx, jy, jr, bell, rim, trail) in jellies:
        tiny_jelly(cv, cx + jx, cy + jy, jr, bell, rim, trail)
    for a in range(0, 360, 2):                                       # the brass ring and its bolts
        t = math.radians(a)
        for k, c in ((0, "brassdark"), (1, "brass"), (2, "gold" if 200 < a < 340 else "brass"), (3, "brassdark")):
            cv.set(int(round(cx + math.cos(t) * (r + k))), int(round(cy + math.sin(t) * (r + k))), c)
    for a in range(0, 360, 30):
        t = math.radians(a + 15)
        cv.set(int(round(cx + math.cos(t) * (r + 1.5))), int(round(cy + math.sin(t) * (r + 1.5))), "white")
    for k in range(r // 2):                                          # a glint on the glass
        cv.set(cx - r // 2 + k // 2, cy - r // 2 - k // 3, "periwinkle")


def panel_jelly() -> None:
    """The Jellyfish Theater: a great round window in a dark wall, two small portholes beside it."""
    W, H = 208, 76
    cv = Canvas(W, H)
    for y in range(H - 2):                                           # velvet-dark backing plate
        for x in range(W):
            v = 2.2 + (hash2(x // 6, y // 6, 41) - 0.5) * 0.5 - (y / H) * 0.6
            cv.set(x, y, rstep(["void", "abyss", "aubergine", "night", "indigo"], v + bayer(x, y) * 0.4))
    cv.hline(0, 0, W, "violet"); cv.hline(0, 1, W, "aubergine")
    cv.hline(0, H - 2, W, "steeldark"); cv.hline(0, H - 1, W, "graphite")
    moon = ("frost", "white", "lavender")
    nettle = ("amber", "apricot", "cinnamon")
    lion = ("crimson", "salmon", "maroon")
    crystal = ("ice", "white", "seafoam")
    round_window(cv, W // 2, 33, 29, 7, [
        (-14, -12, 3, *moon), (6, -16, 2, *moon), (16, -4, 3, *moon), (-4, 2, 4, *nettle),
        (-18, 6, 2, *moon), (12, 10, 2, *crystal), (0, 16, 2, *moon), (-10, 18, 2, *moon), (20, -14, 2, *moon)])
    round_window(cv, 30, 30, 15, 8, [(-3, -2, 3, *lion), (5, 6, 2, *lion)])
    round_window(cv, W - 30, 30, 15, 9, [(1, -3, 3, *crystal), (-5, 5, 2, *crystal)])
    # sill with a nameplate under the big window
    sy = H - 12
    pw = text_width("JELLYFISH THEATER") + 10
    px = W // 2 - pw // 2
    cv.rect(px, sy, pw, 8, "brass"); cv.frame(px, sy, pw, 8, "brassdark")
    cv.hline(px + 1, sy + 1, pw - 2, "gold")
    text_center(cv, W // 2, sy + 2, "JELLYFISH THEATER", "coal")
    for x in (30, W - 30):                                           # little lamps under the portholes
        cv.rect(x - 3, 50, 6, 2, "brassdark"); cv.hline(x - 2, 50, 4, "lamplight")
    save(cv, "aq_panel_jelly", (W // 2, H), None, NONE)


# ---------------------------------------------------------------------- the eel tanks
def eel_tank() -> None:
    """A long, low, white-framed tank of bright water over deep sand, garden eels standing up in rows."""
    W, H = 72, 46
    cv = Canvas(W, H)
    cab = ["putty", "stucco", "bone", "linen", "ivory", "white"]
    box(cv, 2, H - 16, W - 4, 4, 12, cab, top_i=4)
    cv.hline(2, H - 5, W - 4, "putty")
    gx, gy, gw, gh = 4, 6, W - 8, H - 22
    water_fill(cv, gx, gy, gw, gh, REEF, 7.4, 3.0, 13)
    sand = gy + gh - 9
    for x in range(gx, gx + gw):
        top = sand + int(round(math.sin(x * 0.18) * 0.8))
        for y in range(top, gy + gh):
            cv.set(x, y, rstep(RAMPS["sand"], 5.4 - (y - top) * 0.35 + hash2(x, y, 3) * 0.6))
    rng = random.Random(17)
    for row in range(3):                                             # eels in three rows, back row first
        for i in range(9 + row):
            x = gx + 4 + i * (gw - 8) // (8 + row) + rng.randrange(-1, 2)
            base = sand + 1 + row * 2
            length = 5 + row * 2 + rng.randrange(0, 3)
            spotted = rng.random() < 0.75
            for k in range(length):
                c = ("ivory" if (k + i) % 3 else "coal") if spotted else ("burntorange" if (k // 2) % 2 else "ivory")
                cv.set(x + (k * k) // 18, base - k, c)
            hx = x + (length * length) // 18
            cv.set(hx - 1, base - length, "ivory" if spotted else "burntorange")
            cv.set(hx - 1, base - length + 1, "coal")
    for x in range(gx, gx + gw):
        if (x // 3) % 3 == 0:
            cv.set(x, gy, "foam")
    glass_glints(cv, gx, gy, gw, gh, 2)
    cv.frame(gx - 2, gy - 2, gw + 4, gh + 4, "bone")                # slim ivory frame
    cv.hline(gx - 2, gy - 2, gw + 4, "white"); cv.hline(gx - 2, gy - 3, gw + 4, "ivory")
    cv.hline(gx - 2, gy + gh + 1, gw + 4, "putty")
    save(cv, "aq_tank_eels", (W // 2, H), (2, H - 14, W - 4, 14), BLOB(1.4))


def electric_tank() -> None:
    """A dark wooden river tank of tea-brown water with roots, the electric eel, a voltmeter and bulbs."""
    W, H = 60, 62
    cv = Canvas(W, H)
    wood = ["soot", "trunkshadow", "bark", "barkmid", "wood", "woodmid"]
    box(cv, 2, H - 18, W - 4, 5, 13, wood, top_i=4)
    gx, gy, gw, gh = 5, 14, W - 10, H - 36
    TANNIN = ["peat", "umber", "sepia", "toast", "caramel", "ochre", "honey"]
    water_fill(cv, gx, gy, gw, gh, TANNIN, 5.4, 1.4, 19)
    for x in range(gx, gx + gw):                                     # leaf-litter bed
        for y in range(gy + gh - 4, gy + gh):
            cv.set(x, y, rstep(["peat", "umber", "sienna", "cinnamon"], 2.4 - (y - gy - gh + 4) * 0.5 + hash2(x, y, 4)))
    for (rx, length) in ((gx + 6, 11), (gx + 10, 8), (gx + 38, 13), (gx + 43, 7)):  # roots from the top
        for k in range(length):
            cv.set(rx + int(math.sin(k * 0.5) * 1.2), gy + k, "trunkshadow")
    # the eel: a long dark body in a lazy S, an orange throat
    pts = [(gx + 8 + i, gy + 12 + math.sin(i * 0.16) * 3.0) for i in range(34)]
    for i, (x, y) in enumerate(pts):
        thick = 1 if i < 4 else 2
        for d in range(thick + 1):
            cv.set(int(x), int(round(y)) + d - 1, "olive" if d == 0 else "mossdark" if d == 1 else "saffron")
    hx, hy = pts[-1]
    cv.set(int(hx) + 1, int(round(hy)), "mossdark"); cv.set(int(hx), int(round(hy)) - 1, "void")
    for x in range(gx, gx + gw):
        if (x // 3) % 3 == 0:
            cv.set(x, gy, "honey")
    glass_glints(cv, gx, gy, gw, gh, 6)
    cv.frame(gx - 2, gy - 2, gw + 4, gh + 4, "bark")
    cv.hline(gx - 2, gy - 2, gw + 4, "woodmid")
    # bulbs on a wire across the top, the voltmeter on a post at the right
    for x in range(gx - 2, gx + gw + 2):
        cv.set(x, 6 + int(abs(math.sin((x - gx) / gw * math.pi * 2)) * 2), "graphite")
    for i, x in enumerate(range(gx + 2, gx + gw, 6)):
        y = 7 + int(abs(math.sin((x - gx) / gw * math.pi * 2)) * 2)
        c = ("signalyellow", "neoncyan", "signalred", "neongreen")[i % 4]
        cv.set(x, y + 1, c); cv.set(x, y + 2, c); cv.set(x + 1, y + 1, "white")
    cv.rect(W - 18, 0, 14, 10, "coal"); cv.frame(W - 18, 0, 14, 10, "brass")
    cv.rect(W - 16, 2, 10, 5, "cream")
    cv.line(W - 11, 6, W - 8, 3, "signalred")
    cv.vline(W - 11, 10, 4, "brassdark")
    save(cv, "aq_tank_electric", (W // 2, H), (2, H - 16, W - 4, 16), BLOB(1.2))


# ---------------------------------------------------------------------- the octopus tank
def octopus_tank() -> None:
    W, H = 46, 64
    cv = Canvas(W, H)
    cx = W // 2
    # plinth: a dark-stained cabinet with a brass band
    box(cv, 3, H - 18, W - 6, 6, 12, ["soot", "trunkshadow", "bark", "barkmid", "wood", "woodmid"], top_i=4)
    cv.hline(3, H - 8, W - 6, "brass"); cv.hline(3, H - 7, W - 6, "brassdark")
    cv.rect(cx - 6, H - 6, 12, 3, "brass")
    # glass cylinder
    top, bot = 8, H - 17
    rx = 19
    for y in range(top, bot + 1):
        for x in range(cx - rx, cx + rx + 1):
            t = (y - top) / (bot - top)
            edge = abs(x - cx) / rx
            v = 6.0 - t * 3.4 - edge ** 3 * 1.6 + (hash2(x // 3, y // 3, 31) - 0.5) * 0.4
            cv.set(x, y, rstep(REEF, v + bayer(x, y) * 0.4))
    cv.ellipse(cx, bot, rx, 3, lambda x, y, dx, dy: rstep(RAMPS["sand"], 4 - dy))
    # rocks and a den
    cv.ellipse(cx + 7, bot - 4, 9, 6, lambda x, y, dx, dy: rstep(["coal", "graphite", "gunmetal", "slate", "pebble"],
                                                                 3.4 - dy * 1.5 - dx * 0.8))
    cv.ellipse(cx + 9, bot - 2, 4, 3, "coal")
    cv.ellipse(cx - 12, bot - 2, 5, 3, lambda x, y, dx, dy: rstep(["graphite", "gunmetal", "slate", "pebble"], 2.6 - dy))
    # the octopus draped over the rock: mantle, eye, curling arms
    ox, oy = cx + 2, bot - 14
    cv.ellipse(ox, oy, 5, 6, lambda x, y, dx, dy: rstep(["oxblood", "maroon", "brickmid", "coral", "salmon"],
                                                        3.0 - dy * 1.2 - dx * 0.8))
    cv.set(ox - 2, oy + 3, "ivory"); cv.set(ox - 2, oy + 4, "abyss")
    for i, a in enumerate((-2.4, -1.8, -1.2, 1.4, 2.0)):
        px, py = ox + math.cos(a) * 3, oy + 5
        for k in range(9):
            px += math.cos(a + k * 0.35 * (1 if i % 2 else -1)) * 1.1
            py += 0.6 + math.sin(k * 0.5) * 0.4
            cv.set(int(round(px)), int(round(py)), "brickmid" if k < 6 else "coral")
    for (bx, by) in ((cx - 9, top + 10), (cx - 8, top + 6), (cx - 9, top + 2)):
        cv.set(bx, by, "foam")
    # glass edge highlights and rims
    for y in range(top, bot):
        cv.set(cx - rx, y, "frost" if y % 3 else "waterlight")
        cv.set(cx + rx, y, "harbor")
        if bayer(cx - rx + 4, y) < 0.5:
            cv.set(cx - rx + 4, y, "frost")
    cv.ellipse(cx, top, rx + 1, 4, None)
    for x in range(cx - rx - 1, cx + rx + 2):                        # top rim: brass ellipse ring
        dx = (x - cx) / (rx + 1)
        if abs(dx) <= 1:
            dy = int(round(math.sqrt(1 - dx * dx) * 3))
            cv.set(x, top - dy, "gold" if x < cx else "brass")
            cv.set(x, top + dy, "brassdark")
    for y in range(top - 2, top + 3):                                 # water surface inside the rim
        for x in range(cx - rx + 2, cx + rx - 1):
            dx = (x - cx) / rx
            if ((y - top) / 2.6) ** 2 + dx * dx < 0.8:
                cv.set(x, y, "waterlight" if (x + y) % 3 else "foam")
    for x in range(cx - rx - 1, cx + rx + 2):                        # bottom collar
        cv.set(x, bot + 2, "brassdark"); cv.set(x, bot + 3, "brass")
    save(cv, "aq_tank_octopus", (cx, H), (2, H - 14, W - 4, 14), BLOB(1.1))


# ---------------------------------------------------------------------- small furniture
def info_panel(pid: str, title: str, mark) -> None:
    """Backlit wall lightbox: an emblem, a title and a few lines of text."""
    W, H = 32, 40
    cv = Canvas(W, H)
    cv.rect(0, 0, W, H - 4, "steeldark")
    cv.rect(2, 2, W - 4, H - 8, "navy")
    for y in range(2, H - 6):
        cv.set(2, y, "indigo")
    mark(cv, W // 2, 11)
    text_center(cv, W // 2, 20, title, "foam")
    for i, y in enumerate((27, 29, 31)):
        cv.hline(6, y, W - 12 - (6 if i == 2 else 0), "slateblue")
    cv.hline(0, H - 4, W, "steel")
    cv.rect(W // 2 - 1, H - 3, 2, 3, "graphite")                    # wall bracket
    save(cv, pid, (W // 2, H), None, NONE, emissive=True, emissiveHours=[0, 24])


def mark_whale(cv, x, y):
    for dx in range(-9, 8):
        half = 3 if -6 < dx < 5 else 2 if dx > -8 else 1
        for dy in range(-half + 1, half + 1):
            cv.set(x + dx, y + dy, "white" if dy >= 2 else "periwinkle")
    for k in range(3):
        cv.set(x - 10 - k, y - 1 - k, "periwinkle"); cv.set(x - 10 - k, y + k // 2, "periwinkle")
    cv.set(x + 5, y - 1, "abyss")
    cv.set(x - 1, y + 3, "periwinkle"); cv.set(x - 2, y + 4, "periwinkle")


def mark_shark(cv, x, y):
    for dx in range(-9, 9):
        half = 2 if -6 < dx < 6 else 1
        for dy in range(-half, half + 1):
            cv.set(x + dx, y + dy, "white" if dy > 0 else "silver")
    for k in range(4):
        cv.set(x - 1 + k // 2, y - 3 - k, "silver"); cv.set(x - 2 + k, y - 3, "silver")
    for k in range(3):
        cv.set(x - 10 - k, y - 1 - k, "silver"); cv.set(x - 10 - k, y + 1 + k // 2, "silver")
    cv.set(x + 6, y - 1, "abyss")


def mark_octopus(cv, x, y):
    cv.ellipse(x, y - 2, 4, 4, "coral")
    cv.set(x - 2, y - 1, "white"); cv.set(x + 1, y - 1, "white")
    for i, dx in enumerate((-4, -2, 0, 2, 4)):
        for k in range(4):
            cv.set(x + dx + (k // 2) * (1 if dx > 0 else -1 if dx < 0 else 0), y + 2 + k, "coral" if k < 3 else "salmon")


def mark_jelly(cv, x, y):
    tiny_jelly(cv, x, y, 4, "lavender", "white", "pinklight")


def mark_eel(cv, x, y):
    for k in range(10):                                             # a garden eel out of its burrow
        cv.set(x - 5 + (k * k) // 30, y + 4 - k, "ivory" if k % 3 else "coal")
    cv.set(x - 3, y - 6, "ivory"); cv.set(x - 3, y - 5, "coal")
    cv.hline(x - 8, y + 5, 6, "sand")
    for i in range(7):                                              # and a bolt of lightning
        cv.set(x + 3 + (i % 3), y - 5 + i, "signalyellow")
    cv.set(x + 6, y - 1, "signalyellow"); cv.set(x + 2, y + 1, "honey")


def plaque() -> None:
    """A small brass reading stand (readable)."""
    W, H = 14, 24
    cv = Canvas(W, H)
    cv.rect(5, 9, 4, 12, "gunmetal"); cv.vline(5, 9, 12, "lead")
    cv.rect(2, 20, 10, 3, "graphite"); cv.hline(2, 20, 10, "gunmetal")
    for y in range(2, 10):                                          # tilted plate
        x0 = 1 + (9 - y) // 3
        for x in range(x0, W - 1 - (9 - y) // 3):
            cv.set(x, y, "gold" if y < 4 else "brass" if y < 8 else "brassdark")
    for y in (4, 6):
        cv.hline(4, y, W - 8, "brassdark")
    save(cv, "aq_plaque", (W // 2, H - 1), (3, H - 5, W - 6, 4), BLOB(0.6))


def bench() -> None:
    W, H = 48, 18
    cv = Canvas(W, H)
    box(cv, 1, 4, W - 2, 6, 6, VELVET_BLUE, top_i=3)
    for x in range(4, W - 4, 6):                                    # buttoned upholstery
        cv.set(x, 6, "abyss"); cv.set(x + 3, 8, "abyss")
    for lx in (3, W - 6):
        cv.rect(lx, 16, 3, 2, "steel")
    cv.hline(1, 15, W - 2, "steeldark")
    save(cv, "aq_bench", (W // 2, H - 1), (2, H - 9, W - 4, 7), BLOB(1.0))


def ticket_desk() -> None:
    W, H = 64, 34
    cv = Canvas(W, H)
    box(cv, 2, 10, W - 4, 8, 14, ["trunkshadow", "bark", "barkmid", "wood", "woodmid", "woodlight"], top_i=4)
    cv.hline(2, 18, W - 4, "brass")
    for x in range(6, W - 6, 12):                                   # front panels with a wave inlay
        cv.frame(x, 21, 10, 9, "bark")
        for k in range(8):
            cv.set(x + 1 + k, 25 + (1 if k % 4 < 2 else 0), "teal")
    cv.rect(10, 7, 10, 4, "paper"); cv.hline(10, 7, 10, "white")   # brochures
    cv.rect(12, 5, 10, 3, "ice")
    cv.ellipse(46, 9, 3, 2, "gold"); cv.set(46, 6, "brass")          # bell
    cv.rect(26, 0, 14, 8, "navy"); cv.frame(26, 0, 14, 8, "brass")  # TICKETS card
    text_center(cv, 33, 2, "TIX", "foam")
    save(cv, "aq_ticket_desk", (W // 2, H - 1), (2, H - 16, W - 4, 14), BLOB(1.2))


def wall_porthole() -> None:
    W, H = 24, 26
    cv = Canvas(W, H)
    cx, cy, r = 12, 12, 9
    cv.ellipse(cx, cy, r + 2.5, r + 2.5, "brassdark"); cv.ellipse(cx, cy, r + 1.5, r + 1.5, "brass")
    cv.ellipse(cx, cy, r, r, lambda x, y, dx, dy: rstep(WATER, 5.6 - (dy + 1) * 1.8))
    for a in range(0, 360, 45):
        t = math.radians(a + 22)
        cv.set(int(round(cx + math.cos(t) * (r + 1.2))), int(round(cy + math.sin(t) * (r + 1.2))), "gold")
    cv.set(cx + 2, cy + 1, "signalyellow"); cv.set(cx + 3, cy + 1, "signalyellow"); cv.set(cx + 1, cy + 1, "honey")
    cv.set(cx - 4, cy - 4, "white"); cv.set(cx - 3, cy - 5, "frost")
    save(cv, "aq_wall_porthole", (W // 2, H), None, NONE)


# ---------------------------------------------------------------------- Exhibit 7: Dniester Fish People
SWAMP_WATER = ["abyss", "pinedark", "mossdark", "deepwater", "harbor", "lagoon", "teal", "seafoam"]


def _fishperson_mini(cv: Canvas, cx: int, bot_y: int, carp: bool = True, holding_gun: bool = False) -> None:
    """Small dead-eyed bipedal fish person standing inside Exhibit 7 behind the glass."""
    # Rubber boots & Adidas-striped track pants
    pant = "soot" if carp else "oxblood"
    pant_l = "charcoal" if carp else "maroon"
    stripe = "silver" if carp else "linen"
    cv.rect(cx - 3, bot_y - 2, 2, 2, "coal")
    cv.rect(cx + 1, bot_y - 2, 2, 2, "coal")
    cv.rect(cx - 3, bot_y - 8, 2, 6, pant); cv.vline(cx - 3, bot_y - 7, 5, stripe)
    cv.rect(cx + 1, bot_y - 8, 2, 6, pant); cv.vline(cx + 2, bot_y - 7, 5, stripe)
    # Tracksuit jacket torso
    cv.rect(cx - 4, bot_y - 16, 8, 8, pant_l)
    cv.vline(cx - 4, bot_y - 15, 7, stripe); cv.vline(cx + 3, bot_y - 15, 7, stripe)
    cv.vline(cx, bot_y - 15, 7, "coal")
    # Arms hanging rigidly at sides (or one faintly gripping a dark pistol behind coral)
    cv.rect(cx - 5, bot_y - 15, 1, 6, pant); cv.set(cx - 5, bot_y - 9, "moss" if carp else "seafoam")
    cv.rect(cx + 4, bot_y - 15, 1, 6, pant); cv.set(cx + 4, bot_y - 9, "moss" if carp else "seafoam")
    if holding_gun:
        cv.rect(cx + 4, bot_y - 10, 4, 2, "graphite"); cv.set(cx + 5, bot_y - 9, "coal")
    # Bulbous scaly fish head + dorsal fin crest
    head_d, head_b, head_l = ("mossdark", "moss", "sage") if carp else ("deepwater", "harbor", "seafoam")
    fin_c = "emerald" if carp else "turquoise"
    cv.vline(cx, bot_y - 24, 3, fin_c); cv.set(cx - 1, bot_y - 23, fin_c)
    cv.rect(cx - 3, bot_y - 22, 6, 6, head_b)
    cv.hline(cx - 2, bot_y - 22, 4, head_l)
    cv.vline(cx + 2, bot_y - 21, 5, head_d)
    cv.set(cx - 4, bot_y - 19, head_d); cv.set(cx + 3, bot_y - 19, head_d)  # gill flares
    # Wide-set glowing dead yellow fish eyes staring straight out
    cv.set(cx - 3, bot_y - 20, "signalyellow"); cv.set(cx - 2, bot_y - 20, "void")
    cv.set(cx + 1, bot_y - 20, "void"); cv.set(cx + 2, bot_y - 20, "signalyellow")
    # Gaping mouth
    cv.hline(cx - 1, bot_y - 18, 2, "salmon" if carp else "stone")
    cv.set(cx, bot_y - 17, "void")


def fishpeople_tank() -> None:
    """Exhibit 7 (intact): tall steel-framed murky green tank with 3 dead-eyed fish people + NO TAP hazard sign."""
    W, H = 76, 68
    cv = Canvas(W, H)
    # Heavy industrial riveted steel cabinet plinth
    box(cv, 2, H - 18, W - 4, 5, 13, STEEL, top_i=4.5, front_i=3.0)
    cv.hline(2, H - 13, W - 4, "silver")
    cv.hline(2, H - 2, W - 4, "coal")
    # Red-and-white NO TAP warning sign mounted on the front plinth + brass EXHIBIT 7 plate
    pw = text_width("NO TAP") + 8
    px = W // 2 - pw // 2
    cv.rect(px, H - 11, pw, 9, "signalred"); cv.frame(px, H - 11, pw, 9, "white")
    text_center(cv, W // 2, H - 9, "NO TAP", "white")
    # Small brass rivets along cabinet corners
    for rx in (6, 12, W - 13, W - 7):
        cv.set(rx, H - 10, "brass"); cv.set(rx, H - 4, "brassdark")

    # Tall glass chamber
    gx, gy, gw, gh = 5, 9, W - 10, H - 29
    water_fill(cv, gx, gy, gw, gh, SWAMP_WATER, 5.2, 1.0, 77)
    # Murky gravel/pebble bed at tank bottom
    bed_y = gy + gh - 6
    for x in range(gx, gx + gw):
        top = bed_y + int(round(math.sin(x * 0.14) * 1.0))
        for y in range(top, gy + gh):
            cv.set(x, y, rstep(["peat", "umber", "olive", "khaki", "sand"], 2.8 - (y - top) * 0.35 + hash2(x, y, 71) * 0.7))
    # Swaying background kelp stalks
    for kx, kh in ((gx + 4, 24), (gx + 7, 18), (gx + gw - 6, 26), (gx + gw - 10, 17)):
        for k in range(kh):
            ox = int(round(math.sin(k * 0.35 + kx) * 1.2))
            cv.set(kx + ox, bed_y + 1 - k, "pinedark" if k % 3 == 0 else "mossdark")
    # Three bipedal fish people standing eerily still behind the glass
    _fishperson_mini(cv, gx + 17, bed_y + 2, carp=True)
    _fishperson_mini(cv, gx + 33, bed_y + 3, carp=False, holding_gun=True)
    _fishperson_mini(cv, gx + 50, bed_y + 2, carp=True)
    # Fake coral / amphora foreground cover near the center fishman's knees
    cv.ellipse(gx + 39, bed_y + 1, 5, 4, "terracotta")
    cv.ellipse(gx + 38, bed_y, 3, 2, "sienna")
    cv.set(gx + 39, bed_y - 2, "umber")
    coral_clump(cv, gx + 10, bed_y + 2, "branch", 31)
    coral_clump(cv, gx + 57, bed_y + 2, "brain", 32)
    # Bubbles & murky surface line
    rng = random.Random(73)
    for _ in range(12):
        bx = gx + 4 + rng.randrange(gw - 8)
        by = gy + 3 + rng.randrange(gh - 12)
        cv.set(bx, by, "seafoam"); cv.set(bx, by - 2, "foam")
    for x in range(gx, gx + gw):
        cv.set(x, gy, "seafoam" if (x // 3) % 2 == 0 else "teal")
    # Subtle 3/4 side-edge glass reflections that frame the fish people without covering their faces
    for y in range(gy + 1, gy + gh - 2):
        if bayer(gx + 2, y) < 0.65:
            cv.set(gx + 1, y, "waterlight"); cv.set(gx + 2, y, "teal")
        if bayer(gx + gw - 2, y) < 0.45:
            cv.set(gx + gw - 2, y, "deepwater")
    # Crisp corner specular glint in top-left glass corner only (leaves all 3 faces crystal clear!)
    for k in range(14):
        x0 = gx + 3 + k // 2
        y0 = gy + 13 - k
        if gx <= x0 < gx + gw and gy <= y0 < gy + gh:
            cv.set(x0, y0, "foam" if k % 3 == 0 else "waterlight")
            if k < 10:
                cv.set(x0 + 3, y0, "seafoam")
    # Heavy steel frame & fluorescent green top hood
    cv.frame(gx - 2, gy - 2, gw + 4, gh + 4, "gunmetal")
    cv.frame(gx - 3, gy - 3, gw + 6, gh + 6, "steeldark")
    cv.hline(gx - 3, gy - 3, gw + 6, "silver")
    box(cv, 2, 1, W - 4, 3, 5, STEEL, top_i=5.2, front_i=3.0)
    cv.hline(8, 7, W - 16, "seafoam")  # eerie overhead tank strip light
    for rx in range(6, W - 5, 12):
        cv.set(rx, 4, "silver")
    save(cv, "aq_tank_fishpeople", (W // 2, H), (2, H - 16, W - 4, 16), BLOB(1.5))


def _fill_poly(cv: Canvas, pts: list[tuple[int, int]], fill_fn) -> None:
    ys = [p[1] for p in pts]
    for y in range(min(ys), max(ys) + 1):
        xs = []
        n = len(pts)
        for i in range(n):
            (x0, y0), (x1, y1) = pts[i], pts[(i + 1) % n]
            if (y0 <= y + 0.5 < y1) or (y1 <= y + 0.5 < y0):
                xs.append(x0 + (y + 0.5 - y0) * (x1 - x0) / (y1 - y0))
        xs.sort()
        for a, b in zip(xs[0::2], xs[1::2]):
            for x in range(int(round(a)), int(round(b)) + 1):
                cv.set(x, y, fill_fn(x, y))


def fishpeople_tank_broken() -> None:
    """Exhibit 7 (permanently destroyed): blasted-out jagged glass corners, empty dark cavity, organic puddle & shards."""
    W, H = 76, 78
    BASE_H = 68  # same anchor y=68 so swapping prop id aligns pixel-for-pixel!
    cv = Canvas(W, H)

    # Organic spilled water puddle splashing out onto the lobby floor in front of the busted plinth
    puddle_blobs = [
        (W // 2, BASE_H + 3, 28, 5),
        (W // 2 - 14, BASE_H + 4, 15, 4),
        (W // 2 + 16, BASE_H + 4, 14, 4),
        (W // 2 + 4, BASE_H + 6, 12, 3),
        (W // 2 - 22, BASE_H + 2, 9, 2),
    ]
    for cx, cy, rx, ry in puddle_blobs:
        cv.ellipse(cx, cy, rx, ry, lambda x, y, dx, dy:
                   "teal" if (dx * dx + dy * dy) < 0.25 else
                   ("lagoon" if (dx * dx + dy * dy) < 0.65 else "harbor"))
    # Wet shimmer streaks across puddle surface
    cv.hline(20, BASE_H + 2, 11, "waterlight"); cv.hline(42, BASE_H + 3, 9, "waterlight")
    cv.hline(28, BASE_H + 5, 7, "seafoam")

    # Heavy steel plinth (soaked, with crooked NO TAP sign)
    box(cv, 2, BASE_H - 18, W - 4, 5, 13, STEEL, top_i=4.0, front_i=2.6)
    cv.hline(2, BASE_H - 13, W - 4, "steel")
    cv.hline(2, BASE_H - 2, W - 4, "coal")
    # Slightly crooked / cracked NO TAP sign (right side dropped 1px!)
    pw = text_width("NO TAP") + 8
    px = W // 2 - pw // 2
    cv.rect(px, BASE_H - 11, pw // 2, 9, "maroon"); cv.rect(px + pw // 2, BASE_H - 10, pw - pw // 2, 9, "maroon")
    cv.frame(px, BASE_H - 11, pw, 9, "fog")
    text_center(cv, W // 2, BASE_H - 9, "NO TAP", "fog")
    cv.line(px + pw // 2 - 1, BASE_H - 11, px + pw // 2 + 1, BASE_H - 3, "coal")  # crack through sign
    # Natural wet drips around the sides of the cabinet (not over the sign!)
    for wx, wh in ((9, 13), (10, 8), (15, 11), (60, 14), (61, 9), (66, 10)):
        for wy in range(BASE_H - 16, BASE_H - 16 + wh):
            cv.set(wx, wy, "harbor" if wy < BASE_H - 8 else "lagoon")

    # Empty blown-out tank cavity (no water, dark back wall with faint back-corner depth lines)
    gx, gy, gw, gh = 5, 9, W - 10, BASE_H - 29
    for y in range(gy, gy + gh):
        t = (y - gy) / max(1, gh - 1)
        for x in range(gx, gx + gw):
            v = 1.4 - t * 0.7 + (hash2(x // 5, y // 5, 88) - 0.5) * 0.35
            cv.set(x, y, rstep(["void", "abyss", "coal", "soot"], v + bayer(x, y) * 0.3))
    # Interior back corners (3/4 depth)
    cv.vline(gx + 5, gy + 2, gh - 7, "coal"); cv.vline(gx + gw - 6, gy + 2, gh - 7, "coal")
    # Wet dark sand bed & tipped broken amphora + limp kelp
    bed_y = gy + gh - 5
    for x in range(gx, gx + gw):
        for y in range(bed_y, gy + gh):
            cv.set(x, y, rstep(["void", "peat", "umber", "olive"], 2.0 - (y - bed_y) * 0.3 + hash2(x, y, 81) * 0.6))
    cv.ellipse(gx + 43, bed_y + 1, 5, 3, "sienna"); cv.set(gx + 41, bed_y + 1, "void"); cv.set(gx + 45, bed_y + 2, "terracotta")
    cv.hline(gx + 10, bed_y + 2, 12, "pinedark"); cv.hline(gx + 12, bed_y + 1, 8, "mossdark")

    # Asymmetric, radial jagged glass panes clinging to the four corners of the steel bezel!
    # Translucent dark-teal glass body with bright ice/white fracture edges (no uniform sawtooth!)
    def glass_body(x, y):
        return "harbor" if (x + y) % 5 == 0 else "deepwater"

    shards_poly = [
        # Top-left jagged pane
        [(gx, gy), (gx + 19, gy), (gx + 11, gy + 6), (gx + 14, gy + 10), (gx + 5, gy + 12), (gx + 8, gy + 18), (gx, gy + 22)],
        # Top-right jagged pane
        [(gx + gw - 1, gy), (gx + gw - 22, gy), (gx + gw - 13, gy + 8), (gx + gw - 7, gy + 7), (gx + gw - 10, gy + 15), (gx + gw - 1, gy + 20)],
        # Bottom-left shard
        [(gx, gy + gh - 1), (gx, gy + gh - 14), (gx + 6, gy + gh - 9), (gx + 12, gy + gh - 11), (gx + 17, gy + gh - 1)],
        # Bottom-right shard
        [(gx + gw - 1, gy + gh - 1), (gx + gw - 1, gy + gh - 16), (gx + gw - 7, gy + gh - 10), (gx + gw - 15, gy + gh - 6), (gx + gw - 20, gy + gh - 1)],
        # Small stray top-center splinter
        [(gx + 31, gy), (gx + 39, gy), (gx + 34, gy + 6)],
    ]
    for poly_pts in shards_poly:
        _fill_poly(cv, poly_pts, glass_body)
        # Bright crisp glass fracture edge along the inner broken segments
        for i in range(len(poly_pts)):
            x0, y0 = poly_pts[i]
            x1, y1 = poly_pts[(i + 1) % len(poly_pts)]
            # Skip edges lying on the steel frame border
            on_border = (x0 == x1 and x0 in (gx, gx + gw - 1)) or (y0 == y1 and y0 in (gy, gy + gh - 1))
            if not on_border:
                cv.line(x0, y0, x1, y1, "ice")
                cv.set(x0, y0, "white"); cv.set(x1, y1, "white")
    # Hairline stress cracks inside top-left & top-right glass panes
    cv.line(gx + 2, gy + 3, gx + 10, gy + 6, "waterlight")
    cv.line(gx + gw - 3, gy + 2, gx + gw - 12, gy + 7, "waterlight")

    # Frame & dim/half-dead top hood
    cv.frame(gx - 2, gy - 2, gw + 4, gh + 4, "gunmetal")
    cv.frame(gx - 3, gy - 3, gw + 6, gh + 6, "steeldark")
    cv.hline(gx - 3, gy - 3, gw + 6, "steel")
    box(cv, 2, 1, W - 4, 3, 5, STEEL, top_i=4.4, front_i=2.6)
    cv.hline(10, 7, 22, "graphite")
    cv.hline(42, 7, 16, "mossdark")

    # Varied irregular sharp glass slivers scattered across the spilled puddle
    slivers = [
        [(16, BASE_H + 2), (19, BASE_H + 1), (18, BASE_H + 3)],
        [(25, BASE_H + 5), (28, BASE_H + 4), (27, BASE_H + 6)],
        [(36, BASE_H + 2), (40, BASE_H + 2), (38, BASE_H + 4)],
        [(47, BASE_H + 5), (51, BASE_H + 4), (49, BASE_H + 6)],
        [(56, BASE_H + 2), (59, BASE_H + 3), (57, BASE_H + 4)],
        [(22, BASE_H + 1), (24, BASE_H + 2)],
        [(43, BASE_H + 1), (45, BASE_H + 2)],
        [(32, BASE_H + 6), (34, BASE_H + 6)],
    ]
    for sl in slivers:
        for idx, (sx, sy) in enumerate(sl):
            cv.set(sx, sy, "white" if idx == 0 else ("ice" if idx == 1 else "waterlight"))

    save(cv, "aq_tank_fishpeople_broken", (W // 2, BASE_H), (2, BASE_H - 16, W - 4, 16), BLOB(1.5))


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    panel_whale(); panel_shark(); octopus_tank()
    info_panel("aq_info_whale", "WHALES", mark_whale)
    info_panel("aq_info_shark", "SHARKS", mark_shark)
    info_panel("aq_info_octopus", "OCTOPUS", mark_octopus)
    panel_jelly(); eel_tank(); electric_tank()
    fishpeople_tank(); fishpeople_tank_broken()
    info_panel("aq_info_jelly", "JELLIES", mark_jelly)
    info_panel("aq_info_eels", "EELS", mark_eel)
    plaque(); bench(); ticket_desk(); wall_porthole()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/aquarium_props.png")
    sheet(items, out, scale=3, cols=3)
    print("wrote", len(items), "->", out)
