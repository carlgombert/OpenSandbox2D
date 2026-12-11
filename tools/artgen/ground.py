"""Ground material textures (seamless 32x32) for the baked ground painter.

Each material texture is written as content/tiles/mat_<name>.tile.json and is
referenced from content/data/ground.json. The painter samples them per pixel
(x mod size, y mod size), so they must tile seamlessly: all noise here is
periodic and all stamped features wrap.
"""
from __future__ import annotations

import math
import random

from pix import Canvas, RAMPS, bayer, hash2, rstep, tnoise, write_tile, darker, lighter

S = 32


def wrap_put(cv: Canvas, x: int, y: int, c: str) -> None:
    cv.set(x % cv.w, y % cv.h, c)


def wrap_get(cv: Canvas, x: int, y: int) -> str:
    return cv.px[y % cv.h][x % cv.w]


def base_noise(r: list[str], lo: float, hi: float, period: int, seed: int, size: int = S,
               octaves: int = 3, dither: float = 1.0) -> Canvas:
    """Seamless noise fill using ramp indices in [lo, hi]."""
    cv = Canvas(size, size)
    f = size / period
    for y in range(size):
        for x in range(size):
            n = tnoise(x / f, y / f, period, seed, octaves)
            v = lo + (hi - lo) * n
            fi = math.floor(v)
            idx = fi + (1 if bayer(x, y) < (v - fi) * dither else 0)
            cv.set(x, y, rstep(r, idx))
    return cv


# ---------------------------------------------------------------- vegetation
def grass(seed: int, lo: float, hi: float, blade_density: float, r=None, dry: float = 0.0) -> Canvas:
    r = r or RAMPS["grass"]
    cv = base_noise(r, lo, hi, 4, seed)
    rng = random.Random(seed)
    dryr = RAMPS["drygrass"]
    n = int(S * S * blade_density)
    for _ in range(n):
        x, y = rng.randrange(S), rng.randrange(S)
        h = rng.choice((2, 2, 3, 3, 4))
        base = wrap_get(cv, x, y + h)
        dark = darker(base, 1)
        lit = lighter(base, 1 + (rng.random() < 0.35))
        if dry and rng.random() < dry:
            lit = rstep(dryr, rng.choice((2, 3, 4)))
        lean = rng.choice((-1, 0, 0, 1))
        for i in range(h):
            xx = x + (lean if i < h // 2 else 0)
            c = lit if i == 0 else (dark if i == h - 1 else base)
            wrap_put(cv, xx, y + i, c)
        # tiny shadow pixel at the root, offset right (light from the left)
        wrap_put(cv, x + 1, y + h - 1, darker(base, 1))
    return cv


def tallgrass(seed: int) -> Canvas:
    r = RAMPS["grass"]
    cv = base_noise(r, 1.0, 3.0, 4, seed)
    rng = random.Random(seed)
    for _ in range(170):
        x, y = rng.randrange(S), rng.randrange(S)
        h = rng.choice((4, 5, 6, 7))
        lean = rng.choice((-1, 1))
        tip = rng.choice(("meadow", "leaflight", "reed", "drygrass", "hay"))
        for i in range(h):
            xx = x + (lean * (h - i) // 3)
            c = tip if i == 0 else ("lawn" if i < h // 2 else ("mossmid" if i < h - 1 else "hedge"))
            wrap_put(cv, xx, y + i, c)
    return cv


# ---------------------------------------------------------------- earth
def speckle(cv: Canvas, rng: random.Random, count: int, light: str, dark: str, big: float = 0.3) -> None:
    for _ in range(count):
        x, y = rng.randrange(S), rng.randrange(S)
        if rng.random() < big:
            wrap_put(cv, x, y, light)
            wrap_put(cv, x + 1, y, light)
            wrap_put(cv, x, y + 1, dark)
            wrap_put(cv, x + 1, y + 1, dark)
            wrap_put(cv, x + 2, y + 1, darker(dark, 1))
        else:
            wrap_put(cv, x, y, light)
            wrap_put(cv, x + 1, y + 1, dark)


def path(seed: int, lo=3.0, hi=5.2) -> Canvas:
    r = RAMPS["dust"]
    cv = base_noise(r, lo, hi, 4, seed, dither=0.8)
    rng = random.Random(seed)
    speckle(cv, rng, 26, "biscuit", "khaki", 0.25)
    speckle(cv, rng, 10, "sawdust", "tan", 0.4)
    # faint wheel-worn streaks
    for _ in range(3):
        x, y, ln = rng.randrange(S), rng.randrange(S), rng.randrange(4, 9)
        for i in range(ln):
            wrap_put(cv, x + i, y, "tan")
    return cv


def dirt(seed: int) -> Canvas:
    r = RAMPS["soil"]
    cv = base_noise(r, 2.2, 4.6, 4, seed)
    rng = random.Random(seed)
    for _ in range(18):  # clods
        x, y = rng.randrange(S), rng.randrange(S)
        wrap_put(cv, x, y, "soillight")
        wrap_put(cv, x + 1, y, "sepia")
        wrap_put(cv, x, y + 1, "soildark")
        wrap_put(cv, x + 1, y + 1, "peat")
    speckle(cv, rng, 14, "clay", "mud", 0.0)
    for _ in range(4):  # little dead-grass bits
        x, y = rng.randrange(S), rng.randrange(S)
        wrap_put(cv, x, y, "olive")
        wrap_put(cv, x + 1, y - 1, "reed")
    return cv


def mud(seed: int) -> Canvas:
    r = RAMPS["soil"]
    cv = base_noise(r, 0.6, 3.0, 4, seed)
    rng = random.Random(seed)
    for _ in range(7):  # wet sheen streaks
        x, y, ln = rng.randrange(S), rng.randrange(S), rng.randrange(3, 7)
        for i in range(ln):
            wrap_put(cv, x + i, y, "soil" if i in (0, ln - 1) else "clay")
            wrap_put(cv, x + i, y + 1, "peat")
    return cv


def sand(seed: int) -> Canvas:
    r = RAMPS["sand"]
    cv = Canvas(S, S)
    for y in range(S):
        for x in range(S):
            # wind ripples: periodic diagonal bands
            band = math.sin((x * 2 + y * 6) * math.pi / S * 2 + tnoise(x / 8, y / 8, 4, seed) * 3)
            n = tnoise(x / 8, y / 8, 4, seed + 3)
            v = 3.4 + n * 1.4 + (0.6 if band > 0.75 else (-0.6 if band < -0.85 else 0))
            fi = math.floor(v)
            cv.set(x, y, rstep(r, fi + (1 if bayer(x, y) < v - fi else 0)))
    rng = random.Random(seed)
    speckle(cv, rng, 8, "cream", "tan", 0.0)
    for _ in range(3):  # shell / pebble
        x, y = rng.randrange(S), rng.randrange(S)
        wrap_put(cv, x, y, "ivory")
        wrap_put(cv, x + 1, y, "bone")
        wrap_put(cv, x + 1, y + 1, "khaki")
    return cv


def gravel(seed: int, r=None, lo=2.0, hi=4.5) -> Canvas:
    r = r or RAMPS["concrete"]
    cv = base_noise(r, lo, hi, 6, seed, dither=0.6)
    rng = random.Random(seed)
    for _ in range(70):
        x, y = rng.randrange(S), rng.randrange(S)
        b = rng.uniform(lo + 0.5, hi + 1.0)
        wrap_put(cv, x, y, rstep(r, b + 1))
        wrap_put(cv, x + 1, y, rstep(r, b))
        wrap_put(cv, x, y + 1, rstep(r, b - 1))
        wrap_put(cv, x + 1, y + 1, rstep(r, b - 2))
    return cv


# ---------------------------------------------------------------- paving
def cobble(seed: int, r=None) -> Canvas:
    """Small rounded setts in offset courses; soft per-stone shading, dark joints."""
    r = r or RAMPS["coolconcrete"]
    cv = Canvas(S, S, "slate")
    rng = random.Random(seed)
    rows = [0, 6, 13, 19, 26, 32]
    for ri in range(5):
        y0, h = rows[ri], rows[ri + 1] - rows[ri] - 1
        widths = [7, 6, 7, 6, 6]
        rng.shuffle(widths)
        x0 = (ri * 3) % 7
        for w0 in widths:
            w = w0 - 1
            tone = rng.uniform(3.1, 4.3)
            for yy in range(h):
                for xx in range(w):
                    if (xx in (0, w - 1)) and (yy in (0, h - 1)):
                        continue
                    t = tone
                    if yy == 0 or (xx == 0 and yy < h - 1):
                        t += 0.9
                    elif yy == h - 1:
                        t -= 1.0
                    t += (hash2(x0 + xx, y0 + yy, seed) - 0.5) * 0.6
                    wrap_put(cv, x0 + xx, y0 + yy, rstep(r, t))
            x0 += w0
    return cv


def slabs(seed: int, slab: int, r: list[str], lo: float, hi: float, seam: str, cracks: int = 2,
          stains: int = 2, seam_light: str | None = None) -> Canvas:
    cv = base_noise(r, lo, hi, 4, seed, dither=0.45)
    rng = random.Random(seed)
    # per-slab tone offset so the grid reads
    for sy in range(0, S, slab):
        for sx in range(0, S, slab):
            d = rng.choice((-1, 0, 0, 0, 1))
            if d:
                for y in range(sy, sy + slab):
                    for x in range(sx, sx + slab):
                        if bayer(x, y) < 0.25:
                            c = cv.get(x, y)
                            cv.set(x, y, lighter(c) if d > 0 else darker(c))
    for k in range(0, S, slab):
        for i in range(S):
            cv.set(k + slab - 1, i, seam)  # vertical seam (right edge)
            cv.set(i, k + slab - 1, seam)  # horizontal seam (bottom edge)
            if seam_light:
                cv.set(k, i, seam_light) if bayer(k, i) < 0.5 else None
                cv.set(i, k, seam_light) if bayer(i, k) < 0.5 else None
    for _ in range(cracks):
        x, y = rng.randrange(S), rng.randrange(S)
        for i in range(rng.randrange(4, 10)):
            wrap_put(cv, x, y, darker(wrap_get(cv, x, y), 2))
            x += rng.choice((1, 1, 0))
            y += rng.choice((1, 0, -1))
    for _ in range(stains):
        cx, cy, rr = rng.randrange(S), rng.randrange(S), rng.uniform(2, 4)
        for y in range(-5, 6):
            for x in range(-5, 6):
                if x * x + y * y <= rr * rr and bayer(cx + x, cy + y) < 0.6:
                    wrap_put(cv, cx + x, cy + y, darker(wrap_get(cv, cx + x, cy + y), 1))
    return cv



def granite_setts(seed: int) -> Canvas:
    """Granite setts (brusschatka): small squarish stones in offset courses, calm mid-grey with a
    few warm-grey stones, thin dark joints, a soft lit edge. Quiet enough to pave a whole square."""
    grey = ["graphite", "gunsmoke", "slate", "stone", "coolgrey", "fog"]
    warm = ["cinder", "ashtray", "warmgrey", "mortardark", "grout", "putty"]
    cv = Canvas(S, S, "graphite")
    rng = random.Random(seed)
    heights = [4, 4, 4, 4, 4, 4, 4, 4]
    y0 = 0
    for ri, h in enumerate(heights):
        widths = [4, 4, 4, 4, 4, 4, 4, 4]
        x0 = (ri % 2) * 2
        for w0 in widths:
            ramp = warm if rng.random() < 0.14 else grey
            tone = rng.uniform(2.0, 2.9)
            w, hh = w0 - 1, h - 1
            for yy in range(hh):
                for xx in range(w):
                    t = tone + (0.6 if yy == 0 else 0) - (0.5 if yy == hh - 1 and xx == w - 1 else 0)
                    t += (hash2(x0 + xx, y0 + yy, seed) - 0.5) * 0.5
                    wrap_put(cv, x0 + xx, y0 + yy, rstep(ramp, t))
            if rng.random() < 0.08:
                wrap_put(cv, x0 + 1, y0, "silver")
            x0 += w0
        y0 += h
    return cv


def marble_floor(seed: int) -> Canvas:
    """Polished 16 px marble slabs: cream and dove-grey checker, soft veins, thin grout, sheen."""
    cream = ["putty", "stucco", "linen", "bone", "ivory", "white"]
    dove = ["gunsmoke", "stone", "coolgrey", "fog", "mist", "silver"]
    cv = Canvas(S, S)
    for y in range(S):
        for x in range(S):
            on = ((x // 16) + (y // 16)) % 2 == 0
            r = cream if on else dove
            n = tnoise(x / 6, y / 6, 32 // 6 + 1, seed + (0 if on else 9))
            v = 3.2 + (n - 0.5) * 1.4
            # diagonal veins
            vein = abs(((x * 0.7 + y * 1.3 + n * 9) % 13) - 6.5)
            if vein < 0.6:
                v -= 1.6
            elif vein < 1.2:
                v -= 0.7
            # sheen: a soft diagonal band across each slab
            if (x % 16 + y % 16) in (7, 8, 9) and bayer(x, y) < 0.5:
                v += 1.0
            c = rstep(r, v)
            if x % 16 == 15 or y % 16 == 15:
                c = "ash" if on else "gunsmoke"
            elif x % 16 == 0 or y % 16 == 0:
                c = rstep(r, 4.6)
            cv.set(x, y, c)
    return cv

def asphalt(seed: int, patches: bool) -> Canvas:
    r = RAMPS["asphalt"]
    cv = base_noise(r, 2.4, 4.0, 4, seed)
    rng = random.Random(seed)
    for _ in range(60):
        x, y = rng.randrange(S), rng.randrange(S)
        wrap_put(cv, x, y, rng.choice(("pebble", "gunmetal", "soot")))
    if patches:
        x0, y0, w, h = rng.randrange(S), rng.randrange(S), rng.randrange(8, 14), rng.randrange(6, 10)
        for y in range(h):
            for x in range(w):
                c = "graphite" if (x in (0, w - 1) or y in (0, h - 1)) else ("charcoal" if bayer(x, y) < 0.3 else "asphalt")
                wrap_put(cv, x0 + x, y0 + y, c)
        x, y = rng.randrange(S), rng.randrange(S)
        for i in range(12):
            wrap_put(cv, x, y, "coal")
            x += 1
            y += rng.choice((0, 0, 1, -1))
    return cv


# ---------------------------------------------------------------- water
def water(seed: int) -> Canvas:
    r = RAMPS["water"]
    cv = base_noise(r, 2.0, 3.6, 4, seed, dither=0.7)
    rng = random.Random(seed)
    for _ in range(9):  # ripple highlights: short horizontal dashes with a dark trough under
        x, y, ln = rng.randrange(S), rng.randrange(S), rng.randrange(2, 6)
        for i in range(ln):
            wrap_put(cv, x + i, y, "skymid" if 0 < i < ln - 1 else "river")
            wrap_put(cv, x + i, y + 1, "harbor")
    for _ in range(3):
        x, y = rng.randrange(S), rng.randrange(S)
        wrap_put(cv, x, y, "waterlight")
    return cv


# ---------------------------------------------------------------- wood / floors
def planks(seed: int, ph: int, r: list[str], lo: float, hi: float, horizontal: bool = True,
           nails: bool = True) -> Canvas:
    cv = Canvas(S, S)
    rng = random.Random(seed)
    for row in range(0, S, ph):
        tone = rng.uniform(lo, hi)
        joint = rng.randrange(S)
        for k in range(ph):
            for i in range(S):
                grain = math.sin((i + row * 7) * 0.7 + seed) * 0.35 + (hash2(i // 3, row, seed) - 0.5) * 0.8
                t = tone + grain
                if k == 0:
                    t += 1.0
                if k == ph - 1:
                    c = rstep(r, 1)
                else:
                    c = rstep(r, t)
                x, y = (i, row + k) if horizontal else (row + k, i)
                cv.set(x, y, c)
            # butt joint
            x, y = (joint, row + k) if horizontal else (row + k, joint)
            if k < ph - 1:
                cv.set(x, y, rstep(r, 1))
        if nails:
            for jx in (joint + 1, joint - 2):
                x, y = (jx % S, row + 1) if horizontal else (row + 1, jx % S)
                cv.set(x, y, rstep(r, 0))
    return cv


def parquet(seed: int) -> Canvas:
    """Herringbone-ish blocks: alternating 8x4 / 4x8 staves."""
    r = RAMPS["wood"]
    cv = Canvas(S, S)
    rng = random.Random(seed)
    for by in range(0, S, 8):
        for bx in range(0, S, 8):
            horiz = ((bx // 8) + (by // 8)) % 2 == 0
            for k in range(2):
                tone = rng.uniform(3.8, 4.9)
                for a in range(8):
                    for b in range(4):
                        x, y = (bx + a, by + k * 4 + b) if horiz else (bx + k * 4 + b, by + a)
                        t = tone + (hash2(x, y // 2 if horiz else y, seed) - 0.5) * 0.45
                        edge = (b == 3)
                        cv.set(x, y, rstep(r, 3 if edge else t))
    return cv


def linoleum(seed: int) -> Canvas:
    """Worn Soviet lino: warm beige field with a faint printed lattice."""
    r = ["sepia", "clay", "claydull", "tan", "biscuit", "sawdust"]
    cv = base_noise(r, 2.8, 3.3, 8, seed, dither=0.3)
    for y in range(S):
        for x in range(S):
            dx, dy = abs((x % 16) - 8), abs((y % 16) - 8)
            if dx + dy == 8 and bayer(x, y) < 0.7:
                cv.set(x, y, "claydull")
            elif dx + dy <= 1:
                cv.set(x, y, "clay")
    return cv


def tiles_checker(seed: int, a: str, b: str, grout: str, t: int = 8) -> Canvas:
    cv = Canvas(S, S)
    for y in range(S):
        for x in range(S):
            on = ((x // t) + (y // t)) % 2 == 0
            c = a if on else b
            if x % t == t - 1 or y % t == t - 1:
                c = grout
            elif (x % t == 0 or y % t == 0) and on:
                c = lighter(a)
            cv.set(x, y, c)
    rng = random.Random(seed)
    for _ in range(3):
        x, y = rng.randrange(S), rng.randrange(S)
        cv.set(x, y, darker(cv.get(x, y)))
    return cv


def carpet(seed: int) -> Canvas:
    """Red 'kovyor' field: lozenge medallions on wine ground."""
    cv = Canvas(S, S)
    for y in range(S):
        for x in range(S):
            dx, dy = abs((x % 16) - 8), abs((y % 16) - 8)
            d = dx + dy
            c = "wine"
            if d <= 2:
                c = "gold"
            elif d == 3:
                c = "oxblood"
            elif d in (5, 6):
                c = "crimson"
            elif d == 8:
                c = "navy" if (x + y) % 2 == 0 else "burgundy"
            if c == "wine" and bayer(x, y) < 0.2:
                c = "burgundy"
            cv.set(x, y, c)
    return cv


def carpet_sea(seed: int) -> Canvas:
    """Deep-navy aquarium carpet: a quiet running-wave pattern in teal, flecked like deep water."""
    cv = Canvas(S, S)
    for y in range(S):
        for x in range(S):
            k = x % 16
            wy = (y % 16) - (0 if k < 4 else 1 if k < 6 else 2 if k < 10 else 1 if k < 12 else 0)
            c = "navy"
            if wy == 4:
                c = "teal" if (x + y) % 2 else "harbor"
            elif wy == 5:
                c = "deepwater"
            elif bayer(x, y) < 0.14:
                c = "indigo"
            cv.set(x, y, c)
    return cv


def polished_concrete(seed: int) -> Canvas:
    """Ground and sealed concrete (the Chipotle floor): pale cool grey, saw cuts every two tiles, a faint sheen."""
    cv = slabs(seed, 32, RAMPS["coolconcrete"], 4.5, 5.2, "stone", cracks=0, stains=1, seam_light="silver")
    rng = random.Random(seed)
    for _ in range(6):                                    # aggregate flecks the grinder opened up
        x, y = rng.randrange(1, S - 1), rng.randrange(1, S - 1)
        cv.set(x, y, rng.choice(["gunsmoke", "stone", "mist"]))
    for i in range(10):                                   # a diagonal sheen from the bulbs
        x, y = (seed * 7 + i * 3) % S, (i * 3 + 5) % S
        if 0 < x < S - 1 and 0 < y < S - 1:
            cv.set(x, y, lighter(cv.get(x, y)))
    return cv


def factory_floor(seed: int) -> Canvas:
    """Poured shop-floor concrete: calm grey-green slabs, expansion joints, faint oil."""
    r = ["graphite", "steeldark", "gunsmoke", "lead", "iron", "stone", "coolgrey"]
    cv = slabs(seed, 32, r, 3.7, 4.3, "steeldark", cracks=1, stains=0, seam_light="stone")
    rng = random.Random(seed)
    cx, cy, rr = rng.randrange(S), rng.randrange(S), rng.uniform(3.0, 4.5)
    for y in range(-6, 7):
        for x in range(-6, 7):
            d = (x * x + y * y) / (rr * rr)
            if d <= 1 and bayer(cx + x, cy + y) < (0.9 - d):
                wrap_put(cv, cx + x, cy + y, "lead")
    return cv


def hazard(seed: int) -> Canvas:
    cv = Canvas(S, S)
    for y in range(S):
        for x in range(S):
            band = ((x + y) // 6) % 2 == 0
            c = "mustard" if band else "soot"
            if band and bayer(x, y) < 0.18:
                c = "golddark"
            if not band and bayer(x, y) < 0.12:
                c = "graphite"
            cv.set(x, y, c)
    return cv


# ---------------------------------------------------------------- interior wall faces (32 x 48)
def wall_face(style: str, seed: int) -> Canvas:
    W, H = 32, 48
    cv = Canvas(W, H)
    rng = random.Random(seed)
    if style == "plaster":
        # Soviet two-tone: pale upper, sage lower dado, dark stripe, wood skirting
        upper = ["linen", "plaster", "limewash"]
        lower = ["slategreen", "oxidized", "sage", "lichen"]
        for y in range(H):
            for x in range(W):
                if y < 2:
                    c = "stucco" if y == 0 else "limewash"
                elif y < 24:
                    n = tnoise(x / 8, y / 8, 4, seed)
                    c = rstep(upper, 1 + (n - 0.5) * 1.6 + (0.4 if bayer(x, y) < 0.3 else 0))
                elif y == 24:
                    c = "jade"
                elif y == 25:
                    c = "slategreen"
                elif y < 44:
                    n = tnoise(x / 8, y / 8, 4, seed + 1)
                    c = rstep(lower, 2 + (n - 0.5) * 1.8)
                    if y == 26:
                        c = "lichen"
                elif y == 44:
                    c = "woodlight"
                elif y < 47:
                    c = "wood"
                else:
                    c = "bark"
                cv.set(x, y, c)
        for _ in range(3):  # scuffs on the dado
            x, y = rng.randrange(W), rng.randrange(30, 43)
            cv.set(x, y, "oxidized")
            cv.set(x + 1, y, "oxidized")
    elif style == "tile":
        for y in range(H):
            for x in range(W):
                if y >= 44:
                    c = "graphite" if y == 47 else ("gunsmoke" if y == 44 else "lead")
                elif y >= 26:
                    on = (x % 8 != 7) and ((y - 26) % 6 != 5)
                    c = ("periwinkle" if (x // 8 + (y - 26) // 6) % 2 else "slateblue") if on else "storm"
                    if on and ((y - 26) % 6 == 0):
                        c = "horizon" if c == "periwinkle" else "periwinkle"
                elif y < 2:
                    c = "fog" if y == 0 else "silver"
                else:
                    on = (x % 8 != 7) and ((y - 2) % 8 != 7)
                    c = ("bone" if bayer(x, y) < 0.8 else "linen") if on else "mist"
                    if on and ((y - 2) % 8 == 0 or x % 8 == 0):
                        c = "ivory"
                cv.set(x, y, c)
    elif style == "brick":
        r = RAMPS["brick"]
        for y in range(H):
            for x in range(W):
                if y >= 45:
                    c = "graphite" if y == 47 else "cinder"
                else:
                    row = y // 4
                    off = 4 if row % 2 else 0
                    mortar = (y % 4 == 3) or ((x + off) % 8 == 7)
                    if mortar:
                        c = "mortardark" if y % 4 == 3 else "grout"
                    else:
                        tone = 3 + (hash2((x + off) // 8, row, seed) - 0.5) * 2.2
                        if y % 4 == 0:
                            tone += 1
                        c = rstep(r, tone)
                cv.set(x, y, c)
        # soot gradient near the top (old factory)
        for y in range(0, 10):
            for x in range(W):
                if bayer(x, y) < (10 - y) / 14:
                    cv.set(x, y, darker(cv.get(x, y), 1))
    elif style == "wood":
        r = RAMPS["darkwood"]
        for y in range(H):
            for x in range(W):
                if y < 2:
                    c = "woodmid" if y == 0 else "wood"
                elif y >= 44:
                    c = "soot" if y == 47 else ("bark" if y > 44 else "barkmid")
                elif y in (20, 21):
                    c = "woodlight" if y == 20 else "sepia"
                else:
                    board = x // 6
                    tone = 3.2 + (hash2(board, 0, seed) - 0.5) * 1.6 + math.sin(y * 0.6 + board) * 0.3
                    c = rstep(r, tone)
                    if x % 6 == 5:
                        c = "trunkshadow"
                    elif x % 6 == 0:
                        c = rstep(r, tone + 1)
                cv.set(x, y, c)
    elif style == "panel":
        # factory: green painted lower, grey concrete upper, pipe line
        for y in range(H):
            for x in range(W):
                if y < 26:
                    n = tnoise(x / 8, y / 8, 4, seed)
                    c = rstep(RAMPS["coolconcrete"], 3 + (n - 0.5) * 2)
                    if y % 16 == 15 or x % 32 == 31:
                        c = "gunsmoke"
                elif y == 26:
                    c = "steeldark"
                elif y < 45:
                    n = tnoise(x / 8, y / 8, 4, seed + 4)
                    c = rstep(["thicket", "slategreen", "oxidized", "verdigris", "sage"], 2 + (n - 0.5) * 1.6)
                    if y == 27:
                        c = "verdigris"
                else:
                    c = "soot" if y == 47 else "graphite"
                cv.set(x, y, c)
    elif style == "wallpaper":
        for y in range(H):
            for x in range(W):
                if y < 2:
                    c = "stucco" if y == 0 else "plaster"
                elif y >= 44:
                    c = "bark" if y == 47 else ("woodlight" if y == 44 else "wood")
                else:
                    c = "biscuit"
                    if x % 8 == 0:
                        c = "tan"
                    fx, fy = x % 16, (y + (8 if (x // 16) % 2 else 0)) % 16
                    if (fx, fy) in ((8, 6), (8, 10), (6, 8), (10, 8)):
                        c = "maroon"
                    if (fx, fy) == (8, 8):
                        c = "gold"
                    if (fx, fy) in ((7, 7), (9, 9), (7, 9), (9, 7)):
                        c = "sage"
                cv.set(x, y, c)
    elif style == "marble":
        # grand hall: cream marble panels in gilt frames above a dark green marble dado
        cream = ["putty", "stucco", "linen", "bone", "ivory"]
        green = ["void", "pinedark", "thicket", "slategreen", "oxidized", "verdigris"]
        for y in range(H):
            for x in range(W):
                if y < 2:
                    c = "gold" if y == 0 else "golddark"
                elif y < 27:
                    n = tnoise(x / 7, y / 7, 5, seed)
                    v = 2.6 + (n - 0.5) * 1.5
                    vein = abs(((x * 1.1 + y * 0.6 + n * 8) % 11) - 5.5)
                    if vein < 0.6:
                        v -= 1.3
                    c = rstep(cream, v)
                    px, py = x % 16, y - 2
                    if px in (2, 13) and 3 <= py <= 22 or py in (3, 22) and 2 <= px <= 13:
                        c = "brass" if (px == 2 or py == 3) else "brassdark"
                elif y == 27:
                    c = "gold"
                elif y == 28:
                    c = "brassdark"
                elif y < 44:
                    n = tnoise(x / 6, y / 6, 6, seed + 3)
                    v = 2.4 + (n - 0.5) * 1.8
                    vein = abs(((x * 0.9 - y * 1.2 + n * 10) % 9) - 4.5)
                    if vein < 0.5:
                        v += 1.6
                    c = rstep(green, v)
                    if x % 16 == 15:
                        c = "void"
                elif y == 44:
                    c = "gold"
                else:
                    c = "void" if y == 47 else "soot"
                cv.set(x, y, c)
    elif style == "tin":
        # corrugated galvanised steel: vertical ribs every 6 px, a rail at the top, a scuffed kick plate
        for y in range(H):
            for x in range(W):
                rib = x % 6
                if y < 2:
                    c = "graphite" if y == 0 else "steeldark"
                elif y == 2:
                    c = "lead"
                elif y < 42:
                    v = 3.2 + {0: 1.3, 1: 0.8, 2: 0.0, 3: -0.4, 4: -0.9, 5: 0.2}[rib] - (y / 42.0) * 0.5
                    v += (hash2(x // 6, y // 7, seed) - 0.5) * 0.35 + (bayer(x, y) - 0.5) * 0.3
                    c = rstep(RAMPS["tin"], v)
                elif y == 42:
                    c = "chrome"
                elif y < 46:
                    c = "steel" if (x + y) % 9 else "lead"
                elif y == 46:
                    c = "irondark"
                else:
                    c = "graphite"
                cv.set(x, y, c)
    elif style == "como":
        # Como Tap signature cool slate-blue-grey painted plaster wall with warm golden-oak baseboard
        wall_r = ["storm", "slateblue", "coolgrey", "stone", "mist", "fog"]
        for y in range(H):
            for x in range(W):
                if y < 2:
                    c = "graphite" if y == 0 else "steeldark"
                elif y == 2:
                    c = "storm"
                elif y < 42:
                    n = tnoise(x / 8, y / 8, 4, seed)
                    # subtle top-down light falloff and matte roller texture
                    v = 2.6 + (n - 0.5) * 1.15 - (y / 42.0) * 0.45 + (0.25 if bayer(x, y) < 0.35 else 0)
                    c = rstep(wall_r, v)
                elif y == 42:
                    # warm golden-oak baseboard top highlight
                    c = "plank"
                elif y == 43:
                    c = "woodlight"
                elif y < 46:
                    n = hash2(x // 6, y, seed + 5)
                    c = "woodmid" if n > 0.35 else "wood"
                elif y == 46:
                    c = "barkmid"
                else:
                    c = "bark"
                cv.set(x, y, c)
    return cv


def rail_overlay() -> Canvas:
    """Transparent 16x16 horizontal track: sleepers + two steel rails."""
    cv = Canvas(16, 16)
    for x in range(16):
        # sleepers every 4 px (2 px wide), slightly irregular colour
        if x % 4 in (0, 1):
            c = "barkmid" if x % 8 < 4 else "sepia"
            for y in range(2, 14):
                cv.set(x, y, c if y not in (2, 13) else "bark")
            cv.set(x, 2, "barklight") if x % 4 == 0 else None
        for ry in (4, 10):
            cv.set(x, ry - 1, "steelight")
            cv.set(x, ry, "steel")
            cv.set(x, ry + 1, "irondark")
            if x % 4 in (0, 1):
                cv.set(x, ry + 2, "trunkshadow")
    return cv


def generate() -> list[tuple[str, Canvas]]:
    mats: dict[str, Canvas] = {
        "grass_a": grass(11, 2.6, 4.2, 0.10, dry=0.05),
        "grass_b": grass(12, 1.8, 3.4, 0.14),
        "grass_c": grass(13, 2.0, 3.8, 0.08, r=["weed", "olive", "mossmid", "reed", "lichen", "drygrass", "khaki"], dry=0.35),
        "tallgrass_a": tallgrass(14),
        "path_a": path(21),
        "path_b": path(22, 2.6, 4.6),
        "dirt_a": dirt(31),
        "dirt_b": dirt(32),
        "mud_a": mud(41),
        "sand_a": sand(51),
        "sand_b": sand(52),
        "gravel_a": gravel(61, RAMPS["warmconcrete"], 2.8, 3.9),
        "ballast_a": gravel(62, ["peat", "umber", "sepia", "ashtray", "warmgrey", "grout", "putty"], 1.5, 4.0),
        "cobble_a": cobble(71),
        "cobble_b": cobble(72, RAMPS["warmconcrete"]),
        "plaza_a": slabs(81, 32, RAMPS["warmconcrete"], 4.0, 5.0, "mortardark", cracks=2, stains=2, seam_light="stucco"),
        "plaza_b": slabs(82, 32, RAMPS["warmconcrete"], 3.7, 4.7, "mortardark", cracks=3, stains=3, seam_light="stucco"),
        "sidewalk_a": slabs(91, 16, RAMPS["concrete"], 4.0, 5.0, "pavement", cracks=1, stains=1, seam_light="fog"),
        "sidewalk_b": slabs(92, 16, RAMPS["concrete"], 3.7, 4.7, "pavement", cracks=3, stains=2, seam_light="fog"),
        "asphalt_a": asphalt(101, False),
        "asphalt_b": asphalt(102, True),
        "platform_a": slabs(111, 16, RAMPS["concrete"], 4.3, 5.2, "concrete", cracks=1, stains=1, seam_light="silver"),
        "water_a": water(121),
        "water_b": water(122),
        "dock_a": planks(131, 4, RAMPS["wood"], 2.6, 4.2),
        "woodfloor_a": planks(141, 4, RAMPS["wood"], 3.9, 5.0, nails=False),
        "parquet_a": parquet(151),
        "linoleum_a": linoleum(161),
        "tilefloor_a": tiles_checker(171, "bone", "linen", "mist"),
        "carpet_a": carpet(181),
        "carpet_sea_a": carpet_sea(185),
        "factory_a": factory_floor(191),
        "factory_b": factory_floor(192),
        "hazard_a": hazard(201),
        "foundation_a": slabs(211, 32, RAMPS["concrete"], 1.2, 2.4, "graphite", cracks=0, stains=0),
        "granite_a": granite_setts(221),
        "granite_b": granite_setts(222),
        "marble_a": marble_floor(231),
        "polished_a": polished_concrete(241),
        "polished_b": polished_concrete(242),
        "quarry_a": tiles_checker(251, "brick", "brickmid", "brickdark"),
    }
    out = []
    for k, cv in mats.items():
        write_tile(cv, f"mat_{k}")
        out.append((k, cv))
    for style in ("plaster", "tile", "brick", "wood", "panel", "wallpaper", "marble", "como", "tin"):
        cv = wall_face(style, 300 + len(style))
        # wall faces are 32x48 -> store as 48x48 tiles padded? keep non-square as sprite instead
        from pix import write_sprite
        write_sprite(cv, f"wallface_{style}")
        out.append((f"wall_{style}", cv))
    rail = rail_overlay()
    write_tile(rail, "rail")
    out.append(("rail", rail))
    return out


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    # tile 2x2 for a seam check
    tiled = []
    for name, cv in items:
        t = Canvas(cv.w * 2, cv.h * 2)
        t.blit(cv, 0, 0); t.blit(cv, cv.w, 0); t.blit(cv, 0, cv.h); t.blit(cv, cv.w, cv.h)
        tiled.append((name, t))
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/ground.png")
    sheet(tiled, out, scale=3, cols=7)
    print("wrote", len(items), "materials ->", out)
