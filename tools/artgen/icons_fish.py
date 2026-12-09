"""Catch icons (16x16): fish lie on the diagonal, head to the upper right, like a
trophy held up to the light. A parametric body (profile, fins, back-to-belly
ramp, glint, gill, eye) gives each species its silhouette; patterns are drawn
on top. Junk (boot, seaweed) is hand-placed. Used by icons.py.
"""
from __future__ import annotations

import math
import random
from dataclasses import dataclass, field

from pix import Canvas, darker

S = 16


@dataclass
class Fish:
    ramp: list[str]                 # back (dark) -> belly (light)
    fin: str
    width: float = 2.6              # body half-thickness in px
    tail: float = 0.2               # fraction of length that is tail fin
    spread: float = 2.6             # tail fork half-width
    head: float = 0.85              # profile skew: <1 blunt head, >1 pointy
    start: tuple[float, float] = (2.0, 14.0)
    end: tuple[float, float] = (14.2, 1.8)
    dorsal: tuple[float, float, float] = (0.42, 0.68, 1.6)   # from u, to u, height
    belly_fin: bool = True
    eye: str = "soot"
    glint: str = "chrome"
    extra: dict = field(default_factory=dict)


def _frame(f: Fish):
    tx, ty = f.start
    hx, hy = f.end
    ax, ay = hx - tx, hy - ty
    ln = math.hypot(ax, ay)
    ax, ay = ax / ln, ay / ln
    nx, ny = ay, -ax            # perpendicular pointing up-left (the back)
    if nx > 0:
        nx, ny = -nx, -ny
    return tx, ty, ax, ay, nx, ny, ln


def _half(f: Fish, u: float) -> float:
    if u <= f.tail or u > 1.0:
        return 0.0
    t = (u - f.tail) / (1.0 - f.tail)
    t = t ** f.head
    return f.width * 2.0 * math.sqrt(max(0.0, t * (1.0 - t)))


def fish_icon(f: Fish, pattern=None) -> Canvas:
    cv = Canvas(S, S)
    tx, ty, ax, ay, nx, ny, ln = _frame(f)
    rng = random.Random(len(f.ramp) * 31 + int(f.width * 10))
    r = f.ramp
    for y in range(S):
        for x in range(S):
            px, py = x + 0.5 - tx, y + 0.5 - ty
            u = (px * ax + py * ay) / ln
            v = px * nx + py * ny
            w = _half(f, u)
            if w > 0.35 and abs(v) <= w:
                s = v / w                               # +1 back, -1 belly
                i = (1.0 - s) / 2.0 * (len(r) - 1)
                c = r[max(0, min(len(r) - 1, int(round(i))))]
                if 0.3 < s < 0.62 and 0.42 < u < 0.86:
                    c = r[min(len(r) - 1, int(round(i)) + 2)]      # wet sheen on the upper flank
                if pattern:
                    c = pattern(u, s, x, y, c, rng) or c
                cv.set(x, y, c)
            elif u <= f.tail + 0.06 and u >= -0.02:
                k = 1.0 - max(0.0, u) / (f.tail + 0.06)
                notch = u < f.tail * 0.5 and abs(v) < 0.3 + f.spread * k * 0.45
                if abs(v) <= 0.5 + f.spread * k and not notch:
                    cv.set(x, y, f.fin if abs(v) > 0.8 * f.spread * k else darker(f.fin, 1))
            else:
                d0, d1, dh = f.dorsal
                wb = _half(f, u)
                if d0 <= u <= d1 and wb > 0 and wb < v <= wb + dh * math.sin(math.pi * (u - d0) / (d1 - d0)):
                    cv.set(x, y, f.fin)
                elif f.belly_fin and 0.5 <= u <= 0.62 and wb > 0 and -wb - 1.2 <= v < -wb:
                    cv.set(x, y, f.fin)
    # gill arc and eye
    _mark(cv, f, 0.79, 0.0, lambda c: darker(c, 1), span=0.55)
    ex, ey = _point(f, 0.88, 0.25 * f.width)
    cv.set(ex, ey, f.eye)
    gx, gy = _point(f, 0.62, 0.5 * f.width)
    if cv.get(gx, gy) is not None:
        cv.set(gx, gy, f.glint)
    return cv


def _point(f: Fish, u: float, v: float) -> tuple[int, int]:
    tx, ty, ax, ay, nx, ny, ln = _frame(f)
    return int(tx + ax * u * ln + nx * v), int(ty + ay * u * ln + ny * v)


def _mark(cv: Canvas, f: Fish, u: float, v0: float, fn, span: float = 0.6) -> None:
    w = _half(f, u)
    steps = int(w * 2 * span) + 1
    for k in range(-steps, steps + 1):
        x, y = _point(f, u, v0 + k * 0.5)
        c = cv.get(x, y)
        if c is not None:
            cv.set(x, y, fn(c))


# ---------------------------------------------------------------- species
SILVER = ["steeldark", "lead", "tin", "tinlight", "silver", "chrome"]


def sprat() -> Canvas:
    f = Fish(["steeldark", "lead", "tin", "tinlight", "silver"], fin="tin", width=1.8, tail=0.22, spread=1.6,
             start=(3.5, 12.5), end=(12.8, 3.2), dorsal=(0.45, 0.62, 1.0), belly_fin=False)
    return fish_icon(f)


def herring() -> Canvas:
    f = Fish(["navy", "harbor", "lagoon", "tin", "tinlight", "silver", "chrome"], fin="lead", width=2.3,
             tail=0.19, spread=2.0, dorsal=(0.44, 0.6, 1.3))
    return fish_icon(f)


def flounder() -> Canvas:
    f = Fish(["umber", "sepia", "khaki", "tan", "biscuit"], fin="sepia", width=4.6, tail=0.16, spread=2.2,
             head=0.95, start=(2.0, 13.5), end=(13.6, 2.2), dorsal=(0.2, 0.9, 1.2), belly_fin=False)

    def spots(u, s, x, y, c, rng):
        if s > -0.5 and rng.random() < 0.16:
            return "biscuit" if rng.random() < 0.5 else "umber"
        return None
    return fish_icon(f, spots)


def mullet() -> Canvas:
    f = Fish(["graphite", "gunsmoke", "stone", "coolgrey", "fog", "silver"], fin="gunsmoke", width=2.5,
             tail=0.19, spread=2.1, head=0.75)

    def lines(u, s, x, y, c, rng):
        if 0.1 < s < 0.7 and (x - y) % 3 == 0 and u > 0.3:
            return "gunsmoke"
        return None
    return fish_icon(f, lines)


def mackerel() -> Canvas:
    f = Fish(["abyss", "slategreen", "verdigris", "tinlight", "silver", "chrome"], fin="navy", width=2.3,
             tail=0.2, spread=2.0, head=1.1, dorsal=(0.38, 0.52, 1.3))

    def bars(u, s, x, y, c, rng):
        if s > 0.05 and math.sin(u * 46 + s * 4.0) > 0.45:
            return "abyss"
        return None
    return fish_icon(f, bars)


def sea_bass() -> Canvas:
    f = Fish(["graphite", "irondark", "lead", "iron", "steel", "steelight", "chrome"], fin="lead", width=3.0,
             tail=0.17, spread=2.2, head=0.8, dorsal=(0.3, 0.72, 2.2))

    def spines(u, s, x, y, c, rng):
        return None
    cv = fish_icon(f, spines)
    # spiny dorsal: break the fin into points
    for (x, y) in ((6, 4), (8, 3)):
        if cv.get(x, y) == "lead":
            cv.set(x, y, None)
    return cv


def sturgeon() -> Canvas:
    f = Fish(["slate", "gunsmoke", "ash", "fog", "silver", "bone"], fin="ash", width=2.1, tail=0.15, spread=2.0,
             head=1.45, start=(1.2, 14.8), end=(15.0, 1.0), dorsal=(0.25, 0.4, 1.3))
    cv = fish_icon(f)
    # bony scutes along the back
    for u in (0.4, 0.56, 0.72):
        x, y = _point(f, u, _half(f, u) - 0.3)
        if cv.get(x, y) is not None:
            cv.set(x, y, "bone")
    # barbels under the snout
    x, y = _point(f, 0.93, -_half(f, 0.93) - 1.0)
    cv.set(x, y, "fog")
    return cv


def eel() -> Canvas:
    cv = Canvas(S, S)
    ramp = ["soot", "peat", "olive", "olive", "khaki"]
    pts = []
    for i in range(80):
        t = i / 79
        x = 1.5 + t * 13.0
        y = 13.5 - t * 11.0 + math.sin(t * math.pi * 2.2) * 2.4
        pts.append((x, y, t))
    for (x, y, t) in pts:
        rad = 0.55 + 0.75 * math.sin(math.pi * min(1.0, t * 1.15)) ** 0.5
        for yy in range(int(y - 2), int(y + 3)):
            for xx in range(int(x - 2), int(x + 3)):
                d = math.hypot(xx + 0.5 - x, yy + 0.5 - y)
                if d <= rad:
                    # back is the upper-left side of the stroke
                    side = ((xx + 0.5 - x) + (yy + 0.5 - y)) / max(rad, 0.01)
                    i = int(round((side + 1.0) / 2.0 * (len(ramp) - 1)))
                    cur = cv.get(xx, yy)
                    cand = ramp[max(0, min(len(ramp) - 1, i))]
                    if cur is None or ramp.index(cand) > ramp.index(cur):
                        cv.set(xx, yy, cand)
    hx, hy, _ = pts[-6]
    cv.set(int(hx), int(hy) - 1, "signalyellow")
    # sheen
    for (x, y, t) in pts[20:60:9]:
        cv.set(int(x) - 1, int(y) - 1, "khaki") if cv.get(int(x) - 1, int(y) - 1) else None
    return cv


def old_boot() -> Canvas:
    rows = [
        "................",
        "................",
        "....kkkkk.......",
        "....LlllLk......",
        "....LlhlLk......",
        "....LllllL......",
        "....LlhllL......",
        "....LlllLLk.....",
        "....LlllllLLk...",
        "....LlhllllllLk.",
        "....LllllllllllL",
        "....LLLLLLLLLLLL",
        "...ssssssssssss.",
        "...dddddddddddd.",
        "........w.......",
        "................",
    ]
    key = {"k": "peat", "L": "umber", "l": "sepia", "h": "toast", "s": "graphite", "d": "soot", "w": "waterlight"}
    from icons import grid
    return grid(rows, key)


def seaweed() -> Canvas:
    rows = [
        "................",
        "......kk........",
        ".....kGGk..k....",
        "....kGgGk.kGk...",
        "...kGg.kGkGgk...",
        "...kGk..kGGgk...",
        "....kGk.kGgk....",
        ".....kGkGgGk....",
        "....kGgGGgk.....",
        "...kGgk.kGGk....",
        "..kGgk...kGGk...",
        "..kGGk....kGgk..",
        "...kGGk...kGGk..",
        "....kGk....kGk..",
        ".....k......k...",
        "................",
    ]
    key = {"k": "thicket", "G": "emerald", "g": "leafbright"}
    from icons import grid
    return grid(rows, key)


FISH_ICONS = {
    "icon_sprat": sprat,
    "icon_herring": herring,
    "icon_flounder": flounder,
    "icon_mullet": mullet,
    "icon_mackerel": mackerel,
    "icon_sea_bass": sea_bass,
    "icon_eel": eel,
    "icon_sturgeon": sturgeon,
    "icon_old_boot": old_boot,
    "icon_seaweed": seaweed,
}
