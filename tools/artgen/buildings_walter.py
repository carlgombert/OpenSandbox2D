"""Walter Library: the university library on the south lane, four floors under a copper dome.

Brick wings with double-height arched reading-room windows, a limestone central pavilion with six
giant columns over a lit loggia, three arched bronze doors (the middle pair is the real entrance,
footprint columns 8 and 9), a copper standing-seam roof with skylights, and a ribbed dome.
A night overlay (bld_walter_glow) keeps the loggia windows, fanlights and lanterns bright after dark.

Called from buildings_civic.generate(); run that script to rebuild and preview.
"""
from __future__ import annotations

import math

from buildings import Spec, T, build
from pix import Canvas, RAMPS, bayer, darker, hash2, rstep, vnoise
from shapes import cylinder, door, text_center, window

WALTER = Spec("bld_walter", w=18, d=6, floors=4, wall="brick", roof="flat", ground_h=36, floor_h=24,
              bay=36, win_w=14, win_h=14, windows_ground=False, roof_props=False, seed=41, trim="bone",
              grime=0.25)
DOME = 84                                       # headroom above the roof for the dome and its star
LIME = ["sepia", "tan", "putty", "linen", "bone", "ivory"]          # limestone, dark -> light
BRONZE = ["soot", "umber", "sepia", "bronze", "brass", "gold"]
COPPER = RAMPS["roof_green"]
WARM = RAMPS["glass_warm"]


def lime(i: float) -> str:
    return rstep(LIME, i)


class Frame:
    """Key y-lines of the facade, in sprite pixels."""

    def __init__(self, cv: Canvas, fh: int):
        s = WALTER
        self.W = cv.w
        self.rtop = DOME                            # roof top
        self.fy = DOME + s.d * T                    # facade top
        self.fb = self.fy + fh - 4                  # facade bottom (top of plinth)
        self.gy0 = self.fy + fh - s.ground_h        # ground floor top
        self.a0 = self.fy + 6                       # attic floor (4th)
        self.a1 = self.a0 + s.floor_h
        self.r0, self.r1 = self.a1, self.gy0        # reading-room floors (2nd + 3rd), double height
        self.cx = self.W // 2
        pav = 9 * T // 2                            # half-width of the central pavilion
        self.px0, self.px1 = self.cx - pav, self.cx + pav


# ---------------------------------------------------------------------- walls
def brick_wall(cv: Canvas, f: Frame) -> None:
    """Repaint the upper wall as plain running-bond brick (no generator windows)."""
    br = RAMPS["brick"]
    for y in range(f.a0, f.gy0):
        for x in range(f.W):
            row = (y - f.fy) // 3
            off = 3 if row % 2 else 0
            if (y - f.fy) % 3 == 2:
                c = rstep(br, 1)
            elif (x + off) % 6 == 5:
                c = rstep(br, 2)
            else:
                c = rstep(br, 3.6 + (hash2((x + off) // 6, row, 41) - 0.5) * 2.0 + (0.7 if (y - f.fy) % 3 == 0 else 0))
            cv.set(x, y, c)


def rusticated_ground(cv: Canvas, f: Frame) -> None:
    for y in range(f.gy0, f.fb):
        for x in range(f.W):
            band = (y - f.gy0) // 6
            v = 3.0 + (hash2(x // 24 + band % 2, band, 7) - 0.5) * 0.8
            if (y - f.gy0) % 6 == 5:
                v = 1.2
            elif (x + 12 * (band % 2)) % 24 == 0:
                v = 1.6
            cv.set(x, y, lime(v + (bayer(x, y) - 0.5) * 0.6))
    cv.hline(0, f.gy0, f.W, lime(5))
    cv.hline(0, f.gy0 + 1, f.W, lime(4))


def cornice(cv: Canvas, f: Frame) -> None:
    for x in range(f.W):
        for k in range(6):
            cv.set(x, f.fy + k, lime([5, 4, 4, 3, 1, 0][k]))
        cv.set(x, f.a1 - 1, lime(5)); cv.set(x, f.a1, lime(3)); cv.set(x, f.a1 + 1, lime(1))
    for x in range(0, f.W, 4):
        cv.rect(x, f.fy + 6, 2, 2, lime(2))                         # dentils


def wing_bays(f: Frame) -> list[int]:
    return [f.px0 // 4, f.px0 * 3 // 4 + 2, f.px1 + (f.W - f.px1) // 4 - 2, f.px1 + (f.W - f.px1) * 3 // 4]


def arch_top(cv: Canvas, x0: int, y: int, w: int, rise: int, fill: str, rim: str) -> None:
    for xx in range(w + 1):
        dx = (xx - w / 2) / (w / 2)
        hh = int(round(rise * math.sqrt(max(0, 1 - dx * dx))))
        for k in range(hh):
            cv.set(x0 + xx, y - k, rim if k == hh - 1 else fill)


def wings(cv: Canvas, f: Frame) -> None:
    """Double-height arched reading-room windows, attic squares, ground windows, quoins."""
    for bx in wing_bays(f):
        ww = 16
        wy, wb = f.r0 + 9, f.r1 - 5
        window(cv, bx - ww // 2, wy, ww, wb - wy, frame="bone", seed=bx, sill=None, style="day")
        arch_top(cv, bx - ww // 2, wy, ww, 6, "windowdark", "bone")
        cv.rect(bx - 1, wy - 8, 3, 3, "ivory")                      # keystone
        cv.hline(bx - ww // 2 - 2, wb, ww + 5, lime(5)); cv.hline(bx - ww // 2 - 1, wb + 1, ww + 3, lime(2))
        window(cv, bx - 6, f.a0 + 6, 12, 10, frame="bone", seed=bx + 7, sill="putty", mullion=False)
        window(cv, bx - 6, f.gy0 + 9, 12, 15, frame="ivory", seed=bx + 3, sill="bone")
    for qx in (0, f.W - 6):
        for y in range(f.a0, f.gy0):
            if ((y - f.a0) // 5) % 2 == 0:
                for x in range(qx, qx + 6):
                    cv.set(x, y, lime(3.5 + (bayer(x, y) - 0.5)))


# ---------------------------------------------------------------------- central pavilion
def pavilion(cv: Canvas, f: Frame) -> list[int]:
    """Limestone pavilion: carved name, lit loggia, entablature, six columns. Returns column xs."""
    px0, px1, cx = f.px0, f.px1, f.cx
    for y in range(f.fy, f.fb):
        for x in range(px0, px1):
            v = 3.6 + (hash2(x // 16, (y - f.fy) // 8, 3) - 0.5) * 0.5
            if (y - f.fy) % 8 == 7 and y < f.gy0:
                v = 2.6
            cv.set(x, y, lime(v + (bayer(x, y) - 0.5) * 0.5))
    cv.vline(px0, f.fy, f.fb - f.fy, lime(5)); cv.vline(px1 - 1, f.fy, f.fb - f.fy, lime(1))
    cv.vline(px1, f.fy + 6, f.fb - f.fy - 6, "brickdeep")         # cast shadow on the east wing
    for k in range(6):
        cv.hline(px0 - 2, f.fy + k, px1 - px0 + 4, lime([5, 4, 4, 3, 1, 0][k]))
    text_center(cv, cx, f.a0 + 8, "WALTER LIBRARY", "bronze", shadow="tan", scale=2)
    cv.hline(px0 + 6, f.a0 + 4, px1 - px0 - 12, lime(2))
    cv.hline(px0 + 6, f.a1 - 4, px1 - px0 - 12, lime(2))
    # recessed loggia behind the columns: deep shadow and tall lit windows
    ly0, ly1 = f.r0 + 8, f.gy0 - 8
    for y in range(ly0, ly1):
        for x in range(px0 + 8, px1 - 8):
            cv.set(x, y, "sepia" if bayer(x, y) < 0.55 else "umber")
    for k in range(4):
        wx = px0 + 24 + k * ((px1 - px0 - 48) // 3)
        window(cv, wx - 6, ly0 + 5, 12, ly1 - ly0 - 8, frame="bone", seed=wx, sill=None, style="lit")
    cv.rect(px0 - 2, f.r0 + 1, px1 - px0 + 4, 8, lime(4))
    cv.hline(px0 - 2, f.r0 + 1, px1 - px0 + 4, lime(5)); cv.hline(px0 - 2, f.r0 + 8, px1 - px0 + 4, lime(1))
    text_center(cv, cx, f.r0 + 3, "KNOWLEDGE IS POWER", "bronze")
    n = 6
    ctop, cbot = f.r0 + 11, f.gy0 - 8
    cols = [px0 + 10 + int(i * (px1 - px0 - 20) / (n - 1)) for i in range(n)]
    for x in cols:
        for y in range(ctop, cbot):
            for xx in range(-3, 4):
                fl = ["tan", "putty", "bone", "ivory", "bone", "linen", "putty"][xx + 3]
                if xx in (-1, 1) and (y // 2) % 2 == 0:
                    fl = darker(fl)
                cv.set(x + xx, y, fl)
        cv.rect(x - 4, ctop - 2, 9, 2, lime(4)); cv.hline(x - 5, ctop - 2, 11, lime(5))
        cv.rect(x - 4, cbot, 9, 2, lime(2)); cv.hline(x - 5, cbot + 1, 11, lime(4))
    banners(cv, cols, ctop)
    for x in range(px0 + 4, px1 - 4):                               # balustrade on the podium
        cv.set(x, f.gy0 - 8, lime(5))
        if x % 3 == 0:
            cv.vline(x, f.gy0 - 7, 5, lime(4))
        cv.set(x, f.gy0 - 2, lime(2))
    return cols


def banners(cv: Canvas, cols: list[int], ctop: int) -> None:
    """Red banners between the outer column pairs, with a gold open-book emblem."""
    for (xa, xb) in ((cols[0], cols[1]), (cols[4], cols[5])):
        bx0, bx1 = xa + 6, xb - 5
        for y in range(ctop + 1, ctop + 28):
            for x in range(bx0, bx1):
                cv.set(x, y, "maroon" if x == bx1 - 1 else ("crimson" if x - bx0 > 1 else "signalred"))
        mid = (bx0 + bx1) // 2
        for x in range(bx0, bx1):                                   # swallowtail
            cut = abs(x - mid + 0.5)
            for y in range(ctop + 28, ctop + 31 + int(cut // 2)):
                cv.set(x, y, "crimson" if x > bx0 + 1 else "signalred")
        cv.rect(mid - 4, ctop + 9, 4, 5, "gold"); cv.rect(mid, ctop + 9, 4, 5, "golddark")
        cv.vline(mid, ctop + 9, 5, "brass")


def entrance(cv: Canvas, f: Frame) -> None:
    """Three arched bronze doors (the middle pair is the real door), lanterns, the book return."""
    cx = f.cx
    for dx in (-36, 0, 36):
        dw, dh = (16, 24) if dx == 0 else (12, 20)
        x0, y0 = cx + dx - dw // 2, f.fb - dh
        cv.rect(x0 - 3, y0 - 6, dw + 6, dh + 6, lime(1))
        door(cv, x0, y0, dw, dh, BRONZE[1:], style="double", knob="gold")
        arch_top(cv, x0, y0, dw, 5, "lamplight", "bone")
    for lx in (cx - 22, cx + 22):
        cv.vline(lx, f.fb - 22, 8, "soot")
        cv.rect(lx - 2, f.fb - 27, 5, 6, "brass")
        cv.rect(lx - 1, f.fb - 26, 3, 4, "lamplight")
    cv.rect(cx - 60, f.fb - 16, 12, 9, "brassdark"); cv.rect(cx - 59, f.fb - 13, 10, 2, "soot")


# ---------------------------------------------------------------------- roof, pediment, dome
def roof(cv: Canvas, f: Frame) -> None:
    """Copper standing seam with a skylight ridge over each wing and a balustrade at the eaves."""
    for y in range(f.rtop, f.fy):
        for x in range(f.W):
            v = 3.0 + (vnoise(x / 10, y / 10, 5) - 0.5) * 1.2
            if x % 8 == 0:
                v += 1.3
            elif x % 8 == 7:
                v -= 0.9
            cv.set(x, y, rstep(COPPER, v + (bayer(x, y) - 0.5) * 0.7))
    gl = RAMPS["glass"]
    for (sx0, sx1) in ((10, f.px0 - 6), (f.px1 + 6, f.W - 10)):
        for y in range(f.rtop + 10, f.rtop + 40):
            for x in range(sx0, sx1):
                v = 5.2 - (y - f.rtop - 10) / 30 * 2.0 + (1.6 if (x + y) % 11 in (3, 4) else 0)
                c = rstep(gl, v)
                if (x - sx0) % 9 == 0 or (y - f.rtop - 10) % 10 == 0:
                    c = "steel"
                cv.set(x, y, c)
        cv.hline(sx0, f.rtop + 9, sx1 - sx0, "chrome")
        cv.hline(sx0, f.rtop + 40, sx1 - sx0, "steeldark")
    for x in range(f.W):
        cv.set(x, f.rtop, lime(5)); cv.set(x, f.rtop + 1, lime(3))
        cv.set(x, f.fy - 3, lime(5)); cv.set(x, f.fy - 2, lime(3))
        if x % 4 == 0:
            cv.vline(x, f.fy - 7, 4, lime(4))
        cv.set(x, f.fy - 8, lime(5))
    for y in range(f.rtop, f.fy):
        cv.set(0, y, lime(4)); cv.set(1, y, lime(3)); cv.set(f.W - 1, y, lime(1)); cv.set(f.W - 2, y, lime(2))


def pediment(cv: Canvas, f: Frame) -> None:
    """Pediment over the pavilion, with an open book and a sunburst in the tympanum."""
    cx, fy = f.cx, f.fy
    ph, pw = 24, f.px1 - f.px0 + 8
    for k in range(ph):
        half = int((pw / 2) * (1 - k / ph))
        for x in range(cx - half, cx + half):
            c = lime(3.2 + (bayer(x, k) - 0.5) * 0.6)
            if x <= cx - half + 1:
                c = lime(5)
            elif x >= cx + half - 2:
                c = lime(1)
            cv.set(x, fy - k, c)
    cv.hline(cx - pw // 2, fy, pw, lime(5))
    for r in (6, 9, 12):
        for a in range(0, 181, 10):
            t = math.radians(a)
            cv.set(int(cx + math.cos(t) * r * 1.3), int(fy - 3 - math.sin(t) * r * 0.85), "brass")
    for x in range(-9, 10):
        cv.vline(cx + x, fy - 8 + abs(x) // 4, 5, "ivory" if x < 0 else "bone")
    cv.vline(cx, fy - 9, 7, "tan")


def drum_windows(f: Frame) -> list[tuple[int, int, int, int]]:
    rcy = f.rtop + WALTER.d * T // 2 + 4
    return [(f.cx + k * 10 - 2, rcy - 19, 4, 13) for k in range(-3, 4)]


def dome(cv: Canvas, f: Frame) -> None:
    """Limestone drum with windows, ribbed copper dome, lantern, gilded star."""
    cx = f.cx
    rcy = f.rtop + WALTER.d * T // 2 + 4
    cylinder(cv, cx, rcy - 34, 40, 10, 28, LIME, cap=False, outline=False)
    for (wx, wy, ww, wh) in drum_windows(f):
        cv.rect(wx, wy, ww, wh, "windowdark")
        cv.vline(wx, wy, wh, "night")
        cv.set(wx + 1, wy - 1, "bone"); cv.set(wx + 2, wy - 1, "bone")
    cv.hline(cx - 40, rcy - 26, 81, lime(5))
    for yy in range(-42, 1):
        for xx in range(-40, 41):
            u, v = xx / 40, yy / 42
            if u * u + v * v <= 1:
                nz = math.sqrt(max(0, 1 - u * u - v * v))
                light = max(0, -u * 0.6 - v * 0.5 + nz * 0.6)
                i = 0.6 + light * 4.4 + (bayer(xx, yy) - 0.5) * 0.8
                if (xx + 40) % 10 == 0:
                    i -= 1.2
                cv.set(cx + xx, rcy - 26 + yy, rstep(COPPER, i))
    lt = rcy - 26 - 42
    cylinder(cv, cx, lt - 12, 6, 3, 10, LIME, cap=True, outline=False)
    for yy in range(-7, 1):
        for xx in range(-7, 8):
            if (xx / 7) ** 2 + (yy / 7) ** 2 <= 1:
                cv.set(cx + xx, lt - 12 + yy, rstep(COPPER, 2 + (xx < 0) * 2))
    cv.vline(cx, lt - 26, 8, "golddark")
    for (dx, dy) in ((0, -4), (-1, -3), (0, -3), (1, -3), (-3, -2), (-2, -2), (-1, -2), (0, -2), (1, -2),
                     (2, -2), (3, -2), (-1, -1), (0, -1), (1, -1), (-2, 0), (-1, 0), (1, 0), (2, 0)):
        cv.set(cx + dx, lt - 26 + dy, "gold" if dx <= 0 else "golddark")


# ---------------------------------------------------------------------- night overlay
def glow_layer(cv: Canvas, f: Frame) -> Canvas:
    """Late study hours: the loggia windows, the door fanlights and the lanterns stay bright after dark.

    The overlay is drawn all day as an ordinary prop and at full brightness at night, so it only copies pixels
    that are already warm in the building itself."""
    glow = Canvas(cv.w, cv.h)
    for y in range(cv.h):
        for x in range(cv.w):
            c = cv.get(x, y)
            if c == "lamplight" or (f.px0 < x < f.px1 and f.r0 < y < f.gy0 and c in WARM):
                glow.set(x, y, c)
    return glow


def walter() -> None:
    from buildings_civic import save_building, save_overlay
    base, fh = build(WALTER)
    cv = Canvas(base.w, base.h + DOME)
    cv.blit(base, 0, DOME)
    f = Frame(cv, fh)
    brick_wall(cv, f)
    rusticated_ground(cv, f)
    cornice(cv, f)
    wings(cv, f)
    pavilion(cv, f)
    entrance(cv, f)
    roof(cv, f)
    pediment(cv, f)
    dome(cv, f)
    H = cv.h
    lights = [{"offset": [x, -(H - (f.fb - 24))], "radius": 56, "color": [1.0, 0.82, 0.55],
               "intensity": 0.8, "nightOnly": True, "flicker": {"amp": 0.04, "speed": 1.3}}
              for x in (f.cx - 22, f.cx + 22)]
    save_building(cv, WALTER.id, WALTER.d, fh, cast=int(fh * 0.6), lights=lights)
    save_overlay(glow_layer(cv, f), "bld_walter_glow", hours=(18, 7))


def generate() -> list:
    import buildings_civic as bc
    start = len(bc.OUT)
    walter()
    items = bc.OUT[start:]
    del bc.OUT[start:]
    return items
