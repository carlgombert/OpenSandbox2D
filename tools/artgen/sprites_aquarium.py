"""Aquarium viewing-screen sprites: whales, sharks, reef fish, coral, rocks and the octopus.

Every swimmer faces RIGHT (the game flips it); light comes from above, so backs are dark
and bellies pale (countershading), with a rim of light along the top edge. The screens
bend swimmers column by column as they swim, so tails are drawn at the left end and
sprites carry no motion blur. Octopus arms are drawn in code; only the mantle poses,
den, jar and props are sprites here.

Run:  python3 sprites_aquarium.py [preview.png]
"""
from __future__ import annotations

import math
import random
from typing import Callable

from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, write_sprite

OUT: list[tuple[str, Canvas]] = []


def save(cv: Canvas, sid: str) -> None:
    write_sprite(cv, sid)
    OUT.append((sid, cv))


# ---------------------------------------------------------------------- helpers
def poly(cv: Canvas, pts: list[tuple[float, float]], color: Callable[[int, int], str] | str) -> None:
    """Scanline polygon fill (even-odd)."""
    ys = [p[1] for p in pts]
    for y in range(int(math.floor(min(ys))), int(math.ceil(max(ys))) + 1):
        xs = []
        n = len(pts)
        for i in range(n):
            (x0, y0), (x1, y1) = pts[i], pts[(i + 1) % n]
            if (y0 <= y + 0.5 < y1) or (y1 <= y + 0.5 < y0):
                xs.append(x0 + (y + 0.5 - y0) * (x1 - x0) / (y1 - y0))
        xs.sort()
        for a, b in zip(xs[0::2], xs[1::2]):
            for x in range(int(round(a)), int(round(b))):
                cv.put(x, y, color(x, y) if callable(color) else color)


def outline(cv: Canvas, color_for: Callable[[str], str] | None = None, sides=("b", "l", "r", "t")) -> None:
    """Darken the outermost opaque pixels (selective outline, stronger underneath)."""
    src = cv.copy()
    for y in range(cv.h):
        for x in range(cv.w):
            c = src.get(x, y)
            if not c:
                continue
            below = src.get(x, y + 1) is None
            above = src.get(x, y - 1) is None
            left = src.get(x - 1, y) is None
            right = src.get(x + 1, y) is None
            if (below and "b" in sides) or (left and "l" in sides) or (right and "r" in sides):
                cv.set(x, y, color_for(c) if color_for else darker(c, 2))
            elif above and "t" in sides:
                cv.set(x, y, lighter(c))


def body(cv: Canvas, x0: int, cy: float, length: int, top: Callable[[float], float], bot: Callable[[float], float],
         back: list[str], belly: list[str], split: Callable[[float], float] | float = 0.55, seed: int = 0,
         mottle: float = 0.0) -> dict[int, tuple[int, int]]:
    """A side-on streamlined body: x0 = tail end, snout at x0+length. top/bot give the half
    heights above/below the midline for t in 0..1 (tail..snout). Returns {x: (y_top, y_bot)}."""
    cols = {}
    for i in range(length):
        t = i / (length - 1)
        yt = cy - top(t)
        yb = cy + bot(t)
        s = split(t) if callable(split) else split
        cols[x0 + i] = (int(round(yt)), int(round(yb)))
        for y in range(int(round(yt)), int(round(yb)) + 1):
            u = (y - yt) / max(1.0, yb - yt)                         # 0 at the back, 1 at the belly
            if u < s:
                v = 1.2 + (u / s) * (len(back) - 2.2)
                n = (hash2((x0 + i) // 3, y // 2, seed) - 0.5) * mottle
                cv.set(x0 + i, y, rstep(back, v + n + bayer(x0 + i, y) * 0.35))
            else:
                v = len(belly) - 1.5 - ((u - s) / max(0.01, 1 - s)) * 1.6
                cv.set(x0 + i, y, rstep(belly, v + bayer(x0 + i, y) * 0.35))
    return cols


def fin(cv: Canvas, pts, ramp: list[str], light_from_top=True) -> None:
    ys = [p[1] for p in pts]
    y0, y1 = min(ys), max(ys)
    poly(cv, pts, lambda x, y: rstep(ramp, (len(ramp) - 1.5) - (y - y0) / max(1, y1 - y0) * 2.2 + bayer(x, y) * 0.4)
         if light_from_top else rstep(ramp, 1.5 + (y - y0) / max(1, y1 - y0) * 2 + bayer(x, y) * 0.4))


def eye(cv: Canvas, x: int, y: int, size: int = 1, glint: bool = True) -> None:
    for dy in range(size):
        for dx in range(size):
            cv.set(x + dx, y + dy, "void")
    if glint:
        cv.set(x, y, "frost" if size > 1 else "abyss")


# ---------------------------------------------------------------------- whales
WHALE_BACK = ["void", "abyss", "night", "storm", "slateblue", "gunsmoke", "coolgrey"]
WHALE_BELLY = ["coolgrey", "stone", "fog", "silver", "bone", "ivory", "white"]


def humpback(sid: str, length: int, back: list[str], belly: list[str], seed: int, fin_len: int) -> None:
    th = length * 0.15
    W, H = length + 8, int(th * 2 + fin_len * 0.55 + 6)
    cv = Canvas(W, H)
    cy = th + 3
    x0 = 6

    def top(t):
        if t < 0.18:
            return th * (0.16 + t * 1.3)
        if t < 0.72:
            return th * (0.4 + (t - 0.18) * 1.1)
        return th * max(0.2, 0.99 - ((t - 0.72) / 0.28) ** 2 * 0.7)

    def bot(t):
        if t < 0.18:
            return th * (0.16 + t * 1.2)
        if t < 0.8:
            return th * (0.38 + (t - 0.18) * 1.0)
        return th * max(0.25, 1.0 - ((t - 0.8) / 0.2) ** 1.6 * 0.6)

    cols = body(cv, x0, cy, length, top, bot, back, belly, split=lambda t: 0.74 if t > 0.55 else 0.84,
                seed=seed, mottle=1.0)
    # ventral pleats from the chin back to mid-belly
    for x, (yt, yb) in cols.items():
        t = (x - x0) / length
        if 0.55 < t < 0.97:
            for y in range(yb - int((yb - yt) * 0.28), yb):
                if (y + (x // 5)) % 3 == 0:
                    cv.set(x, y, darker(cv.get(x, y)))
    # knobby tubercles on the head
    rng = random.Random(seed)
    for _ in range(length // 10):
        t = rng.uniform(0.78, 0.98)
        x = x0 + int(t * length)
        yt, yb = cols[x]
        cv.set(x, yt + 1, back[1]); cv.set(x, yt, back[3])
    # small dorsal hump
    dx = x0 + int(length * 0.3)
    dyt = cols[dx][0]
    fin(cv, [(dx - 6, dyt + 1), (dx + 1, dyt - 4), (dx + 3, dyt - 3), (dx + 5, dyt + 1)], back)
    # fluke seen edge-on (horizontal, spreading as it flicks)
    fy = cy
    fin(cv, [(x0 + 4, fy - 1), (x0 - 6, fy - th * 0.75), (x0 - 4, fy - 1), (x0 - 6, fy + th * 0.75), (x0 + 4, fy + 1)],
        back)
    # mouth line and eye
    mx0 = x0 + int(length * 0.74)
    for x in range(mx0, x0 + length - 1):
        t = (x - mx0) / (x0 + length - mx0)
        y = int(round(cy + th * 0.15 - t * th * 0.25))
        cv.set(x, y, back[1])
    eye(cv, mx0 - 2, int(cy + th * 0.06), 2)
    # long pectoral fin, white with a scalloped dark leading edge, sweeping back and down
    px, py = x0 + int(length * 0.66), int(cy + th * 0.55)
    pts = [(px + 4, py - 2), (px - fin_len * 0.84, py + fin_len * 0.56),
           (px - fin_len * 0.6, py + fin_len * 0.5 + 1), (px - fin_len * 0.2, py + fin_len * 0.22 + 3), (px - 7, py + 4)]
    fin(cv, pts, belly)
    for k in range(int(fin_len * 0.8)):
        x = int(px - k)
        y = int(py + k * 0.62) - 1
        if k % 5 in (0, 1):
            cv.set(x, y, back[3])
    outline(cv, lambda c: darker(c, 2))
    save(cv, sid)


def beluga() -> None:
    length = 60
    th = 9.0
    cv = Canvas(length + 10, 26)
    cy = 11
    x0 = 7
    pale = ["slate", "coolgrey", "fog", "silver", "mist", "frost", "white"]
    belly = ["fog", "silver", "mist", "ice", "frost", "white"]

    def top(t):
        if t < 0.2:
            return th * (0.25 + t * 1.6)
        if t < 0.82:
            return th * (0.57 + (t - 0.2) * 0.65)
        return th * max(0.35, 1.0 - ((t - 0.82) / 0.18) ** 2 * 0.55)   # the melon

    def bot(t):
        if t < 0.2:
            return th * (0.2 + t * 1.4)
        return th * max(0.3, 0.55 + min(t - 0.2, 0.5) * 0.7 - max(0, t - 0.85) * 3.2)

    cols = body(cv, x0, cy, length, top, bot, pale[::-1][::-1], belly, split=0.5, seed=5)
    # repaint as white with a soft grey underside (light from above)
    for x, (yt, yb) in cols.items():
        for y in range(yt, yb + 1):
            u = (y - yt) / max(1, yb - yt)
            cv.set(x, y, rstep(pale, 6.2 - u * 3.4 + bayer(x, y) * 0.35))
    # beak and smile
    sx = x0 + length - 1
    for k in range(3):
        cv.set(sx + k, cy + 2, "mist"); cv.set(sx + k, cy + 3, "fog")
    for x in range(sx - 7, sx + 2):
        cv.set(x, cy + 3 + (1 if x < sx - 4 else 0), "coolgrey")
    eye(cv, sx - 9, cy, 1)
    # dorsal ridge (no fin) and paddle flipper
    for x in range(x0 + 16, x0 + 30):
        cv.set(x, cols[x][0], "fog")
    fin(cv, [(x0 + 42, cy + 4), (x0 + 36, cy + 8), (x0 + 34, cy + 11), (x0 + 38, cy + 10), (x0 + 44, cy + 6)], pale)
    fin(cv, [(x0 + 3, cy - 1), (x0 - 6, cy - 6), (x0 - 4, cy), (x0 - 6, cy + 6), (x0 + 3, cy + 1)], pale)
    outline(cv, lambda c: rstep(pale, 1.2))
    save(cv, "aq_beluga")


def whale_far() -> None:
    """A far-off whale: a soft deep-blue silhouette for the background layer."""
    length = 84
    cv = Canvas(length + 12, 26)
    th = 9.0
    cy = 11
    x0 = 8
    deep = ["abyss", "night", "navy", "deepwater"]
    for i in range(length):
        t = i / (length - 1)
        h = th * (0.2 + t * 1.2 if t < 0.6 else math.sqrt(max(0, 1 - ((t - 0.6) / 0.42) ** 2)))
        for y in range(int(cy - h), int(cy + h * 0.95) + 1):
            cv.set(x0 + i, y, rstep(deep, 2.6 - (y - cy + h) / (2 * h + 1) * 1.4 + bayer(x0 + i, y) * 0.5))
    fin(cv, [(x0 + 3, cy), (x0 - 7, cy - 7), (x0 - 5, cy), (x0 - 7, cy + 7), (x0 + 3, cy + 1)], deep)
    fin(cv, [(x0 + 56, cy + 6), (x0 + 30, cy + 15), (x0 + 28, cy + 16), (x0 + 52, cy + 9)], deep)
    save(cv, "aq_whale_far")


def sardine() -> None:
    cv = Canvas(7, 3)
    for x in range(1, 6):
        cv.set(x, 1, "silver" if x < 5 else "white")
    for x in range(2, 5):
        cv.set(x, 0, "steel"); cv.set(x, 2, "white")
    cv.set(0, 0, "steel"); cv.set(0, 2, "steel")
    cv.set(5, 1, "white"); cv.set(4, 1, "void")
    save(cv, "aq_sardine")


# ---------------------------------------------------------------------- sharks
GW_BACK = ["void", "coal", "graphite", "gunmetal", "slate", "pebble"]
GW_BELLY = ["coolgrey", "fog", "silver", "bone", "white"]


def shark(sid: str, length: int, th: float, back: list[str], belly: list[str], seed: int, dorsal: float,
          tips: str | None = None, hammer: bool = False, teeth: bool = False) -> None:
    pad_l, pad_r = int(length * 0.2), 6 if not hammer else 8
    W = length + pad_l + pad_r
    H = int(th * 2 + dorsal + th * 1.6 + 6)
    cv = Canvas(W, H)
    cy = int(dorsal + th + 3)
    x0 = pad_l

    def top(t):
        if t < 0.25:
            return th * (0.22 + t * 1.4)
        if t < 0.8:
            return th * (0.57 + (t - 0.25) * 0.75)
        return th * max(0.12, 0.98 - ((t - 0.8) / 0.2) ** 1.3 * 0.85)

    def bot(t):
        if t < 0.25:
            return th * (0.2 + t * 1.2)
        if t < 0.78:
            return th * (0.5 + (t - 0.25) * 0.8)
        return th * max(0.15, 0.92 - ((t - 0.78) / 0.22) ** 0.9 * 0.85)

    # an irregular countershading line, high on the flank
    cols = body(cv, x0, cy, length, top, bot, back, belly,
                split=lambda t: 0.5 + math.sin(t * 17 + seed) * 0.05, seed=seed, mottle=0.4)
    tip = (lambda c: tips) if tips else None

    def tipped(pts, ramp, frac=0.3):
        fin(cv, pts, ramp)
        if tips:
            ys = [p[1] for p in pts]
            ymin, ymax = min(ys), max(ys)
            for y in range(int(ymin), int(ymax) + 1):
                for x in range(W):
                    c = cv.get(x, y)
                    if c in ramp and (y - ymin) < (ymax - ymin) * frac and poly_has(pts, x, y):
                        cv.set(x, y, tips)

    # dorsal fin (tall, swept back), second dorsal, anal fin
    dx = x0 + int(length * 0.55)
    dyt = cols[dx][0]
    tipped([(dx - int(length * 0.1), dyt + 2), (dx - int(length * 0.07), dyt - dorsal),
            (dx - int(length * 0.04), dyt - dorsal + 1), (dx + int(length * 0.07), dyt + 2)], back)
    d2 = x0 + int(length * 0.25)
    fin(cv, [(d2 - 3, cols[d2][0] + 1), (d2 - 2, cols[d2][0] - th * 0.35), (d2 + 2, cols[d2][0] + 1)], back)
    a2 = x0 + int(length * 0.27)
    fin(cv, [(a2 - 3, cols[a2][1] - 1), (a2 - 2, cols[a2][1] + th * 0.3), (a2 + 2, cols[a2][1] - 1)], back)
    # crescent tail: big upper lobe, smaller lower lobe
    ty = cy - th * 0.05
    tipped([(x0 + 4, ty - th * 0.45), (x0 - pad_l + 2, ty - th * 1.8), (x0 - pad_l * 0.45, ty - th * 0.55),
            (x0 - 1, ty), (x0 - pad_l * 0.7, ty + th * 1.1), (x0 - pad_l * 0.3, ty + th * 0.85),
            (x0 + 4, ty + th * 0.4)], back, 0.18)
    # pectoral fin, swept back and down
    px = x0 + int(length * 0.68)
    py = cols[px][1] - 1
    tipped([(px + 5, py - 1), (px - int(length * 0.15), py + th * 1.35), (px - int(length * 0.11), py + th * 1.3),
            (px - int(length * 0.07), py - 1)], back, 0.6)
    # gill slits
    for k in range(5):
        gx = x0 + int(length * (0.74 + k * 0.025))
        for y in range(cy - int(th * 0.25), cy + int(th * 0.4)):
            if cv.get(gx, y):
                cv.set(gx, y, darker(cv.get(gx, y)))
    # eye and mouth
    ex = x0 + int(length * 0.9)
    eye(cv, ex, cy - int(th * 0.3), 2 if length > 70 else 1, glint=length > 70)
    mx = x0 + int(length * 0.82)
    for x in range(mx, x0 + length - 3):
        y = cy + int(th * 0.35) + (1 if x < mx + 3 else 0)
        cv.set(x, y, "void")
        if teeth and x % 2 == 0 and x > mx + 2:
            cv.set(x, y - 1, "white")
            cv.set(x, y + 1, "ivory")
    if hammer:
        hx = x0 + length - 2
        hy = cy - 1
        span = int(th * 1.3)
        cv.ellipse(hx + 0.5, hy, 3.2, span + 0.5,
                   lambda x, y, dx, dy: rstep(back, 4.4 - (dy + 1) * 1.1 - max(0.0, dx) * 0.9 + bayer(x, y) * 0.3))
        eye(cv, hx + 1, hy - span + 1, 1); eye(cv, hx + 1, hy + span - 1, 1)
    outline(cv, lambda c: darker(c, 2))
    save(cv, sid)


def poly_has(pts, x, y) -> bool:
    inside = False
    n = len(pts)
    for i in range(n):
        (x0, y0), (x1, y1) = pts[i], pts[(i + 1) % n]
        if (y0 <= y + 0.5 < y1) or (y1 <= y + 0.5 < y0):
            xi = x0 + (y + 0.5 - y0) * (x1 - x0) / (y1 - y0)
            if x + 0.5 < xi:
                inside = not inside
    return inside


# ---------------------------------------------------------------------- reef fish
def reef_fish(sid: str, w: int, h: int, draw) -> None:
    cv = Canvas(w, h)
    draw(cv)
    save(cv, sid)


def oval(cv: Canvas, cx: float, cy: float, rx: float, ry: float, ramp: list[str], shade=True) -> None:
    cv.ellipse(cx, cy, rx, ry, lambda x, y, dx, dy: rstep(ramp, (len(ramp) - 1.4) - (dy + 1) * (len(ramp) - 2) / 2
                                                                  + bayer(x, y) * 0.3) if shade else ramp[-2])


def tang_blue(cv):
    oval(cv, 7, 4.5, 5.5, 4, ["navy", "indigo", "neonblue", "skymid"])
    for x in range(3, 10):                                      # black palette mark
        cv.set(x, 3 if x < 6 else 2 + (x - 6) // 2, "void")
    cv.set(5, 5, "void"); cv.set(6, 6, "void")
    for y in range(2, 8):
        cv.set(1, y, "signalyellow" if 3 <= y <= 6 else "navy")
    cv.set(0, 2, "navy"); cv.set(0, 7, "navy")
    cv.set(10, 3, "void"); cv.set(11, 5, "indigo")


def tang_yellow(cv):
    oval(cv, 6, 5, 5, 4.5, ["golddark", "mustard", "signalyellow", "honey"])
    for x in range(3, 9):
        cv.set(x, 0, "signalyellow"); cv.set(x, 9, "mustard")
    for y in range(3, 8):
        cv.set(0, y, "mustard")
    cv.set(9, 4, "void"); cv.set(11, 6, "mustard"); cv.set(1, 5, "white")


def clownfish(cv):
    oval(cv, 5, 3, 4.2, 2.6, ["burntorange", "amber", "saffron", "apricot"])
    for x in (3, 6):
        for y in range(1, 6):
            if cv.get(x, y):
                cv.set(x, y, "white")
    for y in range(1, 6):
        cv.set(0, y, "amber" if y in (2, 3, 4) else "burntorange")
    cv.set(8, 2, "void")


def chromis(cv):
    oval(cv, 3, 2, 2.6, 1.6, ["harbor", "teal", "turquoise", "seafoam"])
    cv.set(0, 1, "teal"); cv.set(0, 3, "teal"); cv.set(5, 1, "void")


def angelfish(cv):
    oval(cv, 6, 6, 4.5, 4.8, ["navy", "indigo", "denimmid", "periwinkle"])
    for y in range(1, 12):
        for x in range(2, 11):
            if cv.get(x, y) and (x + y) % 3 == 0:
                cv.set(x, y, "signalyellow")
    for k in range(4):
        cv.set(5 - k // 2, 0 - 0 + k * 0, "signalyellow")
    poly(cv, [(4, 2), (2, 0), (7, 1)], "signalyellow")
    poly(cv, [(4, 10), (2, 13), (7, 11)], "signalyellow")
    cv.set(9, 5, "void")


def butterflyfish(cv):
    oval(cv, 5.5, 4.5, 4.5, 4, ["golddark", "honey", "cream", "ivory"])
    for y in range(1, 9):
        cv.set(7, y, "void") if cv.get(7, y) else None
    cv.set(8, 4, "void")
    for x in range(1, 4):
        cv.set(x, 8 - x, "signalyellow")
    for y in range(3, 7):
        cv.set(0, y, "signalyellow")


def wrasse(cv):
    oval(cv, 5, 2, 4.6, 1.6, ["emerald", "jade", "neongreen", "mint"])
    for x in range(2, 9):
        cv.set(x, 2, "magenta" if x % 3 else "neonpink")
    cv.set(0, 1, "jade"); cv.set(0, 3, "jade"); cv.set(8, 1, "void")


def grouper(cv):
    oval(cv, 9, 5, 8, 4.4, ["umber", "sepia", "caramel", "tan", "biscuit"])
    rng = random.Random(3)
    for _ in range(12):
        x, y = rng.randrange(3, 16), rng.randrange(2, 9)
        if cv.get(x, y):
            cv.set(x, y, "sienna")
    for y in range(2, 9):
        cv.set(0, y, "sepia"); cv.set(1, y, "caramel")
    cv.set(15, 3, "void"); cv.hline(14, 6, 3, "sepia")


# ---------------------------------------------------------------------- reef decor
def coral_brain():
    cv = Canvas(30, 16)
    cv.ellipse(15, 11, 14, 9, lambda x, y, dx, dy: rstep(["brassdark", "golddark", "mustard", "honey", "cream"],
                                                         3.8 - (dy + 1) * 1.4 + bayer(x, y) * 0.3))
    for x in range(2, 28):
        for y in range(3, 16):
            if cv.get(x, y) and (math.sin(x * 0.9 + math.sin(y * 0.8) * 2) > 0.65):
                cv.set(x, y, darker(cv.get(x, y)))
    save(cv, "aq_coral_brain")


def coral_branch(sid: str, ramp: list[str], seed: int, w=28, h=30):
    cv = Canvas(w, h)
    rng = random.Random(seed)

    def grow(x, y, ang, length, thick):
        for k in range(int(length)):
            x += math.cos(ang); y -= math.sin(ang)
            for t in range(thick):
                cv.set(int(round(x)) + t, int(round(y)), rstep(ramp, 2.2 + k / length * 2.4 + bayer(int(x), int(y)) * 0.4))
            ang += rng.uniform(-0.12, 0.12)
        cv.set(int(round(x)), int(round(y)) - 1, ramp[-1])
        if length > 6:
            for d in (-0.5, 0.55):
                grow(x, y, ang + d, length * 0.62, max(1, thick - 1))
    grow(w / 2 - 1, h - 1, math.pi / 2, h * 0.45, 2)
    save(cv, sid)


def sea_fan():
    cv = Canvas(28, 32)
    ramp = ["aubergine", "violet", "magenta", "fuchsia", "lavender"]
    for y in range(2, 30):
        r = 12 * math.sin(min(1, (30 - y) / 26) * math.pi * 0.62)
        for x in range(int(14 - r), int(14 + r) + 1):
            if ((x + y) % 3 == 0 or (x - y) % 4 == 0) and hash2(x, y, 4) > 0.2:
                cv.set(x, y, rstep(ramp, 2.4 + (30 - y) / 30 * 1.8 + bayer(x, y) * 0.4))
    cv.vline(14, 18, 13, "aubergine"); cv.vline(13, 24, 7, "aubergine")
    save(cv, "aq_coral_fan")


def coral_table():
    cv = Canvas(38, 18)
    ramp = ["thicket", "emerald", "jade", "applegreen", "chartreuse", "mint"]
    cv.ellipse(19, 6, 18, 4.2, lambda x, y, dx, dy: rstep(ramp, 3.6 - dy * 1.6 + bayer(x, y) * 0.4))
    for x in range(2, 37, 3):
        cv.set(x, 6 + (x % 2), "chartreuse")
    for x in range(14, 25):
        for y in range(10, 18):
            if abs(x - 19) < 2 + (y - 10) // 3:
                cv.set(x, y, rstep(ramp, 1.6 + bayer(x, y) * 0.5))
    save(cv, "aq_coral_table")


def anemone():
    cv = Canvas(22, 16)
    cv.ellipse(11, 13, 7, 3, lambda x, y, dx, dy: rstep(["wine", "crimson", "fuchsia"], 1.6 - dy))
    for i in range(13):
        a = math.pi * (0.1 + i * 0.8 / 12)
        x, y = 11.0, 12.0
        for k in range(9):
            x += math.cos(a) * 0.95; y -= math.sin(a) * 0.95
            cv.set(int(round(x)), int(round(y)), "pinklight" if k > 5 else "neonpink" if k > 2 else "fuchsia")
    save(cv, "aq_anemone")


def rock(sid: str, w: int, h: int, seed: int, ramp=None, flecks=("olive", "mossmid"), density=6) -> None:
    """A lumpy boulder lit from above. `flecks` are encrusting growths scattered over its top."""
    ramp = ramp or ["coal", "soot", "graphite", "gunmetal", "slate", "pebble", "stone"]
    cv = Canvas(w, h)
    rng = random.Random(seed)
    blobs = [(rng.uniform(w * 0.2, w * 0.8), rng.uniform(h * 0.45, h * 0.8), rng.uniform(w * 0.18, w * 0.32),
              rng.uniform(h * 0.3, h * 0.5)) for _ in range(5)]
    for y in range(h):
        for x in range(w):
            best = 0.0
            for (bx, by, rx, ry) in blobs:
                d = 1 - (((x - bx) / rx) ** 2 + ((y - by) / ry) ** 2)
                best = max(best, d)
            if best > 0 and y < h:
                ny = y / h
                v = 4.6 - ny * 3.2 + best * 0.8 + (hash2(x // 3, y // 3, seed) - 0.5) * 1.1
                cv.set(x, y, rstep(ramp, v + bayer(x, y) * 0.4))
    for x in range(w):                                          # flat footing
        for y in range(h - 2, h):
            if cv.get(x, y - 3):
                cv.set(x, y, ramp[1])
    for _ in range(w // density):                                # algae and coralline flecks
        x, y = rng.randrange(w), rng.randrange(max(1, h // 2))
        if cv.get(x, y) and cv.get(x, y) != ramp[0]:
            c = rng.choice(flecks)
            cv.set(x, y, c)
            if rng.random() < 0.4 and cv.get(x + 1, y):
                cv.set(x + 1, y, c)
    outline(cv, lambda c: ramp[0], sides=("l", "r", "b"))
    save(cv, sid)


# ---------------------------------------------------------------------- octopus
RED = ["void", "oxblood", "maroon", "brickmid", "coral", "salmon", "peach"]
PALE = ["umber", "sepia", "caramel", "tan", "biscuit", "sand", "cream"]


def octo_mantle(sid: str, ramp: list[str], mottled: bool) -> None:
    """Upright mantle with the eye bulges at the arm crown: 34x30, arms attach along the bottom."""
    cv = Canvas(34, 30)
    cx = 17
    cv.ellipse(cx, 11, 11, 11, lambda x, y, dx, dy: rstep(ramp, 5.2 - (dy + 1) * 1.6 - max(0, dx) * 1.1
                                                            + bayer(x, y) * 0.4))
    cv.ellipse(cx, 22, 14, 7, lambda x, y, dx, dy: rstep(ramp, 4.0 - (dy + 1) * 1.2 - max(0, dx) * 0.9
                                                           + bayer(x, y) * 0.4))
    for ex in (cx - 8, cx + 8):                                  # eye bulges
        cv.ellipse(ex, 19, 4, 3.5, lambda x, y, dx, dy: rstep(ramp, 4.6 - (dy + 1) * 1.2 + bayer(x, y) * 0.3))
        cv.hline(ex - 2, 19, 5, "cream" if ramp is RED else "ivory")
        cv.hline(ex - 1, 19, 3, "void")                          # the slit pupil
        cv.set(ex - 2, 18, lighter(ramp[-2]))
    rng = random.Random(7 if mottled else 3)
    for _ in range(40 if mottled else 14):                       # skin texture / papillae
        x, y = rng.randrange(6, 29), rng.randrange(2, 27)
        if cv.get(x, y) and cv.get(x, y) not in ("void", "cream", "ivory"):
            cv.set(x, y, ramp[2] if mottled and rng.random() < 0.6 else lighter(cv.get(x, y)))
    if mottled:
        for _ in range(8):
            x, y = rng.randrange(8, 27), rng.randrange(3, 16)
            cv.ellipse(x, y, 1.5, 1.2, ramp[1])
    outline(cv, lambda c: ramp[1], sides=("l", "r", "b"))
    save(cv, sid)


def octo_swim(sid: str, ramp: list[str]) -> None:
    """Jetting pose: the mantle streamlined and pointing right (arms trail left, drawn in code)."""
    cv = Canvas(40, 22)
    cv.ellipse(24, 10, 14, 8, lambda x, y, dx, dy: rstep(ramp, 5.0 - (dy + 1) * 1.6 + bayer(x, y) * 0.4))
    cv.ellipse(10, 11, 7, 6, lambda x, y, dx, dy: rstep(ramp, 4.0 - (dy + 1) * 1.3 + bayer(x, y) * 0.4))
    cv.hline(9, 9, 4, "cream"); cv.hline(10, 9, 2, "void")
    cv.set(8, 8, lighter(ramp[-2]))
    outline(cv, lambda c: ramp[1], sides=("l", "r", "b"))
    save(cv, sid)


def octo_den() -> None:
    """A rock arch the octopus lives under: dark hollow in the middle."""
    w, h = 120, 64
    cv = Canvas(w, h)
    ramp = ["coal", "soot", "graphite", "gunmetal", "slate", "pebble", "stone", "stonelight"]
    rng = random.Random(41)
    for y in range(h):
        for x in range(w):
            arch_out = ((x - 60) / 58) ** 2 + ((y - 64) / 62) ** 2 <= 1
            hollow = ((x - 64) / 30) ** 2 + ((y - 64) / 34) ** 2 <= 1
            if arch_out and not hollow:
                v = 5.4 - y / h * 2.6 + (vnoise_like(x, y) - 0.5) * 1.8
                cv.set(x, y, rstep(ramp, v + bayer(x, y) * 0.4))
            elif hollow and arch_out:
                cv.set(x, y, "void" if ((x - 64) / 26) ** 2 + ((y - 64) / 30) ** 2 <= 1 else "coal")
    for _ in range(26):                                          # encrusting algae and barnacles
        x, y = rng.randrange(4, w - 4), rng.randrange(4, h // 2)
        if cv.get(x, y) and cv.get(x, y) not in ("void", "coal"):
            cv.set(x, y, rng.choice(["olive", "mossmid", "ivory", "coral"]))
    outline(cv, lambda c: "coal", sides=("l", "r"))
    save(cv, "aq_octo_den")


def vnoise_like(x, y):
    return (math.sin(x * 0.21 + math.sin(y * 0.17) * 2) + math.sin(y * 0.3 + x * 0.07) + 2) / 4


def octo_jar() -> None:
    cv = Canvas(20, 26)
    glass = ["harbor", "lagoon", "teal", "turquoise", "seafoam", "frost"]
    cv.rect(5, 0, 10, 4, "brass"); cv.hline(5, 0, 10, "gold"); cv.hline(5, 3, 10, "brassdark")
    for y in range(4, 25):
        r = 7 if y > 7 else 5 + (y - 4) // 2
        for x in range(10 - r, 10 + r):
            edge = x in (10 - r, 10 + r - 1)
            cv.set(x, y, "frost" if edge and x < 10 else rstep(glass, 3.0 - (x - 10) * 0.12 + bayer(x, y) * 0.5))
    for y in range(8, 22):
        cv.set(6, y, "white" if y % 3 else "frost")
    cv.hline(3, 25, 14, "harbor")
    save(cv, "aq_octo_jar")


def shell() -> None:
    cv = Canvas(12, 8)
    for i in range(6):
        a = math.pi * (0.1 + i * 0.16)
        cv.line(6, 7, int(round(6 + math.cos(a) * 6)), int(round(7 - math.sin(a) * 6)), "peach" if i % 2 else "linen")
    cv.hline(1, 7, 11, "sepia")
    save(cv, "aq_shell")


def starfish() -> None:
    cv = Canvas(13, 12)
    for i in range(5):
        a = math.radians(90 + i * 72)
        for k in range(6):
            x = int(round(6 + math.cos(a) * k)); y = int(round(6 - math.sin(a) * k))
            cv.set(x, y, "burntorange" if k < 4 else "apricot")
            if k < 3:
                cv.set(x + 1, y, "amber")
    cv.set(6, 6, "saffron")
    save(cv, "aq_starfish")


def generate() -> list[tuple[str, Canvas]]:
    OUT.clear()
    humpback("aq_humpback", 136, WHALE_BACK, WHALE_BELLY, 11, fin_len=46)
    humpback("aq_humpback_calf", 70, ["abyss", "storm", "slateblue", "gunsmoke", "coolgrey", "stone", "fog"],
             ["stone", "fog", "silver", "bone", "ivory", "white"], 12, fin_len=24)
    beluga(); whale_far(); sardine()
    shark("aq_great_white", 104, 13.0, GW_BACK, GW_BELLY, 21, dorsal=17, teeth=True)
    shark("aq_hammerhead", 76, 8.5, ["void", "umber", "sepia", "warmgrey", "khaki", "tan"],
          ["warmgrey", "fog", "bone", "linen", "ivory"], 22, dorsal=15, hammer=True)
    shark("aq_reef_shark", 56, 6.5, ["void", "graphite", "gunmetal", "pebble", "stone", "stonelight"],
          ["coolgrey", "fog", "silver", "white"], 23, dorsal=9, tips="void")
    reef_fish("aq_fish_tang", 13, 10, tang_blue)
    reef_fish("aq_fish_yellowtang", 12, 10, tang_yellow)
    reef_fish("aq_fish_clown", 10, 6, clownfish)
    reef_fish("aq_fish_chromis", 6, 4, chromis)
    reef_fish("aq_fish_angel", 12, 14, angelfish)
    reef_fish("aq_fish_butterfly", 11, 9, butterflyfish)
    reef_fish("aq_fish_wrasse", 10, 4, wrasse)
    reef_fish("aq_fish_grouper", 18, 10, grouper)
    coral_brain()
    coral_branch("aq_coral_staghorn", ["sienna", "cinnamon", "burntorange", "apricot", "peach"], 5)
    coral_branch("aq_coral_pink", ["wine", "crimson", "coral", "salmon", "peach"], 9, w=24, h=24)
    sea_fan(); coral_table(); anemone()
    rock("aq_rock_big", 88, 40, 1); rock("aq_rock_med", 48, 24, 2); rock("aq_rock_small", 24, 13, 3)
    deep = ["void", "black", "night", "denimdark", "storm", "slateblue", "denimmid"]
    for sid, w, h, seed in (("aq_rock_deep_big", 88, 40, 1), ("aq_rock_deep_med", 48, 24, 2), ("aq_rock_deep_small", 24, 13, 3)):
        rock(sid, w, h, seed, deep, flecks=("harbor", "coatlight"), density=9)
    live = ["coal", "roofdeep", "roofshadow", "roofmid", "mauve", "rooflight", "blush"]
    for sid, w, h, seed in (("aq_reef_rock_big", 88, 40, 4), ("aq_reef_rock_med", 48, 24, 5), ("aq_reef_rock_small", 24, 13, 6)):
        rock(sid, w, h, seed, live, flecks=("fuchsia", "pink", "lavender", "olive", "leafmid", "seafoam", "salmon"), density=2)
    octo_mantle("aq_octo_red", RED, False); octo_mantle("aq_octo_pale", PALE, True)
    octo_swim("aq_octo_swim_red", RED); octo_swim("aq_octo_swim_pale", PALE)
    octo_den(); octo_jar(); shell(); starfish()
    return list(OUT)


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/aquarium_sprites.png")
    sheet(items, out, scale=3, cols=4, bg=(20, 40, 70))
    print("wrote", len(items), "->", out)
