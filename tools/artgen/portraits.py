"""Dialogue portraits: 64x64 head-and-shoulders busts, one per NPC and expression.

Colours come from characters.LOOKS so the bust matches the walk sheet. Light
from the upper left (same as everything else). Each portrait is drawn on a
transparent figure layer, outlined selectively, then laid over a small
backdrop that hints at where the NPC lives (shop tiles, bar glow, platform...).

Expressions: neutral, happy, worried (the ones dialogue JSON uses).

Run:  python3 portraits.py [preview.png]
"""
from __future__ import annotations

import math
from dataclasses import dataclass, field
from typing import Callable, Optional

from characters import LOOKS, Look
from pix import CONTENT, Canvas, _dump, bayer, darker, hash2, lighter, ramp

S = 64
CX = 32.0
EXPRESSIONS = ("neutral", "happy", "worried")
L = (-0.52, -0.6, 0.6)
_ln = math.sqrt(sum(c * c for c in L))
L = tuple(c / _ln for c in L)

SKIN_FAIR = ["skindeep", "skinshadow", "skinmid", "skin", "skinpale", "skinfair"]
SKIN_TAN = ["skindark", "skinbrown", "skinshadow", "skintan", "skinmid", "skin"]


@dataclass
class Bust:
    look: Look
    skin: list[str] = field(default_factory=lambda: SKIN_FAIR)
    eye: str = "denimmid"            # iris colour
    jaw: float = 11.0                # jaw half-width
    age: int = 0                     # 0 young, 1 lined, 2 old
    stubble: bool = False
    backdrop: str = "plain"
    bg: tuple[str, ...] = ("slate", "gunmetal", "pebble")


# ---------------------------------------------------------------- helpers
def clamp(v: float, a: float = 0.0, b: float = 1.0) -> float:
    return a if v < a else b if v > b else v


def ell(x: int, y: int, cx: float, cy: float, rx: float, ry: float) -> float:
    """<=1 inside the ellipse (pixel centres)."""
    dx = (x + 0.5 - cx) / rx
    dy = (y + 0.5 - cy) / ry
    return dx * dx + dy * dy


def light(x: int, y: int, cx: float, cy: float, rx: float, ry: float) -> float:
    nx = clamp((x + 0.5 - cx) / rx, -1, 1)
    ny = clamp((y + 0.5 - cy) / ry, -1, 1)
    nz = math.sqrt(max(0.0, 1 - nx * nx - ny * ny))
    lam = nx * L[0] + ny * L[1] + nz * L[2]
    return clamp(0.12 + 0.88 * lam)


def q(r: list[str], v: float, x: int, y: int, dith: float = 0.3) -> str:
    i = v * (len(r) - 1) + (bayer(x, y) - 0.5) * dith
    return r[max(0, min(len(r) - 1, int(round(i))))]


def r4(r3: tuple[str, str, str]) -> list[str]:
    d, b, l = r3
    return [darker(d), d, b, l]


def mirror(x: int) -> int:
    return S - 1 - x


def put(cv: Canvas, x: int, y: int, c: Optional[str]) -> None:
    cv.put(x, y, c)


def sym(cv: Canvas, x: int, y: int, c: str, c2: Optional[str] = None) -> None:
    """Put at x and its mirror (c2 for the shadowed right side)."""
    cv.put(x, y, c)
    cv.put(mirror(x), y, c2 or c)


# ---------------------------------------------------------------- geometry
def face_mask(b: Bust, x: int, y: int) -> bool:
    return ell(x, y, CX, 25, 12.5, 13.5) <= 1 or ell(x, y, CX, 31.5, b.jaw, 12) <= 1


def torso_hw(y: int) -> float:
    t = clamp((y - 45) / 9)
    return 9 + 18 * (t * t * (3 - 2 * t))


def torso_mask(x: int, y: int) -> bool:
    return y >= 45 and abs(x + 0.5 - CX) <= torso_hw(y)


def cloth_v(x: int, y: int) -> float:
    v = light(x, y, CX, 66, 30, 22)
    # crease where the arm meets the chest
    d = abs(abs(x + 0.5 - CX) - 17)
    if y > 52 and d < 1.0:
        v -= 0.25
    return v


# ---------------------------------------------------------------- layers
def draw_body(cv: Canvas, b: Bust) -> None:
    lk = b.look
    top = r4(lk.top)
    # neck
    for y in range(37, 52):
        for x in range(26, 38):
            v = light(x, y, CX, 44, 7, 14) - 0.15
            if y < 42:
                v -= 0.35 * (1 - (y - 37) / 5)  # chin shadow
            cv.set(x, y, q(b.skin, clamp(0.2 + v * 0.55), x, y))
    # torso
    for y in range(45, S):
        for x in range(S):
            if torso_mask(x, y):
                cv.set(x, y, q(top, cloth_v(x, y), x, y, 0.12))
    style = lk.top_style
    under = lk.under or "bone"
    ur = [darker(under, 2), darker(under), under, lighter(under)]

    if style == "overalls":
        # telnyashka stripes then denim bib with straps
        for y in range(45, S):
            for x in range(S):
                if torso_mask(x, y):
                    v = cloth_v(x, y)
                    c = lk.under if (y // 2) % 2 == 0 else (lk.under_b or "navy")
                    cv.set(x, y, darker(c) if v < 0.42 else c)
        den = r4(lk.top)
        for y in range(52, S):
            for x in range(21, 43):
                cv.set(x, y, q(den, cloth_v(x, y), x, y))
        for y in range(45, 53):
            for sx in (18, 41):
                for x in range(sx, sx + 4):
                    if torso_mask(x, y):
                        cv.set(x, y, q(den, cloth_v(x, y), x, y))
        for x0 in (21, 40):
            for dx in range(2):
                cv.set(x0 + dx, 53, "brass" if dx == 0 else "brassdark")
        cv.hline(21, 52, 22, darker(lk.top[0]))
        cv.vline(31, 56, 8, den[1])
        cv.hline(26, 57, 4, den[1])
        return

    if style in ("coat", "suit", "uniform", "cardigan", "jacket"):
        # V opening with shirt
        for y in range(44, S):
            half = 2 + (y - 44) * (0.45 if style in ("suit", "uniform") else 0.33)
            for x in range(S):
                if torso_mask(x, y) and abs(x + 0.5 - CX) <= half:
                    cv.set(x, y, q(ur, 0.75 - (x + 0.5 - CX) / 16, x, y, 0.2))
        # shirt collar points
        if style in ("coat", "suit", "uniform"):
            for i in range(4):
                sym(cv, 27 + i, 46 + i // 2, ur[3], ur[2])
                sym(cv, 27 + i, 47 + i // 2, ur[2], ur[1])
        # lapel edges
        for y in range(46, S):
            half = 2 + (y - 44) * (0.45 if style in ("suit", "uniform") else 0.33)
            xl = int(CX - half - 1)
            cv.set(xl, y, top[1])
            cv.set(mirror(xl), y, top[0])
            if style in ("coat", "suit", "uniform") and y < 56:
                cv.set(xl - 1, y, top[3])
        if style == "suit" and lk.accent:
            # tie
            tr = [darker(lk.accent, 2), darker(lk.accent), lk.accent, lighter(lk.accent)]
            for y in range(47, S):
                w = 1 if y < 50 else 2 if y < 58 else 3
                for x in range(32 - w, 32 + w):
                    cv.set(x, y, q(tr, 0.7 - (x - 31) * 0.18, x, y, 0.1))
            cv.hline(30, 47, 4, tr[1])
        if style == "uniform":
            cv.vline(31, 49, 15, "soot")
            cv.vline(32, 49, 15, "graphite")
            for y in (53, 59):
                cv.set(25, y, "gold")
                cv.set(25, y + 1, "golddark")
                cv.set(mirror(25), y, "golddark")
            # collar insignia
            cv.set(22, 50, "gold")
            cv.set(23, 50, "golddark")
            cv.set(mirror(22), 50, "golddark")
            cv.set(mirror(23), 50, "brassdark")
        if style == "cardigan":
            acc = lk.accent or "bone"
            for y in (53, 58, 63):
                cv.set(int(CX - 2 - (y - 44) * 0.35) - 2, y, acc)
        if style == "coat":
            # breast pocket with a pen
            cv.hline(38, 55, 6, top[1])
            cv.set(40, 53, "signalred")
            cv.set(40, 54, "signalred")
        return

    if style in ("tank", "gown"):
        sk = b.skin
        for y in range(44, S):
            for x in range(S):
                if not torso_mask(x, y):
                    continue
                d = abs(x + 0.5 - CX)
                if style == "tank":
                    bare = d > 12.5 or (d < 7.5 and y < 51 + (7.5 - d) * 0.5)
                else:
                    # off-the-shoulder velvet: bare above a sweetheart line
                    bare = y < 50 - abs(d - 5.5) * 0.35 or (d < 3.5 and y < 54 - d)
                if bare:
                    v = light(x, y, CX, 52, 26, 16) - (0.1 if d > 12.5 and style == "tank" else 0)
                    cv.set(x, y, q(sk, clamp(0.25 + v * 0.6), x, y, 0.25))
        if style == "tank":
            # strap edges
            for y in range(45, S):
                for sx in (int(CX - 13), int(CX + 12)):
                    if torso_mask(sx, y):
                        cv.set(sx, y, top[1] if sx > CX else top[2])
        else:
            # velvet sheen across the bodice
            for y in range(50, S):
                for x in range(20, 44):
                    c = cv.get(x, y)
                    if c in top and hash2(x // 2, y // 3, 4) < 0.18:
                        cv.set(x, y, top[min(3, top.index(c) + 1)])
        if lk.necklace:
            nr = [darker(lk.necklace, 2), darker(lk.necklace), lk.necklace, lighter(lk.necklace)]
            if style == "gown":
                for i, x in enumerate(range(23, 42, 2)):
                    y = int(44 + ((x - CX) / 9.5) ** 2 * -3.5 + 5)
                    cv.set(x, y, nr[3] if x < 32 else nr[2])
                    cv.set(x + 1, y, nr[1])
                    cv.set(x, y + 1, nr[0])
            else:
                for i in range(12):
                    cv.set(25 + i // 2, 44 + i, nr[2] if i % 3 else nr[1])
                    cv.set(mirror(25 + i // 2), 44 + i, nr[1])
                cv.rect(30, 56, 5, 3, "chrome")
                cv.hline(30, 56, 5, "white")
                cv.hline(30, 58, 5, "steel")
                cv.set(29, 57, "steel")
        return

    if style == "dress":
        # round white collar + apron bib
        for y in range(45, 51):
            for x in range(S):
                d = abs(x + 0.5 - CX)
                if torso_mask(x, y) and 5.5 <= d + (y - 45) * 0.9 <= 11 and y <= 49:
                    cv.set(x, y, q(ur, 0.8 - (x + 0.5 - CX) / 20, x, y, 0.2))
        if lk.apron:
            a, ash = lk.apron
            ar = [darker(ash), ash, a, "white"]
            for y in range(55, S):
                for x in range(23, 41):
                    cv.set(x, y, q(ar, 0.75 - (x - 23) / 40, x, y, 0.2))
            cv.hline(23, 55, 18, ar[1])
            for y in range(46, 55):
                sx = 21 + (y - 46) // 4
                cv.set(sx, y, ar[2])
                cv.set(sx + 1, y, ar[1])
                cv.set(mirror(sx), y, ar[1])
                cv.set(mirror(sx + 1), y, ar[0])
        return

    # shirt / sweater: crew neck rib
    for x in range(S):
        for y in range(45, 50):
            d = abs(x + 0.5 - CX)
            if torso_mask(x, y) and 5 <= d <= 7.5 and y <= 46 + (7.5 - d):
                cv.set(x, y, top[3] if x < 32 else top[1])


def draw_ears(cv: Canvas, b: Bust) -> None:
    for cx in (19.5, 44.5):
        for y in range(25, 36):
            for x in range(16, 48):
                if ell(x, y, cx, 30, 2.2, 3.8) <= 1:
                    v = 0.55 if cx < 32 else 0.2
                    cv.set(x, y, q(b.skin, v, x, y))
        inner = 19 if cx < 32 else 44
        cv.set(inner, 29, b.skin[1])
        cv.set(inner, 30, b.skin[1])


def draw_face(cv: Canvas, b: Bust) -> None:
    for y in range(8, 46):
        for x in range(14, 50):
            if face_mask(b, x, y):
                v = light(x, y, CX, 27, 13.5, 17)
                # cheekbones catch light, jaw edge goes darker
                if y > 38:
                    v -= 0.08 * (y - 38)
                idx = 1 + v * 3.4
                c = b.skin[max(1, min(4, int(round(idx + (bayer(x, y) - 0.5) * 0.12))))]
                cv.set(x, y, c)
    sk = b.skin
    # eye sockets
    for x in range(23, 30):
        sym(cv, x, 27, sk[2] if cv.get(x, 27) != sk[1] else sk[1], sk[1])
    # nose
    for y in range(30, 35):
        cv.set(31, y, sk[4])
        cv.set(33, y, sk[2])
    cv.set(33, 34, sk[1])
    cv.set(31, 34, sk[5])
    cv.set(32, 34, sk[4])
    cv.set(30, 35, sk[1])
    cv.set(31, 35, sk[2])
    cv.set(32, 35, sk[2])
    cv.set(33, 35, sk[1])
    cv.set(34, 35, sk[2])
    # forehead and cheek highlights
    for x, y in ((26, 21), (27, 21), (27, 20), (25, 33), (26, 33)):
        cv.set(x, y, sk[5] if y < 30 else sk[4])
    # philtrum / chin
    cv.set(32, 36, sk[2])
    cv.hline(30, 41, 4, sk[2])
    cv.set(30, 40, sk[4])
    if b.look.blush:
        for x, y in ((24, 34), (25, 34), (24, 35), (38, 34), (39, 34), (39, 35)):
            cv.set(x, y, "blush" if x < 32 else "salmon")
    if b.stubble:
        for y in range(36, 44):
            for x in range(22, 42):
                if face_mask(b, x, y) and hash2(x, y, 3) < 0.35 and not (29 <= x <= 34 and 37 <= y <= 39):
                    c = cv.get(x, y)
                    if c in sk:
                        cv.set(x, y, sk[max(0, sk.index(c) - 1)])
    if b.age >= 1:
        cv.line(29, 36, 28, 38, sk[2])
        cv.line(34, 36, 35, 38, sk[1])
        sym(cv, 22, 30, sk[2], sk[1])
        sym(cv, 22, 31, sk[2], sk[1])
    if b.age >= 2:
        cv.hline(27, 19, 10, sk[2])
        cv.hline(28, 17, 8, sk[2])
        sym(cv, 25, 32, sk[2], sk[1])
        sym(cv, 26, 32, sk[2], sk[1])
        cv.set(28, 39, sk[2])
        cv.set(35, 39, sk[1])


def draw_eyes(cv: Canvas, b: Bust, expr: str) -> None:
    sk = b.skin
    lash = darker(b.look.hair[0]) if b.look.hair_style != "bald" else "soot"
    lash = "soot" if b.look.hair[1] in ("hairwhite", "hairgrey") else lash
    iris = [darker(b.eye), b.eye, lighter(b.eye)]
    for side in (0, 1):
        xs = [25, 26, 27, 28] if side == 0 else [mirror(x) for x in (25, 26, 27, 28)]
        xs.sort()
        inner = xs[-1] if side == 0 else xs[0]
        outer = xs[0] if side == 0 else xs[-1]
        white = "bone" if side == 0 else "stucco"
        if expr == "happy":
            # smiling eyes: closed upward arcs
            for x in xs:
                cv.set(x, 29, lash)
            cv.set(outer, 30, lash)
            cv.set(inner, 30, lash)
            cv.set(outer, 29, sk[3])
            cv.set(inner, 29, sk[3])
            for x in xs[1:3]:
                cv.set(x, 28, lash)
                cv.set(x, 30, sk[4] if side == 0 else sk[3])
            for x in xs:
                cv.set(x, 31, sk[2])
            continue
        wide = expr == "worried"
        top = 28 if wide else 29
        for x in xs:
            cv.set(x, top - 1 if wide else top - 1, lash if x != outer or not wide else sk[2])
        for y in range(top, 31):
            for x in xs:
                cv.set(x, y, white)
        ix = xs[1:3]
        for y in range(top, 31):
            cv.set(ix[0], y, iris[1])
            cv.set(ix[1], y, iris[0])
        cv.set(ix[0] if side == 0 else ix[1], 30, "ink")
        cv.set(ix[1] if side == 0 else ix[0], 30, iris[0])
        cv.set(ix[0], top, "white")
        cv.set(outer, top - 1, lash)
        cv.set(outer + (-1 if side == 0 else 1), top - 1 if not wide else top, lash)
        for x in xs:
            cv.set(x, 31, sk[2] if b.age else sk[3])


def draw_brows(cv: Canvas, b: Bust, expr: str) -> None:
    hb = b.look.hair
    c = hb[0] if b.look.hair_style not in ("bald",) else "hairgrey"
    if b.look.hair[1] in ("hairwhite",):
        c = "hairgrey" if b.look.hair_style != "wild" else "hairwhite"
    thick = b.look.moustache or b.look.hair_style in ("wild", "short", "peaked", "bald")
    for side in (0, 1):
        xs = [24, 25, 26, 27, 28]
        for i, x in enumerate(xs):
            if expr == "worried":
                y = 26 - (1 if i >= 3 else 0) - (1 if i == 4 else 0)
            elif expr == "happy":
                y = 25 + (1 if i in (0, 4) else 0)
            else:
                y = 26 if i < 4 else 26
                if i == 0:
                    y = 27
            px = x if side == 0 else mirror(x)
            col = c if side == 0 else darker(c) if c not in ("hairwhite",) else "hairgrey"
            cv.set(px, y, col)
            if thick and i < 4:
                cv.set(px, y - 1, col if i in (1, 2) else lighter(col) if side == 0 else col)
    if expr == "worried":
        cv.set(31, 24, b.skin[2])
        cv.set(32, 24, b.skin[2])


def draw_mouth(cv: Canvas, b: Bust, expr: str) -> None:
    sk = b.skin
    lip = "lips" if b.look.blush else sk[1]
    dark = "wine" if b.look.blush else sk[0]
    if expr == "happy":
        cv.hline(29, 38, 6, dark)
        cv.set(28, 37, dark)
        cv.set(35, 37, dark)
        cv.hline(30, 39, 4, "bone")
        cv.set(33, 39, "stucco")
        cv.hline(30, 40, 4, lip)
        cv.set(29, 39, dark)
        cv.set(34, 39, dark)
        cv.set(27, 36, sk[2])
        cv.set(36, 36, sk[1])
        return
    if expr == "worried":
        cv.hline(30, 38, 4, dark)
        cv.set(29, 39, dark)
        cv.set(34, 39, dark)
        cv.hline(31, 39, 2, lip)
        cv.hline(31, 40, 2, sk[4])
        return
    cv.hline(29, 38, 6, dark)
    cv.set(29, 38, sk[1])
    cv.set(34, 38, sk[1])
    cv.hline(30, 39, 4, lip)
    cv.set(30, 39, sk[2])
    cv.hline(31, 40, 2, sk[4])


def draw_beard(cv: Canvas, b: Bust) -> None:
    """Full beard along the jaw and over the chin; the mouth stays a dark slot."""
    hr = r4(b.look.hair)
    for y in range(31, 50):
        for x in range(14, 50):
            d = abs(x + 0.5 - CX)
            on_jaw = face_mask(b, x, y) and (y >= 37 or d > 10.5 - (y - 31) * 0.4)
            under = ell(x, y, CX, 42, b.jaw - 0.5, 7.5) <= 1
            if not (on_jaw or under):
                continue
            if 29 <= x <= 34 and 37 <= y <= 39:
                continue  # lips
            v = light(x, y, CX, 36, 14, 14)
            s = hash2(int((x + 0.5 - CX) * 0.8), y // 2, 13)
            cv.set(x, y, q(hr, clamp(v * 0.9 + (s - 0.5) * 0.45), x, y, 0.4))
    cv.hline(29, 38, 6, hr[0])
    cv.hline(30, 39, 4, "lips" if b.look.blush else b.skin[1])


def draw_moustache(cv: Canvas, b: Bust) -> None:
    hr = r4(b.look.hair) if b.look.hair_style not in ("bald",) else ["soildark", "hairdark", "hair", "beard"]
    if b.look.hair_style == "bald":
        hr = ["hairdark", "hair", "beard", "hairgrey"]
    for y in range(35, 39):
        for x in range(27, 37):
            d = abs(x + 0.5 - CX)
            if (y == 35 and d < 3.5) or (y == 36 and d < 4.6) or (y == 37 and 1.2 < d < 5) or (y == 38 and 3 < d < 5):
                v = 0.85 - (x - 27) / 12 - (y - 35) * 0.12
                cv.set(x, y, q(hr, clamp(v), x, y, 0.4))
    cv.set(32, 35, hr[1])


# ---------------------------------------------------------------- hair
def hair_ramp(b: Bust) -> list[str]:
    return r4(b.look.hair)


def hair_v(x: int, y: int, cy: float = 24, rx: float = 15, ry: float = 15.5) -> float:
    v = 0.22 + 0.78 * light(x, y, CX, cy, rx, ry)
    strand = hash2(int((x + 0.5 - CX) * 0.9 + y * 0.15), 0, 11)
    return clamp(v + (strand - 0.5) * 0.35)


def hairline(x: int, base: float = 18.5) -> float:
    d = abs(x + 0.5 - CX)
    return base + max(0.0, d - 6.5) * 1.1


def hair_back(cv: Canvas, b: Bust) -> None:
    st = b.look.hair_style
    hr = hair_ramp(b)
    if st == "bald":
        gr = ["graphite", "gunsmoke", "hairgrey", "fog"]
        for y in range(20, 34):
            for x in range(16, 26):
                if ell(x, y, 20.5, 27, 3.6, 7) <= 1:
                    s = hash2(x, y // 2, 3)
                    cv.set(x, y, q(gr, clamp(0.75 - (y - 20) / 30 + (s - 0.5) * 0.4), x, y, 0.3))
                    mx = mirror(x)
                    cv.set(mx, y, q(gr, clamp(0.4 - (y - 20) / 30 + (s - 0.5) * 0.4), mx, y, 0.3))
    if st == "long":
        for y in range(12, 58):
            for x in range(14, 50):
                d = abs(x + 0.5 - CX)
                w = 16.5 if y < 40 else 16.5 - (y - 40) * 0.25
                if ell(x, y, CX, 24, 16.5, 14) <= 1 or (y >= 24 and d <= w and y < 56 - (d > 14) * 2):
                    v = hair_v(x, y, 30, 18, 26) - 0.2
                    cv.set(x, y, q(hr, v, x, y, 0.4))
    elif st == "bun":
        for y in range(2, 18):
            for x in range(20, 44):
                if ell(x, y, CX, 10, 7.5, 6.5) <= 1:
                    v = light(x, y, CX, 10, 7.5, 6.5)
                    s = hash2(int((x - 32) * 0.7 - (y - 10) * 0.7), 0, 5)
                    cv.set(x, y, q(hr, clamp(v + (s - 0.5) * 0.3), x, y, 0.3))
    elif st == "wild":
        for y in range(5, 44):
            for x in range(6, 58):
                ang = math.atan2(y + 0.5 - 24, x + 0.5 - CX)
                rr = 17.5 + 3.0 * math.sin(ang * 7 + 1.3) + 1.5 * math.sin(ang * 13)
                dx, dy = (x + 0.5 - CX) / 1.15, (y + 0.5 - 24)
                if dx * dx + dy * dy <= rr * rr and y < 40 - (abs(x + 0.5 - CX) < 12) * 6:
                    v = light(x, y, CX, 22, 21, 19)
                    s = hash2(int(ang * 9), int(math.hypot(dx, dy) / 3), 2)
                    cv.set(x, y, q(hr, clamp(v + (s - 0.5) * 0.5), x, y, 0.5))
    elif st == "scarf":
        hat = b.look.hat
        sr = [darker(hat[0]), hat[0], hat[1], hat[2]]
        for y in range(8, 54):
            for x in range(10, 54):
                inside = ell(x, y, CX, 25, 16.5, 17.5) <= 1
                d = abs(x + 0.5 - CX)
                # drape down to the knot under the chin
                drape = 30 <= y <= 50 and d <= 15.5 - max(0, y - 40) * 0.9
                if inside or drape:
                    v = light(x, y, CX, 26, 18, 20)
                    cv.set(x, y, q(sr, v, x, y, 0.4))


def hair_front(cv: Canvas, b: Bust) -> None:
    st = b.look.hair_style
    hr = hair_ramp(b)
    if st == "bald":
        # crown shine and grey fringe over the ears
        for x, y in ((25, 15), (26, 15), (27, 14), (24, 16), (26, 14)):
            cv.set(x, y, b.skin[5])
        return
    if st == "scarf":
        hat = b.look.hat
        sr = [darker(hat[0]), hat[0], hat[1], hat[2]]
        # grey hair peeking at the forehead
        for x in range(24, 40):
            y = int(19 + abs(x + 0.5 - CX) * 0.15)
            cv.set(x, y, "hairwhite" if x < 32 else "hairgrey")
            cv.set(x, y - 1, "hairgrey" if x < 32 else darker("hairgrey"))
        # scarf front edge (folded hem) framing the face
        for y in range(10, 48):
            for x in range(10, 54):
                if ell(x, y, CX, 25, 16.5, 17.5) <= 1 or (30 <= y <= 50 and abs(x + 0.5 - CX) <= 15.5 - max(0, y - 40) * 0.9):
                    on_face = face_mask(b, x, y) and y > 17
                    if not on_face and (y < 18 or abs(x + 0.5 - CX) > 9.5 or y > 43):
                        v = light(x, y, CX, 26, 18, 20)
                        cv.set(x, y, q(sr, v, x, y, 0.4))
        # hem line
        for y in range(10, 46):
            for x in range(12, 52):
                c = cv.get(x, y)
                if c in sr and any(cv.get(x + dx, y + dy) in b.skin for dx, dy in ((1, 0), (-1, 0), (0, 1))):
                    cv.set(x, y, sr[3] if x < 32 else sr[2])
        # knot
        for y in range(43, 51):
            for x in range(26, 39):
                if ell(x, y, CX, 46.5, 5.5, 3.6) <= 1:
                    cv.set(x, y, q(sr, light(x, y, CX, 46, 5.5, 4), x, y, 0.2))
        for x, y in ((28, 51), (27, 52), (29, 52), (36, 51), (37, 52), (35, 52)):
            cv.set(x, y, sr[2] if x < 32 else sr[1])
        # flower print
        for y in range(8, 53):
            for x in range(8, 56):
                c = cv.get(x, y)
                if c in sr and hash2(x // 4, y // 4, 9) < 0.45 and x % 4 == (y // 4) % 2 * 2 + 1 and y % 4 == 1:
                    cv.set(x, y, hat[3])
                    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                        if cv.get(x + dx, y + dy) in sr:
                            cv.set(x + dx, y + dy, "bone" if c != sr[0] else "linen")
        return
    if st == "peaked":
        hat = b.look.hat
        cr = [darker(hat[0]), hat[0], hat[1], hat[2]]
        # short sideburns
        for y in range(21, 27):
            for x in (20, 21):
                if y < 26 or x == 21:
                    cv.set(x, y, hr[2] if x == 21 and y < 24 else hr[1])
                    cv.set(mirror(x), y, hr[1] if y < 24 else hr[0])
        # crown (wider than the head, flat top)
        for y in range(5, 20):
            for x in range(13, 51):
                d = abs(x + 0.5 - CX)
                if ell(x, y, CX, 12, 18.5, 7.5) <= 1 or (12 <= y <= 19 and d <= 14.5 - (y - 12) * 0.2):
                    v = light(x, y, CX - 3, 10, 22, 10)
                    cv.set(x, y, q(cr, v, x, y, 0.3))
        # band
        band = [darker(hat[3], 2), darker(hat[3]), hat[3], lighter(hat[3])]
        for y in (16, 17, 18):
            for x in range(18, 46):
                if cv.get(x, y) in cr:
                    cv.set(x, y, q(band, 0.8 - (x - 18) / 36 - (y - 16) * 0.1, x, y, 0.2))
        # badge
        for x, y, c in ((31, 13, "gold"), (32, 13, "golddark"), (31, 14, "golddark"), (32, 14, "brassdark"),
                        (30, 14, "gold"), (33, 14, "brassdark"), (31, 15, "brassdark"), (32, 15, "brassdark")):
            cv.set(x, y, c)
        # visor
        for x in range(20, 44):
            if face_mask(b, x, 21):
                cv.set(x, 21, b.skin[1] if x > 28 else b.skin[2])
        for y in range(19, 22):
            for x in range(16, 48):
                if ell(x, y, CX, 18.0, 14.5, 3.2) <= 1 and y >= 19:
                    cv.set(x, y, "soot" if y > 19 else "coal")
        cv.hline(21, 20, 9, "graphite")
        cv.hline(23, 20, 4, "gunmetal")
        return
    if st in ("hardhat", "cap"):
        hat = b.look.hat
        cr = [darker(hat[0]), hat[0], hat[1], hat[2]]
        # hair at the temples / over the ears under the brim
        for y in range(19, 30):
            for x in (18, 19, 20, 21):
                if ell(x, y, CX, 26, 14.5, 14) <= 1:
                    cv.set(x, y, q(hr, 0.7 - (y - 19) / 22, x, y, 0.3))
                    cv.set(mirror(x), y, q(hr, 0.35 - (y - 19) / 30, mirror(x), y, 0.3))
        if st == "hardhat":
            for y in range(2, 21):
                for x in range(10, 54):
                    if ell(x, y, CX, 19, 16.5, 16) <= 1 and y < 19:
                        v = light(x, y, CX - 2, 14, 18, 14)
                        cv.set(x, y, q(cr, clamp(v + 0.1), x, y, 0.3))
            # moulded centre ridge
            for y in range(4, 19):
                cv.set(31, y, cr[3]); cv.set(32, y, cr[3] if y < 8 else cr[2]); cv.set(33, y, cr[1])
            # brim, wide, seen slightly from above
            for y in range(16, 23):
                for x in range(8, 56):
                    if ell(x, y, CX, 19.0, 22.5, 3.6) <= 1:
                        top = y < 19
                        cv.set(x, y, q(cr, (0.85 if top else 0.3) - (x - 8) / 140, x, y, 0.2))
            cv.hline(11, 22, 42, cr[0])
            # safety sticker + rivets
            cv.rect(38, 10, 4, 3, hat[3]); cv.hline(38, 10, 4, lighter(hat[3]))
            for (x, y) in ((22, 15), (42, 15)):
                cv.set(x, y, cr[0])
            # shade from the brim on the forehead
            for x in range(18, 46):
                for y in (23, 24):
                    c = cv.get(x, y)
                    if c in b.skin and c != b.skin[0]:
                        cv.set(x, y, b.skin[max(0, b.skin.index(c) - 2 + (y - 23))])
            return
        # flat cap (kepka): broad soft crown pulled forward, short stiff peak
        for y in range(5, 22):
            for x in range(10, 54):
                if ell(x, y, CX + 1, 16.0, 16.0, 7.8) <= 1 and y < 21:
                    v = light(x, y, CX - 4, 11, 20, 10)
                    s = hash2(x // 2, y, 31)
                    cv.set(x, y, q(cr, clamp(v + (s - 0.5) * 0.18), x, y, 0.3))
        cv.line(20, 13, 30, 8, cr[3])          # crown seam catching the light
        cv.set(33, 7, cr[0]); cv.set(32, 7, cr[1])  # button
        for y in range(18, 23):
            for x in range(14, 50):
                if ell(x, y, CX, 20.5, 14.0, 2.4) <= 1:
                    cv.set(x, y, cr[0] if y > 20 else cr[1])
        for x in range(18, 46):
            c = cv.get(x, 23)
            if c in b.skin:
                cv.set(x, 23, b.skin[max(0, b.skin.index(c) - 2)])
        return
    if st == "wild":
        # high forehead: thin wisps across the top, bushy at the temples
        for y in range(10, 24):
            for x in range(14, 50):
                d = abs(x + 0.5 - CX)
                if face_mask(b, x, y) and y < hairline(x, 13) and (d > 5 or hash2(x, y, 4) < 0.35):
                    cv.set(x, y, q(hr, hair_v(x, y), x, y, 0.5))
        return
    # cap of hair over the cranium (short / long / bun)
    base = {"short": 18.0, "long": 18.5, "bun": 19.0}.get(st, 18.5)
    for y in range(6, 40):
        for x in range(12, 52):
            in_cap = ell(x, y, CX, 24, 14.2, 15) <= 1 and y < hairline(x, base)
            if st == "short":
                fringe = 1 if hash2(x, 0, 8) < 0.45 else 0
                in_cap = ell(x, y, CX, 24.5, 13.8, 14.6) <= 1 and y < hairline(x, base) + fringe
            if st == "long":
                # side parting: fringe sweeps from the left over the right temple
                sweep = base + (x - 22) * 0.18 if x > 22 else base
                in_cap = ell(x, y, CX, 24, 14.5, 15) <= 1 and y < max(sweep, hairline(x, base))
                in_cap = in_cap or (abs(x + 0.5 - CX) > 11.5 and 22 <= y <= 39 and ell(x, y, CX, 28, 15.5, 20) <= 1)
            if st == "bun":
                in_cap = ell(x, y, CX, 24, 14, 14.6) <= 1 and y < hairline(x, base)
                in_cap = in_cap or (abs(x + 0.5 - CX) > 11.8 and 20 <= y <= 31 and ell(x, y, CX, 26, 14.2, 17) <= 1)
            if in_cap:
                v = hair_v(x, y)
                cv.set(x, y, q(hr, v, x, y, 0.4))
    if st == "bun":
        for y in range(10, 19):
            cv.set(31, y, hr[0])
    if st == "long":
        cv.line(22, 15, 27, 19, hr[3])
        cv.line(36, 13, 41, 19, hr[0])


def draw_glasses(cv: Canvas, b: Bust) -> None:
    fr, fr2 = "gunmetal", "graphite"
    for cx in (26.5, 37.5):
        for y in range(25, 34):
            for x in range(21, 43):
                e = ell(x, y, cx + 0.5, 29.5, 4.4, 3.6)
                if 0.62 <= e <= 1.0:
                    cv.set(x, y, fr if cx < 32 else fr2)
    cv.hline(30, 28, 4, fr)
    cv.set(23, 27, "frost")
    cv.set(34, 27, "frost")
    cv.hline(18, 28, 4, fr2)
    cv.hline(42, 28, 4, fr2)


# ---------------------------------------------------------------- backdrops
def backdrop(b: Bust) -> Canvas:
    cv = Canvas(S, S)
    d, m, l = b.bg
    r = [darker(d), d, m, l]
    kind = b.backdrop
    for y in range(S):
        for x in range(S):
            # soft spotlight behind the head, upper-left
            v = 0.85 - math.hypot(x - 22, y - 16) / 70
            cv.set(x, y, q(r, clamp(v), x, y, 0.0))
    if kind == "tiles":
        for y in range(S):
            for x in range(S):
                if x % 8 == 0 or y % 8 == 0:
                    cv.set(x, y, darker(cv.get(x, y)))
                elif x % 8 == 1 and y % 8 == 1:
                    cv.set(x, y, lighter(cv.get(x, y)))
    elif kind == "bar":
        for i, (x0, h, c) in enumerate(((5, 12, "seagreen"), (10, 9, "amber"), (14, 13, "wine"), (48, 11, "jade"),
                                        (53, 8, "honey"), (57, 12, "seagreen"))):
            for y in range(34 - h, 34):
                w = 2 if y < 34 - h + 3 else 3
                for x in range(x0, x0 + w):
                    cv.set(x, y, c if x == x0 + 1 and y > 34 - h + 3 else darker(c))
            cv.set(x0 + 1, 34 - h + 4, lighter(c, 2))
        cv.rect(0, 34, S, 2, "bark")
        cv.hline(0, 34, S, "woodmid")
        for x, y in ((50, 8), (51, 9), (49, 9), (50, 10), (50, 9)):
            cv.set(x, y, "lamplight" if (x, y) == (50, 9) else "amber")
    elif kind == "station":
        cv.rect(0, 6, S, 22, "windowdark")
        for y in range(7, 27):
            for x in range(S):
                cv.set(x, y, q(["harbor", "window", "skydeep", "windowlight"], 0.9 - y / 36 - x / 140, x, y, 0.8))
        for x in range(0, S, 16):
            cv.rect(x, 6, 2, 22, "gunsmoke")
        cv.hline(0, 6, S, "coolgrey")
        cv.hline(0, 27, S, "graphite")
        cv.ellipse(9.5, 39.5, 5.5, 5.5, "graphite")
        cv.ellipse(9.5, 39.5, 4.5, 4.5, "bone")
        cv.ellipse(8.5, 38.5, 2.5, 2.5, "ivory")
        cv.vline(9, 36, 4, "ink")
        cv.hline(9, 39, 3, "ink")
        cv.vline(9, 30, 4, "gunsmoke")
    elif kind == "wallpaper":
        for y in range(S):
            for x in range(S):
                if (x + 2) % 9 == 0:
                    cv.set(x, y, darker(cv.get(x, y)))
                if (x + 2) % 9 == 4 and y % 7 == 3:
                    cv.set(x, y, "rosy")
                    cv.set(x, y + 1, darker(cv.get(x, y + 1)))
    elif kind == "garage":
        for y in range(S):
            for x in range(S):
                if x % 4 == 0:
                    cv.set(x, y, darker(cv.get(x, y)))
                elif x % 4 == 1:
                    cv.set(x, y, lighter(cv.get(x, y)))
        for x, y in ((6, 14), (7, 15), (8, 16), (9, 17), (55, 10), (56, 10), (55, 11)):
            cv.set(x, y, "rust")
        # hanging wrench
        cv.vline(52, 18, 12, "steel")
        cv.vline(53, 18, 12, "lead")
        cv.rect(50, 16, 6, 3, "steel")
        cv.set(52, 16, "graphite")
        cv.set(53, 16, "graphite")
    elif kind == "courtyard":
        # birch leaves and a sky gap
        for y in range(S):
            for x in range(S):
                n = hash2(x // 3, y // 3, 21)
                if y < 30 and n < 0.28 and (x < 16 or x > 46):
                    cv.set(x, y, "leafmid" if n < 0.14 else "leaflight")
        cv.rect(0, 36, S, S - 36, "plaster")
        for y in range(36, S):
            for x in range(S):
                cv.set(x, y, q(["mortardark", "grout", "putty", "stucco"], 0.8 - y / 120 - x / 160, x, y, 0.1))
        cv.hline(0, 36, S, "stucco")
    elif kind == "sea":
        for y in range(S):
            for x in range(S):
                if y < 30:
                    cv.set(x, y, q(["dusk", "twilight", "sunset", "afterglow"], clamp(y / 30 + 0.05), x, y, 0.8))
                else:
                    cv.set(x, y, q(["abyss", "deepwater", "harbor", "lagoon"], 0.7 - (y - 30) / 50, x, y, 0.6))
                    if hash2(x // 3, y, 6) < 0.12:
                        cv.set(x, y, "waterlight")
        for x in range(40, 64):
            for y in range(22, 30):
                if (x - 52) ** 2 / 100 + (y - 30) ** 2 / 50 <= 1:
                    cv.set(x, y, "pinedark")
        cv.set(55, 18, "pinedark")
        cv.rect(54, 19, 2, 4, "bark")
        cv.rect(51, 18, 7, 2, "pine")
    else:
        _story_backdrop(cv, kind)
    return cv


def _story_backdrop(cv: Canvas, kind: str) -> None:
    """Backdrops for the story cast (casino, offices, beach, cemetery...)."""
    if kind == "casino":
        # red velvet curtain in heavy folds, gold rope, a row of marquee bulbs
        vr = ["void", "oxblood", "burgundy", "maroon", "crimson"]
        for y in range(S):
            for x in range(S):
                fold = 0.5 + 0.5 * math.sin(x * 0.55 + math.sin(y * 0.08) * 0.8)
                v = fold * 0.75 + 0.2 - y / 220 - abs(x - 22) / 240
                cv.set(x, y, q(vr, clamp(v), x, y, 0.5))
        # gold tie-backs gathering the curtain at either side
        for x0 in (0, 50):
            for x in range(x0, x0 + 14):
                y = int(36 + 3 * math.sin((x - x0) / 14 * math.pi))
                cv.set(x, y, "gold"); cv.set(x, y + 1, "golddark")
                if x % 3 == 0:
                    cv.set(x, y + 1, "honey")
            tx = 12 if x0 == 0 else 51
            cv.rect(tx, 38, 2, 6, "gold"); cv.vline(tx + 1, 38, 6, "golddark")
            for k in range(4):
                cv.set(tx - 1 + k, 44, "brassdark" if k % 2 else "gold")
        cv.rect(0, 0, S, 8, "soot")
        cv.hline(0, 7, S, "golddark"); cv.hline(0, 8, S, "brassdark")
        for x in range(3, S, 6):
            on = (x // 6) % 2 == 0
            cv.set(x, 3, "lamplight" if on else "amber"); cv.set(x + 1, 3, "cream" if on else "honey")
            cv.set(x, 4, "amber"); cv.set(x + 1, 4, "lamplight" if on else "amber")
    elif kind == "office":
        # wall of document binders, two shelves, warm desk light
        cv.rect(0, 0, S, S, "toast")
        for y in range(S):
            for x in range(S):
                cv.set(x, y, q(["umber", "sepia", "toast", "tan"], clamp(0.75 - math.hypot(x - 20, y - 14) / 70), x, y, 0.2))
        spines = ["navy", "burgundy", "slategreen", "ochre", "indigo", "maroon", "olive", "storm"]
        for sy, sh in ((5, 18), (29, 18)):
            cv.rect(0, sy + sh, S, 3, "bark"); cv.hline(0, sy + sh, S, "woodlight")
            x = 0
            i = 0
            while x < S:
                w = 3 + int(hash2(i, sy, 1) * 3)
                c = spines[int(hash2(i, sy, 2) * len(spines))]
                top = sy + int(hash2(i, sy, 3) * 3)
                for xx in range(x, min(S, x + w)):
                    for yy in range(top, sy + sh):
                        cv.set(xx, yy, lighter(c) if xx == x else (darker(c) if xx == x + w - 1 else c))
                    cv.set(xx, sy + sh - 6, "bone")
                    cv.set(xx, sy + sh - 5, "linen")
                x += w + (1 if hash2(i, sy, 4) < 0.3 else 0)
                i += 1
    elif kind == "counter":
        # institutional green wall, a numbered queue sign and a clock
        for y in range(S):
            for x in range(S):
                base = 0.7 - y / 150
                c = q(["slategreen", "oxidized", "sage", "lichen"], clamp(base), x, y, 0.2)
                if y > 40:
                    c = q(["thicket", "slategreen", "oxidized", "sage"], clamp(0.55 - (y - 40) / 60), x, y, 0.2)
                cv.set(x, y, c)
        cv.hline(0, 40, S, "lichen"); cv.hline(0, 41, S, "thicket")
        cv.rect(46, 6, 16, 11, "soot"); cv.frame(46, 6, 16, 11, "steel")
        from shapes import text as _t
        _t(cv, 48, 9, "47", "signalred")
        cv.set(56, 10, "coral"); cv.set(57, 12, "coral")
        cv.ellipse(9.5, 11.5, 6, 6, "graphite")
        cv.ellipse(9.5, 11.5, 5, 5, "bone")
        cv.vline(9, 8, 4, "ink"); cv.hline(9, 11, 3, "ink")
        cv.rect(2, 26, 12, 9, "paper"); cv.frame(2, 26, 12, 9, "putty")
        for yy in (28, 30, 32):
            cv.hline(4, yy, 8, "ash")
    elif kind == "factory":
        # sodium-lit hall: girders, hazard band, haze
        for y in range(S):
            for x in range(S):
                v = 0.8 - math.hypot(x - 18, y - 10) / 60
                cv.set(x, y, q(["coal", "graphite", "steeldark", "lead", "amber"], clamp(v), x, y, 0.5))
        for gx in (4, 52):
            cv.rect(gx, 0, 6, 46, "steeldark"); cv.vline(gx, 0, 46, "lead"); cv.vline(gx + 5, 0, 46, "soot")
            for y in range(4, 46, 8):
                cv.line(gx + 1, y, gx + 4, y + 6, "iron")
        cv.rect(0, 14, S, 3, "steeldark"); cv.hline(0, 14, S, "lead")
        for y in range(46, 52):
            for x in range(S):
                cv.set(x, y, "signalyellow" if ((x + y) // 4) % 2 == 0 else "coal")
        cv.ellipse(30, 4, 6, 2, "lamplight"); cv.ellipse(30, 4, 3, 1, "cream")
    elif kind == "lifeguard":
        # bright noon: sky, a band of river, a red-and-white flag
        for y in range(S):
            for x in range(S):
                if y < 34:
                    c = q(["skydeep", "skymid", "sky", "cloud"], clamp(0.3 + y / 40), x, y, 0.6)
                    if 6 < y < 12 and 34 < x < 60 and hash2(x // 3, y // 2, 3) < 0.55:
                        c = "cloud"
                elif y < 44:
                    c = q(["harbor", "lagoon", "river", "waterlight"], clamp(0.75 - (y - 34) / 20), x, y, 0.6)
                    if hash2(x // 3, y, 7) < 0.15:
                        c = "foam"
                else:
                    c = q(["tan", "biscuit", "sand", "cream"], clamp(0.8 - (y - 44) / 30), x, y, 0.3)
                cv.set(x, y, c)
        cv.vline(7, 6, 40, "woodmid"); cv.vline(8, 6, 40, "bark")
        for y in range(6, 18):
            for x in range(9, 19 - (y - 6) // 3):
                cv.set(x, y, "signalred" if (y - 6) // 6 == 0 else "ivory")
    elif kind == "bakery":
        # kiosk shelves stacked with loaves and batons
        for y in range(S):
            for x in range(S):
                cv.set(x, y, q(["trunkshadow", "bark", "barkmid", "woodmid"], clamp(0.7 - math.hypot(x - 22, y - 14) / 60), x, y, 0.3))
        loaf = ["umber", "toast", "caramel", "biscuit", "cream"]
        for sy in (16, 36):
            cv.rect(0, sy, S, 3, "woodlight"); cv.hline(0, sy + 2, S, "bark")
            for i, lx in enumerate(range(2, S, 10)):
                for yy in range(sy - 7, sy):
                    for xx in range(lx, lx + 8):
                        if ell(xx, yy, lx + 4, sy - 3, 4.2, 3.4) <= 1:
                            v = light(xx, yy, lx + 4, sy - 3, 4.2, 3.4)
                            cv.set(xx, yy, q(loaf, v, xx, yy, 0.4))
                for k in range(3):
                    cv.set(lx + 2 + k * 2, sy - 5 + k % 2, "sawdust")
        for y in range(44, S):
            cv.line(0, y, 6, y - 10, "caramel") if y % 9 == 0 else None
    elif kind == "cemetery":
        # overcast sky, birch trunks, the top of a painted iron cross
        for y in range(S):
            for x in range(S):
                cv.set(x, y, q(["coolgrey", "fog", "mist", "silver"], clamp(0.85 - y / 80), x, y, 0.6))
        for tx in (5, 54, 59):
            for y in range(S):
                w = 3 if tx != 59 else 2
                for xx in range(tx, tx + w):
                    c = "bone" if xx == tx else ("fog" if xx < tx + w - 1 else "ash")
                    if hash2(xx // 2, y // 3, tx) < 0.2:
                        c = "soot"
                    cv.set(xx, y, c)
        for y in range(0, 22):
            for x in range(0, 16):
                if hash2(x // 2, y // 2, 8) < 0.3 and y < 18:
                    cv.set(x, y, "leafmid" if hash2(x, y, 9) < 0.5 else "leafyellow")
        cr = ["navy", "denimmid", "periwinkle"]
        cv.rect(47, 30, 2, 34, cr[1]); cv.vline(47, 30, 34, cr[2])
        cv.rect(42, 36, 12, 2, cr[1]); cv.hline(42, 36, 12, cr[2])
        cv.rect(44, 44, 8, 2, cr[1])
        cv.ellipse(48, 37, 3.5, 3.5, None)
    elif kind == "customs":
        # open field sky behind a red-and-white boom barrier
        for y in range(S):
            for x in range(S):
                if y < 40:
                    c = q(["horizon", "skymid", "sky", "cloud"], clamp(0.2 + y / 45), x, y, 0.6)
                else:
                    c = q(["olive", "drygrass", "hay"], clamp(0.8 - (y - 40) / 30), x, y, 0.5)
                cv.set(x, y, c)
        for x in range(S):
            for k in range(4):
                y = 30 + k - x // 9
                if 0 <= y < S:
                    cv.set(x, y, ("signalred" if (x // 6) % 2 else "ivory") if k < 3 else "graphite")
        cv.rect(52, 18, 12, 30, "ivory")
        for y in range(18, 48, 6):
            cv.rect(52, y, 12, 3, "signalgreen")
        cv.vline(52, 18, 30, "silver")


def frame(cv: Canvas) -> None:
    cv.frame(0, 0, S, S, "brassdark")
    cv.frame(1, 1, S - 2, S - 2, "soot")
    cv.hline(2, 2, S - 4, "graphite")
    cv.vline(2, 2, S - 4, "graphite")


# ---------------------------------------------------------------- busts
BUSTS: dict[str, Bust] = {
    "nina": Bust(LOOKS["npc_nina"], eye="slateblue", jaw=10.5, age=2, backdrop="courtyard",
                 bg=("lichen", "seafoam", "mint")),
    "ivan": Bust(LOOKS["npc_ivan"], eye="beard", jaw=12.0, age=1, backdrop="tiles",
                 bg=("slateblue", "periwinkle", "horizon")),
    "olga": Bust(LOOKS["npc_olga"], eye="seagreen", jaw=10.4, age=1, backdrop="bar",
                 bg=("trunkshadow", "sepia", "umber")),
    "pavel": Bust(LOOKS["npc_pavel"], eye="slate", jaw=11.6, age=1, backdrop="station",
                  bg=("gunsmoke", "stone", "coolgrey")),
    "lena": Bust(LOOKS["npc_lena"], eye="jade", jaw=10.2, age=0, backdrop="wallpaper",
                 bg=("tan", "biscuit", "linen")),
    "sergei": Bust(LOOKS["npc_sergei"], skin=SKIN_TAN, eye="hair", jaw=12.0, age=0, stubble=True,
                   backdrop="garage", bg=("graphite", "lead", "iron")),
    "hopstein": Bust(LOOKS["npc_hopstein"], eye="slate", jaw=11.0, age=2, backdrop="sea",
                     bg=("dusk", "twilight", "sunset")),
    # story cast
    "barbu": Bust(LOOKS["npc_barbu"], eye="emerald", jaw=10.2, age=1, backdrop="casino",
                  bg=("oxblood", "burgundy", "maroon")),
    "gruzin": Bust(LOOKS["npc_gruzin"], eye="sepia", jaw=11.4, age=2, backdrop="office",
                   bg=("umber", "sepia", "toast")),
    "boris": Bust(LOOKS["npc_boris"], eye="umber", jaw=11.2, age=1, backdrop="counter",
                  bg=("slategreen", "oxidized", "sage")),
    "tamara": Bust(LOOKS["npc_tamara"], eye="slateblue", jaw=11.0, age=1, backdrop="factory",
                   bg=("graphite", "steeldark", "lead")),
    "mitya": Bust(LOOKS["npc_mitya"], skin=SKIN_TAN, eye="skymid", jaw=11.2, age=0, backdrop="lifeguard",
                  bg=("skymid", "sky", "cloud")),
    "dusya": Bust(LOOKS["npc_dusya"], eye="denimmid", jaw=12.2, age=1, backdrop="bakery",
                  bg=("bark", "barkmid", "woodmid")),
    "gleb": Bust(LOOKS["npc_gleb"], eye="slate", jaw=11.4, age=2, backdrop="cemetery",
                 bg=("coolgrey", "fog", "mist")),
    "valera": Bust(LOOKS["npc_valera"], eye="hair", jaw=12.0, age=1, stubble=True, backdrop="customs",
                   bg=("horizon", "skymid", "sky")),
}


def portrait(b: Bust, expr: str) -> Canvas:
    fg = Canvas(S, S)
    hair_back(fg, b)
    draw_body(fg, b)
    draw_ears(fg, b)
    draw_face(fg, b)
    draw_eyes(fg, b, expr)
    draw_brows(fg, b, expr)
    draw_mouth(fg, b, expr)
    if b.look.beard:
        draw_beard(fg, b)
        if expr == "happy":
            fg.hline(30, 38, 4, "bone")
    if b.look.moustache or b.look.beard:
        draw_moustache(fg, b)
    hair_front(fg, b)
    if b.look.glasses:
        draw_glasses(fg, b)
    fg.outline(darken=2)
    cv = backdrop(b)
    cv.blit(fg, 0, 0)
    frame(cv)
    return cv


def write_portrait(cv: Canvas, pid: str) -> None:
    chars, rows = cv.rows()
    _dump(CONTENT / "portraits" / f"{pid}.portrait.json",
          {"id": pid, "size": S, "chars": chars, "pixels": rows})


def generate() -> list[tuple[str, Canvas]]:
    out = []
    for stem, b in BUSTS.items():
        for expr in EXPRESSIONS:
            cv = portrait(b, expr)
            write_portrait(cv, f"{stem}_{expr}")
            out.append((f"{stem}_{expr}", cv))
    return out


if __name__ == "__main__":
    import sys
    from pathlib import Path
    from pix import sheet
    items = generate()
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("/tmp/portraits.png")
    sheet(items, out, scale=3, cols=3)
    print(f"wrote {len(items)} -> {out}")
