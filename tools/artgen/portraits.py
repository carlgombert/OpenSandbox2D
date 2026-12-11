"""Dialogue portraits: 64x64 head-and-shoulders busts, one per NPC and expression.

Colours come from characters.LOOKS so the bust matches the walk sheet. Light
from the upper left (same as everything else). Heads come from
portrait_face.py: each NPC has its own proportions (Face), the head is turned
slightly towards the dialogue text, and features are placed on the turned
head. Each portrait is drawn on a transparent figure layer, outlined
selectively, then laid over a small backdrop that hints at where the NPC lives
(shop tiles, bar glow, platform...).

Expressions: neutral, happy, worried (the ones dialogue JSON uses).

Run:  python3 portraits.py [preview.png]
"""
from __future__ import annotations

import math
from dataclasses import dataclass, field

from characters import LOOKS, Look
from pix import CONTENT, Canvas, _dump, bayer, darker, hash2, lighter
import portrait_face as pf
from portrait_face import SKIN_FAIR, SKIN_TAN, Face, edges, fx, inside, mid

S = 64
CX = 32.0
EXPRESSIONS = ("neutral", "happy", "worried")
L = pf.L


@dataclass
class Bust:
    look: Look
    face: Face = field(default_factory=Face)
    skin: list[str] = field(default_factory=lambda: SKIN_FAIR)
    eye: str = "denimmid"            # iris colour
    age: int = 0                     # 0 young, 1 lined, 2 old
    stubble: bool = False
    tache: str = "walrus"            # walrus, trim, thin
    holds: str = ""                  # "tea": a tulip glass of tea on a saucer, lower left
    backdrop: str = "plain"
    bg: tuple[str, ...] = ("slate", "gunmetal", "pebble")


# ---------------------------------------------------------------- helpers
clamp = pf.clamp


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


def sym(cv: Canvas, x: int, y: int, c: str, c2: str | None = None) -> None:
    """Put at x and its mirror (c2 for the shadowed right side)."""
    cv.put(x, y, c)
    cv.put(mirror(x), y, c2 or c)


# ---------------------------------------------------------------- body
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


def draw_body(cv: Canvas, b: Bust) -> None:
    lk = b.look
    if lk.top_style == "hotdog":
        _hotdog_body(cv, b)
        return
    top = r4(lk.top)
    stripe = r4((darker(lk.stripes), lk.stripes, lighter(lk.stripes))) if lk.stripes else None
    for y in range(45, S):
        for x in range(S):
            if torso_mask(x, y):
                ramp = stripe if stripe and (y // 2) % 2 == 0 else top
                cv.set(x, y, q(ramp, cloth_v(x, y), x, y, 0.12))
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
            # collarbones
            cv.line(23, 46, 28, 47, sk[2])
            cv.line(35, 47, 40, 46, sk[1])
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

    if lk.emblem:
        _jersey(cv, b, top)
        return
    # shirt / sweater: crew neck rib
    for x in range(S):
        for y in range(45, 50):
            d = abs(x + 0.5 - CX)
            if torso_mask(x, y) and 5 <= d <= 7.5 and y <= 46 + (7.5 - d):
                cv.set(x, y, top[3] if x < 32 else top[1])
    if lk.logo:
        _logo(cv, b)
    if lk.letters:
        _letters(cv, b)


def _letters(cv: Canvas, b: Bust) -> None:
    """Sorority letters across the chest: A X O, tackle-twill with a darker stitched edge."""
    from shapes import text
    c = b.look.letters
    shadow = darker(b.look.top[1], 1)
    text(cv, 26, 53, "AXO", c, shadow=shadow)


def _jersey(cv: Canvas, b: Bust, top: list[str]) -> None:
    """Football jersey: woven diamond texture, V-neck, crest, gold chain and pendant."""
    lk = b.look
    sk = b.skin
    for y in range(45, S):
        for x in range(S):
            c = cv.get(x, y)
            if c in top and torso_mask(x, y) and (x + y) % 4 == 0 and (x - y) % 4 == 0:
                cv.set(x, y, top[max(0, top.index(c) - 1)])
    # V-neck: skin down to a point, trimmed in the darker red
    for y in range(44, 53):
        half = max(0.0, 5.5 - (y - 44) * 0.75)
        for x in range(S):
            d = x + 0.5 - (CX + 0.5)
            if abs(d) <= half:
                cv.set(x, y, sk[2] if d < 0 else sk[1])
            elif abs(d) <= half + 1.2:
                cv.set(x, y, top[0])
    # crest: white crescent and star on the far chest
    ex, ey = 40, 55
    for y in range(ey - 3, ey + 4):
        for x in range(ex - 3, ex + 4):
            o = ell(x, y, ex + 0.5, ey + 0.5, 3.0, 3.2) <= 1
            i = ell(x, y, ex + 1.6, ey + 0.2, 2.4, 2.6) <= 1
            if o and not i:
                cv.set(x, y, lk.emblem)
    for x, y in ((ex + 3, ey), (ex + 4, ey), (ex + 5, ey), (ex + 4, ey - 1), (ex + 4, ey + 1)):
        cv.set(x, y, lk.emblem)
    # chain from the neck sides down to a crescent pendant
    if lk.necklace:
        g = lk.necklace
        for i in range(9):
            cv.set(27 + i // 2, 45 + i, g if i % 2 == 0 else darker(g))
            cv.set(36 - i // 3, 45 + i, darker(g))
        for x, y, c in ((31, 54, g), (32, 55, g), (31, 56, g), (30, 55, darker(g)), (33, 54, darker(g))):
            cv.set(x, y, c)


def _hotdog_back(cv: Canvas, b: Bust) -> None:
    """Upper half of a full-body foam hotdog costume framing the head: tall sausage dome + toasted buns."""
    f = b.face
    saus = ["brickdeep", "brickdark", "brick", "bricklight"]
    bun = ["sienna", "caramel", "toast", "tan", "biscuit"]
    cx = hx(f) + 0.5
    # tall rounded sausage dome rising cleanly above the buns
    for y in range(2, 48):
        for x in range(15, 49):
            if ell(x, y, cx, 22, 14.5, 20.0) <= 1 or (22 <= y < 48 and abs(x + 0.5 - cx) <= 14.0):
                v = light(x, y, cx - 2, 16, 15, 20)
                cv.set(x, y, q(saus, clamp(v), x, y, 0.25))
    # puffy toasted hotdog bun cushions wrapping both flanks (starting below the sausage dome!)
    for side in (-1, 1):
        bcx = cx + side * 16.5
        for y in range(10, S):
            t = clamp((y - 10) / 36.0)
            rx = 7.2 + 3.0 * math.sin(t * math.pi * 0.72)
            for x in range(4, S - 4):
                in_cap = y < 23 and ell(x, y, bcx - side * 1.2, 23, rx + 0.3, 13.0) <= 1
                in_col = y >= 23 and abs(x + 0.5 - (bcx + side * (t * 1.6))) <= rx
                if in_cap or in_col:
                    u = (x + 0.5 - bcx) / (rx + 1.0)
                    v = clamp(0.70 - u * 0.44 - (0.14 if side > 0 else 0.0) - max(0.0, (y - 44) / 80.0))
                    cv.set(x, y, q(bun, v, x, y, 0.25))
    # inner foam shadow ring right around the face opening
    for y in range(12, 47):
        for x in range(14, 50):
            if ell(x, y, cx, 29, 13.5, 16.0) <= 1 and ell(x, y, cx, 29, 11.2, 13.5) > 1:
                if cv.get(x, y) in saus:
                    cv.set(x, y, "brickdeep")


def _hotdog_body(cv: Canvas, b: Bust) -> None:
    """Lower half of the hotdog suit across the shoulders/chest: sausage, mustard squiggle, toasted buns."""
    saus = ["brickdeep", "brickdark", "brick", "bricklight"]
    bun = ["sienna", "caramel", "toast", "tan", "biscuit"]
    cx = CX
    for y in range(44, S):
        for x in range(4, S - 4):
            d = x + 0.5 - cx
            if abs(d) <= 13.5:
                v = clamp(0.62 - (d / 15.0) * 0.48 - max(0.0, (47 - y) * 0.08))
                cv.set(x, y, q(saus, v, x, y, 0.2))
            elif abs(d) <= 24.5:
                side = -1 if d < 0 else 1
                bcx = cx + side * 18.8
                u = (x + 0.5 - bcx) / 7.2
                v = clamp(0.68 - u * 0.42 - (0.14 if side > 0 else 0.0))
                cv.set(x, y, q(bun, v, x, y, 0.25))
    # dark crease where the bun hugs the sausage on both sides
    for y in range(44, S):
        cv.set(int(cx - 13), y, "sienna")
        cv.set(int(cx - 12), y, "brickdeep")
        cv.set(int(cx + 13), y, "brickdeep")
        cv.set(int(cx + 14), y, "sienna")
    # bold wavy yellow mustard squiggle snaking down the center of the sausage chest
    for y in range(47, S - 1):
        mx = cx + 4.2 * math.sin((y - 46) * 0.62)
        ix = int(round(mx))
        cv.set(ix - 1, y, "signalyellow")
        cv.set(ix, y, "signalyellow")
        cv.set(ix + 1, y, "gold")
        if y < S - 2:
            cv.set(ix + 1, y + 1, "mustard")


# ---------------------------------------------------------------- hair
def hair_ramp(b: Bust) -> list[str]:
    return r4(b.look.hair)


def hx(f: Face) -> float:
    """Centre of the hair mass: the back of the turned head is on the near side."""
    return f.x0 - 0.4


def fore(f: Face) -> float:
    """Midline of the forehead (hairline centre)."""
    return fx(f, 0.0, f.brow - 4)


def hair_v(f: Face, x: int, y: int, ry: float = 16.0) -> float:
    v = 0.22 + 0.78 * light(x, y, hx(f) - 1, f.brow - 3, f.skull + 3, ry)
    strand = hash2(int((x + 0.5 - fore(f)) * 0.9 + y * 0.2), 0, 11)
    return clamp(v + (strand - 0.5) * 0.35)


def hairline(f: Face, x: int, base: float) -> float:
    d = abs(x + 0.5 - fore(f))
    return base + max(0.0, d - 5.0) * 1.15


def cranium(f: Face, x: int, y: int, grow: float) -> bool:
    cy = f.brow - 1
    return ell(x, y, hx(f), cy, f.skull + grow, cy - f.crown + grow) <= 1


def hat_ramp(b: Bust) -> list[str]:
    hat = b.look.hat
    return [darker(hat[0]), hat[0], hat[1], hat[2]]


def hair_back(cv: Canvas, b: Bust) -> None:
    if b.look.top_style == "hotdog":
        _hotdog_back(cv, b)
    f = b.face
    st = b.look.hair_style
    hr = hair_ramp(b)
    if st == "long":
        for y in range(10, 58):
            for x in range(10, 54):
                d = x + 0.5 - hx(f)
                w = f.skull + 4.0 - max(0, y - 40) * 0.3
                if cranium(f, x, y, 3.0) or (y >= f.brow and abs(d) <= w and y < 55 - (abs(d) > w - 2) * 2):
                    v = hair_v(f, x, y, 26) - 0.25
                    cv.set(x, y, q(hr, v, x, y, 0.4))
    elif st == "shag":
        # chin-to-shoulder layers: ends flick out and stop at uneven lengths
        bottom = int(f.chin) + 6
        for y in range(10, bottom + 4):
            for x in range(8, 56):
                d = x + 0.5 - hx(f)
                flare = max(0, y - f.mouth) * 0.35
                w = f.skull + 3.5 + flare
                end = bottom + int(hash2(x // 2, 0, 31) * 4) - (2 if abs(d) < f.skull - 1 else 0)
                if cranium(f, x, y, 3.0) or (y >= f.brow and abs(d) <= w and y < end):
                    v = hair_v(f, x, y, 24) - 0.25 - (0.35 if y > end - 2 else 0)
                    cv.set(x, y, q(hr, v, x, y, 0.45))
        for k in range(7):                                         # choppy strand partings
            x0 = int(hx(f) - f.skull) - 2 + k * 5
            if k not in (2, 3, 4):
                y0, y1 = int(f.mouth) - 2, int(bottom) + 1
                for y in range(y0, y1 + 1):
                    x = x0 + round((1 if k < 3 else -1) * (y - y0) / max(1, y1 - y0))
                    if cv.get(x, y) in hr:
                        cv.set(x, y, hr[0])
    elif st == "bun":
        bx, by = hx(f) - 1.5, f.crown - 0.5
        for y in range(0, int(f.crown) + 7):
            for x in range(int(bx) - 9, int(bx) + 10):
                if ell(x, y, bx, by, 7.0, 5.6) <= 1:
                    v = light(x, y, bx, by, 7.0, 5.6)
                    s = hash2(int((x - bx) * 0.7 - (y - by) * 0.7), 0, 5)
                    cv.set(x, y, q(hr, clamp(v + (s - 0.5) * 0.3), x, y, 0.3))
        # the twist of the bun
        cv.line(int(bx) - 4, int(by) + 2, int(bx) + 2, int(by) - 3, hr[0])
    elif st == "perm":
        cy = f.brow - 3
        for y in range(2, f.mouth + 1):
            for x in range(4, 60):
                ang = math.atan2(y + 0.5 - cy, x + 0.5 - hx(f))
                rr = 1.0 + 0.06 * math.sin(ang * 11)
                e = ell(x, y, hx(f), cy, (f.skull + 5.0) * rr, 15.5 * rr)
                if e <= 1 and y < f.mouth - 1 + (abs(x + 0.5 - hx(f)) > f.skull + 2) * 2:
                    v = hair_v(f, x, y, 18) - 0.2
                    cv.set(x, y, q(hr, v, x, y, 0.4))
        _curls(cv, hr, 0, f.mouth + 1)
    elif st == "fez":
        cy = f.brow - 2
        for y in range(4, f.mouth):
            for x in range(4, 60):
                ang = math.atan2(y + 0.5 - cy, x + 0.5 - hx(f))
                rr = 1.0 + 0.08 * math.sin(ang * 9 + 0.6)
                if ell(x, y, hx(f) - 0.5, cy, (f.skull + 4.2) * rr, 14.0 * rr) <= 1:
                    v = hair_v(f, x, y, 18) - 0.2
                    cv.set(x, y, q(hr, v, x, y, 0.4))
        _curls(cv, hr, 0, f.mouth)
    elif st == "wild":
        cx, cy = hx(f), f.brow - 2
        for y in range(3, f.mouth + 2):
            for x in range(4, 60):
                ang = math.atan2(y + 0.5 - cy, x + 0.5 - cx)
                rr = 17.5 + 3.0 * math.sin(ang * 7 + 1.3) + 1.5 * math.sin(ang * 13)
                dx, dy = (x + 0.5 - cx) / 1.15, (y + 0.5 - cy)
                low = y < f.nose + 1 - (abs(x + 0.5 - cx) < f.skull + 1) * 6
                if dx * dx + dy * dy <= rr * rr and low:
                    v = light(x, y, cx, cy - 2, 21, 19)
                    s = hash2(int(ang * 9), int(math.hypot(dx, dy) / 3), 2)
                    cv.set(x, y, q(hr, clamp(v + (s - 0.5) * 0.5), x, y, 0.5))
    elif st == "scarf":
        sr = hat_ramp(b)
        for y in range(6, 54):
            for x in range(8, 56):
                inside_ = ell(x, y, hx(f) + 0.5, f.brow + 1, f.skull + 4.5, 18.0) <= 1
                d = abs(x + 0.5 - (hx(f) + 1.5))
                drape = f.eye + 4 <= y <= 51 and d <= f.skull + 3.5 - max(0, y - (f.chin - 2)) * 1.0
                if inside_ or drape:
                    v = light(x, y, hx(f), f.brow + 2, 19, 21)
                    cv.set(x, y, q(sr, v, x, y, 0.4))


def _curls(cv: Canvas, hr: list[str], y0: int, y1: int) -> None:
    """Tight perm curls: a lit nub and a dark underside on a staggered grid."""
    for y in range(y0, y1):
        for x in range(S):
            c = cv.get(x, y)
            if c not in hr:
                continue
            gx, gy = x % 3, (y + (x // 3) % 2) % 3
            if gx == 0 and gy == 0:
                cv.set(x, y, hr[min(3, hr.index(c) + 1)])
            elif gx == 1 and gy == 1:
                cv.set(x, y, hr[max(0, hr.index(c) - 1)])


def _twists(cv: Canvas, b: Bust, hr: list[str]) -> None:
    """Short tapered sides; dense rope twists on top, the front ones hanging ragged over the forehead."""
    f = b.face
    m = fore(f)
    for y in range(0, f.brow + 1):
        for x in range(6, 58):
            d = x + 0.5 - m
            col = (x + 1) // 3                                    # one twist every 3 px
            gx = (x + 1) % 3
            if not cranium(f, x, y, 3.0 - 1.8 * hash2(col, 1, 43)):   # lumpy crown silhouette
                continue
            if abs(d) > f.skull - 3.0 and y > f.brow - 6:          # tapered temples: close-cropped
                if y < f.brow - 1 and hash2(x, y, 19) < 0.75:
                    cv.set(x, y, hr[0] if hash2(x, y, 23) < 0.5 else hr[1])
                continue
            if inside(f, x, y):
                tip = f.brow - 4.0 + hash2(col, 0, 41) * 3.6      # ragged fringe ends
                if y >= tip or (gx == 0 and y >= tip - 3):         # forehead shows between twists
                    continue
            v = hair_v(f, x, y) - 0.08
            c = q(hr, v, x, y, 0.35)
            i = hr.index(c)
            if gx == 0:
                c = hr[max(0, i - 1)]                               # parting between twists
            elif gx == 1 and (y + col) % 3 == 0:
                c = hr[min(3, i + 1)]                               # lit ridge of the twist
            cv.set(x, y, c)
    _temples(cv, b, hr, f.brow - 2, f.eye - 1, f.eye - 2, 1)


def _logo(cv: Canvas, b: Bust) -> None:
    """Small two-line embroidered wordmark on the far chest."""
    c, dk = b.look.logo, darker(b.look.logo)
    for x0, y0, w in ((38, 53, 5), (37, 56, 7)):
        for k in range(w):
            cv.set(x0 + k, y0, c)
            cv.set(x0 + k, y0 + 1, dk if k % 2 else c)


def _temples(cv: Canvas, b: Bust, hr: list[str], top: int, near_bot: int, far_bot: int, width: int = 2) -> None:
    """Hair down the sides of the face to the ears (sideburns / temples)."""
    f = b.face
    for y in range(top, near_bot):
        xn, _ = edges(f, y)
        for k in range(width):
            cv.set(xn + k, y, hr[1] if k == 0 else hr[0])
    for y in range(top, far_bot):
        _, xf = edges(f, y)
        for k in range(max(1, width - 1)):
            cv.set(xf - k, y, hr[0])


def hair_shadow(cv: Canvas, b: Bust) -> None:
    """Hair sits on the skin: darken its lower edge and the skin just under it."""
    hr = hair_ramp(b)
    sk = b.skin
    src = cv.copy()
    for y in range(1, S - 1):
        for x in range(S):
            c = src.get(x, y)
            if c in hr and src.get(x, y + 1) in sk:
                cv.set(x, y, hr[max(0, hr.index(c) - 1)])
            if c in sk and src.get(x, y - 1) in hr:
                pf.tone(cv, sk, x, y, -1)
            elif c in sk and src.get(x - 1, y) in hr and src.get(x, y - 1) not in sk:
                pf.tone(cv, sk, x, y, -1)


def _fez_front(cv: Canvas, b: Bust, hr: list[str]) -> None:
    f = b.face
    m = fore(f)
    # curly fringe tumbling over the forehead and temples
    base = f.brow - 6
    for y in range(4, f.eye + 3):
        for x in range(6, 58):
            if not cranium(f, x, y, 2.2):
                continue
            d = x + 0.5 - m
            bump = 1.4 * math.sin(x * 1.1 + 0.4)
            line = base + bump + max(0.0, abs(d) - 4) * (0.95 if d < 0 else 1.3)
            if y < line or not inside(f, x, y):
                cv.set(x, y, q(hr, hair_v(f, x, y), x, y, 0.4))
    _curls(cv, hr, 0, f.eye + 3)
    # the fez: a short truncated cone perched on the curls, tilted back a little
    hat = b.look.hat
    fr = [darker(hat[0]), hat[0], hat[1], hat[2]]
    cx = hx(f) + 1.0
    top, bot = 1, f.brow - 9
    for y in range(top, bot + 1):
        t = (y - top) / (bot - top)
        hw = 6.6 + 1.9 * t
        for x in range(4, 60):
            u = (x + 0.5 - cx) / hw
            if abs(u) <= 1:
                v = clamp(0.55 - u * 0.5 + (0.12 if y == bot - 1 else 0))
                cv.set(x, y, q(fr, v, x, y, 0.3))
    # felt crown seen from just below: a lighter rim at the top, dark band at the base
    for x in range(int(cx - 6), int(cx + 6)):
        cv.set(x, top, fr[3] if x < cx else fr[2])
    for x in range(int(cx - 8.5), int(cx + 9)):
        if cv.get(x, bot) in fr:
            cv.set(x, bot, fr[0])
    # tassel: cord from the button over the near edge, a black brush hanging by the temple
    tc = hat[3]
    cv.set(int(cx), top, tc)
    cv.set(int(cx) - 1, top, tc)
    cv.line(int(cx) - 2, top + 1, int(cx - 6.8), top + 3, tc)
    tx = int(cx - 8.5)
    for y in range(top + 3, top + 16):
        w = 1 if y < top + 10 else 2
        for k in range(w + 1):
            cv.set(tx - k, y, "graphite" if k == 0 else "coal")
    for k in range(3):
        cv.set(tx - k, top + 16, "soot")


def _tea(cv: Canvas, b: Bust) -> None:
    """A tulip glass of strong red tea on a saucer, held up in the lower left."""
    sk = b.skin
    cx, y0 = 13, 44
    halves = [3.5, 3.5, 3.0, 2.4, 1.8, 1.4, 1.8, 2.4, 3.0, 3.0]
    tea = ["brickdeep", "brickmid", "brick", "rust"]
    for r, hw in enumerate(halves):
        y = y0 + r
        for x in range(int(cx - hw - 0.5), int(cx + hw + 1.5)):
            d = (x + 0.5 - (cx + 0.5)) / (hw + 0.5)
            edge = abs(d) > 0.72
            if r == 0:
                c = "frost" if x < cx + 1 else "fog"
            elif r == 1:
                c = "frost" if edge else ("rust" if x < cx else "brick")
            elif edge:
                c = "frost" if d < 0 else "silver"
            else:
                c = q(tea, clamp(0.55 - d * 0.5 - r * 0.04), x, y, 0.2)
            cv.set(x, y, c)
    cv.set(int(cx) - 1, y0 + 3, "white")     # glint on the glass
    cv.set(int(cx) - 1, y0 + 7, "frost")
    sy = y0 + len(halves)
    for x in range(cx - 5, cx + 7):
        cv.set(x, sy, "ivory" if x < cx + 3 else "bone")
        cv.set(x, sy + 1, "stucco")
    for x in (cx - 4, cx, cx + 4):
        cv.set(x, sy, "signalred")
    # hand from below: fingers under the saucer, thumb over its rim, a red-stone ring
    for y in range(sy + 2, S):
        for x in range(cx - 4, cx + 4):
            d = x - (cx - 4)
            cv.set(x, y, sk[3] if d < 3 else sk[2] if d < 6 else sk[1])
    for y in (sy + 3, sy + 5):
        cv.hline(cx - 3, y, 5, sk[1])
    cv.set(cx - 5, sy - 1, sk[3])
    cv.set(cx - 4, sy - 1, sk[2])
    cv.set(cx + 1, sy + 4, "gold")
    cv.set(cx + 2, sy + 4, "crimson")
    cv.set(cx + 3, sy + 4, "golddark")
    # the sleeve's edge at the bottom of the frame
    lk = b.look
    for x in range(cx - 6, cx + 6):
        cv.set(x, S - 4, darker(lk.top[0]))
        for y in range(S - 3, S):
            cv.set(x, y, lk.top[1] if x < cx else lk.top[0])


def _earring(cv: Canvas, b: Bust) -> None:
    f = b.face
    xn, _ = edges(f, f.nose)
    x = xn - 1
    for dx, dy, c in ((0, 1, b.look.earring), (-1, 2, darker(b.look.earring)), (0, 3, b.look.earring)):
        cv.set(x + dx, f.nose + dy, c)


def _nose_ring(cv: Canvas, b: Bust) -> None:
    """A small hoop through the near nostril."""
    f = b.face
    m = pf.mid(f, f.nose)
    c = b.look.nose_ring
    for dx, dy, col in ((-2, 0, lighter(c)), (-2, 1, c), (-1, 1, darker(c))):
        cv.set(m + dx, f.nose + dy, col)


def hair_front(cv: Canvas, b: Bust) -> None:
    f = b.face
    st = b.look.hair_style
    hr = hair_ramp(b)
    m = fore(f)
    sk = b.skin
    if st == "buzzcut":
        # close-cropped buzzcut: tight stippled crown hugging the skull with crisp hairline
        base = f.brow - 6.0
        for y in range(6, f.eye):
            for x in range(10, 54):
                if cranium(f, x, y, 0.45) and inside(f, x, y) and y < hairline(f, x, base):
                    v = hair_v(f, x, y)
                    # fine buzzed stubble grain
                    grain = (hash2(x, y, 19) - 0.5) * 0.28
                    cv.set(x, y, q(hr, clamp(v + grain), x, y, 0.45))
        _temples(cv, b, hr, f.brow - 4, f.eye, f.eye - 1, 1)
        return
    if st == "bald":
        # grey tufts above the ears, crown shine
        gr = r4(b.look.hair)
        for side, rx, ry in ((-1, 2.4, 4.0), (1, 1.5, 3.2)):
            ty = f.eye - 4.0
            xn, xf = edges(f, int(ty))
            tx = (xn + 1.2) if side < 0 else (xf + 0.3)
            for y in range(int(ty - ry) - 1, f.eye - 1):
                for x in range(int(tx - rx) - 1, int(tx + rx) + 2):
                    if ell(x, y, tx, ty, rx, ry) <= 1:
                        sv = hash2(x, y // 2, 3)
                        v = light(x, y, tx - 1, ty - 1, rx + 1, ry + 1) - (0.0 if side < 0 else 0.35)
                        cv.set(x, y, q(gr, clamp(v + (sv - 0.5) * 0.3), x, y, 0.3))
        cx = hx(f) - 4
        for x, y in ((cx, f.crown + 3), (cx + 1, f.crown + 3), (cx + 2, f.crown + 2), (cx - 1, f.crown + 4),
                     (cx, f.crown + 4)):
            cv.set(int(x), int(y), sk[5])
        return
    if st == "scarf":
        sr = hat_ramp(b)
        hat = b.look.hat
        # grey hair peeking at the forehead
        for x in range(int(m) - 7, int(m) + 6):
            y = int(f.brow - 6 + abs(x + 0.5 - m) * 0.2)
            if inside(f, x, y):
                cv.set(x, y, "hairwhite" if x < m else "hairgrey")
                cv.set(x, y - 1, "hairgrey" if x < m else darker("hairgrey"))
        # the scarf's front edge frames the face in a smooth oval
        ox, oy = fx(f, -0.8, f.eye + 3), (f.brow - 6 + f.chin + 1) / 2
        orx, ory = f.cheek - 0.7, (f.chin + 1 - (f.brow - 6)) / 2
        for y in range(4, f.chin + 2):
            for x in range(4, 60):
                if inside(f, x, y) and ell(x, y, ox, oy, orx, ory) > 1:
                    v = light(x, y, hx(f), f.brow + 2, 19, 21)
                    cv.set(x, y, q(sr, v, x, y, 0.4))
        # hem line where cloth meets skin
        for y in range(6, 50):
            for x in range(8, 56):
                c = cv.get(x, y)
                if c in sr and any(cv.get(x + dx, y + dy) in sk for dx, dy in ((1, 0), (-1, 0), (0, 1))):
                    cv.set(x, y, sr[3] if x < m else sr[2])
        # knot under the chin
        kx = mid(f, f.chin) - 1
        for y in range(f.chin, f.chin + 8):
            for x in range(kx - 7, kx + 8):
                if ell(x, y, kx + 0.5, f.chin + 3.5, 5.0, 3.2) <= 1:
                    cv.set(x, y, q(sr, light(x, y, kx, f.chin + 3, 5.5, 4), x, y, 0.2))
        for dx, dy in ((-4, 7), (-5, 8), (-3, 8), (4, 7), (5, 8), (3, 8)):
            cv.set(kx + dx, f.chin + dy, sr[2] if dx < 0 else sr[1])
        # flower print
        for y in range(6, 54):
            for x in range(6, 58):
                c = cv.get(x, y)
                if c in sr and hash2(x // 4, y // 4, 9) < 0.45 and x % 4 == (y // 4) % 2 * 2 + 1 and y % 4 == 1:
                    cv.set(x, y, hat[3])
                    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                        if cv.get(x + dx, y + dy) in sr:
                            cv.set(x + dx, y + dy, "bone" if c != sr[0] else "linen")
        return
    if st == "peaked":
        cr = hat_ramp(b)
        hat = b.look.hat
        _temples(cv, b, hr, f.brow - 4, f.eye + 1, f.eye - 1)
        # crown: wider than the head, flat top, sits forward on the turned head
        ccx = hx(f) + 1.0
        for y in range(3, f.brow - 4):
            for x in range(8, 56):
                d = abs(x + 0.5 - ccx)
                if ell(x, y, ccx, 10, f.skull + 7.5, 7.0) <= 1 or (10 <= y and d <= f.skull + 3.5 - (y - 10) * 0.2):
                    v = light(x, y, ccx - 4, 8, 22, 10)
                    cv.set(x, y, q(cr, v, x, y, 0.3))
        band = [darker(hat[3], 2), darker(hat[3]), hat[3], lighter(hat[3])]
        by = f.brow - 7
        for y in (by, by + 1, by + 2):
            for x in range(8, 56):
                if cv.get(x, y) in cr:
                    cv.set(x, y, q(band, 0.85 - (x - 18) / 36 - (y - by) * 0.1, x, y, 0.2))
        bx = int(m) + 1
        for x, y, c in ((bx, by - 3, "gold"), (bx + 1, by - 3, "golddark"), (bx - 1, by - 2, "gold"),
                        (bx, by - 2, "golddark"), (bx + 1, by - 2, "brassdark"), (bx, by - 1, "brassdark")):
            cv.set(x, y, c)
        # visor juts forward: shifted towards the far side, shadow on the brow
        vx = m + 1.5
        for y in range(by + 2, by + 6):
            for x in range(8, 56):
                if ell(x, y, vx, by + 2.5, f.skull + 2.5, 2.6) <= 1 and y >= by + 3:
                    cv.set(x, y, "soot" if y > by + 3 else "coal")
        cv.hline(int(vx) - 10, by + 3, 9, "graphite")
        cv.hline(int(vx) - 8, by + 3, 4, "gunmetal")
        for x in range(8, 56):
            for y in (by + 5, by + 6):
                if cv.get(x, y) in sk:
                    pf.tone(cv, sk, x, y, -2 if y == by + 5 else -1)
        return
    if st in ("hardhat", "cap"):
        cr = hat_ramp(b)
        hat = b.look.hat
        _temples(cv, b, hr, f.brow - 5, f.eye + 1, f.eye)
        if st == "hardhat":
            dx = hx(f) + 0.8
            for y in range(1, f.brow - 3):
                for x in range(6, 58):
                    if ell(x, y, dx, f.brow - 5, f.skull + 5.0, 16) <= 1 and y < f.brow - 5:
                        v = light(x, y, dx - 2, 12, 18, 14)
                        cv.set(x, y, q(cr, clamp(v + 0.1), x, y, 0.3))
            rx = int(m)
            for y in range(4, f.brow - 6):
                cv.set(rx, y, cr[3])
                cv.set(rx + 1, y, cr[3] if y < 8 else cr[2])
                cv.set(rx + 2, y, cr[1])
            # brim, wide, seen slightly from above, juts forward
            bcx, bcy = m - 0.5, f.brow - 5.0
            for y in range(int(bcy) - 3, int(bcy) + 4):
                for x in range(4, 60):
                    if ell(x, y, bcx, bcy, f.skull + 10.5, 3.5) <= 1:
                        top = y < bcy
                        cv.set(x, y, q(cr, (0.85 if top else 0.3) - (x - 8) / 140, x, y, 0.2))
            cv.hline(int(bcx - f.skull - 8), int(bcy) + 3, int(2 * f.skull + 16), cr[0])
            cv.rect(rx + 6, 9, 4, 3, hat[3])
            cv.hline(rx + 6, 9, 4, lighter(hat[3]))
            for x in range(8, 56):
                for y in (int(bcy) + 4, int(bcy) + 5):
                    if cv.get(x, y) in sk:
                        pf.tone(cv, sk, x, y, -2 if y == int(bcy) + 4 else -1)
            return
        # flat cap (kepka): broad soft crown pulled forward, short stiff peak
        ccx = hx(f) + 1.5
        for y in range(3, f.brow - 2):
            for x in range(6, 58):
                if ell(x, y, ccx, f.brow - 8.5, f.skull + 5.0, 7.8) <= 1 and y < f.brow - 3:
                    v = light(x, y, ccx - 5, 10, 20, 10)
                    s = hash2(x // 2, y, 31)
                    cv.set(x, y, q(cr, clamp(v + (s - 0.5) * 0.18), x, y, 0.3))
        cv.line(int(ccx) - 11, f.brow - 11, int(ccx) - 1, f.brow - 16, cr[3])
        cv.set(int(ccx) + 1, f.brow - 17, cr[0])
        cv.set(int(ccx), f.brow - 17, cr[1])
        pcx, pcy = m + 2.0, f.brow - 3.5
        for y in range(int(pcy) - 2, int(pcy) + 3):
            for x in range(6, 58):
                if ell(x, y, pcx, pcy, f.skull + 1.5, 2.3) <= 1:
                    cv.set(x, y, cr[0] if y > pcy else cr[1])
        for x in range(8, 56):
            y = int(pcy) + 2
            if cv.get(x, y) in sk:
                pf.tone(cv, sk, x, y, -2)
        return
    if st == "wild":
        # high forehead: thin wisps across the top, bushy at the temples
        for y in range(4, f.brow - 3):
            for x in range(8, 56):
                d = abs(x + 0.5 - m)
                if inside(f, x, y) and y < hairline(f, x, f.brow - 10) and (d > 5 or hash2(x, y, 4) < 0.35):
                    cv.set(x, y, q(hr, hair_v(f, x, y), x, y, 0.5))
        return
    if st == "fez":
        _fez_front(cv, b, hr)
        return
    if st == "twists":
        _twists(cv, b, hr)
        return
    if st == "perm":
        base = f.brow - 5
        for y in range(2, f.eye + 2):
            for x in range(6, 58):
                if not cranium(f, x, y, 2.5):
                    continue
                bump = 1.2 * math.sin(x * 1.25)
                d = x + 0.5 - m
                line = base + bump + max(0.0, abs(d) - 5) * (1.0 if d < 0 else 1.25)
                if y < line or not inside(f, x, y):
                    cv.set(x, y, q(hr, hair_v(f, x, y), x, y, 0.4))
        _curls(cv, hr, 0, f.eye + 2)
        return
    # cap of hair over the cranium (short / long / bun)
    base = {"short": f.brow - 6.5, "long": f.brow - 5.5, "bun": f.brow - 5.5, "shag": f.brow - 1.0}.get(st, f.brow - 6)
    for y in range(2, f.chin + 1):
        for x in range(6, 58):
            d = x + 0.5 - m
            if st == "short":
                fringe = 1 if hash2(x, 0, 8) < 0.45 else 0
                on = cranium(f, x, y, 1.3) and y < hairline(f, x, base) + fringe
            elif st == "long":
                # side parting on the near side: the fringe sweeps across to the far temple
                sweep = base + 0.6 + max(0.0, d + 3) * 0.32 if d > -3 else base
                on = cranium(f, x, y, 2.6) and y < max(sweep, hairline(f, x, base))
                xn, xf = edges(f, y)
                if f.brow - 2 <= y <= f.chin - 1 and xn - 3 <= x <= xf + 2:
                    on = on or x - xn < (2 if y < f.mouth else 1) or xf - x < 1
            elif st == "shag":
                # heavy blunt-ish fringe to the brows, cut choppy; curtains down both cheeks
                jag = int(hash2(x // 2, 1, 17) * 2.6)
                on = cranium(f, x, y, 2.8) and y < base + jag
                xn, xf = edges(f, y)
                if f.brow - 2 <= y <= f.chin + 1 and xn - 3 <= x <= xf + 2:
                    on = on or x - xn < (3 if y < f.nose else 2) or xf - x < 1
            else:  # bun: pulled back tight, covers the tops of the ears
                on = cranium(f, x, y, 1.0) and y < hairline(f, x, base)
            if on:
                cv.set(x, y, q(hr, hair_v(f, x, y), x, y, 0.4))
    if st == "short":
        _temples(cv, b, hr, f.brow - 3, f.eye + 2, f.eye, 1)
    if st == "bun":
        _temples(cv, b, hr, f.brow - 3, f.eye, f.eye - 1, 2)
        # combed-back grooves
        for k in range(3):
            x0 = int(m) - 6 + k * 4
            cv.line(x0, int(base) - 1, x0 - 2, int(f.crown) + 2, hr[0 if k else 1])
    if st == "shag":
        for k in range(-3, 4):                                     # separated fringe pieces
            x0 = int(m) + k * 3
            cv.line(x0, int(base) - 5, x0 + (1 if k < 0 else 0), int(base) + 1, hr[0])
        cv.line(int(m) - 6, int(f.crown) + 4, int(m) - 2, int(base) - 6, hr[3])
    if st == "long":
        cv.line(int(m) - 4, int(f.crown) + 3, int(m) - 3, int(base), hr[0])
        cv.line(int(m) - 1, int(base) + 1, int(m) + 7, int(base) + 4, hr[3])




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
    elif kind == "clinic":
        # mint waiting-room wall, white tiled dado, a pinned postcard of a domed skyline
        for y in range(S):
            for x in range(S):
                v = 0.85 - math.hypot(x - 22, y - 16) / 70
                cv.set(x, y, q(["oxidized", "sage", "mint", "seafoam"], clamp(v), x, y, 0.2))
        for y in range(42, S):
            for x in range(S):
                c = "bone" if (x + 2) % 8 and (y - 42) % 6 else "putty"
                cv.set(x, y, c if x < 40 else ("stucco" if c == "bone" else "ashtray"))
        cv.hline(0, 41, S, "oxidized"); cv.hline(0, 42, S, "fog")
        px0, py0, pw, ph = 47, 9, 14, 18
        cv.rect(px0 - 1, py0 - 1, pw + 2, ph + 2, "oxidized")
        cv.rect(px0, py0, pw, ph, "ivory")
        for y in range(py0 + 1, py0 + 12):
            for x in range(px0 + 1, px0 + pw - 1):
                cv.set(x, y, q(["sunset", "afterglow", "dawn"], clamp((y - py0) / 11), x, y, 0.6))
        sil = "dusk"
        cv.ellipse(px0 + 6.5, py0 + 10.5, 3.2, 2.6, sil)
        cv.rect(px0 + 2, py0 + 10, 10, 2, sil)
        for mx in (px0 + 2, px0 + 11):
            cv.vline(mx, py0 + 3, 8, sil); cv.set(mx, py0 + 2, sil)
        cv.set(px0 + 6, py0 + 7, sil)
        for y in range(py0 + 12, py0 + ph - 1):
            for x in range(px0 + 1, px0 + pw - 1):
                cv.set(x, y, "lagoon" if (x + y) % 5 else "waterlight")
        cv.set(px0 + pw // 2, py0 - 2, "signalred")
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
    elif kind == "redwall":
        # sky over a crenellated red brick wall
        for y in range(S):
            for x in range(S):
                if y < 34:
                    c = q(["horizon", "skymid", "sky", "cloud"], clamp(0.25 + y / 50), x, y, 0.6)
                else:
                    c = q(["brickdeep", "oxblood", "maroon", "brickmid"], clamp(0.75 - (y - 34) / 60), x, y, 0.3)
                    if (y - 34) % 5 == 4 or (x + ((y - 34) // 5) * 4) % 9 == 0:
                        c = "brickdeep"
                cv.set(x, y, c)
        for x0 in range(-2, S, 12):                       # swallowtail merlons
            for y in range(25, 34):
                for x in range(x0, x0 + 7):
                    notch = y < 29 and x0 + 2 < x < x0 + 4
                    if 0 <= x < S and not notch:
                        cv.set(x, y, "maroon" if x > x0 else "brickmid")
        cv.hline(0, 34, S, "brickmid")
    elif kind == "library":
        # oak shelves of books behind, a green lamp glowing on the left
        spines = ["burgundy", "navy", "thicket", "mustard", "oxblood", "slateblue", "sepia", "emerald", "wine",
                  "denimmid", "ochre", "teal"]
        for row, (y0, y1) in enumerate(((2, 15), (19, 32), (36, 49), (53, 63))):
            x = 0
            k = row * 7
            while x < S:
                w = 2 + (k * 7 % 3)
                h = (y1 - y0) - (k * 5 % 4)
                c = spines[k % len(spines)]
                for xx in range(x, min(S, x + w)):
                    for yy in range(y1 - h, y1):
                        cv.set(xx, yy, c if xx > x else lighter(c))
                    cv.set(xx, y1 - h + 2, "golddark" if k % 3 == 0 else c)
                x += w
                k += 1
            cv.rect(0, y1, S, 3, "barkmid")
            cv.hline(0, y1, S, "woodmid")
        # dim the whole wall so the head reads: one step everywhere, two on a checker
        for y in range(S):
            for x in range(S):
                cv.set(x, y, darker(cv.get(x, y), 2 if (x + y) % 2 == 0 else 1))
        cv.ellipse(7, 44, 5, 2, "emerald")
        cv.hline(3, 45, 9, "lamplight")
    elif kind == "chipotle":
        # corrugated tin behind the line, the maroon roundel on it, a bare bulb on a cord
        for y in range(S):
            for x in range(S):
                rib = x % 6
                c = cv.get(x, y)
                if rib == 0:
                    c = darker(c, 2)
                elif rib in (1, 4):
                    c = darker(c)
                elif rib == 2:
                    c = lighter(c)
                cv.set(x, y, c)
        cv.ellipse(53, 15, 10, 10, "oxblood")
        cv.ellipse(53, 15, 9, 9, "maroon")
        for (x, y) in ((52, 9), (53, 10), (53, 11), (52, 12), (51, 13), (51, 14), (51, 15), (52, 16), (53, 17),
                       (54, 18), (54, 19), (53, 20), (54, 11), (54, 12)):
            cv.set(x, y, "ivory")
        cv.set(55, 9, "leaflight"); cv.set(54, 9, "leaflight")
        cv.vline(9, 0, 7, "soot")
        cv.ellipse(9, 9, 2, 2, "lamplight")
        cv.set(9, 8, "white")
        cv.rect(0, 52, S, S - 52, "biscuit")
        cv.hline(0, 52, S, "tan")
        for x in range(3, S, 9):
            cv.vline(x, 53, S - 53, "tan")
    elif kind == "vault":
        # marble wall and the edge of a round steel vault door
        for y in range(S):
            for x in range(S):
                if (x + 3) % 16 == 0 or y % 16 == 0:
                    cv.set(x, y, darker(cv.get(x, y)))
        cv.ellipse(56, 26, 20, 20, "graphite")
        cv.ellipse(56, 26, 18, 18, "steel")
        cv.ellipse(56, 26, 13, 13, "lead")
        for a in range(0, 360, 30):
            px = int(56 + math.cos(math.radians(a)) * 16)
            py = int(26 + math.sin(math.radians(a)) * 16)
            cv.set(px, py, "chrome")


def frame(cv: Canvas) -> None:
    cv.frame(0, 0, S, S, "brassdark")
    cv.frame(1, 1, S - 2, S - 2, "soot")
    cv.hline(2, 2, S - 4, "graphite")
    cv.vline(2, 2, S - 4, "graphite")


# ---------------------------------------------------------------- busts
BUSTS: dict[str, Bust] = {
    # babushka: soft round face, hooded smiling eyes, button nose
    "nina": Bust(LOOKS["npc_nina"], Face(cheek=10.8, jaw=9.8, jaw_y=38.5, chin_w=3.8, chin=42, eye_kind="hooded",
                                         nose_kind="button", mouth_w=2.8, teeth=False),
                 eye="slateblue", age=2, backdrop="courtyard", bg=("lichen", "seafoam", "mint")),
    # shopkeeper: broad, bulbous nose, bushy brows, short brown hair
    "ivan": Bust(LOOKS["npc_ivan"], Face(skull=11.4, cheek=11.2, jaw=10.4, chin_w=4.2, chin=43, brow_th=2,
                                         nose_kind="bulb", mouth_w=3.4),
                 eye="beard", age=1, backdrop="tiles", bg=("slateblue", "periwinkle", "horizon")),
    # bartender: high cheekbones, narrow jaw, knowing look
    "olga": Bust(LOOKS["npc_olga"], Face(cheek=10.4, jaw=8.4, chin_w=2.8, eye_kind="lashes", cheekbones=True,
                                         lips="natural", mouth_w=3.0),
                 eye="seagreen", age=1, backdrop="bar", bg=("trunkshadow", "sepia", "umber")),
    # conductor: long face, hooked nose, trim moustache
    "pavel": Bust(LOOKS["npc_pavel"], Face(skull=10.8, cheek=10.4, jaw=9.0, chin_w=3.4, chin=44, jaw_y=39,
                                           nose_kind="hook", mouth_w=3.2),
                  eye="slate", age=1, tache="trim", backdrop="station", bg=("gunsmoke", "stone", "coolgrey")),
    # neighbour: young oval face, freckles
    "lena": Bust(LOOKS["npc_lena"], Face(cheek=10.2, jaw=8.2, chin_w=2.6, chin=42, eye_kind="lashes",
                                         nose_kind="button", lips="natural", mouth_w=2.9, freckles=True),
                 eye="jade", age=0, backdrop="wallpaper", bg=("tan", "biscuit", "linen")),
    # mechanic: square jaw, broad nose, deep-set eyes, stubble
    "sergei": Bust(LOOKS["npc_sergei"], Face(skull=11.2, cheek=10.8, jaw=10.2, jaw_y=39, chin_w=4.4, chin=44,
                                             brow_th=2, eye_kind="deep", nose_kind="broad", mouth_w=3.3),
                   skin=SKIN_TAN, eye="hair", age=0, stubble=True, backdrop="garage",
                   bg=("graphite", "lead", "iron")),
    # eccentric: long thin face, big hooked nose, bushy white brows
    "hopstein": Bust(LOOKS["npc_hopstein"], Face(skull=10.6, cheek=10.0, jaw=8.4, chin_w=3.0, chin=44, jaw_y=39,
                                                 brow_th=2, brow_up=2, nose_kind="hook", mouth_w=3.0,
                                                 cheekbones=True),
                     eye="slate", age=2, backdrop="sea", bg=("dusk", "twilight", "sunset")),
    # ---- story cast
    # casino owner: sculpted cheekbones, arched brows, red lips, beauty mark
    "barbu": Bust(LOOKS["npc_barbu"], Face(cheek=10.3, jaw=8.2, chin_w=2.6, chin=43, eye_kind="lashes",
                                           brow_up=1, cheekbones=True, lips="rouge", mouth_w=3.0, teeth=False,
                                           mole=(3.6, 35)),
                  eye="emerald", age=1, backdrop="casino", bg=("oxblood", "burgundy", "maroon")),
    # notary: heavy jowls, hooded eyes, round nose
    "gruzin": Bust(LOOKS["npc_gruzin"], Face(skull=11.2, cheek=11.2, jaw=10.8, jaw_y=40, chin_w=4.8, chin=44,
                                             eye_kind="hooded", nose_kind="bulb", mouth_w=3.0, teeth=False),
                   eye="sepia", age=2, backdrop="office", bg=("umber", "sepia", "toast")),
    # clerk: narrow face, narrow eyes, long straight nose, pencil moustache
    "boris": Bust(LOOKS["npc_boris"], Face(skull=10.4, cheek=9.8, jaw=8.6, chin_w=3.0, chin=44, jaw_y=39,
                                           eye_kind="narrow", mouth_w=3.0),
                  eye="umber", age=1, tache="trim", backdrop="counter", bg=("slategreen", "oxidized", "sage")),
    # foreman: strong jaw, heavy brows, no-nonsense
    "tamara": Bust(LOOKS["npc_tamara"], Face(cheek=10.8, jaw=9.8, jaw_y=39, chin_w=3.8, brow_th=2,
                                             lips="natural", mouth_w=3.3),
                   eye="slateblue", age=1, backdrop="factory", bg=("graphite", "steeldark", "lead")),
    # lifeguard: chiselled jaw, cleft chin, big grin
    "mitya": Bust(LOOKS["npc_mitya"], Face(cheek=10.6, jaw=10.0, jaw_y=39, chin_w=4.0, chin=44, dimple=True,
                                           mouth_w=3.4),
                  skin=SKIN_TAN, eye="skymid", age=0, backdrop="lifeguard", bg=("skymid", "sky", "cloud")),
    # baker: full round cheeks, button nose
    "dusya": Bust(LOOKS["npc_dusya"], Face(cheek=11.3, jaw=10.4, jaw_y=38, chin_w=4.2, chin=42,
                                           nose_kind="button", lips="natural", mouth_w=3.4),
                  eye="denimmid", age=1, backdrop="bakery", bg=("bark", "barkmid", "woodmid")),
    # caretaker: deep-set eyes, big nose, grey beard
    "gleb": Bust(LOOKS["npc_gleb"], Face(cheek=10.8, jaw=9.8, chin=43, brow_th=2, eye_kind="deep",
                                         nose_kind="bulb", mouth_w=3.0),
                 eye="slate", age=2, backdrop="cemetery", bg=("coolgrey", "fog", "mist")),
    # customs guard: heavy square face, narrow eyes, walrus moustache, stubble
    "valera": Bust(LOOKS["npc_valera"], Face(skull=11.4, cheek=11.0, jaw=10.6, jaw_y=39, chin_w=4.6, chin=44,
                                             brow_th=2, eye_kind="narrow", nose_kind="broad", mouth_w=3.4),
                   eye="hair", age=1, stubble=True, backdrop="customs", bg=("horizon", "skymid", "sky")),
    # clinic receptionist: long young face, easy grin, thin moustache, fez and a glass of tea
    "peter": Bust(LOOKS["npc_peter"], Face(skull=10.8, cheek=10.3, jaw=9.2, jaw_y=39, chin_w=3.4, chin=44,
                                           mouth_w=3.7, eye_gap=5.1),
                  eye="periwinkle", age=0, tache="thin", holds="tea", backdrop="clinic",
                  bg=("oxidized", "sage", "mint")),
    # ---- Block 4 shops
    # barber: long face, thin moustache, raised brow of a man judging your fringe
    "arkady": Bust(LOOKS["npc_arkady"], Face(skull=10.6, cheek=10.0, jaw=9.0, jaw_y=39, chin_w=3.0, chin=44,
                                             brow_up=1, nose_kind="hook", mouth_w=3.0, teeth=False),
                   eye="slate", age=2, tache="thin", backdrop="tiles", bg=("wine", "rosy", "pinklight")),
    # clothes clerk, 21: narrow face, big pale eyes under heavy bangs, crooked half-smile, nose ring
    "vika": Bust(LOOKS["npc_vika"], Face(skull=10.2, cheek=9.6, jaw=8.4, jaw_y=39, chin_w=2.6, chin=43,
                                         eye_kind="lashes", lips="natural", mouth_w=2.8, teeth=False),
                 eye="seagreen", age=0, backdrop="plain", bg=("pinedark", "slategreen", "sage")),
    # Peter's roommate: dirty-blonde buzzcut, wide friendly grin, full-body hotdog costume
    "morrie": Bust(LOOKS["npc_morrie"], Face(skull=11.0, cheek=10.6, jaw=9.8, jaw_y=39, chin_w=4.0, chin=44,
                                             brow_th=2, mouth_w=4.0, eye_gap=5.0),
                   eye="skymid", age=0, backdrop="bar", bg=("trunkshadow", "sepia", "umber")),
    # Peter and Morrie's friend: square young jaw, full lips, green-hazel eyes, twists over the brow
    "carl": Bust(LOOKS["npc_carl"], Face(skull=10.8, cheek=10.2, jaw=9.6, jaw_y=39, chin_w=3.8, chin=44,
                                         lips="natural", mouth_w=3.4, eye_gap=5.0),
                 skin=["skindeep", "skinshadow", "skinmid", "skinwarm", "skin", "peach"],
                 eye="sage", age=0, backdrop="plain", bg=("sienna", "cinnamon", "adobe")),
    # ---- Moscow
    # ticket cashier: sharp nose, pencilled brows, tight mouth
    "zhanna": Bust(LOOKS["npc_zhanna"], Face(cheek=10.4, jaw=8.8, chin_w=2.8, chin=43, eye_kind="lashes",
                                             brow_up=1, cheekbones=True, lips="rouge", mouth_w=2.8, teeth=False),
                   eye="slate", age=1, backdrop="station", bg=("stucco", "linen", "bone")),
    # bank teller: young narrow face, eager eyes
    "kostya": Bust(LOOKS["npc_kostya"], Face(skull=10.4, cheek=9.9, jaw=8.8, chin_w=3.0, chin=44, jaw_y=39,
                                             mouth_w=3.4, eye_gap=5.0),
                   eye="denimmid", age=0, backdrop="vault", bg=("putty", "stucco", "linen")),
    # casino host: big round head, heavy jaw, broken nose, walrus moustache
    "rustam": Bust(LOOKS["npc_rustam"], Face(skull=11.6, cheek=11.4, jaw=11.0, jaw_y=40, chin_w=5.0, chin=44,
                                             brow_th=2, eye_kind="deep", nose_kind="broad", mouth_w=3.4),
                   skin=SKIN_TAN, eye="sepia", age=2, backdrop="casino", bg=("thicket", "pinedark", "slategreen")),
    # Representation: Boris's brother; narrow face, long nose, tired eyes behind glasses
    "fyodor": Bust(LOOKS["npc_fyodor"], Face(skull=10.4, cheek=9.9, jaw=8.8, chin_w=3.0, chin=44, jaw_y=39,
                                             eye_kind="hooded", mouth_w=3.0, teeth=False),
                   eye="umber", age=2, tache="trim", backdrop="office", bg=("slategreen", "oxidized", "sage")),
    # militia sergeant: pale, puffy, small eyes, trim moustache
    "kovalyov": Bust(LOOKS["npc_kovalyov"], Face(skull=11.0, cheek=11.0, jaw=10.2, jaw_y=39, chin_w=4.2, chin=43,
                                                 eye_kind="narrow", nose_kind="bulb", mouth_w=3.0, teeth=False),
                     eye="slateblue", age=1, tache="trim", backdrop="redwall", bg=("horizon", "skymid", "sky")),
    # ---- Chapters 4-6
    # Station Square boss: broad heavy face, flat calm eyes, deep lines, crew cut
    "dolgov": Bust(LOOKS["npc_dolgov"], Face(skull=11.4, cheek=11.2, jaw=10.8, jaw_y=40, chin_w=4.8, chin=44,
                                             brow_th=2, eye_kind="hooded", nose_kind="broad", mouth_w=3.2, teeth=False),
                   eye="slate", age=2, backdrop="redwall", bg=("coal", "soot", "graphite")),
    # Dolgov's young guy: round head, wide grin, buzzcut
    "vitya": Bust(LOOKS["npc_vitya"], Face(skull=11.0, cheek=10.8, jaw=9.8, jaw_y=39, chin_w=4.0, chin=43,
                                           nose_kind="button", mouth_w=3.6),
                  eye="sepia", age=0, stubble=True, backdrop="station", bg=("stucco", "linen", "bone")),
    # Dolgov's practical guy: long tired face
    "sanya": Bust(LOOKS["npc_sanya"], Face(skull=10.4, cheek=9.8, jaw=8.8, jaw_y=39, chin_w=3.2, chin=45,
                                           eye_kind="hooded", nose_kind="hook", mouth_w=3.0, teeth=False),
                  eye="umber", age=1, stubble=True, backdrop="station", bg=("stucco", "linen", "bone")),
    # Window 7: sharp, pursed, glasses
    "inna": Bust(LOOKS["npc_inna"], Face(cheek=10.2, jaw=8.8, chin_w=2.8, chin=43, eye_kind="narrow", brow_up=1,
                                         lips="natural", mouth_w=2.6, teeth=False),
                 eye="slate", age=2, backdrop="office", bg=("slategreen", "oxidized", "sage")),
    # hotel desk: heavy-lidded, done with everyone
    "lyuda": Bust(LOOKS["npc_lyuda"], Face(cheek=10.6, jaw=9.4, chin_w=3.4, chin=43, eye_kind="hooded",
                                           lips="rouge", mouth_w=2.8, teeth=False),
                  eye="sepia", age=1, backdrop="wallpaper", bg=("wine", "maroon", "oxblood")),
    # ex-dispatcher: lean, quick eyes, a smile that comes too easily
    "zhenya": Bust(LOOKS["npc_zhenya"], Face(skull=10.6, cheek=10.0, jaw=9.0, jaw_y=39, chin_w=3.0, chin=44,
                                             eye_kind="narrow", nose_kind="straight", mouth_w=3.4, cheekbones=True),
                   eye="jade", age=1, stubble=True, backdrop="bar", bg=("wine", "maroon", "oxblood")),
    # branch manager: schoolteacher, raised brows, thin mouth
    "galina": Bust(LOOKS["npc_galina"], Face(cheek=10.4, jaw=9.0, chin_w=3.0, chin=43, eye_kind="plain", brow_up=1,
                                             lips="natural", mouth_w=2.6, teeth=False, mole=(0.5, 35)),
                   eye="slateblue", age=2, backdrop="vault", bg=("putty", "stucco", "linen")),
    # surplus dealer: weathered, big moustache, one ear turned to you
    "petya": Bust(LOOKS["npc_petya"], Face(skull=11.2, cheek=11.0, jaw=10.4, jaw_y=40, chin_w=4.4, chin=44,
                                           brow_th=2, eye_kind="deep", nose_kind="bulb", mouth_w=3.2),
                  eye="sepia", age=2, tache="walrus", backdrop="garage", bg=("mossdark", "olive", "khaki")),
    # lockup mechanic: young, patchy, pleased with himself
    "tolik": Bust(LOOKS["npc_tolik"], Face(skull=10.6, cheek=10.2, jaw=9.2, chin_w=3.4, chin=44,
                                           nose_kind="button", mouth_w=3.6, freckles=True),
                  eye="hair", age=0, stubble=True, backdrop="garage", bg=("denimdark", "storm", "slateblue")),
    # dacha broker: soft, eager, glasses
    "edik": Bust(LOOKS["npc_edik"], Face(skull=10.8, cheek=10.8, jaw=9.6, chin_w=3.8, chin=43,
                                         nose_kind="bulb", mouth_w=3.4),
                 eye="umber", age=1, backdrop="courtyard", bg=("leafmid", "leaf", "leaflight")),
    # wholesale boss: bald, heavy brow, gold chain
    "slava": Bust(LOOKS["npc_slava"], Face(skull=11.6, cheek=11.4, jaw=11.0, jaw_y=40, chin_w=5.0, chin=44,
                                           brow_th=2, eye_kind="deep", nose_kind="broad", mouth_w=3.4, teeth=False),
                  eye="sepia", age=2, tache="walrus", backdrop="redwall", bg=("coal", "soot", "graphite")),
    # Moscow baker: small, round, flour on her
    "roza": Bust(LOOKS["npc_roza"], Face(cheek=10.8, jaw=9.8, jaw_y=38.5, chin_w=3.8, chin=42, eye_kind="hooded",
                                         nose_kind="button", mouth_w=2.8, teeth=False),
                 eye="umber", age=2, backdrop="bakery", bg=("caramel", "biscuit", "linen")),
    # roulette whale: florid, loud
    "borislav": Bust(LOOKS["npc_borislav"], Face(skull=11.2, cheek=11.2, jaw=10.6, jaw_y=40, chin_w=4.4, chin=43,
                                                 nose_kind="bulb", mouth_w=3.6),
                     skin=SKIN_TAN, eye="sepia", age=1, tache="trim", backdrop="casino", bg=("thicket", "pinedark", "slategreen")),
    # rec-league forward: calm, level look
    "katya": Bust(LOOKS["npc_katya"], Face(cheek=10.2, jaw=8.8, chin_w=3.0, chin=44, eye_kind="plain",
                                           mouth_w=2.8, teeth=False, cheekbones=True),
                  eye="umber", age=0, backdrop="courtyard", bg=("skymid", "sky", "cloud")),
    # ---- Walter Library
    # head librarian: long narrow face, hooded eyes over half-moon glasses, a mouth that has said shh for forty years
    "rimma": Bust(LOOKS["npc_rimma"], Face(skull=10.4, cheek=9.8, jaw=8.4, jaw_y=39, chin_w=2.6, chin=44,
                                           eye_kind="hooded", brow_up=1, nose_kind="hook", mouth_w=2.6, teeth=False),
                  eye="slate", age=2, backdrop="library", bg=("trunkshadow", "bark", "barkmid")),
    # AXO president: bright, arched brows, a smile with an agenda
    "sadie": Bust(LOOKS["npc_sadie"], Face(skull=10.2, cheek=9.8, jaw=8.4, jaw_y=39, chin_w=2.6, chin=43,
                                           eye_kind="lashes", brow_up=1, nose_kind="button", lips="natural",
                                           mouth_w=3.0, teeth=False),
                  eye="skymid", age=0, backdrop="library", bg=("abyss", "navy", "indigo")),
    # the enforcer: sharp cheekbones, narrow eyes, flat mouth
    "brooke": Bust(LOOKS["npc_brooke"], Face(skull=10.4, cheek=10.0, jaw=8.6, jaw_y=39, chin_w=2.8, chin=44,
                                             eye_kind="narrow", brow_th=2, cheekbones=True, lips="natural",
                                             mouth_w=2.9, teeth=False),
                   skin=SKIN_TAN, eye="umber", age=0, backdrop="library", bg=("graphite", "gunsmoke", "stone")),
    # the leak: round face, freckles, eyebrows already apologising
    "bea": Bust(LOOKS["npc_bea"], Face(skull=10.6, cheek=10.4, jaw=9.0, jaw_y=38.5, chin_w=3.2, chin=43,
                                       eye_kind="plain", nose_kind="button", lips="natural", mouth_w=2.9,
                                       freckles=True, teeth=False),
                eye="seagreen", age=0, backdrop="library", bg=("wine", "rosy", "pinklight")),
    # door duty: big earnest eyes, braids, a lanyard she was given today
    "kenzie": Bust(LOOKS["npc_kenzie"], Face(skull=10.4, cheek=10.2, jaw=8.8, jaw_y=39, chin_w=3.0, chin=43,
                                             eye_kind="lashes", nose_kind="button", lips="natural", mouth_w=3.0,
                                             teeth=False),
                   skin=["skindeep", "skinshadow", "skinmid", "skinwarm", "skin", "peach"],
                   eye="umber", age=0, backdrop="library", bg=("fuchsia", "neonpink", "pinklight")),
    # Carl's ex: calm oval face, level gaze, done with it
    "hailey": Bust(LOOKS["npc_hailey"], Face(skull=10.4, cheek=9.9, jaw=8.6, jaw_y=39, chin_w=2.8, chin=44,
                                             eye_kind="lashes", cheekbones=True, lips="natural", mouth_w=3.0,
                                             teeth=False),
                   skin=SKIN_TAN, eye="sepia", age=0, backdrop="library", bg=("sepia", "toast", "biscuit")),
    # ---- Chipotle
    # shift lead: level brows, steady eyes, the face of someone on hour eleven of a double
    "zoya": Bust(LOOKS["npc_zoya"], Face(skull=10.4, cheek=9.9, jaw=8.6, jaw_y=39, chin_w=2.8, chin=44,
                                         eye_kind="lashes", nose_kind="straight", lips="natural",
                                         mouth_w=2.9, teeth=False, cheekbones=True),
                 eye="umber", age=1, backdrop="chipotle", bg=("steeldark", "steel", "steelight")),
}


def _lash(b: Bust) -> str:
    if b.face.eye_kind == "lashes":
        return "raven"
    return "bark" if b.skin is SKIN_FAIR else "soot"


def _brow_ramp(b: Bust) -> tuple[str, str, str]:
    lk = b.look
    if lk.hair_style == "bald" or lk.hair[1] in ("hairwhite", "hairgrey"):
        return ("ash", "hairgrey", "fog") if lk.hair_style != "wild" else ("hairgrey", "hairwhite", "white")
    return (darker(lk.hair[0]), lk.hair[0], lk.hair[1])


def _facial_hair_ramp(b: Bust) -> list[str]:
    if b.look.hair_style == "bald":
        return ["hairdark", "hair", "beard", "hairgrey"]
    return r4(b.look.hair)


def portrait(b: Bust, expr: str) -> Canvas:
    f, sk = b.face, b.skin
    fg = Canvas(S, S)
    hair_back(fg, b)
    pf.draw_neck(fg, f, sk, older=b.age >= 2)
    draw_body(fg, b)
    pf.draw_far_ear(fg, f, sk)
    pf.draw_skin(fg, f, sk)
    pf.draw_near_ear(fg, f, sk)
    pf.draw_sockets(fg, f, sk, deep=f.eye_kind == "deep")
    pf.draw_nose(fg, f, sk)
    pf.draw_details(fg, f, sk, b.age, b.look.blush, expr)
    if b.stubble:
        pf.draw_stubble(fg, f, sk)
    pf.draw_mouth(fg, f, sk, expr)
    pf.draw_eyes(fg, f, sk, expr, b.eye, _lash(b))
    pf.draw_brows(fg, f, sk, expr, _brow_ramp(b))
    if b.look.beard:
        pf.draw_beard(fg, f, _facial_hair_ramp(b), expr)
    if b.look.moustache or b.look.beard:
        pf.draw_moustache(fg, f, _facial_hair_ramp(b), b.tache)
    hair_front(fg, b)
    if b.look.hair_style in ("short", "buzzcut", "long", "shag", "bun", "perm", "wild", "fez"):
        hair_shadow(fg, b)
    if b.look.earring:
        _earring(fg, b)
    if b.look.nose_ring:
        _nose_ring(fg, b)
    if b.look.glasses:
        pf.draw_glasses(fg, f)
    if b.holds == "tea":
        _tea(fg, b)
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
