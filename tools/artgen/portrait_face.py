"""Portrait heads: per-character face geometry, planar skin shading and features.

The head is turned a little to the viewer's right (towards the dialogue text),
a classic three-quarter portrait pose. Each row of the head is a horizontal
slice (a circle in top view); the slices share one front point, so features
placed by lateral offset `s` land where a turned head would show them: the
near (left) half of the face is broad, the far half is foreshortened, and the
chin and jaw drift towards the far side.

Shading is planar rather than spherical: a flat front plane, a lit near side,
a far side in shadow with a reflected rim, then hand-placed accents (eye
sockets, nose side plane and cast shadow, under-lip and under-jaw shadow).

Coordinates: `y` rows, `s` lateral offset in head space (negative = near side,
the character's right, viewer's left).
"""
from __future__ import annotations

import math
from dataclasses import dataclass
from typing import Optional

from pix import Canvas, bayer, darker, hash2, lighter

# light from the upper left, towards the viewer (same as the rest of the art)
_L = (-0.52, -0.6, 0.6)
_n = math.sqrt(sum(c * c for c in _L))
L = tuple(c / _n for c in _L)

SKIN_FAIR = ["skindeep", "skinshadow", "skinmid", "skin", "skinpale", "skinfair"]
SKIN_TAN = ["skindark", "skinbrown", "skinshadow", "skintan", "skinwarm", "peach"]


def clamp(v: float, a: float = 0.0, b: float = 1.0) -> float:
    return a if v < a else b if v > b else v


@dataclass
class Face:
    """Proportions of one head. Rows are absolute portrait rows (64x64)."""
    yaw: float = 0.22          # turn towards the viewer's right, radians
    x0: float = 30.5           # skull axis (screen x)
    crown: float = 9.0         # top of the skull
    brow: int = 24             # near brow row
    eye: int = 26              # upper lash-line row
    nose: int = 33             # nostril row
    mouth: int = 37            # lip-line row
    chin: int = 43             # last row of the chin
    skull: float = 11.0        # cranium half-width
    cheek: float = 10.6        # half-width across the cheekbones
    jaw: float = 9.2           # half-width at the jaw angle
    jaw_y: float = 38.0        # row of the jaw angle
    chin_w: float = 3.4        # half-width of the chin's flat
    neck: float = 5.5          # neck half-width
    eye_gap: float = 5.0       # eye centre offset from the midline (head space)
    eye_kind: str = "plain"    # plain, lashes, hooded, deep, narrow
    brow_th: int = 1           # 1 thin, 2 bushy
    brow_up: int = 0           # extra rows of brow lift (raised, arched)
    nose_kind: str = "straight"  # straight, bulb, hook, button, broad
    mouth_w: float = 3.2       # half-width of the mouth (head space)
    lips: str = "plain"        # plain, natural, rouge
    teeth: bool = True         # open smile when happy
    cheekbones: bool = False   # hollow under the cheekbone
    freckles: bool = False
    mole: Optional[tuple[float, int]] = None   # (s, row)
    dimple: bool = False       # cleft / chin dimple


# ---------------------------------------------------------------- geometry
def half_w(f: Face, yc: float) -> float:
    """Half-width of the head silhouette at row centre yc."""
    cy = f.brow - 1.0
    if yc < cy:
        ry = cy - f.crown
        t = (cy - yc) / ry
        return f.skull * math.sqrt(max(0.0, 1 - t * t)) if t < 1 else 0.0
    keys = [(cy, f.skull), (f.eye + 3.0, f.cheek), (f.jaw_y, f.jaw),
            (f.chin - 1.0, f.chin_w + 1.4), (f.chin + 0.6, f.chin_w)]
    if yc > keys[-1][0]:
        return 0.0
    for (y0, w0), (y1, w1) in zip(keys, keys[1:]):
        if yc <= y1:
            t = (yc - y0) / (y1 - y0)
            return w0 + (w1 - w0) * t
    return 0.0


def slice_cx(f: Face, yc: float) -> float:
    """Screen x of the slice centre: lower slices sit forward of the skull axis."""
    w = half_w(f, yc)
    zc = 0.0 if yc < f.eye else max(0.0, f.skull - w)
    return f.x0 + zc * math.sin(f.yaw)


def fx(f: Face, s: float, y: int) -> float:
    """Screen x (float) of head-space lateral offset s on row y."""
    yc = y + 0.5
    w = half_w(f, yc)
    if w <= 0:
        return f.x0
    return slice_cx(f, yc) + w * math.sin(math.asin(clamp(s / w, -1, 1)) + f.yaw)


def px(f: Face, s: float, y: int) -> int:
    return int(math.floor(fx(f, s, y)))


def mid(f: Face, y: Optional[int] = None) -> int:
    """Pixel column of the face's midline (nose bridge)."""
    return px(f, 0.0, f.eye + 2 if y is None else y)


def inside(f: Face, x: int, y: int) -> bool:
    yc = y + 0.5
    w = half_w(f, yc)
    return w > 0 and abs(x + 0.5 - slice_cx(f, yc)) <= w


def edges(f: Face, y: int) -> tuple[int, int]:
    """First and last face pixel on row y (near, far)."""
    xs = [x for x in range(64) if inside(f, x, y)]
    return (xs[0], xs[-1]) if xs else (0, -1)


# ---------------------------------------------------------------- shading
def _normal(f: Face, x: int, y: int) -> tuple[float, float, float]:
    yc = y + 0.5
    w = half_w(f, yc)
    u = clamp((x + 0.5 - slice_cx(f, yc)) / w, -1, 1)
    phi = math.asin(u) - f.yaw                  # local angle around the slice
    s = math.sin(phi)
    flat = 0.62 if yc > f.brow else 0.4         # flat front plane, rounder forehead
    if abs(s) < flat:
        th = 0.0
    else:
        th = math.copysign((abs(s) - flat) / (1 - flat), s) * 1.45
    if yc < f.brow - 1:
        ny = -0.15 - 0.5 * clamp((f.brow - yc) / (f.brow - f.crown))
    elif yc < f.nose + 1:
        ny = -0.04
    elif yc < f.chin - 2:
        ny = 0.06
    else:
        ny = 0.35
    k = math.sqrt(1 - ny * ny)
    return (math.sin(th + f.yaw) * k, ny, math.cos(th + f.yaw) * k)


def skin_index(f: Face, x: int, y: int) -> int:
    n = _normal(f, x, y)
    lam = n[0] * L[0] + n[1] * L[1] + n[2] * L[2]
    if lam > 0.66:
        # below the brow, highlights are placed by hand (cheekbone, nose, chin)
        return 4 if y < f.brow - 1 else 3
    if lam > 0.33:
        return 3
    if lam > 0.08:
        return 2
    return 1


def shift(sk: list[str], c: Optional[str], d: int) -> Optional[str]:
    """Move a skin pixel d steps along the ramp (non-skin pixels unchanged)."""
    if c not in sk:
        return c
    return sk[max(0, min(len(sk) - 1, sk.index(c) + d))]


def tone(cv: Canvas, sk: list[str], x: int, y: int, d: int) -> None:
    c = cv.get(x, y)
    if c in sk:
        cv.set(x, y, shift(sk, c, d))


# ---------------------------------------------------------------- base head
def draw_neck(cv: Canvas, f: Face, sk: list[str], top: int = 38, bottom: int = 52, older: bool = False) -> None:
    ncx = f.x0 + 1.2
    for y in range(top, bottom):
        hw = f.neck + max(0, y - 45) * 0.9
        for x in range(int(ncx - hw - 2), int(ncx + hw + 3)):
            d = x + 0.5 - ncx
            if abs(d) > hw:
                continue
            i = 2 if d < -hw * 0.35 else 1
            if y > f.chin + 1 and d < -hw * 0.55:
                i = 3
            cv.set(x, y, sk[i])
    if older:
        # sternocleidomastoid catching light on the near side
        cv.line(int(ncx - 2), f.chin + 1, int(ncx + 1), bottom - 2, sk[2])


def draw_far_ear(cv: Canvas, f: Face, sk: list[str]) -> None:
    for y in range(f.eye - 1, f.nose + 1):
        _, xr = edges(f, y)
        t = (y - (f.eye - 1)) / max(1, f.nose - f.eye + 1)
        w = 1 if t < 0.15 or t > 0.85 else 2
        for k in range(1, w + 1):
            cv.set(xr + k, y, sk[1] if k == w else sk[2])
        if 0.3 < t < 0.7:
            cv.set(xr + 1, y, sk[0])


def draw_skin(cv: Canvas, f: Face, sk: list[str]) -> None:
    for y in range(int(f.crown) - 1, f.chin + 1):
        xn, xf = edges(f, y)
        for x in range(xn, xf + 1):
            cv.set(x, y, sk[skin_index(f, x, y)])
        # reflected light along the far rim, below the cheekbone
        if f.eye + 2 < y < f.chin - 1 and cv.get(xf, y) == sk[1]:
            cv.set(xf, y, sk[2])
    # jaw underside: the last rows of the near jaw turn down, away from the light
    for y in range(int(f.jaw_y) - 1, f.chin + 1):
        xn, xf = edges(f, y)
        for x in range(xn, xf + 1):
            if not inside(f, x, y + 1):
                tone(cv, sk, x, y, -1)


def draw_near_ear(cv: Canvas, f: Face, sk: list[str]) -> None:
    top, bot = f.eye - 1, f.nose
    for y in range(top, bot + 1):
        xn, _ = edges(f, y)
        t = (y - top) / max(1, bot - top)
        w = 2 if 0.1 < t < 0.8 else 1
        for k in range(w):
            cv.set(xn - 1 - k, y, sk[3] if k == w - 1 else sk[2])
        cv.set(xn, y, sk[2])
        if 0.2 < t < 0.7:
            cv.set(xn - 1, y, sk[1])           # concha
            cv.set(xn + 1, y, sk[2])           # the ear's front edge shadow
    cv.set(edges(f, top)[0] - 1, top, sk[3])
    cv.set(edges(f, bot)[0] - 1, bot, sk[2])   # lobe


# ---------------------------------------------------------------- features
def draw_sockets(cv: Canvas, f: Face, sk: list[str], deep: bool = False) -> None:
    """Shadow under the brow ridge and at the inner corners beside the nose."""
    m = mid(f)
    for side in (-1, 1):
        for s in [side * (f.eye_gap + k * 0.9) for k in range(-3, 4)]:
            x = px(f, s, f.eye - 1)
            tone(cv, sk, x, f.eye - 1, -1)
            if deep:
                tone(cv, sk, x, f.eye - 2, -1)
    # inner corners
    for y in range(f.eye - 1, f.eye + 3):
        tone(cv, sk, m - 2, y, -1)
        tone(cv, sk, m + 2, y, -1)
    tone(cv, sk, m + 1, f.eye, -1)


# eye templates: rows top (lash line) to bottom (lower lid).
#   L lash line   w sclera   W sclera in shade   i iris   I dark iris   p pupil   h catchlight
#   b skin one step darker   c skin one step lighter   . untouched
NEAR = {  # outer corner on the left
    "neutral": [".LLLL.", "LwhpIw", ".Wiii.", "..bb.."],
    "happy":   [".LLLL.", "LWhpIW", ".bbbb.", "..cc.."],
    "worried": ["..LLL.", ".LwhpI", ".Wiii.", ".bbb.."],
}
FAR = {     # inner corner on the left
    "neutral": [".LLLL", "WhpIL", ".iiI.", ".bb.."],
    "happy":   [".LLLL", "WhpIL", ".bbb.", "..c.."],
    "worried": [".LLL.", "WhpIL", ".iiI.", ".bbb."],
}
NEAR_ANCHOR, FAR_ANCHOR = 3, 2   # template column of the pupil


def draw_eyes(cv: Canvas, f: Face, sk: list[str], expr: str, iris: str, lash: str) -> None:
    ir = [darker(iris), iris, lighter(iris)]
    cols = {"w": "bone", "W": "stucco", "i": ir[1], "I": ir[0], "p": "ink", "h": "white", "L": lash}
    narrow = f.eye_kind == "narrow"
    for side, tpl, anchor in ((-1, NEAR, NEAR_ANCHOR), (1, FAR, FAR_ANCHOR)):
        rows = list(tpl[expr])
        if narrow and expr != "happy":
            rows[2] = rows[2].replace("i", "b").replace("I", "b").replace("W", "b")
        ax = px(f, side * f.eye_gap, f.eye + 1)
        for r, row in enumerate(rows):
            y = f.eye + r
            for c, ch in enumerate(row):
                x = ax - anchor + c
                if ch == ".":
                    continue
                if ch == "b":
                    tone(cv, sk, x, y, -1)
                elif ch == "c":
                    tone(cv, sk, x, y, 1)
                else:
                    cv.set(x, y, cols[ch])
        out = ax - anchor if side < 0 else ax - anchor + len(rows[0]) - 1
        if f.eye_kind == "lashes":
            # lashes flick up and out at the outer corner
            cv.set(out + side, f.eye - 1, lash)
            cv.set(out + side, f.eye, lash)
            if expr != "worried":
                cv.set(out, f.eye - 1, lash)
        if f.eye_kind == "hooded":
            # heavy upper lid: skin folds over the outer half of the lash line
            for c in range(2):
                x = out - side * c
                cv.set(x, f.eye, shift(sk, sk[3], -1))
                cv.set(x, f.eye - 1, sk[1])
        if f.eye_kind in ("hooded", "deep"):
            # crease above the lid
            for c in range(1, len(rows[0]) - 1):
                tone(cv, sk, ax - anchor + c, f.eye - 1, -1)


# brow shapes, row offsets per column. Near: outer->inner; far: inner->outer.
BROWS = {
    "neutral": ([1, 0, 0, 0, 0, 0], [0, 0, 0, 0, 1]),
    "happy":   ([1, 0, -1, -1, -1, 0], [0, -1, -1, -1, 0]),
    "worried": ([1, 1, 0, 0, -1, -2], [-2, -1, 0, 0, 1]),
}


def draw_brows(cv: Canvas, f: Face, sk: list[str], expr: str, hair: tuple[str, str, str]) -> None:
    near, far = BROWS[expr]
    dark, base = hair[0], hair[1]
    for side, shape in ((-1, near), (1, far)):
        n = len(shape)
        ax = px(f, side * f.eye_gap, f.brow)
        x0 = ax - 3 if side < 0 else ax - 1
        if side > 0:
            x0 = max(x0, mid(f) + 2)
        for c, dy in enumerate(shape):
            x = x0 + c
            y = f.brow + dy - f.brow_up
            outer = (c == 0) if side < 0 else (c == n - 1)
            if f.brow_th >= 2 and not outer:
                cv.set(x, y - 1, base if side < 0 else dark)
                cv.set(x, y, dark)
            else:
                cv.set(x, y, dark if (side > 0 or c > 1) else base)
            # the brow casts a soft shade on the lid below
            if y + 1 < f.eye - 1:
                tone(cv, sk, x, y + 1, -1)
    if expr == "worried":
        m = mid(f, f.brow)
        tone(cv, sk, m, f.brow - 2 - f.brow_up, -1)
        tone(cv, sk, m + 1, f.brow - 1 - f.brow_up, -1)
        for x in range(m - 2, m + 3):
            if (x + f.brow) % 2:
                tone(cv, sk, x, f.brow - 4 - f.brow_up, -1)


def draw_nose(cv: Canvas, f: Face, sk: list[str]) -> None:
    k = f.nose_kind
    n = f.nose
    m = mid(f, n)
    top = f.eye + (3 if k == "button" else 1)
    # bridge: lit ridge line and far side plane in half shadow
    for y in range(top, n):
        bump = 1 if (k == "hook" and top + 2 <= y <= top + 4) else 0
        cv.set(m + 1 + bump, y, shift(sk, cv.get(m + 1 + bump, y), -1) or sk[2])
        if y >= top + 1 and y < n - 1:
            cv.set(m + bump, y, sk[4] if y < n - 2 else sk[3])
    # far side plane widens towards the tip
    tone(cv, sk, m + 2, n - 2, -1)
    tone(cv, sk, m + 2, n - 1, -1)
    # tip
    wide = 1 if k in ("bulb", "broad") else 0
    tip = n - 1
    cv.set(m, tip, sk[5] if k == "bulb" else sk[4])
    cv.set(m - 1, tip, sk[4] if k == "bulb" else sk[3])
    if k == "bulb":
        cv.set(m, tip - 1, sk[4])
        cv.set(m - 1, tip - 1, sk[3])
        cv.set(m + 1, tip, sk[3])
        cv.set(m + 2, tip, sk[2])
    # wings and nostrils
    cv.set(m - 2 - wide, tip, sk[2])
    cv.set(m - 2 - wide, n, sk[2])
    cv.set(m - 1 - wide, n, sk[1])
    cv.set(m, n, sk[2])
    cv.set(m + 1, n, sk[0] if k != "button" else sk[1])
    cv.set(m + 2 + wide, n, sk[1])
    if k in ("broad", "bulb"):
        cv.set(m + 3, n - 1, sk[2])
        cv.set(m - 3, n - 1, sk[2])
    # cast shadow down and to the right
    for x in range(m, m + 3):
        tone(cv, sk, x, n + 1, -1)


def draw_mouth(cv: Canvas, f: Face, sk: list[str], expr: str) -> None:
    my = f.mouth
    xl = px(f, -f.mouth_w, my)
    xr = px(f, f.mouth_w, my)
    if f.lips == "rouge":
        line, upper, lower, hi = "wine", "brick", "lips", "rosy"
    elif f.lips == "natural":
        line, upper, lower, hi = sk[0], "brickpale", "blush", "rosy"
    else:
        line, upper, lower, hi = sk[0], None, sk[2], sk[3]

    def up(x: int, y: int) -> None:
        if upper:
            cv.set(x, y, upper)
        else:
            tone(cv, sk, x, y, -1)

    if expr == "happy":
        cv.set(xl, my - 1, line)
        cv.set(xr, my - 1, line)
        if f.teeth:
            for x in range(xl + 1, xr):
                cv.set(x, my - 1, line if upper is None else upper)
                cv.set(x, my, "bone" if x < xr - 2 else "stucco")
            cv.set(xl + 1, my, line)
            cv.set(xr - 1, my, line)
            for x in range(xl + 2, xr - 1):
                cv.set(x, my + 1, line)
            for x in range(xl + 2, xr - 1):
                cv.set(x, my + 2, lower)
            cv.set(xl + 3, my + 2, hi)
            for x in range(xl + 3, xr - 2):
                tone(cv, sk, x, my + 3, -1)
        else:
            for x in range(xl + 1, xr):
                cv.set(x, my, line)
                up(x, my - 1)
            for x in range(xl + 2, xr - 1):
                cv.set(x, my + 1, lower)
            cv.set(xl + 2, my + 1, hi)
            for x in range(xl + 3, xr - 1):
                tone(cv, sk, x, my + 2, -1)
        # smile lines and lifted cheeks
        tone(cv, sk, xl - 1, my - 2, -1)
        tone(cv, sk, xl - 1, my - 1, -1)
        tone(cv, sk, xr + 1, my - 1, -1)
        return
    if expr == "worried":
        for x in range(xl + 1, xr):
            cv.set(x, my, line)
            up(x, my - 1)
        cv.set(xl, my + 1, line)
        cv.set(xr, my + 1, line)
        for x in range(xl + 2, xr - 1):
            cv.set(x, my + 1, lower)
        cv.set(xl + 2, my + 1, hi)
        tone(cv, sk, mid(f, my) - 1, my + 3, -1)
        tone(cv, sk, mid(f, my), my + 3, -1)
        return
    for x in range(xl, xr + 1):
        cv.set(x, my, line)
    cv.set(xl, my, shift(sk, sk[2], -1) if upper is None else line)
    for x in range(xl + 1, xr):
        up(x, my - 1)
    for x in range(xl + 1, xr):
        cv.set(x, my + 1, lower)
    cv.set(xl + 2, my + 1, hi)
    for x in range(xl + 2, xr - 1):
        tone(cv, sk, x, my + 2, -1)


def draw_details(cv: Canvas, f: Face, sk: list[str], age: int, blush: bool, expr: str) -> None:
    m = mid(f, f.nose)
    xl = px(f, -f.mouth_w, f.mouth)
    xr = px(f, f.mouth_w, f.mouth)
    cb = px(f, -f.eye_gap - 1.0, f.eye + 4)
    if f.cheekbones:
        # lit cheekbone over a short hollow
        for x in range(cb - 1, cb + 2):
            tone(cv, sk, x, f.eye + 4, 1)
        tone(cv, sk, px(f, f.eye_gap + 2.5, f.nose), f.nose, -1)
    if age >= 1:
        # soft nasolabial fold on the near side
        tone(cv, sk, m - 3, f.nose + 1, -1)
        tone(cv, sk, m - 4, f.nose + 2, -1)
    if age >= 2:
        # full folds and bags under the eyes
        cv.line(m - 3, f.nose, xl - 1, f.mouth + 1, sk[2])
        cv.line(m + 3, f.nose + 1, xr + 1, f.mouth, sk[1])
        ax = px(f, -f.eye_gap, f.eye + 4)
        for x in range(ax - 2, ax + 2):
            tone(cv, sk, x, f.eye + 4, -1)
        # forehead lines, crow's feet, marionette lines and jowls
        for r in (f.brow - 4, f.brow - 6):
            for x in range(mid(f, r) - 5, mid(f, r) + 5):
                if hash2(x, r, 5) < 0.8:
                    tone(cv, sk, x, r, -1)
        on = px(f, -f.eye_gap - 3, f.eye) - 1
        tone(cv, sk, on, f.eye + 1, -1)
        tone(cv, sk, on - 1, f.eye + 2, -1)
        tone(cv, sk, on, f.eye + 3, -1)
        cv.line(xl - 1, f.mouth + 2, xl - 2, f.mouth + 4, sk[2])
        tone(cv, sk, xr + 1, f.mouth + 2, -1)
        tone(cv, sk, xr + 1, f.mouth + 3, -1)
    # cheekbone and chin catch the light
    for x in (cb, cb + 1):
        if cv.get(x, f.eye + 4) in sk[2:4]:
            cv.set(x, f.eye + 4, sk[4])
    cm = mid(f, f.chin - 2)
    if cv.get(cm - 1, f.chin - 2) in sk[2:4]:
        cv.set(cm - 1, f.chin - 2, sk[4])
    if blush:
        warm = "skinwarm" if sk[3] == "skin" else "salmon"
        for s_, y, c in ((-f.eye_gap - 1.5, f.nose - 1, warm), (-f.eye_gap - 0.5, f.nose - 1, warm),
                         (-f.eye_gap - 1.0, f.nose, warm), (-f.eye_gap - 2.0, f.nose, warm),
                         (f.eye_gap + 1.0, f.nose - 1, warm)):
            if cv.get(px(f, s_, y), y) in sk:
                cv.set(px(f, s_, y), y, c)
    if f.freckles:
        for y in range(f.eye + 4, f.nose):
            for x in range(px(f, -f.eye_gap - 3, y), px(f, f.eye_gap + 3, y)):
                near_nose = abs(x - m) < 6
                if hash2(x, y, 17) < (0.22 if near_nose else 0.07) and cv.get(x, y) in sk[3:]:
                    cv.set(x, y, sk[2])
    if f.mole:
        s, y = f.mole
        cv.set(px(f, s, y), y, sk[0])
    if f.dimple:
        cv.set(mid(f, f.chin - 1), f.chin - 1, sk[2])


def draw_stubble(cv: Canvas, f: Face, sk: list[str]) -> None:
    for y in range(f.nose + 1, f.chin + 1):
        for x in range(64):
            if not inside(f, x, y):
                continue
            if f.mouth - 1 <= y <= f.mouth + 1 and px(f, -f.mouth_w, f.mouth) <= x <= px(f, f.mouth_w, f.mouth):
                continue
            # heavier along the jaw, light on the upper lip
            dens = 0.4 if y > f.mouth + 1 else 0.25
            if bayer(x, y) < dens:
                tone(cv, sk, x, y, -1)


def draw_moustache(cv: Canvas, f: Face, hr: list[str], style: str = "walrus") -> None:
    """Moustache over the upper lip (walrus, trim or thin). hr: 4-step hair ramp dark->light."""
    my = f.mouth
    m = mid(f, my)
    xl = px(f, -f.mouth_w - 1.2, my)
    xr = px(f, f.mouth_w + 1.0, my)
    if style == "thin":
        # a slim line over the lip that droops just past the corners
        for x in range(xl + 1, xr):
            t = (x - xl) / max(1, xr - xl)
            cv.set(x, my - 2, hr[2] if t < 0.45 else hr[1])
            if 0.1 < t < 0.9:
                cv.set(x, my - 1, hr[1] if t < 0.5 else hr[0])
        cv.set(m, my - 2, hr[1])
        cv.set(xl, my - 1, hr[1])
        cv.set(xl, my, hr[0])
        cv.set(xr, my - 1, hr[0])
        cv.set(xr, my, hr[0])
        return
    for y in range(my - 3, my + 1):
        for x in range(xl, xr + 1):
            t = (x - xl) / max(1, xr - xl)
            if y == my - 3 and not (m - 3 <= x <= m + 2):
                continue
            if y == my - 2 and x in (xl, xr):
                continue
            if y == my and style == "trim" and not (x in (xl, xl + 1, xr, xr - 1)):
                continue
            v = 0.9 - t * 0.8 - (y - (my - 3)) * 0.1
            i = max(0, min(3, int(round(v * 3 + (bayer(x, y) - 0.5) * 0.6))))
            cv.set(x, y, hr[i])
    # philtrum notch and droop at the ends
    cv.set(m, my - 3, hr[1])
    if style == "walrus":
        cv.set(xl, my + 1, hr[1])
        cv.set(xr, my + 1, hr[0])


def draw_beard(cv: Canvas, f: Face, hr: list[str], expr: str) -> None:
    """Full beard: sideburns down the jaw, full below the mouth, hanging past the chin."""
    my = f.mouth
    xl = px(f, -f.mouth_w, my)
    xr = px(f, f.mouth_w, my)
    bx = fx(f, -1.0, my)
    for y in range(f.eye + 3, f.chin + 6):
        for x in range(64):
            on_face = inside(f, x, y)
            below = y > f.chin and abs(x + 0.5 - (slice_cx(f, f.chin) + 1)) < (f.jaw - 1 - (y - f.chin) * 1.5)
            if not (on_face or below):
                continue
            if on_face:
                xn, xfar = edges(f, y)
                d_side = min(x - xn, xfar - x)
                if y < f.nose and d_side > 1:
                    continue                    # sideburns only
                if y < my - 1 and d_side > 1 + (y - f.nose) * 1.2:
                    continue                    # cheeks stay bare, beard line slopes in
            if xl <= x <= xr and my - 1 <= y <= my + 1:
                continue
            n = hash2(x, y // 3, 13)
            v = light(x, y, bx - 2, my - 3, f.jaw + 3, 11) + (n - 0.5) * 0.45
            if y > f.chin:
                v -= 0.15 * (y - f.chin)
            i = max(0, min(3, int(round(v * 3 + (bayer(x, y) - 0.5) * 0.4))))
            cv.set(x, y, hr[i])
    for x in range(xl, xr + 1):
        cv.set(x, my, hr[0])
    if expr == "happy":
        for x in range(xl + 1, xr):
            cv.set(x, my, "bone")
    for x in range(xl + 1, xr):
        cv.set(x, my + 1, "brickpale" if expr != "worried" else hr[0])


def light(x: int, y: int, cx: float, cy: float, rx: float, ry: float) -> float:
    nx = clamp((x + 0.5 - cx) / rx, -1, 1)
    ny = clamp((y + 0.5 - cy) / ry, -1, 1)
    nz = math.sqrt(max(0.0, 1 - nx * nx - ny * ny))
    return clamp(0.12 + 0.88 * (nx * L[0] + ny * L[1] + nz * L[2]))


def draw_glasses(cv: Canvas, f: Face, frame: str = "gunmetal", frame_far: str = "graphite") -> None:
    for side, rx in ((-1, 3.4), (1, 2.6)):
        cx = fx(f, side * f.eye_gap, f.eye + 1) + 0.2
        cy = f.eye + 1.6
        for y in range(f.eye - 2, f.eye + 5):
            for x in range(int(cx - rx - 2), int(cx + rx + 2)):
                dx = (x + 0.5 - cx) / rx
                dy = (y + 0.5 - cy) / 2.9
                e = dx * dx + dy * dy
                if 0.6 <= e <= 1.0:
                    cv.set(x, y, frame if side < 0 else frame_far)
        # a glint on the near lens
        if side < 0:
            cv.set(int(cx - 1.5), f.eye, "frost")
            cv.set(int(cx - 0.5), f.eye - 1, "white")
    m = mid(f)
    cv.hline(m - 1, f.eye, 3, frame)
    # temple arms back to the ears
    xn, xf = edges(f, f.eye)
    nl = int(fx(f, -f.eye_gap, f.eye) - 3.4)
    cv.hline(xn - 1, f.eye, max(0, nl - xn + 1), frame)
    fr = int(fx(f, f.eye_gap, f.eye) + 2.6)
    cv.hline(fr + 1, f.eye, max(0, xf - fr + 1), frame_far)
