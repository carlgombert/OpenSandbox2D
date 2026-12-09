"""3/4-view drawing primitives on top of pix.Canvas.

Conventions: light from the upper-left. "Top" faces are lit (high ramp index),
front faces mid, right-hand side faces / undersides dark. Outlines are the
darkest ramp step, never pure black, except for deep holes.
"""
from __future__ import annotations

import math
import random
from typing import Callable, Optional

from pix import Canvas, RAMPS, bayer, darker, hash2, lighter, rstep, vnoise

Ramp = list[str]


def box(cv: Canvas, x: int, y: int, w: int, top: int, front: int, r: Ramp,
        top_i: float = None, front_i: float = None, outline: bool = True,
        top_tex: Optional[Callable[[int, int], Optional[str]]] = None,
        front_tex: Optional[Callable[[int, int], Optional[str]]] = None,
        edge_hi: bool = True) -> None:
    """Axis-aligned 3/4 box: top face (w x top) above front face (w x front).

    (x, y) is the top-left of the top face. Total screen height = top + front.
    """
    n = len(r)
    ti = top_i if top_i is not None else n - 2
    fi = front_i if front_i is not None else n // 2 - 0.5
    for yy in range(top):
        for xx in range(w):
            c = top_tex(xx, yy) if top_tex else None
            cv.put(x + xx, y + yy, c or rstep(r, ti))
    for yy in range(front):
        for xx in range(w):
            c = front_tex(xx, yy) if front_tex else None
            # slight darkening toward the bottom of the front face
            f = fi - (0.6 if yy > front * 0.6 and bayer(xx, yy) < 0.5 else 0)
            cv.put(x + xx, y + top + yy, c or rstep(r, f))
    if edge_hi and top > 0:
        cv.hline(x, y + top - 1, w, rstep(r, ti + 1))  # lit rim where top meets front
    if outline:
        o = r[0]
        cv.hline(x, y - 1, w, o)
        cv.hline(x, y + top + front, w, o)
        cv.vline(x - 1, y, top + front, o)
        cv.vline(x + w, y, top + front, o)
        # right edge of front face darker
        if front > 0:
            cv.vline(x + w - 1, y + top, front, rstep(r, max(1, fi - 1)))


def cylinder(cv: Canvas, cx: float, top_y: int, rx: float, ry: float, h: int, r: Ramp,
             cap: bool = True, outline: bool = True, lit: float = 0.65) -> None:
    """Vertical cylinder; elliptical cap of radii rx, ry at top_y + ry."""
    n = len(r)
    for yy in range(int(top_y + ry), int(top_y + ry + h)):
        for xx in range(int(cx - rx), int(cx + rx + 1)):
            u = (xx + 0.5 - cx) / rx
            if abs(u) > 1:
                continue
            # lambert-ish across the body, light from left
            nx = u
            nz = math.sqrt(max(0.0, 1 - u * u))
            l = max(0.0, -nx * 0.7 + nz * 0.7)
            i = 1 + l * (n - 2.5) * lit / 0.65
            i += (bayer(xx, yy) - 0.5) * 0.9
            cv.set(xx, yy, rstep(r, i))
    # bottom ellipse
    cy = top_y + ry + h
    for yy in range(int(cy - ry), int(cy + ry + 1)):
        for xx in range(int(cx - rx), int(cx + rx + 1)):
            u = (xx + 0.5 - cx) / rx
            v = (yy + 0.5 - cy) / ry
            if u * u + v * v <= 1 and v > 0:
                nz = math.sqrt(max(0.0, 1 - u * u))
                l = max(0.0, -u * 0.7 + nz * 0.7)
                cv.set(xx, yy, rstep(r, 1 + l * (n - 3)))
    if cap:
        for yy in range(int(top_y), int(top_y + 2 * ry + 1)):
            for xx in range(int(cx - rx), int(cx + rx + 1)):
                u = (xx + 0.5 - cx) / rx
                v = (yy + 0.5 - (top_y + ry)) / ry
                if u * u + v * v <= 1:
                    edge = u * u + v * v > 0.55
                    cv.set(xx, yy, rstep(r, n - 1 if not edge else n - 2))
    if outline:
        cv.outline(r[0])


def foliage(cv: Canvas, blobs: list[tuple[float, float, float]], r: Ramp, seed: int,
            light=(-0.62, -0.7), clump: float = 3.2, outline: bool = True,
            sky_hi: Optional[str] = None) -> None:
    """Leafy mass from overlapping spheres. Per-pixel lambert + leaf clump texture.

    blobs: (cx, cy, radius). Later blobs draw over earlier ones (put back ones first).
    """
    n = len(r)
    lx, ly = light
    lz = math.sqrt(max(0.0, 1 - lx * lx - ly * ly))
    mask = Canvas(cv.w, cv.h)
    for bi, (cx, cy, rad) in enumerate(blobs):
        for yy in range(int(cy - rad - 1), int(cy + rad + 2)):
            for xx in range(int(cx - rad - 1), int(cx + rad + 2)):
                dx = (xx + 0.5 - cx) / rad
                dy = (yy + 0.5 - cy) / rad
                # leafy, irregular silhouette
                wob = (vnoise(xx / 2.3, yy / 2.3, seed + bi) - 0.5) * 0.5
                d2 = dx * dx + dy * dy
                if d2 > 1 + wob:
                    continue
                nz = math.sqrt(max(0.0, 1 - min(1.0, d2)))
                lam = max(0.0, -(dx * lx + dy * ly) * 0.9 + nz * lz)  # note light dir points from upper-left
                lam = lam * 0.85 + 0.1
                # clump texture: little leaf clusters catch light
                t = vnoise(xx / clump, yy / clump, seed + 7)
                t2 = hash2(xx, yy, seed)
                v = lam * (n - 1) + (t - 0.5) * 2.2 + (t2 - 0.5) * 0.7
                # self-shadow: lower part of the whole mass darker
                v -= max(0.0, dy) * 0.8
                cv.set(xx, yy, rstep(r, v))
                mask.set(xx, yy, "black")
    # sparkle highlights on the lit side
    if sky_hi:
        rng = random.Random(seed)
        for (cx, cy, rad) in blobs:
            for _ in range(int(rad * 0.8)):
                a = rng.uniform(math.pi * 1.0, math.pi * 1.5)
                d = rng.uniform(0.3, 0.8) * rad
                x, y = int(cx + math.cos(a) * d), int(cy + math.sin(a) * d)
                if mask.get(x, y):
                    cv.set(x, y, sky_hi)
    if outline:
        for yy in range(cv.h):
            for xx in range(cv.w):
                if mask.get(xx, yy) is None:
                    continue
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    if mask.get(xx + dx, yy + dy) is None and cv.get(xx + dx, yy + dy) is None:
                        cv.set(xx + dx, yy + dy, r[0])


def shadow_under(cv: Canvas, x: int, y: int, w: int, color: str = "black") -> None:
    pass


# ---------------------------------------------------------------- tiny sign font (3x5)
FONT3 = {
    "A": ["010", "101", "111", "101", "101"], "B": ["110", "101", "110", "101", "110"],
    "C": ["011", "100", "100", "100", "011"], "D": ["110", "101", "101", "101", "110"],
    "E": ["111", "100", "110", "100", "111"], "F": ["111", "100", "110", "100", "100"],
    "G": ["011", "100", "101", "101", "011"], "H": ["101", "101", "111", "101", "101"],
    "I": ["111", "010", "010", "010", "111"], "J": ["001", "001", "001", "101", "010"],
    "K": ["101", "101", "110", "101", "101"], "L": ["100", "100", "100", "100", "111"],
    "M": ["101", "111", "111", "101", "101"], "N": ["110", "101", "101", "101", "101"],
    "O": ["010", "101", "101", "101", "010"], "P": ["110", "101", "110", "100", "100"],
    "Q": ["010", "101", "101", "110", "011"], "R": ["110", "101", "110", "101", "101"],
    "S": ["011", "100", "010", "001", "110"], "T": ["111", "010", "010", "010", "010"],
    "U": ["101", "101", "101", "101", "111"], "V": ["101", "101", "101", "101", "010"],
    "W": ["101", "101", "111", "111", "101"], "X": ["101", "101", "010", "101", "101"],
    "Y": ["101", "101", "010", "010", "010"], "Z": ["111", "001", "010", "100", "111"],
    "0": ["111", "101", "101", "101", "111"], "1": ["010", "110", "010", "010", "111"],
    "2": ["110", "001", "010", "100", "111"], "3": ["110", "001", "010", "001", "110"],
    "4": ["101", "101", "111", "001", "001"], "5": ["111", "100", "110", "001", "110"],
    "6": ["011", "100", "111", "101", "111"], "7": ["111", "001", "010", "010", "010"],
    "8": ["111", "101", "111", "101", "111"], "9": ["111", "101", "111", "001", "110"],
    " ": ["000", "000", "000", "000", "000"], "-": ["000", "000", "111", "000", "000"],
    ".": ["000", "000", "000", "000", "010"], "*": ["000", "101", "010", "101", "000"],
    "/": ["001", "001", "010", "100", "100"], ":": ["000", "010", "000", "010", "000"],
    "№": ["101", "111", "111", "101", "101"],
}


def text_width(s: str, scale: int = 1) -> int:
    return (len(s) * 4 - 1) * scale if s else 0


def text(cv: Canvas, x: int, y: int, s: str, color: str, shadow: Optional[str] = None, scale: int = 1) -> None:
    for i, ch in enumerate(s.upper()):
        g = FONT3.get(ch, FONT3[" "])
        for gy, row in enumerate(g):
            for gx, bit in enumerate(row):
                if bit != "1":
                    continue
                for sy in range(scale):
                    for sx in range(scale):
                        px = x + (i * 4 + gx) * scale + sx
                        py = y + gy * scale + sy
                        if shadow:
                            cv.put(px + 1, py + 1, shadow)
                for sy in range(scale):
                    for sx in range(scale):
                        cv.set(x + (i * 4 + gx) * scale + sx, y + gy * scale + sy, color)


def text_center(cv: Canvas, cx: int, y: int, s: str, color: str, shadow: Optional[str] = None,
                scale: int = 1) -> None:
    text(cv, cx - text_width(s, scale) // 2, y, s, color, shadow, scale)


# ---------------------------------------------------------------- small reusable bits
def window(cv: Canvas, x: int, y: int, w: int, h: int, frame: str = "bone", style: str = "day",
           seed: int = 0, sill: Optional[str] = "fog", mullion: bool = True, curtains: Optional[str] = None,
           reveal: str = "graphite") -> None:
    """A facade window: dark reveal, frame, glass with a sky reflection, sill."""
    rng = random.Random(seed)
    g = RAMPS["glass"]
    # reveal (depth shadow on top/left inside the opening)
    cv.rect(x, y, w, h, reveal)
    fx, fy, fw, fh = x + 1, y + 1, w - 1, h - 1
    cv.rect(fx, fy, fw, fh, frame)
    gx, gy, gw, gh = fx + 1, fy + 1, fw - 2, fh - 2
    for yy in range(gh):
        for xx in range(gw):
            if style == "lit":
                c = rstep(RAMPS["glass_warm"], 4 - yy / max(1, gh) * 1.5 + (bayer(xx, yy) - 0.5))
            elif style == "dark":
                c = rstep(g, 1 + (bayer(xx, yy) < 0.2))
            else:
                # sky reflection: lighter at top, diagonal glint band
                v = 5.0 - yy / max(1, gh - 1) * 2.6
                diag = (xx + yy) % 9
                if diag in (2, 3) and yy < gh - 1:
                    v += 1.6
                c = rstep(g, v + (bayer(xx + x, yy + y) - 0.5) * 0.8)
            cv.set(gx + xx, gy + yy, c)
    if curtains:
        cw = max(1, gw // 4)
        for yy in range(gh):
            for xx in range(cw):
                cv.set(gx + xx, gy + yy, curtains if (xx + yy) % 3 else darker(curtains))
                cv.set(gx + gw - 1 - xx, gy + yy, curtains if (xx + yy) % 3 else darker(curtains))
    if mullion and gw >= 6:
        mx = gx + gw // 2
        cv.vline(mx, gy, gh, frame)
        if gh >= 8:
            cv.hline(gx, gy + gh // 3, gw, frame)
    # shadow line under the top of the frame
    cv.hline(gx, gy, gw, darker(cv.get(gx, gy) or frame))
    if sill:
        cv.hline(x, y + h, w + 1, sill)
        cv.hline(x + 1, y + h + 1, w, darker(sill, 2))


def door(cv: Canvas, x: int, y: int, w: int, h: int, r: Ramp, style: str = "panel", knob: str = "brass",
         glass: bool = False) -> None:
    cv.rect(x - 1, y - 1, w + 2, h + 1, "soot")
    for yy in range(h):
        for xx in range(w):
            i = len(r) // 2 + (0.6 if xx < 2 else 0) - (0.8 if xx > w - 3 else 0)
            cv.set(x + xx, y + yy, rstep(r, i))
    if style == "panel":
        for (py, ph) in ((3, h // 2 - 5), (h // 2 + 1, h // 2 - 5)):
            cv.frame(x + 2, y + py, w - 4, ph, rstep(r, 1))
            cv.hline(x + 3, y + py + ph - 1, w - 5, rstep(r, len(r) - 2))
    elif style == "double":
        cv.vline(x + w // 2, y, h, rstep(r, 0))
        for side in (0, 1):
            bx = x + 2 + side * (w // 2)
            cv.frame(bx, y + 3, w // 2 - 3, h - 8, rstep(r, 1))
    elif style == "metal":
        for yy in range(2, h - 2, 3):
            cv.hline(x + 1, y + yy, w - 2, rstep(r, 1))
    if glass:
        gw = w - 6 if style != "double" else w // 2 - 4
        for side in ((0,) if style != "double" else (0, 1)):
            bx = x + 3 + side * (w // 2)
            for yy in range(4, h // 2):
                for xx in range(gw):
                    cv.set(bx + xx, y + yy, rstep(RAMPS["glass"], 4.5 - yy * 0.15 + ((xx + yy) % 7 == 2) * 1.5))
    cv.set(x + w - 3, y + h // 2 + 1, knob)
    if style == "double":
        cv.set(x + w // 2 - 2, y + h // 2 + 1, knob)
        cv.set(x + w // 2 + 1, y + h // 2 + 1, knob)
    # threshold
    cv.hline(x - 1, y + h, w + 2, "cement")


def drainpipe(cv: Canvas, x: int, y0: int, y1: int, r: Ramp = None) -> None:
    r = r or RAMPS["tin"]
    for y in range(y0, y1):
        cv.set(x, y, r[3])
        cv.set(x + 1, y, r[1])
        if (y - y0) % 14 == 6:
            cv.set(x - 1, y, r[1])
            cv.set(x + 2, y, r[0])
    cv.set(x, y1, r[4])
    cv.set(x + 1, y1, r[3])
    cv.set(x + 2, y1, r[2])


def streak(cv: Canvas, x: int, y: int, length: int, seed: int, strength: float = 0.5) -> None:
    """Rust / grime run-down streak below something (darkens existing pixels)."""
    for i in range(length):
        if hash2(x, y + i, seed) < strength * (1 - i / length):
            c = cv.get(x, y + i)
            if c:
                cv.set(x, y + i, darker(c))
