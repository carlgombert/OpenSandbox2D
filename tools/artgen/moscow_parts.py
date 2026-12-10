"""Shared drawing parts for the Moscow buildings (buildings_moscow*.py).

All parts draw on a pix.Canvas in sprite pixels with light from the upper left:
lit faces take the high end of a ramp, faces turned away the low end.
"""
from __future__ import annotations

import math
from typing import Callable, Optional

from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, tnoise, vnoise

T = 16

STONE = ["coal", "soot", "graphite", "gunsmoke", "stone", "coolgrey", "fog", "silver"]
GRANITE = ["coal", "soot", "graphite", "gunsmoke", "slate", "stone", "ash"]
REDGRANITE = ["void", "oxblood", "brickdeep", "burgundy", "maroon", "brickmid", "terracotta"]
LIMESTONE = ["sepia", "tan", "biscuit", "linen", "bone", "ivory", "white"]
SAND = ["umber", "sepia", "toast", "tan", "biscuit", "sand", "cream"]
IVORY_COL = ["putty", "stucco", "linen", "bone", "ivory", "white"]
GOLD = ["brassdark", "golddark", "brass", "gold", "honey", "cream"]
BRONZE = ["void", "pinedark", "seagreen", "verdigris", "mint", "seafoam"]
GREENROOF = ["thicket", "slategreen", "oxidized", "verdigris", "sage", "lichen", "mint"]
KREMLIN = ["brickdeep", "oxblood", "maroon", "brickmid", "brick", "terracotta", "bricklight"]


# ---------------------------------------------------------------- canvas utilities
def lift(cv: Canvas, extra: int) -> Canvas:
    """Grow the canvas upward by `extra` px (towers, spires, rooftop signs)."""
    out = Canvas(cv.w, cv.h + extra)
    out.blit(cv, 0, extra)
    return out


def fill_poly(cv: Canvas, pts: list[tuple[float, float]], color: Callable[[int, int], Optional[str]] | str) -> None:
    """Even-odd scanline fill of a polygon (pixel centres)."""
    ys = [p[1] for p in pts]
    for y in range(int(math.floor(min(ys))), int(math.ceil(max(ys))) + 1):
        yc = y + 0.5
        xs = []
        n = len(pts)
        for i in range(n):
            (x0, y0), (x1, y1) = pts[i], pts[(i + 1) % n]
            if (y0 <= yc < y1) or (y1 <= yc < y0):
                xs.append(x0 + (yc - y0) * (x1 - x0) / (y1 - y0))
        xs.sort()
        for a, b in zip(xs[::2], xs[1::2]):
            for x in range(int(math.ceil(a - 0.5)), int(math.floor(b - 0.5)) + 1):
                c = color(x, y) if callable(color) else color
                if c:
                    cv.set(x, y, c)


def shade_lr(ramp: list[str], x: int, x0: int, x1: int, y: int, base: float = 3.0, span: float = 2.2) -> str:
    """Rounded body lit from the left: brightest a third of the way across."""
    t = (x - x0) / max(1, x1 - x0)
    v = base + span * (1 - abs(t - 0.3) * 1.8) + (bayer(x, y) - 0.5) * 0.6
    return rstep(ramp, v)


# ---------------------------------------------------------------- masonry
def rusticate(cv: Canvas, x0: int, x1: int, y0: int, y1: int, ramp: list[str], course: int = 6,
              block: int = 16, seed: int = 1) -> None:
    """Banded rusticated stone: deep horizontal joints, staggered vertical joints, chamfered tops."""
    for y in range(y0, y1):
        row = (y - y0) // course
        k = (y - y0) % course
        off = block // 2 if row % 2 else 0
        for x in range(x0, x1):
            v = 3.2 + (hash2((x + off) // block, row, seed) - 0.5) * 1.0 + (vnoise(x / 5, y / 4, seed) - 0.5) * 0.6
            if k == 0:
                v = 0.6
            elif k == 1:
                v += 1.2
            elif k == course - 1:
                v -= 0.8
            if (x + off) % block == 0:
                v = 1.0
            cv.set(x, y, rstep(ramp, v))


def smooth_wall(cv: Canvas, x0: int, x1: int, y0: int, y1: int, ramp: list[str], seed: int = 1,
                lo: float = 3.4, hi: float = 4.4) -> None:
    for y in range(y0, y1):
        for x in range(x0, x1):
            n = tnoise(x / 9, y / 9, 64, seed) - 0.5
            v = (lo + hi) / 2 + n * (hi - lo) * 1.4
            fi = math.floor(v)
            cv.set(x, y, rstep(ramp, fi + (1 if bayer(x, y) < v - fi else 0)))


def brick_wall(cv: Canvas, x0: int, x1: int, y0: int, y1: int, ramp: list[str] = KREMLIN, seed: int = 3) -> None:
    for y in range(y0, y1):
        row = (y - y0) // 3
        off = 3 if row % 2 else 0
        for x in range(x0, x1):
            if (y - y0) % 3 == 2:
                c = rstep(ramp, 1)
            elif (x + off) % 6 == 5:
                c = rstep(ramp, 2)
            else:
                tone = 3.6 + (hash2((x + off) // 6, row, seed) - 0.5) * 1.8 + (0.6 if (y - y0) % 3 == 0 else 0)
                c = rstep(ramp, tone)
            cv.set(x, y, c)


def cornice(cv: Canvas, x0: int, x1: int, y: int, ramp: list[str], depth: int = 5, dentils: bool = True) -> None:
    """Projecting cornice: lit top lip, shadowed soffit with dentils, cast shadow below."""
    for x in range(x0, x1):
        cv.set(x, y, rstep(ramp, len(ramp) - 1))
        cv.set(x, y + 1, rstep(ramp, len(ramp) - 2))
        for k in range(2, depth - 1):
            cv.set(x, y + k, rstep(ramp, len(ramp) - 3 - (k - 2) * 0.6))
        cv.set(x, y + depth - 1, rstep(ramp, 1))
        if dentils and (x - x0) % 4 < 2:
            cv.set(x, y + depth - 2, rstep(ramp, len(ramp) - 2))
        c = cv.get(x, y + depth)
        if c and bayer(x, y) < 0.75:
            cv.set(x, y + depth, darker(c))


def string_course(cv: Canvas, x0: int, x1: int, y: int, ramp: list[str]) -> None:
    for x in range(x0, x1):
        cv.set(x, y, rstep(ramp, len(ramp) - 1))
        cv.set(x, y + 1, rstep(ramp, len(ramp) - 3))
        c = cv.get(x, y + 2)
        if c and bayer(x, y) < 0.5:
            cv.set(x, y + 2, darker(c))


def pilaster(cv: Canvas, x: int, y0: int, y1: int, ramp: list[str], w: int = 4) -> None:
    for y in range(y0, y1):
        for k in range(w):
            cv.set(x + k, y, rstep(ramp, len(ramp) - 1 - k * 1.2 if k < w - 1 else 1))
    for k in range(-1, w + 1):
        cv.set(x + k, y0, rstep(ramp, len(ramp) - 1))
        cv.set(x + k, y1 - 1, rstep(ramp, 2))


# ---------------------------------------------------------------- classical order
def column(cv: Canvas, cx: int, top: int, bot: int, half: int = 3, ramp: list[str] = IVORY_COL,
           capital: Optional[list[str]] = None, fluted: bool = True) -> None:
    """Round column: shaft shaded as a cylinder, flutes, capital and base."""
    n = len(ramp)
    for y in range(top + 3, bot - 2):
        for dx in range(-half, half + 1):
            u = dx / (half + 0.5)
            l = max(0.0, -u * 0.75 + math.sqrt(max(0.0, 1 - u * u)) * 0.7)
            v = 0.8 + l * (n - 1.6)
            if fluted and dx % 2 == 0 and abs(dx) < half:
                v -= 0.7
            cv.set(cx + dx, y, rstep(ramp, v))
    cap = capital or ramp
    for k in range(3):
        w = half + 2 - (1 if k == 2 else 0)
        for dx in range(-w, w + 1):
            cv.set(cx + dx, top + k, rstep(cap, len(cap) - 1 - k - (0.8 if dx > w - 2 else 0)))
    for k in range(3):
        w = half + 1 + (1 if k == 2 else 0)
        for dx in range(-w, w + 1):
            cv.set(cx + dx, bot - 3 + k, rstep(ramp, n - 2 - k - (0.8 if dx > w - 2 else 0)))


def pediment(cv: Canvas, cx: int, base_y: int, half_w: int, h: int, ramp: list[str],
             tympanum: Optional[list[str]] = None) -> None:
    """Triangular pediment above base_y: lit raking cornice left, shaded right, recessed tympanum."""
    tymp = tympanum or ramp
    for k in range(h):
        half = int(round(half_w * (1 - k / h)))
        y = base_y - k
        for x in range(cx - half, cx + half + 1):
            edge = x <= cx - half + 1 or x >= cx + half - 1
            if edge:
                c = rstep(ramp, len(ramp) - 1) if x < cx else rstep(ramp, 2)
            elif k <= 1:
                c = rstep(ramp, len(ramp) - 2)
            else:
                c = rstep(tymp, 2.6 + (bayer(x, y) - 0.5) * 0.6)
            cv.set(x, y, c)
    for x in range(cx - half_w - 1, cx + half_w + 2):
        cv.set(x, base_y + 1, rstep(ramp, len(ramp) - 1))
        cv.set(x, base_y + 2, rstep(ramp, 3))


def arch_window(cv: Canvas, x: int, y: int, w: int, h: int, frame: str = "ivory", lit: bool = False,
                glass: Optional[list[str]] = None, keystone: Optional[str] = None, mullions: bool = True) -> None:
    """Round-headed window: semicircular head, frame, sky-reflection glass, sill."""
    g = glass or (RAMPS["glass_warm"] if lit else RAMPS["glass"])
    r = w / 2
    cx = x + r
    for yy in range(y - int(r), y + h):
        for xx in range(x, x + w):
            dx = xx + 0.5 - cx
            if yy < y:
                dy = yy + 0.5 - y
                if dx * dx + dy * dy > r * r:
                    continue
                edge = dx * dx + dy * dy > (r - 1.2) ** 2
            else:
                edge = xx in (x, x + w - 1)
            if edge:
                cv.set(xx, yy, frame)
            else:
                t = (yy - (y - r)) / (h + r)
                v = (4.2 - t * 2.4) if not lit else (4.6 - t * 1.6)
                if not lit and (xx + yy) % 9 in (2, 3):
                    v += 1.3
                cv.set(xx, yy, rstep(g, v + (bayer(xx, yy) - 0.5) * 0.7))
    if mullions and w >= 6:
        for yy in range(y - int(r) + 2, y + h):
            cv.set(int(cx), yy, frame)
        cv.hline(x + 1, y + h // 3, w - 2, frame)
    cv.hline(x - 1, y + h, w + 2, lighter(frame))
    cv.hline(x, y + h + 1, w, darker(frame, 2))
    if keystone:
        cv.rect(int(cx) - 1, y - int(r) - 1, 3, 3, keystone)


def rect_window(cv: Canvas, x: int, y: int, w: int, h: int, frame: str = "ivory", lit: bool = False,
                sill: Optional[str] = None, curtain: Optional[str] = None) -> None:
    g = RAMPS["glass_warm"] if lit else RAMPS["glass"]
    cv.rect(x, y, w, h, "graphite")
    cv.rect(x + 1, y + 1, w - 1, h - 1, frame)
    for yy in range(y + 2, y + h - 1):
        for xx in range(x + 2, x + w - 1):
            t = (yy - y) / h
            v = (4.4 - t * 2.4) if not lit else (4.6 - t * 1.4)
            if not lit and (xx + yy) % 8 in (2, 3):
                v += 1.2
            cv.set(xx, yy, rstep(g, v + (bayer(xx, yy) - 0.5) * 0.6))
    if curtain:
        cv.vline(x + 2, y + 2, h - 3, curtain)
        cv.vline(x + w - 2, y + 2, h - 3, curtain)
    if w >= 7:
        cv.vline(x + w // 2, y + 2, h - 3, frame)
    cv.hline(x + 2, y + 2, w - 3, darker(cv.get(x + 2, y + 2) or frame))
    if sill:
        cv.hline(x - 1, y + h, w + 2, sill)
        cv.hline(x, y + h + 1, w, darker(sill, 2))


def balustrade(cv: Canvas, x0: int, x1: int, y: int, ramp: list[str] = IVORY_COL, h: int = 6) -> None:
    """Rail + turned balusters + plinth, e.g. along a parapet or balcony."""
    n = len(ramp)
    for x in range(x0, x1):
        cv.set(x, y, rstep(ramp, n - 1))
        cv.set(x, y + 1, rstep(ramp, n - 3))
        cv.set(x, y + h - 1, rstep(ramp, n - 2))
    for x in range(x0 + 1, x1 - 1, 3):
        for k in range(2, h - 1):
            cv.set(x, y + k, rstep(ramp, n - 2 if k != 3 else n - 1))
            cv.set(x + 1, y + k, rstep(ramp, 2))


# ---------------------------------------------------------------- roofs, towers, domes
def tent(cv: Canvas, cx: int, base_y: int, half_w: int, h: int, ramp: list[str] = GREENROOF,
         ribs: bool = True) -> None:
    """Pyramidal 'shatyor' roof seen from the south: lit left face, shaded right face, sheet ribs."""
    n = len(ramp)
    for k in range(h):
        half = half_w * (1 - k / h)
        y = base_y - k
        for x in range(int(cx - half), int(cx + half) + 1):
            left = x < cx
            v = (n - 2.2) if left else 1.8
            v += (bayer(x, y) - 0.5) * 0.5 + (k / h) * 0.6
            if ribs and (x - cx) % 4 == 0:
                v -= 0.9
            cv.set(x, y, rstep(ramp, v))
        cv.set(int(cx - half), y, rstep(ramp, n - 1))
    cv.vline(cx, base_y - h + 1, h, rstep(ramp, n - 1))


def spire(cv: Canvas, cx: int, base_y: int, h: int, ramp: list[str] = GOLD, w: int = 2) -> None:
    for k in range(h):
        ww = max(0, int(round(w * (1 - k / h))))
        for dx in range(-ww, ww + 1):
            cv.set(cx + dx, base_y - k, rstep(ramp, len(ramp) - 1 if dx < 0 else (3 if dx == 0 else 1)))


def star(cv: Canvas, cx: float, cy: float, r: float, lit: bool = False, rim: str = "gold") -> None:
    """Five-pointed star with a gold rim; ruby body (glowing when lit)."""
    pts = []
    for i in range(10):
        a = -math.pi / 2 + i * math.pi / 5
        rr = r if i % 2 == 0 else r * 0.45
        pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
    body = ["oxblood", "crimson", "signalred", "coral", "salmon"] if not lit else ["crimson", "signalred", "coral", "salmon", "pinklight"]
    fill_poly(cv, pts, lambda x, y: rstep(body, 2.2 - (x - cx) / max(1.0, r) * 1.2 - (y - cy) / max(1.0, r) * 0.6))
    for i in range(10):
        (x0, y0), (x1, y1) = pts[i], pts[(i + 1) % 10]
        cv.line(int(round(x0)), int(round(y0)), int(round(x1)), int(round(y1)), rim)


def onion(cv: Canvas, cx: int, base_y: int, rw: float, h: int, paint: Callable[[int, int, float, float], str],
          tip: int = 6) -> None:
    """Onion dome: bulb wider than its neck, drawn upward from base_y; paint(x, y, u, v) colours it.

    u in [-1, 1] across the bulb, v in [0, 1] from base to the start of the tip.
    """
    body = h - tip
    for k in range(body):
        v = k / max(1, body - 1)
        # bulb profile: narrow neck, swell at ~35 %, taper to the tip
        prof = math.sin(min(1.0, v * 1.15) * math.pi) ** 0.7 if v < 0.87 else (1 - v) / 0.13 * 0.55
        prof = max(prof, 0.55 if v < 0.12 else prof)
        half = rw * prof
        y = base_y - k
        for x in range(int(round(cx - half)), int(round(cx + half)) + 1):
            u = (x - cx) / max(0.5, half)
            cv.set(x, y, paint(x, y, u, v))
    for k in range(tip):
        y = base_y - body - k
        cv.set(cx, y, "gold" if k < tip - 2 else "honey")
        if k < 2:
            cv.set(cx - 1, y, "honey")
            cv.set(cx + 1, y, "golddark")
    # Orthodox cross
    top = base_y - h
    cv.vline(cx, top - 7, 7, "gold")
    cv.hline(cx - 2, top - 5, 5, "gold")
    cv.hline(cx - 1, top - 6, 3, "honey")
    cv.set(cx - 1, top - 2, "golddark")
    cv.set(cx + 1, top - 3, "golddark")


def dome_paint(ramp: list[str], pattern: str = "plain", alt: Optional[list[str]] = None, seed: int = 0):
    """Returns a paint(x, y, u, v) for onion(): lambert shading plus a surface pattern."""
    alt = alt or ramp

    def paint(x: int, y: int, u: float, v: float) -> str:
        l = max(0.0, -u * 0.65 + math.sqrt(max(0.0, 1 - u * u)) * 0.75) - (0.25 if v < 0.15 else 0)
        r = ramp
        if pattern == "swirl" and int((u * 3 + v * 6 + 10)) % 2 == 0:
            r = alt
        elif pattern == "chevron" and int((v * 9 + abs(u) * 3)) % 2 == 0:
            r = alt
        elif pattern == "diamond" and (int(u * 4 + v * 7 + 20) + int(-u * 4 + v * 7 + 20)) % 2 == 0:
            r = alt
        elif pattern == "stripes" and int((u + 1) * 4) % 2 == 0:
            r = alt
        idx = 0.6 + l * (len(r) - 1.4) + (bayer(x, y) - 0.5) * 0.5
        return rstep(r, idx)
    return paint


def drum(cv: Canvas, cx: int, top: int, bot: int, half: int, ramp: list[str], windows: bool = True) -> None:
    """Cylindrical drum under a dome: arched slit windows and a cornice ring."""
    for y in range(top, bot):
        for x in range(cx - half, cx + half + 1):
            cv.set(x, y, shade_lr(ramp, x, cx - half, cx + half, y, base=1.5, span=len(ramp) - 2.5))
    if windows:
        for wx in range(cx - half + 2, cx + half - 1, 4):
            for y in range(top + 4, bot - 3):
                cv.set(wx, y, "abyss" if y > top + 4 else "graphite")
    cv.hline(cx - half - 1, top, 2 * half + 3, rstep(ramp, len(ramp) - 1))
    cv.hline(cx - half - 1, top + 1, 2 * half + 3, rstep(ramp, 2))
    cv.hline(cx - half - 1, bot - 1, 2 * half + 3, rstep(ramp, len(ramp) - 2))


def clock(cv: Canvas, cx: int, cy: int, r: float, lit: bool = False, hour: float = 6.66) -> None:
    """Round clock face with a gold rim, hour ticks and two hands."""
    face = "cream" if lit else "ivory"
    cv.ellipse(cx + 0.5, cy + 0.5, r + 1, r + 1, "golddark")
    cv.ellipse(cx + 0.5, cy + 0.5, r, r, "gold")
    cv.ellipse(cx + 0.5, cy + 0.5, r - 1, r - 1, face)
    if r >= 4:
        for i in range(12):
            a = i * math.pi / 6
            cv.set(int(round(cx + math.cos(a) * (r - 2))), int(round(cy + math.sin(a) * (r - 2))), "graphite")
    ah = (hour % 12) / 12 * 2 * math.pi - math.pi / 2
    am = (hour % 1) * 2 * math.pi - math.pi / 2
    cv.line(cx, cy, int(round(cx + math.cos(ah) * (r * 0.45))), int(round(cy + math.sin(ah) * (r * 0.45))), "ink")
    cv.line(cx, cy, int(round(cx + math.cos(am) * (r * 0.75))), int(round(cy + math.sin(am) * (r * 0.75))), "ink")


def flat_roof_band(cv: Canvas, x0: int, x1: int, y0: int, y1: int, ramp: list[str] = None, seed: int = 5) -> None:
    """A flat roof seen from above (tar with a lit parapet), e.g. a tier's top between setbacks."""
    ramp = ramp or RAMPS["roof_tar"]
    for y in range(y0, y1):
        for x in range(x0, x1):
            v = 4.2 + (vnoise(x / 8, y / 6, seed) - 0.5) * 1.0
            cv.set(x, y, rstep(ramp, v))
    pr = RAMPS["concrete"]
    for x in range(x0, x1):
        cv.set(x, y0, pr[6])
        cv.set(x, y1 - 1, pr[5])
    for y in range(y0, y1):
        cv.set(x0, y, pr[6])
        cv.set(x1 - 1, y, pr[2])


def flagpole(cv: Canvas, x: int, base_y: int, h: int, flag: list[str] = None) -> None:
    flag = flag or ["oxblood", "crimson", "signalred"]
    cv.vline(x, base_y - h, h, "steel")
    cv.set(x, base_y - h - 1, "gold")
    for yy in range(7):
        for xx in range(1, 12):
            wave = int(round(math.sin(xx * 0.7) * 0.8))
            cv.set(x + xx, base_y - h + 1 + yy + wave, flag[2] if yy < 2 else (flag[1] if yy < 5 else flag[0]))
